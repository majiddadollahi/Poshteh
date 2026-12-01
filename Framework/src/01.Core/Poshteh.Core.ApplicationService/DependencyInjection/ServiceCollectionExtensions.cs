using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.Events;
using Poshteh.Core.ApplicationService.Localization;
using Poshteh.Core.ApplicationService.Queries;
using Poshteh.Core.Contract;
using Poshteh.Core.Contract.Localization;
using Poshteh.Core.Contract.Outbox;
using Poshteh.Shared.Kernel.Correlation;
using Poshteh.Shared.Kernel.Time;
using Poshteh.Shared.Kernel.Users;
using System.Reflection;

namespace Poshteh.Core.ApplicationService.DependencyInjection;

/// <summary>
/// Wires the default dispatcher/behavior/event infrastructure and scans the target assemblies for handlers.
/// The default behaviors are intentionally minimal and framework-level, but they remain extension points.
/// Every registration is idempotent: infrastructure uses <c>TryAdd</c> and behaviors/handlers use
/// <c>TryAddEnumerable</c>, so calling these methods more than once (or from a module and from the host,
/// in any order) never duplicates a pipeline behavior or a domain event handler.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers resx-based message localization. Each call's <paramref name="configure"/> is applied to the
    /// same <see cref="MessageLocalizationOptions"/> instance, so a module calling this first never hides the
    /// host's later configuration.
    /// </summary>
    public static IServiceCollection AddPoshtehLocalization(
        this IServiceCollection services,
        Action<MessageLocalizationOptions>? configure = null)
    {
        var options = GetOrAddLocalizationOptions(services);
        configure?.Invoke(options);

        services.TryAddSingleton(sp => new MessageResourceRegistry(sp.GetServices<IMessageResourceProvider>()));
        services.TryAddSingleton<IMessageLocalizer, ResourceManagerMessageLocalizer>();
        services.TryAddSingleton<IJsonMessageLocalizer>(sp => new MessageLocalizerAdapter(sp.GetRequiredService<IMessageLocalizer>()));
        return services;
    }

    /// <summary>
    /// Registers a message-resource marker and the key prefixes it owns (e.g. "Identity.").
    /// A key is only looked up in providers whose prefix it starts with, plus any provider registered
    /// with no prefix (catch-all/legacy). Two providers must not claim the same prefix; this and an
    /// invalid/missing resource manifest are detected eagerly the first time the registry is resolved
    /// (<see cref="Poshteh.Endpoint.Api.Localization.ApplicationBuilderExtensions.UsePoshtehRequestLocalization"/>
    /// forces that at app startup), not on the first request.
    /// </summary>
    public static IServiceCollection AddPoshtehMessageResources<TMarker>(
        this IServiceCollection services, params string[] ownerPrefixes)
    {
        services.AddSingleton<IMessageResourceProvider>(
            new ResourceManagerMessageResourceProvider(typeof(TMarker), ownerPrefixes));
        return services;
    }

    public static IServiceCollection AddApplicationService(this IServiceCollection services, params Assembly[] assemblies)
    {
        services.AddPoshtehApplicationCore();
        ScanAssemblies(services, assemblies, includeValidators: true);
        return services;
    }

    /// <summary>
    /// Registers only the shared CQRS infrastructure (dispatchers, event bus, clock, correlation and the default
    /// pipeline behaviors) without scanning any assembly. Safe to call from a module and from the host.
    /// </summary>
    public static IServiceCollection AddPoshtehApplicationCore(this IServiceCollection services)
    {
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddScoped<ICurrentUser, SystemCurrentUser>();
        services.TryAddScoped<ICorrelationContextAccessor, AsyncLocalCorrelationContextAccessor>();
        services.TryAddScoped<ICommandDispatcher, CommandDispatcher>();
        services.TryAddScoped<IQueryDispatcher, QueryDispatcher>();
        services.TryAddScoped<IEventBus, InMemoryEventBus>();
        services.TryAddScoped<IDomainEventDispatcher, EventBusDomainEventDispatcher>();

        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(ExceptionHandlingBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>)));

        return services;
    }

    /// <summary>
    /// Scans only <paramref name="assemblies"/> for command/query handlers, domain event handlers, pipeline
    /// behaviors and <see cref="IValidator{TRequest}"/> implementations. Does not register the shared
    /// infrastructure (see <see cref="AddPoshtehApplicationCore"/>). Scanning the same assembly twice is harmless.
    /// </summary>
    public static IServiceCollection AddPoshtehHandlersFrom(this IServiceCollection services, params Assembly[] assemblies)
    {
        ScanAssemblies(services, assemblies, includeValidators: true);
        return services;
    }

    private static void ScanAssemblies(IServiceCollection services, Assembly[] assemblies, bool includeValidators)
    {
        RegisterOpenGenericImplementations(services, assemblies, typeof(ICommandHandler<,>));
        RegisterOpenGenericImplementations(services, assemblies, typeof(IQueryHandler<,>));
        RegisterOpenGenericImplementations(services, assemblies, typeof(IDomainEventHandler<>));
        RegisterOpenGenericImplementations(services, assemblies, typeof(IOutboxEventHandler<>));
        RegisterOpenGenericImplementations(services, assemblies, typeof(IPipelineBehavior<,>));

        if (includeValidators)
        {
            RegisterOpenGenericImplementations(services, assemblies, typeof(IValidator<>));
            RegisterOpenGenericImplementations(services, assemblies, typeof(IAsyncValidator<>));
        }
    }

    private static MessageLocalizationOptions GetOrAddLocalizationOptions(IServiceCollection services)
    {
        var existing = services.LastOrDefault(descriptor =>
            descriptor.ServiceType == typeof(MessageLocalizationOptions) &&
            descriptor.ImplementationInstance is MessageLocalizationOptions);

        if (existing?.ImplementationInstance is MessageLocalizationOptions options)
        {
            return options;
        }

        options = new MessageLocalizationOptions();
        services.TryAddSingleton(options);
        return options;
    }

    private static void RegisterOpenGenericImplementations(
        IServiceCollection services,
        Assembly[] assemblies,
        Type openGenericInterface)
    {
        var registrations =
            from assembly in assemblies.Distinct()
            from type in assembly.GetTypes()
            where type is { IsAbstract: false, IsInterface: false }
            from @interface in type.GetInterfaces()
            where @interface.IsGenericType && @interface.GetGenericTypeDefinition() == openGenericInterface
            select (Service: @interface, Implementation: type);

        foreach (var (service, implementation) in registrations)
        {
            // An open generic behavior (e.g. MyBehavior<,>) is registered against the open interface.
            var serviceType = implementation.IsGenericTypeDefinition ? openGenericInterface : service;
            services.TryAddEnumerable(ServiceDescriptor.Scoped(serviceType, implementation));
        }
    }
}
