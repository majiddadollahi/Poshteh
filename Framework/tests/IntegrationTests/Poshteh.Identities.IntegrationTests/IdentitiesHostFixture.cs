using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Poshteh.Core.ApplicationService.DependencyInjection;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.IntegrationTests;

/// <summary>
/// One SQL Server database per test class: the host applies the module migrations at startup, then the initial setup
/// endpoint seeds the empty database and creates the root administrator, exactly like a development host generated
/// by the template on its first run.
/// </summary>
public sealed class IdentitiesHostFixture : IAsyncLifetime
{
    public const string AdminUserName = "root.admin";
    public const string AdminPassword = "Initial-Pass-2026";
    public const string SetupKey = "integration-tests-setup-key";

    private readonly List<WebApplication> _hosts = [];

    public string ConnectionString { get; private set; } = string.Empty;

    public WebApplication Host => _hosts[0];

    public bool Enabled { get; private set; }

    /// <summary>Set to <see langword="false"/> before <see cref="InitializeAsync"/> to get a migrated but empty database.</summary>
    public bool RunInitialSetup { get; init; } = true;

    public async Task InitializeAsync()
    {
        if (DatabaseServers.SkipReason(DatabaseProvider.SqlServer) is not null)
        {
            return;
        }

        var server = await DatabaseServers.GetServerConnectionStringAsync(DatabaseProvider.SqlServer);

        Enabled = true;
        ConnectionString = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = "PoshtehIdentitiesTests_" + Guid.NewGuid().ToString("N")[..12]
        }.ConnectionString;

        _hosts.Add(await StartHostAsync());
        if (RunInitialSetup)
        {
            var response = await RunInitialSetupAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Initial setup failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            }
        }
    }

    public Task<HttpResponseMessage> RunInitialSetupAsync(string setupKey = SetupKey, string password = AdminPassword) =>
        Host.GetTestClient().PostAsJsonAsync("/identity/initial", new
        {
            setupKey,
            userName = AdminUserName,
            password,
            firstName = "Root",
            lastName = "Admin"
        });

    public async Task DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.DisposeAsync();
        }

        if (!Enabled)
        {
            return;
        }

        SqlConnection.ClearAllPools();
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        var database = builder.InitialCatalog;
        builder.InitialCatalog = "master";
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID('{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END";
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Starts another instance on the same database (multi-instance cache tests).</summary>
    public async Task<WebApplication> StartAdditionalHostAsync(TimeSpan? pollInterval = null)
    {
        var host = await StartHostAsync(pollInterval);
        _hosts.Add(host);
        return host;
    }

    public HttpClient CreateClient(long? userId, string? culture = "en", WebApplication? host = null)
    {
        var client = (host ?? Host).GetTestClient();
        if (userId is { } id)
        {
            client.DefaultRequestHeaders.Add(TestAuthenticationHandler.HeaderName, id.ToString(CultureInfo.InvariantCulture));
        }

        if (culture is not null)
        {
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        }

        return client;
    }

    private async Task<WebApplication> StartHostAsync(TimeSpan? pollInterval = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        builder.Logging.ClearProviders();
        if (Environment.GetEnvironmentVariable("POSHTEH_IDENTITIES_TEST_LOGS") == "1")
        {
            builder.Logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Warning);
        }

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Identities"] = ConnectionString,
            ["Identities:AdministrationPolicyName"] = "IdentityAdmin",
            ["Identities:ApplyMigrationsOnStartup"] = "true",
            ["Identities:SetupKey"] = SetupKey,
            ["Identities:AccessStampPollInterval"] = (pollInterval ?? TimeSpan.FromSeconds(5)).ToString("c", CultureInfo.InvariantCulture)
        });

        builder.Services.AddAuthentication(TestAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, null);
        builder.Services.AddAuthorization(options => options.AddPolicy("IdentityAdmin", policy => policy.RequireAuthenticatedUser()));
        builder.Services.AddControllers().AddApplicationPart(typeof(IdentitiesHostFixture).Assembly);

        // The host's own CQRS registrations and Unit of Work (stack coexistence, scenario G).
        builder.Services.AddApplicationService(typeof(IdentitiesHostFixture).Assembly);
        builder.Services.AddSingleton<CountingUnitOfWork>();
        builder.Services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<CountingUnitOfWork>());
        builder.Services.AddSingleton<IIdentityPermissionCatalogContributor, ShopCatalogContributor>();
        builder.Services.AddSingleton<RecordingAuditSink>();
        builder.Services.AddScoped<IIdentityAuditSink>(provider => provider.GetRequiredService<RecordingAuditSink>());

        builder.Services.AddPoshtehIdentities(builder.Configuration);

        var app = builder.Build();
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture("en"),
            SupportedCultures = [CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("fa")],
            SupportedUICultures = [CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("fa")]
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapGet("api/ping", () => "pong");
        app.MapGet("api/health", () => "ok").AllowAnonymous();
        await app.StartAsync();
        return app;
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        return document;
    }
}
