using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Requests;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Initial.Commands;
using Poshteh.Identities.Application.Initial.Queries;

namespace Poshteh.Identities.Api.Controllers;

/// <summary>
/// One-time setup of an empty database. The only anonymous controller of the module: there is no user to authenticate
/// yet, so the configured <c>Identities:SetupKey</c> protects it, and it refuses once any identity data exists.
/// </summary>
[Route("initial")]
[AllowAnonymous]
internal sealed class InitialController : IdentitiesControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiResponse<InitialSetupStatusDto>>(200)]
    public Task<IActionResult> GetStatus(CancellationToken cancellationToken) =>
        Query(new GetInitialSetupStatusQuery(), cancellationToken);

    /// <summary>
    /// Creates every endpoint (as an access) and feature, the administrator, developer and public roles, and the first
    /// user as an administrator and developer. 403 without the right setup key, 409 when the database is not empty.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<InitialSetupDto>>(200)]
    [ProducesResponseType<ApiResponse<object>>(409)]
    public Task<IActionResult> Initialize([FromBody] InitialSetupRequest request, CancellationToken cancellationToken) =>
        Command(new InitializeIdentitiesCommand(request.SetupKey, request.UserName, request.Password, request.FirstName,
            request.LastName, request.Email, request.PhoneNumber), "Identities.Initial.Completed", cancellationToken);
}
