using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Identities.Application.Dtos;

namespace Poshteh.Identities.Application.Initial.Commands;

/// <summary>
/// One-time setup of an empty database, sent anonymously with the configured setup key. It has no actor, so it does
/// not derive from <c>IdentityCommand</c>, but like every module command it owns its transaction.
/// </summary>
internal sealed record InitializeIdentitiesCommand(
    string SetupKey,
    string UserName,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PhoneNumber) : ICommand<InitialSetupDto>, IBypassUnitOfWork;
