using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Security;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class UpdateUserCommandHandler(
    IdentitiesWriteScope scope,
    UserManager<User> userManager,
    IdentitiesAccessGuard guard)
    : ICommandHandler<UpdateUserCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        var updated = await scope.ExecuteAsync(async token =>
        {
            var user = await userManager.FindByIdAsync(command.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null)
            {
                return Result.Failure(IdentitiesErrors.UserNotFound);
            }

            var allowed = await guard.CanManageUserAsync(command.ActorUserId, user.Id, scope.Db, token);
            if (allowed.IsFailure)
            {
                return allowed;
            }

            user.FirstName = command.FirstName.Trim();
            user.LastName = command.LastName.Trim();
            user.Email = string.IsNullOrWhiteSpace(command.Email) ? null : command.Email.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim();
            user.ProfilePictureUrl = string.IsNullOrWhiteSpace(command.ProfilePictureUrl) ? null : command.ProfilePictureUrl.Trim();

            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(result));
            }

            scope.Audit("User.Updated", command.ActorUserId, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        if (updated.IsFailure)
        {
            return Result.Failure<UserDto>(updated.Error);
        }

        return Result.Success((await IdentitiesReadModels.LoadUserAsync(scope.Db, command.UserId, cancellationToken))!);
    }
}
