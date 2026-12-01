using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Catalog;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Accesses;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Application.Initial.Commands;

/// <summary>
/// Seeds an empty, migrated database in one transaction: the administrator, developer and public system roles, every
/// declared feature, every access (contributors first, then the discovered endpoints) with its feature links, and the
/// first user as a member of the administrator and developer roles. Refuses when the setup key is not configured or
/// does not match, and when any user, role, feature or access already exists; an application lock serializes
/// concurrent attempts so only one can succeed.
/// </summary>
internal sealed partial class InitializeIdentitiesCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    ILookupNormalizer normalizer,
    IEnumerable<IIdentityPermissionCatalogContributor> contributors,
    IEndpointCatalogSource endpoints,
    IOptions<IdentitiesOptions> options,
    ILogger<InitializeIdentitiesCommandHandler> logger) : ICommandHandler<InitializeIdentitiesCommand, InitialSetupDto>
{
    public async Task<Result<InitialSetupDto>> Handle(InitializeIdentitiesCommand command, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.SetupKey))
        {
            return Result.Failure<InitialSetupDto>(IdentitiesErrors.InitialSetupDisabled);
        }

        if (!KeysMatch(settings.SetupKey, command.SetupKey))
        {
            LogInvalidSetupKey(logger);
            return Result.Failure<InitialSetupDto>(IdentitiesErrors.InitialSetupKeyInvalid);
        }

        if ((await scope.Db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return Result.Failure<InitialSetupDto>(IdentitiesErrors.InitialDatabaseNotMigrated);
        }

        var catalog = BuildCatalog();

        var result = await scope.ExecuteAsync(async token =>
        {
            await AcquireSetupLockAsync(token);

            var existing = new[]
            {
                await scope.Db.Users.CountAsync(token),
                await scope.Db.Roles.CountAsync(token),
                await scope.Db.Features.CountAsync(token),
                await scope.Db.Accesses.CountAsync(token)
            };
            if (existing.Any(count => count > 0))
            {
                return Result.Failure<InitialSetupDto>(Error.WithArgs(IdentitiesErrors.AlreadyInitializedCode, existing.Cast<object>().ToArray()));
            }

            var administratorRole = AddSystemRole(settings.AdministratorRoleName);
            var developerRole = AddSystemRole(settings.DeveloperRoleName);
            AddSystemRole(settings.PublicRoleName);
            var features = AddFeatures(catalog);
            AddAccesses(catalog, features);
            await scope.Db.SaveChangesAsync(token);

            var userName = command.UserName.Trim();
            var user = new User
            {
                UserName = userName,
                Email = string.IsNullOrWhiteSpace(command.Email) ? null : command.Email.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
                FirstName = command.FirstName.Trim(),
                LastName = command.LastName.Trim(),
                IsActive = true,
                RegisteredAt = scope.UtcNow
            };

            var created = await userManager.CreateAsync(user, command.Password);
            if (!created.Succeeded)
            {
                return Result.Failure<InitialSetupDto>(IdentityResultMapper.ToError(created));
            }

            // The first user is the first developer: only a developer can add developers, so nobody else could.
            scope.Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = administratorRole.Id });
            scope.Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = developerRole.Id });

            scope.MarkAccessChanged();
            scope.Raise(new IdentityUserCreated(user.Id, userName));
            scope.Raise(new IdentityUserRolesChanged(user.Id));
            scope.Audit("Identities.Initialized", null, "User", user.Id, new Dictionary<string, string?>
            {
                ["Features"] = features.Count.ToString(CultureInfo.InvariantCulture),
                ["Accesses"] = catalog.Accesses.Count.ToString(CultureInfo.InvariantCulture)
            });

            return Result.Success(new InitialSetupDto(user.Id, userName, 3, features.Count, catalog.Accesses.Count));
        }, cancellationToken);

        if (result.IsSuccess)
        {
            LogInitialized(logger, result.Value.UserName, result.Value.Features, result.Value.Accesses);
        }

        return result;
    }

    private PermissionCatalogBuilder BuildCatalog()
    {
        var builder = new PermissionCatalogBuilder();
        foreach (var contributor in contributors)
        {
            builder.CurrentSource = contributor.Source;
            contributor.Contribute(builder);
        }

        endpoints.Contribute(builder);
        builder.Validate();
        return builder;
    }

    private async Task AcquireSetupLockAsync(CancellationToken cancellationToken)
    {
        var lockResult = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await scope.Db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = N'Poshteh.Identities.Initial', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 15000",
            [lockResult],
            cancellationToken);
        if ((int)lockResult.Value < 0)
        {
            throw new TimeoutException("Identities: timed out waiting for the initial setup lock.");
        }
    }

    private Role AddSystemRole(string name)
    {
        var role = new Role
        {
            Name = name,
            NormalizedName = normalizer.NormalizeName(name),
            IsSystemRole = true,
            IsActive = true,
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        scope.Db.Roles.Add(role);
        return role;
    }

    private Dictionary<string, Feature> AddFeatures(PermissionCatalogBuilder catalog)
    {
        var features = new Dictionary<string, Feature>(StringComparer.Ordinal);
        var sortOrder = 0;
        foreach (var declaration in catalog.Features)
        {
            var feature = new Feature { Key = declaration.Key, Title = declaration.Title, Source = declaration.Source, IsEnabled = true, SortOrder = sortOrder++ };
            features[declaration.Key] = feature;
            scope.Db.Features.Add(feature);
        }

        foreach (var declaration in catalog.Features.Where(declaration => declaration.ParentKey is not null))
        {
            features[declaration.Key].Parent = features[declaration.ParentKey!];
        }

        return features;
    }

    private void AddAccesses(PermissionCatalogBuilder catalog, Dictionary<string, Feature> features)
    {
        var now = scope.UtcNow;
        foreach (var declaration in catalog.Accesses)
        {
            var access = new Access
            {
                Key = declaration.Key,
                Title = declaration.Title,
                Source = declaration.Source,
                HttpMethod = declaration.HttpMethod,
                RoutePattern = declaration.RoutePattern,
                Mode = declaration.Mode,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var featureKey in declaration.FeatureKeys.Distinct(StringComparer.Ordinal))
            {
                access.FeatureAccesses.Add(new FeatureAccess { Feature = features[featureKey], Access = access });
            }

            scope.Db.Accesses.Add(access);
        }
    }

    /// <summary>Constant-time comparison of the hashes, so neither the content nor the length of the key leaks through timing.</summary>
    private static bool KeysMatch(string configured, string? supplied) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(configured.Trim())),
            SHA256.HashData(Encoding.UTF8.GetBytes((supplied ?? string.Empty).Trim())));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identities: initial setup refused, the setup key does not match.")]
    private static partial void LogInvalidSetupKey(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Identities: initial setup completed by '{UserName}' ({Features} features, {Accesses} accesses). Remove Identities:SetupKey now.")]
    private static partial void LogInitialized(ILogger logger, string userName, int features, int accesses);
}
