using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Core.ApplicationService.Localization;
using Poshteh.Core.ApplicationService.Localization.Json;
using Poshteh.Core.ApplicationService.Tests.Localization;
using Poshteh.Core.ApplicationService.Tests.Localization.Json;
using Poshteh.Core.Contract.Localization;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Tests.DependencyInjection;

public sealed class RegistrationIdempotencyTests
{
    [Fact]
    public void AddApplicationService_CalledTwice_DoesNotDuplicateBehaviorsOrHandlers()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationService(typeof(RegistrationIdempotencyTests).Assembly);
        services.AddApplicationService(typeof(RegistrationIdempotencyTests).Assembly);
        services.AddPoshtehApplicationCore();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = provider.CreateScope();

        Assert.Equal(4, scope.ServiceProvider.GetServices<IPipelineBehavior<PingCommand, Unit>>().Count());
        Assert.Single(services, d => d.ServiceType == typeof(ICommandHandler<PingCommand, Unit>));
        Assert.Single(services, d => d.ServiceType == typeof(IValidator<PingCommand>));
        Assert.Single(services, d => d.ServiceType == typeof(IAsyncValidator<PingCommand>));
        Assert.Single(services, d => d.ServiceType == typeof(ICommandDispatcher));
    }

    [Fact]
    public void AddPoshtehHandlersFrom_BeforeOrAfterHostRegistration_KeepsSingleRegistrations_AndScansValidators()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPoshtehApplicationCore();
        services.AddPoshtehHandlersFrom(typeof(RegistrationIdempotencyTests).Assembly);
        services.AddApplicationService(typeof(RegistrationIdempotencyTests).Assembly);

        Assert.Equal(4, services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>)));
        Assert.Single(services, d => d.ServiceType == typeof(ICommandHandler<PingCommand, Unit>));
        Assert.Single(services, d => d.ServiceType == typeof(IValidator<PingCommand>));
        Assert.Single(services, d => d.ServiceType == typeof(IAsyncValidator<PingCommand>));
    }

    [Fact]
    public void AddApplicationService_ScansSyncAndAsyncValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationService(typeof(RegistrationIdempotencyTests).Assembly);

        Assert.Single(services, d => d.ServiceType == typeof(IValidator<PingCommand>));
        Assert.Single(services, d => d.ServiceType == typeof(IAsyncValidator<PingCommand>));
    }

    [Fact]
    public void CustomDispatcherRegisteredFirst_IsPreserved()
    {
        var services = new ServiceCollection();
        services.AddScoped<ICommandDispatcher, CustomDispatcher>();
        services.AddApplicationService();

        Assert.Equal(typeof(CustomDispatcher), Assert.Single(services, d => d.ServiceType == typeof(ICommandDispatcher)).ImplementationType);
    }

    [Fact]
    public void AddPoshtehLocalization_AccumulatesConfigureCalls()
    {
        var services = new ServiceCollection();
        services.AddPoshtehLocalization(options => options.FallbackMessage = "module");
        services.AddPoshtehLocalization(options => options.DefaultCultureName = "fa");

        var options = Assert.IsType<MessageLocalizationOptions>(
            Assert.Single(services, d => d.ServiceType == typeof(MessageLocalizationOptions)).ImplementationInstance);
        Assert.Equal("module", options.FallbackMessage);
        Assert.Equal("fa", options.DefaultCultureName);
    }

    [Fact]
    public async Task TransactionBehavior_SkipsCommit_ForBypassCommands()
    {
        var unitOfWork = new CountingUnitOfWork();
        var services = new ServiceCollection().AddSingleton<IUnitOfWork>(unitOfWork).BuildServiceProvider();

        await new TransactionBehavior<BypassCommand, Unit>(services).Handle(new BypassCommand(), () => Task.FromResult(Result.Success(Unit.Value)));
        await new TransactionBehavior<PingCommand, Unit>(services).Handle(new PingCommand(), () => Task.FromResult(Result.Success(Unit.Value)));

        Assert.Equal(1, unitOfWork.Commits);
        Assert.Equal(0, unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task TransactionBehavior_RollsBackFailureAndException()
    {
        var unitOfWork = new CountingUnitOfWork();
        var services = new ServiceCollection().AddSingleton<IUnitOfWork>(unitOfWork).BuildServiceProvider();
        var behavior = new TransactionBehavior<PingCommand, Unit>(services);

        var failure = await behavior.Handle(
            new PingCommand(),
            () => Task.FromResult(Result.Failure<Unit>(new Error("Command.Failed"))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => behavior.Handle(
            new PingCommand(),
            () => throw new InvalidOperationException("boom")));

        Assert.True(failure.IsFailure);
        Assert.Equal(0, unitOfWork.Commits);
        Assert.Equal(2, unitOfWork.Rollbacks);
    }

    [Fact]
    public void ResxHost_GetsConvenienceLocalizerAdapter()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPoshtehLocalization(options => options.DefaultCultureName = "fa");
        services.AddPoshtehMessageResources<TestMessages>();
        using var provider = services.BuildServiceProvider();

        var localizer = provider.GetRequiredService<IJsonMessageLocalizer>();

        Assert.IsType<MessageLocalizerAdapter>(localizer);
        Assert.Equal("Missing.Code|7", localizer.Get("Missing.Code", 7));
    }

    [Fact]
    public void JsonLocalizer_FallsBackToModuleResx_WhenCodeIsNotInCatalog()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPoshtehMessageResources<TestMessages>();
        services.AddSingleton(TestJsonCatalog.Create());
        services.AddSingleton<IRequestCultureAccessor>(new FixedCultureAccessor("fa"));
        services.AddPoshtehLocalization(); // registers the MessageResourceRegistry
        services.AddSingleton(sp => new JsonMessageLocalizer(
            sp.GetRequiredService<JsonMessageCatalog>(),
            sp.GetRequiredService<IRequestCultureAccessor>(),
            null,
            sp.GetRequiredService<MessageResourceRegistry>()));
        using var provider = services.BuildServiceProvider();
        var localizer = provider.GetRequiredService<JsonMessageLocalizer>();

        var resx = new System.Resources.ResourceManager(typeof(TestMessages)).GetString("Greeting", CultureInfo.GetCultureInfo("fa"));

        Assert.False(string.IsNullOrEmpty(resx));
        // "Greeting" exists only in resx; "Order.NotFound" only in the JSON catalog, which still wins.
        Assert.Equal(resx, localizer.Get("Greeting"));
        Assert.Equal("سفارش 7 یافت نشد", localizer.Get("Order.NotFound", 7));
        Assert.Equal("Missing.Code", localizer.Get("Missing.Code"));
    }

    public sealed record PingCommand : ICommand;

    public sealed record BypassCommand : ICommand, IBypassUnitOfWork;

    public sealed class PingCommandHandler : ICommandHandler<PingCommand, Unit>
    {
        public Task<Result<Unit>> Handle(PingCommand command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Unit.Value));
    }

    public sealed class PingCommandValidator : IValidator<PingCommand>
    {
        public Result Validate(PingCommand request) => Result.Success();
    }

    public sealed class PingCommandAsyncValidator : IAsyncValidator<PingCommand>
    {
        public Task<Result> ValidateAsync(PingCommand request, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }

    private sealed class CustomDispatcher : ICommandDispatcher
    {
        public Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int Commits { get; private set; }
        public int Rollbacks { get; private set; }

        public Task<int> CommitAsync(CancellationToken cancellationToken = default)
        {
            Commits++;
            return Task.FromResult(0);
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            Rollbacks++;
            return Task.CompletedTask;
        }
    }
}
