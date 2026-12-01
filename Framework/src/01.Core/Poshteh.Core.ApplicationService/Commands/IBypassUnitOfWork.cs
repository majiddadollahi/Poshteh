namespace Poshteh.Core.ApplicationService.Commands;

/// <summary>
/// Marks a command that owns its own persistence (e.g. a module with a separate DbContext and explicit
/// transaction). <see cref="Behaviors.TransactionBehavior{TRequest, TResponse}"/> does not commit the host's
/// <see cref="Poshteh.Core.Domain.IUnitOfWork"/> after it, so unrelated pending changes in the same scope are
/// not saved as a side effect.
/// </summary>
public interface IBypassUnitOfWork
{
}
