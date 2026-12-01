using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Endpoint.Api.Responses;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Controllers;
using Poshteh.Identities.Api.Conventions;

namespace Poshteh.Identities.Tests;

public sealed class ApiSurfaceTests
{
    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void EveryController_RequiresAModulePolicy_AndNothingIsAnonymous()
    {
        var controllers = IdentitiesControllerFeatureProvider.ControllerTypes;
        Assert.Equal(7, controllers.Count);

        foreach (var controller in controllers.Where(controller => controller.AsType() != typeof(InitialController)))
        {
            var authorize = controller.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorize);
            Assert.Contains(authorize.Policy, new[] { IdentitiesPolicies.Administration, IdentitiesPolicies.SelfService });
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>());
            Assert.False(controller.IsPublic, $"{controller.Name} must stay internal so it is not discovered without AddPoshtehIdentities.");

            foreach (var action in Actions(controller))
            {
                Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
                var permission = action.GetCustomAttribute<RequireIdentityPermissionAttribute>();
                Assert.True(permission is not null, $"{controller.Name}.{action.Name} has no permission requirement.");
                if (controller.AsType() != typeof(MeController))
                {
                    Assert.NotEmpty(permission.PermissionKeys);
                }
            }
        }
    }

    /// <summary>The setup endpoint is the one anonymous controller: the setup key protects it, not a policy or a permission.</summary>
    [Fact]
    public void InitialController_IsTheOnlyAnonymousController()
    {
        var controller = typeof(InitialController);

        Assert.NotNull(controller.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(controller.GetCustomAttribute<AuthorizeAttribute>());
        Assert.False(controller.IsPublic);
        Assert.All(Actions(controller), action => Assert.Null(action.GetCustomAttribute<RequireIdentityPermissionAttribute>()));
    }

    [Theory]
    [InlineData(null, "any-setup-key-value", "Identities.Initial.Disabled.Forbidden")]
    [InlineData("the-configured-setup-key", "a-different-setup-key", "Identities.Initial.InvalidSetupKey.Forbidden")]
    public async Task InitialSetup_WithoutConfiguredOrMatchingKey_Gets403BeforeTouchingTheDatabase(string? configured, string supplied, string expectedCode)
    {
        var settings = TestHost.DefaultSettings();
        settings["Identities:SetupKey"] = configured;
        await using var app = await TestHost.StartAsync(settings);

        var response = await app.GetTestClient().PostAsJsonAsync("/identity/initial", new
        {
            setupKey = supplied,
            userName = "first.admin",
            password = "Strong-Pass-2026",
            firstName = "First",
            lastName = "Admin"
        });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(expectedCode, body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Endpoints_UseDefaultPrefix_AndApiExplorerShowsFinalPathsWithApiResponse()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings());

        var routes = RoutePatterns(app);
        Assert.Contains("identity/users", routes);
        Assert.Contains("identity/users/{id:long}/roles/{roleId:long}", routes);
        Assert.Contains("identity/role-feature/{roleId:long}/features/{featureId:long}/tree", routes);
        Assert.Contains("identity/me/access-version", routes);
        Assert.Contains("identity/me/change-email", routes);
        Assert.True(routes.Count(route => route.StartsWith("identity/", StringComparison.Ordinal)) >= 45);

        var descriptions = app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items
            .SelectMany(group => group.Items)
            .ToList();
        var getUser = descriptions.Single(description => description.RelativePath == "identity/users/{id}" && description.HttpMethod == "GET");
        Assert.Contains(getUser.SupportedResponseTypes, response => response.StatusCode == 200 && response.Type == typeof(ApiResponse<Poshteh.Identities.Application.Dtos.UserDto>));
        Assert.Contains(getUser.SupportedResponseTypes, response => response.StatusCode == 404);
    }

    [Theory]
    [InlineData("admin/identity", null, "admin/identity/users")]
    [InlineData("identity", "ops/iam", "ops/iam/users")]
    public async Task Prefix_CanChangeFromConfigurationOrCode(string configured, string? code, string expectedRoute)
    {
        var settings = TestHost.DefaultSettings();
        settings["Identities:RoutePrefix"] = configured;
        await using var app = await TestHost.StartAsync(settings, configureIdentities: code is null ? null : options => options.RoutePrefix = code);

        var routes = RoutePatterns(app);
        Assert.Contains(expectedRoute, routes);
        Assert.DoesNotContain("identity/users", routes.Where(route => expectedRoute != "identity/users"));
    }

    [Fact]
    public async Task PackageReferencedButNotRegistered_ExposesNoEndpoint()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings(), registerIdentities: false);

        Assert.DoesNotContain(RoutePatterns(app), route => route.StartsWith("identity", StringComparison.Ordinal));
        var response = await app.GetTestClient().GetAsync("/identity/users");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HostControllers_AreNotPrefixed()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings());

        // The host's own controllers live in this assembly; the convention only touches the module's controllers.
        Assert.Contains("host/ping", RoutePatterns(app));
    }

    [Fact]
    public async Task Anonymous_Gets401()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings());

        var response = await app.GetTestClient().GetAsync("/identity/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PolicyNotConfigured_DeniesAuthenticatedUsers()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings(policyName: null));
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.HeaderName, "1");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/identity/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/identity/me")).StatusCode);
    }

    [Fact]
    public async Task UnknownHostPolicy_DeniesAuthenticatedUsers()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings(policyName: "DoesNotExist"));
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.HeaderName, "1");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/identity/users")).StatusCode);
    }

    [Fact]
    public async Task AuthenticatedWithoutNumericUserId_Gets401InApiResponseShape()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings());
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.HeaderName, "not-a-number");

        var response = await client.GetAsync("/identity/users");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("Identities.Auth.Unauthorized", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("Authentication is required.", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task HostAuthenticationSettings_AreUnchanged()
    {
        await using var app = await TestHost.StartAsync(TestHost.DefaultSettings());

        var schemes = await app.Services.GetRequiredService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>().GetAllSchemesAsync();
        Assert.Equal([TestAuthenticationHandler.SchemeName], schemes.Select(scheme => scheme.Name));
        Assert.Equal(TestAuthenticationHandler.SchemeName,
            (await app.Services.GetRequiredService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync())?.Name);
    }

    private static List<string> RoutePatterns(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText ?? string.Empty)
            .ToList();
}

[ApiController]
[Route("host/ping")]
public sealed class HostPingController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok();
}
