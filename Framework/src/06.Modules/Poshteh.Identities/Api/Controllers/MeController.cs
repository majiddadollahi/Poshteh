using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Me.Queries;
using Poshteh.Identities.Application.Users.Commands;
using Poshteh.Identities.Application.Users.Queries;

namespace Poshteh.Identities.Api.Controllers;

/// <summary>Self-service endpoints for the signed-in user (protected by the self-service policy, T2).</summary>
[Route("me")]
[Authorize(Policy = IdentitiesPolicies.SelfService)]
internal sealed class MeController : IdentitiesControllerBase
{
    [HttpGet]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse<UserDto>>(200)]
    public Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Query(new GetUserByIdQuery(ActorUserId), cancellationToken);

    [HttpPut]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse<UserDto>>(200)]
    public Task<IActionResult> Update([FromBody] UpdateMyProfileRequest request, CancellationToken cancellationToken) =>
        Command(new UpdateMyProfileCommand(ActorUserId, request.FirstName, request.LastName, request.PhoneNumber, request.ProfilePictureUrl),
            "Identities.User.ProfileUpdated", cancellationToken);

    /// <summary>Changing the email (often the account-recovery address) requires the current password.</summary>
    [HttpPost("change-email")]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> ChangeEmail([FromBody] ChangeEmailRequest request, CancellationToken cancellationToken) =>
        Command(new ChangeMyEmailCommand(ActorUserId, request.CurrentPassword, request.NewEmail), "Identities.User.EmailChanged", cancellationToken);

    [HttpPost("change-password")]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse>(200)]
    public Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken) =>
        Command(new ChangeMyPasswordCommand(ActorUserId, request.CurrentPassword, request.NewPassword), "Identities.User.PasswordChanged", cancellationToken);

    [HttpGet("accesses")]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse<MyAccessesDto>>(200)]
    public Task<IActionResult> GetAccesses(CancellationToken cancellationToken) =>
        Query(new GetMyAccessesQuery(ActorUserId), cancellationToken);

    [HttpGet("access-version")]
    [RequireIdentityPermission]
    [ProducesResponseType<ApiResponse<AccessVersionDto>>(200)]
    public Task<IActionResult> GetAccessVersion(CancellationToken cancellationToken) =>
        Query(new GetAccessVersionQuery(), cancellationToken);
}
