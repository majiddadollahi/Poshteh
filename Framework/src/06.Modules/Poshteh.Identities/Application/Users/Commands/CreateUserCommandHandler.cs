using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Contracts.Events;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class CreateUserCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    IdentitiesAccessGuard guard) : ICommandHandler<CreateUserCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var created = await scope.ExecuteAsync(async token =>
        {
            var roleIds = (command.RoleIds ?? []).Distinct().ToArray();
            var roles = await scope.Db.Roles.Where(role => roleIds.Contains(role.Id)).ToListAsync(token);
            if (roles.Count != roleIds.Length)
            {
                return Result.Failure<long>(IdentitiesErrors.RoleNotFound);
            }

            var user = new User
            {
                UserName = command.UserName.Trim(),
                Email = string.IsNullOrWhiteSpace(command.Email) ? null : command.Email.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
                FirstName = command.FirstName.Trim(),
                LastName = command.LastName.Trim(),
                IsActive = true,
                RegisteredAt = scope.UtcNow
            };

            var result = await userManager.CreateAsync(user, command.Password);
            if (!result.Succeeded)
            {
                return Result.Failure<long>(IdentityResultMapper.ToError(result));
            }

            foreach (var role in roles)
            {
                var allowed = await guard.CanChangeMembershipAsync(command.ActorUserId, user.Id, role, scope.Db, token);
                if (allowed.IsFailure)
                {
                    return Result.Failure<long>(allowed.Error);
                }

                scope.Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            }

            if (roles.Count > 0)
            {
                scope.MarkAccessChanged();
                scope.Raise(new IdentityUserRolesChanged(user.Id));
            }

            scope.Raise(new IdentityUserCreated(user.Id, user.UserName));
            scope.Audit("User.Created", command.ActorUserId, "User", user.Id);
            return Result.Success(user.Id);
        }, cancellationToken);

        if (created.IsFailure)
        {
            return Result.Failure<UserDto>(created.Error);
        }

        var dto = await IdentitiesReadModels.LoadUserAsync(scope.Db, created.Value, cancellationToken);
        return Result.Success(dto!);
    }
}
