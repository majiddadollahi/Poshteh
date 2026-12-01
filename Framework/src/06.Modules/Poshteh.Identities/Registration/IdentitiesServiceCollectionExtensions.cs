using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Catalog;
using Poshteh.Identities.Api.Conventions;
using Poshteh.Identities.Application.Catalog;
using Poshteh.Identities.Application.Permissions;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Application.Users;
using Poshteh.Identities.Contracts.Credentials;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Contracts.Users;
using Poshteh.Identities.Domain.Roles;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Auditing;
using Poshteh.Identities.Infrastructure.Caching;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;
using Poshteh.Identities.Localization;

namespace Poshteh.Identities.Registration;

public static class IdentitiesServiceCollectionExtensions
{
    /// <summary>
    /// Enables the Identities module: persistence, ASP.NET Core Identity user store, handlers and validators of this
    /// module only, Contracts implementations, permission cache, options (validated at startup), localization,
    /// controllers with their route prefix, and the module's authorization policies. Calling it again only applies
    /// <paramref name="configure"/>; nothing is registered twice. It never registers an authentication scheme and
    /// never changes the host's authentication or authorization settings beyond adding the module's own policies.
    /// The host still adds <c>UseAuthentication()</c>, <c>UseAuthorization()</c> and <c>MapControllers()</c>.
    /// </summary>
    public static IServiceCollection AddPoshtehIdentities(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<IdentitiesOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IdentitiesMarker)))
        {
            if (configure is not null)
            {
                services.Configure(configure);
            }

            return services;
        }

        services.AddSingleton<IdentitiesMarker>();
        AddIdentitiesOptions(services, configuration, configure);
        AddIdentitiesPersistence(services);
        AddIdentitiesApplication(services);
        AddIdentitiesApi(services);
        return services;
    }

    private static void AddIdentitiesOptions(IServiceCollection services, IConfiguration configuration, Action<IdentitiesOptions>? configure)
    {
        var builder = services.AddOptions<IdentitiesOptions>()
            .Bind(configuration.GetSection(IdentitiesOptions.SectionName))
            .Configure(options =>
            {
                if (string.IsNullOrWhiteSpace(options.ConnectionString))
                {
                    options.ConnectionString = configuration.GetConnectionString(IdentitiesOptions.ConnectionStringName);
                }
            });

        if (configure is not null)
        {
            builder.Configure(configure);
        }

        builder.PostConfigure(options => options.RoutePrefix = options.RoutePrefix?.Trim().Trim('/') ?? string.Empty);
        builder.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<IdentitiesOptions>, IdentitiesOptionsValidator>());
    }

    private static void AddIdentitiesPersistence(IServiceCollection services)
    {
        services.AddDbContext<IdentitiesDbContext>((provider, builder) =>
        {
            var options = provider.GetRequiredService<IOptions<IdentitiesOptions>>().Value;
            void Sql(Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder sql) => sql
                .MigrationsAssembly(typeof(IdentitiesDbContext).Assembly.GetName().Name)
                .MigrationsHistoryTable(IdentitiesDbContext.MigrationsHistoryTable, IdentitiesDbContext.Schema);

            // Without a connection string the provider is still configured, so design-time tools can supply one
            // (dotnet ef ... --connection, migration bundles). The host itself refuses to start without it.
            if (string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                builder.UseSqlServer(Sql);
            }
            else
            {
                builder.UseSqlServer(options.ConnectionString, Sql);
            }

            options.ConfigureDbContext?.Invoke(builder);
        });

        services.AddIdentityCore<User>()
            .AddRoles<Role>()
            .AddEntityFrameworkStores<IdentitiesDbContext>();

        services.AddOptions<IdentityOptions>().Configure<IOptions<IdentitiesOptions>>((identity, module) =>
        {
            var password = module.Value.Password;
            identity.Password.RequiredLength = password.RequiredLength;
            identity.Password.RequireDigit = password.RequireDigit;
            identity.Password.RequireLowercase = password.RequireLowercase;
            identity.Password.RequireUppercase = password.RequireUppercase;
            identity.Password.RequireNonAlphanumeric = password.RequireNonAlphanumeric;
            identity.Password.RequiredUniqueChars = password.RequiredUniqueChars;
            identity.User.RequireUniqueEmail = module.Value.RequireUniqueEmail;
            identity.Lockout.AllowedForNewUsers = true;
        });

        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPasswordValidator<User>, PasswordRuleValidator>());
    }

    private static void AddIdentitiesApplication(IServiceCollection services)
    {
        services.AddPoshtehApplicationCore();
        services.AddPoshtehHandlersFrom(typeof(IdentitiesDbContext).Assembly);

        services.AddPoshtehLocalization();
        services.AddPoshtehMessageResources<IdentitiesMessages>("Identities.");

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AccessCache>();
        services.AddScoped<IdentitiesWriteScope>();
        services.AddScoped<IdentitiesAccessGuard>();
        services.AddScoped<IdentityPermissionService>();
        services.AddSingleton<IEndpointCatalogSource, EndpointCatalogSource>();

        // Contracts and extension points: TryAdd so the host can replace them.
        services.TryAddScoped<IIdentityPermissionService>(provider => provider.GetRequiredService<IdentityPermissionService>());
        services.TryAddScoped<IIdentityUserReader, IdentityUserReader>();
        services.TryAddScoped<IIdentityAccountService, IdentityAccountService>();
        services.TryAddScoped<IIdentityCredentialValidator, IdentityCredentialValidator>();
        services.TryAddScoped<IIdentityAuditSink, LoggingIdentityAuditSink>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IIdentityPermissionCatalogContributor, IdentitiesCatalogContributor>());

        services.AddHostedService<IdentitiesStartupService>();
    }

    private static void AddIdentitiesApi(IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddAuthorization();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, HostPolicyRequirementHandler>());
        services.AddOptions<AuthorizationOptions>().Configure<IOptions<IdentitiesOptions>>((authorization, module) =>
        {
            var administration = module.Value.AdministrationPolicyName;
            var selfService = module.Value.SelfServicePolicyName ?? administration;
            authorization.AddPolicy(IdentitiesPolicies.Administration, policy => policy.AddRequirements(new HostPolicyRequirement(administration)));
            authorization.AddPolicy(IdentitiesPolicies.SelfService, policy => policy.AddRequirements(new HostPolicyRequirement(selfService)));
        });

        var moduleAssembly = typeof(IdentitiesDbContext).Assembly;
        services.AddControllers().ConfigureApplicationPartManager(manager =>
        {
            if (!manager.ApplicationParts.OfType<AssemblyPart>().Any(part => part.Assembly == moduleAssembly))
            {
                manager.ApplicationParts.Add(new AssemblyPart(moduleAssembly));
            }

            manager.FeatureProviders.Add(new IdentitiesControllerFeatureProvider());
        });

        services.AddOptions<MvcOptions>().Configure<IOptions<IdentitiesOptions>>((mvc, module) =>
            mvc.Conventions.Add(new IdentitiesApiConvention(module.Value.RoutePrefix)));
    }
}
