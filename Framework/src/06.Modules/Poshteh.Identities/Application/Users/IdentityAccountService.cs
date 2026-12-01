using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Contracts.Users;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users;

internal sealed class IdentityAccountService(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    ILookupNormalizer normalizer) : IIdentityAccountService
{
    public Task<Result<long>> CreateAccountAsync(CreateIdentityAccountRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return scope.ExecuteAsync(async token =>
        {
            var roleNames = (request.RoleNames ?? []).Select(normalizer.NormalizeName).Distinct(StringComparer.Ordinal).ToArray();
            var roles = await scope.Db.Roles.Where(role => roleNames.Contains(role.NormalizedName!)).ToListAsync(token);
            if (roles.Count != roleNames.Length)
            {
                return Result.Failure<long>(IdentitiesErrors.RoleNotFound);
            }

            var user = new User
            {
                UserName = request.UserName.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                IsActive = true,
                RegisteredAt = scope.UtcNow
            };

            var created = await userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                return Result.Failure<long>(IdentityResultMapper.ToError(created));
            }

            foreach (var role in roles)
            {
                scope.Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            }

            if (roles.Count > 0)
            {
                scope.MarkAccessChanged();
            }

            scope.Raise(new IdentityUserCreated(user.Id, user.UserName));
            scope.Audit("User.Created", null, "User", user.Id);
            return Result.Success(user.Id);
        }, cancellationToken);
    }

    public async Task RecordSignInAsync(long userId, CancellationToken cancellationToken = default)
    {
        var now = scope.UtcNow;
        await scope.Db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.LastSignInAt, now), cancellationToken);
    }
}
