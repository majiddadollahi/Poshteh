using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.Events;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Tests.Dispatchers;

public sealed class DispatcherTests
{
    [Fact]
    public async Task CommandAndQueryDispatchers_ReuseCompiledPathsAndReturnResults()
    {
        var services = new ServiceCollection()
            .AddSingleton<ICommandHandler<TestCommand, int>, TestCommandHandler>()
            .AddSingleton<IQueryHandler<TestQuery, string>, TestQueryHandler>()
            .BuildServiceProvider();
        var commands = new CommandDispatcher(services);
        var queries = new QueryDispatcher(services);

        Assert.Equal(42, (await commands.Send(new TestCommand(41))).Value);
        Assert.Equal(43, (await commands.Send(new TestCommand(42))).Value);
        Assert.Equal("first", (await queries.Send(new TestQuery("first"))).Value);
        Assert.Equal("second", (await queries.Send(new TestQuery("second"))).Value);
    }

    [Fact]
    public async Task ObjectEventPublish_UsesTypedHandlerOnRepeatedCalls()
    {
        var handler = new TestEventHandler();
        var services = new ServiceCollection()
            .AddSingleton<IDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var eventBus = new InMemoryEventBus(services);

        await eventBus.PublishAsync((object)new TestEvent());
        await eventBus.PublishAsync((object)new TestEvent());

        Assert.Equal(2, handler.Calls);
    }

    private sealed record TestCommand(int Value) : ICommand<int>;
    private sealed record TestQuery(string Value) : IQuery<string>;
    private sealed record TestEvent : IDomainEvent
    {
        public DateTime OccurredOn { get; } = DateTime.UtcNow;
    }

    private sealed class TestCommandHandler : ICommandHandler<TestCommand, int>
    {
        public Task<Result<int>> Handle(TestCommand command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(command.Value + 1));
    }

    private sealed class TestQueryHandler : IQueryHandler<TestQuery, string>
    {
        public Task<Result<string>> Handle(TestQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(query.Value));
    }

    private sealed class TestEventHandler : IDomainEventHandler<TestEvent>
    {
        public int Calls { get; private set; }

        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }
}
