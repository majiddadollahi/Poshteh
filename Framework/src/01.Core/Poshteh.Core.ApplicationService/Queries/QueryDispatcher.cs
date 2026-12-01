using System.Collections.Concurrent;
using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.Domain;
using System.Reflection;

namespace Poshteh.Core.ApplicationService.Queries;

/// <summary>
/// Default <see cref="IQueryDispatcher"/>: resolves the matching <see cref="IQueryHandler{TQuery,TResponse}"/>
/// and any registered <see cref="IPipelineBehavior{TRequest,TResponse}"/> from the composition root, then runs the
/// query through the behavior chain (outermost registered first) down to the handler.
/// </summary>
public sealed class QueryDispatcher(IServiceProvider serviceProvider) : IQueryDispatcher
{
    private static readonly ConcurrentDictionary<(Type Request, Type Response), Func<QueryDispatcher, object, CancellationToken, object>> Senders = new();
    private static readonly MethodInfo SendInternalMethod = typeof(QueryDispatcher)
        .GetMethod(nameof(SendInternal), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public Task<Result<TResponse>> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var sender = Senders.GetOrAdd((query.GetType(), typeof(TResponse)), static key => CreateSender(key.Request, key.Response));
        return (Task<Result<TResponse>>)sender(this, query, cancellationToken);
    }

    private static Func<QueryDispatcher, object, CancellationToken, object> CreateSender(Type requestType, Type responseType)
    {
        var dispatcher = Expression.Parameter(typeof(QueryDispatcher), "dispatcher");
        var request = Expression.Parameter(typeof(object), "request");
        var cancellationToken = Expression.Parameter(typeof(CancellationToken), "cancellationToken");
        var call = Expression.Call(
            dispatcher,
            SendInternalMethod.MakeGenericMethod(requestType, responseType),
            Expression.Convert(request, requestType),
            cancellationToken);

        return Expression.Lambda<Func<QueryDispatcher, object, CancellationToken, object>>(
            Expression.Convert(call, typeof(object)),
            dispatcher,
            request,
            cancellationToken).Compile();
    }

    private async Task<Result<TResponse>> SendInternal<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken)
        where TQuery : IQuery<TResponse>
    {
        var handler = serviceProvider.GetRequiredService<IQueryHandler<TQuery, TResponse>>();
        var behaviors = serviceProvider.GetServices<IPipelineBehavior<TQuery, TResponse>>().Reverse();

        RequestHandlerDelegate<TResponse> pipeline = () => handler.Handle(query, cancellationToken);

        foreach (var behavior in behaviors)
        {
            var next = pipeline;
            pipeline = () => behavior.Handle(query, next, cancellationToken);
        }

        return await pipeline();
    }
}
