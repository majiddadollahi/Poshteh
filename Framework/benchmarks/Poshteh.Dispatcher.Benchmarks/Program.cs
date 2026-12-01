using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

[MemoryDiagnoser]
public class CommandDispatcherBenchmarks
{
    private static readonly PingCommand Command = new();
    private CommandDispatcher cachedDispatcher = null!;
    private ReflectionCommandDispatcher reflectionDispatcher = null!;

    [GlobalSetup]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICommandHandler<PingCommand, int>, PingCommandHandler>();
        var provider = services.BuildServiceProvider();

        cachedDispatcher = new CommandDispatcher(provider);
        reflectionDispatcher = new ReflectionCommandDispatcher(provider);

        // Pay the one-time delegate compilation cost outside the measured operation.
        cachedDispatcher.Send(Command).GetAwaiter().GetResult();
    }

    [Benchmark(Baseline = true)]
    public Task<Result<int>> ReflectionPerDispatch() => reflectionDispatcher.Send(Command);

    [Benchmark]
    public Task<Result<int>> CachedCompiledDelegate() => cachedDispatcher.Send(Command);

    public sealed record PingCommand : ICommand<int>;

    private sealed class PingCommandHandler : ICommandHandler<PingCommand, int>
    {
        public Task<Result<int>> Handle(PingCommand command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<int>.Success(42));
    }

    private sealed class ReflectionCommandDispatcher(IServiceProvider serviceProvider)
    {
        private static readonly MethodInfo SendInternalMethod = typeof(ReflectionCommandDispatcher)
            .GetMethod(nameof(SendInternal), BindingFlags.NonPublic | BindingFlags.Instance)!;

        public Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
        {
            var method = SendInternalMethod.MakeGenericMethod(command.GetType(), typeof(TResponse));
            return (Task<Result<TResponse>>)method.Invoke(this, [command, cancellationToken])!;
        }

        private Task<Result<TResponse>> SendInternal<TCommand, TResponse>(
            TCommand command,
            CancellationToken cancellationToken)
            where TCommand : ICommand<TResponse>
        {
            var handler = serviceProvider.GetRequiredService<ICommandHandler<TCommand, TResponse>>();
            return handler.Handle(command, cancellationToken);
        }
    }
}
