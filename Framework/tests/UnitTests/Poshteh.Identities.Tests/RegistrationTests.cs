using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Poshteh.Core.ApplicationService.Behaviors;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Endpoint.Api.DependencyInjection;
using Poshteh.Identities.Application.Dtos;
using Poshteh.Identities.Application.Users.Commands;
using Poshteh.Identities.Contracts.Credentials;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Contracts.Users;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Tests;

public sealed class RegistrationTests
{
    private static IConfiguration Configuration(Dictionary<string, string?>? extra = null)
    {
        var settings = TestHost.DefaultSettings();
        foreach (var (key, value) in extra ?? [])
        {
            settings[key] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    private static ServiceCollection NewServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        return services;
    }

    [Fact]
    public void SingleCall_RegistersAValidGraph()
    {
        var services = NewServices();
        services.AddPoshtehIdentities(Configuration());

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IIdentityUserReader>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IIdentityPermissionService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IIdentityAccountService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ICommandDispatcher>());
    }

    [Theory]
    [InlineData("before")]
    [InlineData("after")]
    [InlineData("twice")]
    public void HostRegistrationOrder_NeverDuplicatesBehaviorsOrHandlers(string order)
    {
        var services = NewServices();
        if (order == "before")
        {
            services.AddApplicationService(typeof(RegistrationTests).Assembly);
            services.AddEndpointApi();
        }

        services.AddPoshtehIdentities(Configuration());
        if (order == "twice")
        {
            services.AddPoshtehIdentities(Configuration());
        }

        if (order == "after")
        {
            services.AddApplicationService(typeof(RegistrationTests).Assembly);
            services.AddEndpointApi();
        }

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();

        Assert.Equal(4, scope.ServiceProvider.GetServices<IPipelineBehavior<CreateUserCommand, UserDto>>().Count());
        Assert.Single(services, d => d.ServiceType == typeof(ICommandHandler<CreateUserCommand, UserDto>));
        Assert.Single(services, d => d.ServiceType == typeof(IValidator<CreateUserCommand>));
        Assert.Single(services, d => d.ServiceType == typeof(IdentitiesMarker));
        Assert.Single(services, d => d.ServiceType == typeof(IIdentityPermissionCatalogContributor));
    }

    [Fact]
    public void SecondCall_RegistersNothingNew()
    {
        var services = NewServices();
        services.AddPoshtehIdentities(Configuration());
        var count = services.Count;

        services.AddPoshtehIdentities(Configuration(), options => options.RoutePrefix = "admin/identity");

        Assert.Equal(count + 1, services.Count); // only the extra IConfigureOptions from the delegate
        using var provider = services.BuildServiceProvider();
        Assert.Equal("admin/identity", provider.GetRequiredService<IOptions<IdentitiesOptions>>().Value.RoutePrefix);
    }

    [Fact]
    public void ExtensionPoints_RegisteredByTheHostFirst_AreKept()
    {
        var services = NewServices();
        services.AddScoped<IIdentityAuditSink, RecordingAuditSink>();
        services.AddPoshtehIdentities(Configuration());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.IsType<RecordingAuditSink>(scope.ServiceProvider.GetRequiredService<IIdentityAuditSink>());
    }

    [Fact]
    public void Options_ComeFromDefaults_ThenConfiguration_ThenCode()
    {
        var defaults = Resolve(Configuration());
        Assert.Equal("identity", defaults.RoutePrefix);
        Assert.Equal("admin", defaults.AdministratorRoleName);
        Assert.Equal("developer", defaults.DeveloperRoleName);
        Assert.Equal("public", defaults.PublicRoleName);
        Assert.Equal(TestHost.DummyConnection, defaults.ConnectionString);

        var fromConfig = Resolve(Configuration(new() { ["Identities:RoutePrefix"] = "/admin/identity/" }));
        Assert.Equal("admin/identity", fromConfig.RoutePrefix);

        var fromCode = Resolve(Configuration(new() { ["Identities:RoutePrefix"] = "admin/identity" }), options => options.RoutePrefix = "ops/users");
        Assert.Equal("ops/users", fromCode.RoutePrefix);
    }

    [Theory]
    [InlineData("")]
    [InlineData("admin//identity")]
    [InlineData("admin/../identity")]
    [InlineData("admin identity")]
    public void InvalidRoutePrefix_FailsValidation(string prefix)
    {
        var exception = Assert.Throws<OptionsValidationException>(() =>
            Resolve(Configuration(new() { ["Identities:RoutePrefix"] = prefix })));

        Assert.Contains("RoutePrefix", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingConnectionString_FailsHostStartWithClearMessage()
    {
        var settings = TestHost.DefaultSettings();
        settings["ConnectionStrings:Identities"] = null;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => TestHost.StartAsync(settings));

        Assert.Contains("ConnectionStrings:Identities", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingConnectionString_StillResolvesTheDbContext_ForDesignTimeTools()
    {
        var services = NewServices();
        services.AddPoshtehIdentities(Configuration(new() { ["ConnectionStrings:Identities"] = null }));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // dotnet ef ... --connection / migration bundles set the connection after resolving the context.
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<Poshteh.Identities.Infrastructure.Persistence.IdentitiesDbContext>());
    }

    [Fact]
    public void SetupKey_ShorterThanSixteenCharacters_FailsValidation()
    {
        var exception = Assert.Throws<OptionsValidationException>(() =>
            Resolve(Configuration(new() { ["Identities:SetupKey"] = "too-short" })));

        Assert.Contains("SetupKey", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a-long-enough-setup-key")]
    public void SetupKey_EmptyOrLongEnough_IsValid(string? key)
    {
        var options = Resolve(Configuration(new() { ["Identities:SetupKey"] = key }));

        Assert.Equal(string.IsNullOrEmpty(key), string.IsNullOrEmpty(options.SetupKey));
    }

    [Fact]
    public void DefaultRoleNames_MustBeDistinct()
    {
        var exception = Assert.Throws<OptionsValidationException>(() =>
            Resolve(Configuration(new() { ["Identities:PublicRoleName"] = "Admin" })));

        Assert.Contains("must all be different", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PasswordPolicy_DefaultsToTwelveCharactersWithMixedCase()
    {
        var services = NewServices();
        services.AddPoshtehIdentities(Configuration());
        using var provider = services.BuildServiceProvider();

        var password = provider.GetRequiredService<IOptions<IdentityOptions>>().Value.Password;
        Assert.Equal(12, password.RequiredLength);
        Assert.True(password.RequireDigit && password.RequireLowercase && password.RequireUppercase);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    public void RequireUniqueEmail_IsOffByDefault_AndConfigurable(string? configured, bool expected)
    {
        var services = NewServices();
        services.AddPoshtehIdentities(Configuration(new() { ["Identities:RequireUniqueEmail"] = configured }));
        using var provider = services.BuildServiceProvider();

        Assert.Equal(expected, provider.GetRequiredService<IOptions<IdentityOptions>>().Value.User.RequireUniqueEmail);
    }

    private static IdentitiesOptions Resolve(IConfiguration configuration, Action<IdentitiesOptions>? configure = null)
    {
        var services = NewServices();
        services.AddPoshtehIdentities(configuration, configure);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<IdentitiesOptions>>().Value;
    }

    private sealed class RecordingAuditSink : IIdentityAuditSink
    {
        public Task RecordAsync(IdentityAuditEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
