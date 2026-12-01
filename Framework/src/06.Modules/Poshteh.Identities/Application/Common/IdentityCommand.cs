using Poshteh.Core.ApplicationService.Commands;

namespace Poshteh.Identities.Application.Common;

/// <summary>
/// Base for every write command of the module. Commands own their transaction on <c>IdentitiesDbContext</c>,
/// so they bypass the host's <c>IUnitOfWork</c> commit (<see cref="IBypassUnitOfWork"/>).
/// <see cref="ActorUserId"/> is the authenticated caller, used by the escalation rules and audit.
/// </summary>
internal abstract record IdentityCommand<TResponse>(long ActorUserId) : ICommand<TResponse>, IBypassUnitOfWork;
