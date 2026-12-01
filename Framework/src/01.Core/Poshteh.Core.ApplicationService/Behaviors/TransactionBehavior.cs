using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Behaviors;

public sealed class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _serviceProvider;

    public TransactionBehavior(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task<Result<TResponse>> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken = default)
    {
        if (request is not ICommand<TResponse> or IBypassUnitOfWork)
        {
            return await next();
        }

        var unitOfWork = _serviceProvider.GetService<IUnitOfWork>();
        if (unitOfWork is null)
        {
            return await next();
        }

        try
        {
            var result = await next();
            if (result.IsSuccess)
            {
                await unitOfWork.CommitAsync(cancellationToken);
            }
            else
            {
                await unitOfWork.RollbackAsync(CleanupToken(cancellationToken));
            }

            return result;
        }
        catch
        {
            await unitOfWork.RollbackAsync(CleanupToken(cancellationToken));
            throw;
        }
    }

    private static CancellationToken CleanupToken(CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested ? CancellationToken.None : cancellationToken;
}
