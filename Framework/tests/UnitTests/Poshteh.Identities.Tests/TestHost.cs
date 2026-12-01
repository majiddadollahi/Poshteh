using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.Tests;

/// <summary>
/// In-memory web host (TestServer) that never touches a database: requests are rejected by authorization or the
/// permission filter before any query runs, and the startup service only migrates/initializes when asked to.
/// </summary>
internal static class TestHost
{
    public const string DummyConnection = "Server=127.0.0.1,1;Database=PoshtehIdentitiesUnit;User Id=x;Password=x;TrustServerCertificate=true;Connect Timeout=1";

    public static Dictionary<string, string?> DefaultSettings(string? policyName = "IdentityAdmin") => new()
    {
        ["ConnectionStrings:Identities"] = DummyConnection,
        ["Identities:AdministrationPolicyName"] = policyName
    };

    public static async Task<WebApplication> StartAsync(
        Dictionary<string, string?> settings,
        Action<WebApplicationBuilder>? configureBuilder = null,
        bool registerIdentities = true,
        bool withAuthentication = true,
        Action<IdentitiesOptions>? configureIdentities = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        // Validate the whole graph (module + MVC + host) the way Development does.
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(settings);

        if (withAuthentication)
        {
            builder.Services.AddAuthentication(TestAuthenticationHandler.SchemeName)
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, null);
        }

        builder.Services.AddAuthorization(options => options.AddPolicy("IdentityAdmin", policy => policy.RequireAuthenticatedUser()));
        // The test assembly is not the entry assembly, so add what the Web SDK would add for a real host: the host's
        // own controllers and the referenced module assembly (whose internal controllers must stay undiscovered).
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(TestHost).Assembly)
            .AddApplicationPart(typeof(Poshteh.Identities.Registration.IdentitiesOptions).Assembly);
        if (registerIdentities)
        {
            builder.Services.AddPoshtehIdentities(builder.Configuration, configureIdentities);
        }

        configureBuilder?.Invoke(builder);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }
}
