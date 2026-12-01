using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Application.Common;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Users;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Infrastructure.Persistence;

namespace Poshteh.Identities.Application.Users.Commands;

internal sealed class UpdateMyProfileCommandHandler(IdentitiesWriteScope scope, UserManager<User> userManager)
    : ICommandHandler<UpdateMyProfileCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(UpdateMyProfileCommand command, CancellationToken cancellationToken = default)
    {
        var updated = await scope.ExecuteAsync(async _ =>
        {
            var user = await userManager.FindByIdAsync(command.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null)
            {
                return Result.Failure(IdentitiesErrors.UserNotFound);
            }

            if (!user.IsActive)
            {
                return Result.Failure(IdentitiesErrors.UserInactive);
            }

            user.FirstName = command.FirstName.Trim();
            user.LastName = command.LastName.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim();
            user.ProfilePictureUrl = string.IsNullOrWhiteSpace(command.ProfilePictureUrl) ? null : command.ProfilePictureUrl.Trim();

            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return Result.Failure(IdentityResultMapper.ToError(result));
            }

            scope.Audit("User.ProfileUpdated", user.Id, "User", user.Id);
            return Result.Success();
        }, cancellationToken);

        if (updated.IsFailure)
        {
            return Result.Failure<UserDto>(updated.Error);
        }

        return Result.Success((await IdentitiesReadModels.LoadUserAsync(scope.Db, command.ActorUserId, cancellationToken))!);
    }
}
