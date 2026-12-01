using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Identities.Contracts.Credentials;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Contracts.Users;

namespace Poshteh.Identities.IntegrationTests;

public sealed class IdentitiesApiTests(IdentitiesHostFixture fixture) : IClassFixture<IdentitiesHostFixture>
{
    private const string StrongPassword = "Strong-Pass-2026";

    private async Task<long> AdminIdAsync()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var admin = await scope.ServiceProvider.GetRequiredService<IIdentityUserReader>().FindByUserNameAsync(IdentitiesHostFixture.AdminUserName);
        return admin!.Id;
    }

    private static string Unique(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N")[..8];

    private static async Task<JsonElement> OkData(HttpResponseMessage response)
    {
        var body = await IdentitiesHostFixture.ReadAsync(response);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        Assert.True(body.GetProperty("success").GetBoolean());
        return body.TryGetProperty("data", out var data) ? data : body;
    }

    private async Task<long> CreateUserAsync(HttpClient admin, string? userName = null, string password = StrongPassword)
    {
        var data = await OkData(await admin.PostAsJsonAsync("/identity/users", new
        {
            userName = userName ?? Unique("user"),
            password,
            firstName = "Test",
            lastName = "User",
            email = (string?)null
        }));
        return data.GetProperty("id").GetInt64();
    }

    private async Task<long> CreateRoleAsync(HttpClient admin, params string[] featureKeys)
    {
        var roleId = (await OkData(await admin.PostAsJsonAsync("/identity/roles", new { name = Unique("role"), description = "test" })))
            .GetProperty("id").GetInt64();

        var features = await OkData(await admin.GetAsync("/identity/features"));
        foreach (var key in featureKeys)
        {
            var featureId = features.EnumerateArray().Single(feature => feature.GetProperty("key").GetString() == key).GetProperty("id").GetInt64();
            await OkData(await admin.PostAsync($"/identity/role-feature/{roleId}/features/{featureId}", null));
        }

        return roleId;
    }

    [SqlServerFact]
    public async Task Migration_UsesIdentitySchemaAndOwnHistoryTable()
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
              (SELECT COUNT(*) FROM [identity].[__EFMigrationsHistory]),
              (SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id WHERE s.name = 'identity'),
              (SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id WHERE s.name = 'dbo')
            """;
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(13, reader.GetInt32(1)); // 12 entity tables + history
        Assert.Equal(0, reader.GetInt32(2));
    }

    private sealed record StoredAccess(string Key, IdentityAccessMode Mode, string? Source, List<string> Features);

    /// <summary>Accesses by <c>METHOD route</c>, with their linked feature keys (sorted).</summary>
    private async Task<Dictionary<string, StoredAccess>> AccessesAsync()
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.[HttpMethod] + ' ' + a.[RoutePattern], a.[Key], a.[Mode], a.[Source], f.[Key]
            FROM [identity].[Accesses] AS a
            LEFT JOIN [identity].[FeatureAccesses] AS fa ON fa.[AccessId] = a.[Id]
            LEFT JOIN [identity].[Features] AS f ON f.[Id] = fa.[FeatureId]
            ORDER BY f.[Key]
            """;
        await using var reader = await command.ExecuteReaderAsync();
        var accesses = new Dictionary<string, StoredAccess>(StringComparer.Ordinal);
        while (await reader.ReadAsync())
        {
            var endpoint = reader.GetString(0);
            if (!accesses.TryGetValue(endpoint, out var access))
            {
                access = new StoredAccess(reader.GetString(1), (IdentityAccessMode)reader.GetByte(2), reader.IsDBNull(3) ? null : reader.GetString(3), []);
                accesses[endpoint] = access;
            }

            if (!reader.IsDBNull(4))
            {
                access.Features.Add(reader.GetString(4));
            }
        }

        return accesses;
    }

    private static async Task<string?> CodeOf(HttpResponseMessage response) =>
        (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString();

    [SqlServerFact]
    public async Task Initial_SeedsEveryFeatureAndEndpoint_AndRefusesOnceDataExists()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var features = await OkData(await admin.GetAsync("/identity/features"));
        var keys = features.EnumerateArray().Select(feature => feature.GetProperty("key").GetString()).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Contains("Shop.Orders.View", keys);
        Assert.Contains("Orders", keys);
        Assert.All(IdentityPermissions.All, key => Assert.Contains(key, keys));

        var accesses = await AccessesAsync();

        // A contributor's declaration wins over the discovered endpoint with the same method and route.
        Assert.Equal("Shop.Orders.List", accesses["GET api/orders"].Key);
        Assert.Equal(["Shop.Orders.View"], accesses["GET api/orders"].Features);

        // Every other action of a host controller is linked to the controller's feature; anonymous ones are public.
        Assert.Equal(IdentityAccessMode.FeatureGated, accesses["POST api/orders"].Mode);
        Assert.Equal(["Orders"], accesses["POST api/orders"].Features);
        Assert.Equal(typeof(OrdersController).Assembly.GetName().Name, accesses["POST api/orders"].Source);
        Assert.Equal(IdentityAccessMode.Public, accesses["GET api/orders/{id:long}/receipt"].Mode);
        Assert.Empty(accesses["GET api/orders/{id:long}/receipt"].Features);

        // The module's endpoints are linked to their permission keys; "me" only needs a signed-in user.
        Assert.Equal(new[] { IdentityPermissions.UsersManageRoles, IdentityPermissions.UsersView }.Order(StringComparer.Ordinal), accesses["GET identity/users"].Features);
        Assert.Equal(IdentityAccessMode.Authenticated, accesses["GET identity/me"].Mode);
        Assert.Equal(IdentityAccessMode.Public, accesses["POST identity/initial"].Mode);
        Assert.Equal("Poshteh.Identities", accesses["GET identity/users"].Source);

        // Minimal APIs: feature-gated with no feature (administrators only) unless anonymous.
        Assert.Equal(IdentityAccessMode.FeatureGated, accesses["GET api/ping"].Mode);
        Assert.Empty(accesses["GET api/ping"].Features);
        Assert.Equal(IdentityAccessMode.Public, accesses["GET api/health"].Mode);

        var again = await fixture.RunInitialSetupAsync();
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Identities.Initial.AlreadyInitialized.Conflict", await CodeOf(again));

        var status = await OkData(await fixture.CreateClient(userId: null).GetAsync("/identity/initial"));
        Assert.True(status.GetProperty("isInitialized").GetBoolean());
    }

    [SqlServerFact]
    public async Task Initial_OnEmptyDatabase_NeedsTheKey_RollsBackOnFailure_AndOnlyOneConcurrentAttemptWins()
    {
        var empty = new IdentitiesHostFixture { RunInitialSetup = false };
        await empty.InitializeAsync();
        try
        {
            var anonymous = empty.CreateClient(userId: null);
            var status = await OkData(await anonymous.GetAsync("/identity/initial"));
            Assert.False(status.GetProperty("isInitialized").GetBoolean());
            Assert.True(status.GetProperty("isSetupEnabled").GetBoolean());

            var wrongKey = await empty.RunInitialSetupAsync(setupKey: "not-the-configured-key");
            Assert.Equal(HttpStatusCode.Forbidden, wrongKey.StatusCode);
            Assert.Equal("Identities.Initial.InvalidSetupKey.Forbidden", await CodeOf(wrongKey));

            // The password is checked after the roles, features and accesses were written: none of them may remain.
            var weakPassword = await empty.RunInitialSetupAsync(password: "weak");
            Assert.Equal("Identities.User.PasswordInvalid", await CodeOf(weakPassword));
            Assert.False((await OkData(await anonymous.GetAsync("/identity/initial"))).GetProperty("isInitialized").GetBoolean());

            var results = await Task.WhenAll(empty.RunInitialSetupAsync(), empty.RunInitialSetupAsync());
            Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
            var loser = results.Single(response => response.StatusCode != HttpStatusCode.OK);
            Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
            Assert.Equal("Identities.Initial.AlreadyInitialized.Conflict", await CodeOf(loser));

            var created = await OkData(results.Single(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(3, created.GetProperty("roles").GetInt32());
            Assert.True(created.GetProperty("accesses").GetInt32() > IdentityPermissions.All.Count);
        }
        finally
        {
            await empty.DisposeAsync();
        }
    }

    [SqlServerFact]
    public async Task Initial_SeedsAdminDeveloperAndPublicSystemRoles()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var roles = (await OkData(await admin.GetAsync("/identity/roles"))).EnumerateArray()
            .ToDictionary(role => role.GetProperty("name").GetString()!, StringComparer.Ordinal);

        foreach (var name in new[] { "admin", "developer", "public" })
        {
            Assert.True(roles.ContainsKey(name), $"role '{name}' was not seeded");
            Assert.True(roles[name].GetProperty("isSystemRole").GetBoolean());
            Assert.True(roles[name].GetProperty("isActive").GetBoolean());
        }

        var firstUserRoles = (await OkData(await admin.GetAsync($"/identity/users/{await AdminIdAsync()}/roles"))).EnumerateArray()
            .Select(role => role.GetProperty("name").GetString()).ToList();
        Assert.Contains("admin", firstUserRoles);
        Assert.Contains("developer", firstUserRoles);

        var publicId = roles["public"].GetProperty("id").GetInt64();
        var publicFeatures = await OkData(await admin.GetAsync($"/identity/role-feature/{publicId}/features"));
        Assert.Empty(publicFeatures.EnumerateArray());
    }

    [SqlServerFact]
    public async Task UserLifecycle_CreateReadUpdateListSearchDelete()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userName = Unique("crud");

        var created = await admin.PostAsJsonAsync("/identity/users", new { userName, password = StrongPassword, firstName = "Sara", lastName = "Ahmadi", email = "sara@example.com" });
        var createdBody = await IdentitiesHostFixture.ReadAsync(created);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal("Identities.User.Created", createdBody.GetProperty("code").GetString());
        Assert.Equal("User created.", createdBody.GetProperty("message").GetString());
        var id = createdBody.GetProperty("data").GetProperty("id").GetInt64();
        Assert.False(createdBody.GetProperty("data").TryGetProperty("passwordHash", out _));

        var fetched = await OkData(await admin.GetAsync($"/identity/users/{id}"));
        Assert.Equal("Sara Ahmadi", fetched.GetProperty("displayName").GetString());

        var updated = await OkData(await admin.PutAsJsonAsync($"/identity/users/{id}", new { firstName = "Sara", lastName = "Karimi", email = "sara@example.com" }));
        Assert.Equal("Karimi", updated.GetProperty("lastName").GetString());

        var page = await OkData(await admin.GetAsync($"/identity/users?search={userName}&pageSize=500"));
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(100, page.GetProperty("pageSize").GetInt32()); // capped

        var search = await OkData(await admin.GetAsync($"/identity/users/search?text={userName}"));
        Assert.Single(search.EnumerateArray());

        await OkData(await admin.DeleteAsync($"/identity/users/{id}"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/identity/users/{id}")).StatusCode);
    }

    [SqlServerFact]
    public async Task Validation_ReturnsEveryErrorLocalized()
    {
        var admin = fixture.CreateClient(await AdminIdAsync(), "fa");

        var response = await admin.PostAsJsonAsync("/identity/users", new { userName = "", password = "", firstName = "", lastName = "", email = "not-an-email" });
        var body = await IdentitiesHostFixture.ReadAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Identities.Validation.UserNameRequired", body.GetProperty("code").GetString());
        Assert.Equal("نام کاربری الزامی است.", body.GetProperty("message").GetString());
        Assert.Equal(5, body.GetProperty("errors").GetArrayLength());
    }

    [SqlServerFact]
    public async Task WeakPassword_IsRejectedWithEachRuleLocalizedAndJoined()
    {
        var persian = fixture.CreateClient(await AdminIdAsync(), "fa");
        var english = fixture.CreateClient(await AdminIdAsync(), "en");
        var request = new { userName = Unique("weak"), password = "abc", firstName = "W", lastName = "P" };

        var fa = await IdentitiesHostFixture.ReadAsync(await persian.PostAsJsonAsync("/identity/users", request));
        var en = await IdentitiesHostFixture.ReadAsync(await english.PostAsJsonAsync("/identity/users", request));

        Assert.Equal("Identities.User.PasswordInvalid", fa.GetProperty("code").GetString());
        Assert.Equal("رمز عبور شرایط لازم را ندارد: طول آن کافی نیست؛ باید عدد داشته باشد؛ باید حرف بزرگ لاتین داشته باشد", fa.GetProperty("message").GetString());
        Assert.Equal("The password does not meet the requirements: it is too short; it needs a digit; it needs an upper-case letter", en.GetProperty("message").GetString());
    }

    [SqlServerFact]
    public async Task DuplicateUserName_Is409()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userName = Unique("dup");
        await CreateUserAsync(admin, userName);

        var response = await admin.PostAsJsonAsync("/identity/users", new { userName, password = StrongPassword, firstName = "A", lastName = "B" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Identities.User.AlreadyExists", (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());
    }

    [SqlServerFact]
    public async Task RolesFeaturesAndAccesses_FullCrud()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());

        var role = await OkData(await admin.PostAsJsonAsync("/identity/roles", new { name = Unique("editors"), description = "Editors" }));
        var roleId = role.GetProperty("id").GetInt64();
        await OkData(await admin.PutAsJsonAsync($"/identity/roles/{roleId}", new { name = Unique("writers"), description = "Writers" }));

        var parent = await OkData(await admin.PostAsJsonAsync("/identity/features", new { key = Unique("Blog"), title = "Blog" }));
        var parentId = parent.GetProperty("id").GetInt64();
        var child = await OkData(await admin.PostAsJsonAsync("/identity/features", new { key = Unique("Blog.Write"), title = "Write", parentId }));
        var childId = child.GetProperty("id").GetInt64();

        // A feature cannot become its own descendant.
        var cycle = await admin.PutAsJsonAsync($"/identity/features/{parentId}", new { title = "Blog", parentId = childId });
        Assert.Equal(HttpStatusCode.BadRequest, cycle.StatusCode);
        Assert.Equal("Identities.Feature.CircularParent", (await IdentitiesHostFixture.ReadAsync(cycle)).GetProperty("code").GetString());

        var access = await OkData(await admin.PostAsJsonAsync("/identity/accesses", new { key = Unique("Blog.Post"), title = "Post", httpMethod = "post", routePattern = "/api/posts/", mode = 1 }));
        var accessId = access.GetProperty("id").GetInt64();
        Assert.Equal("POST", access.GetProperty("httpMethod").GetString());
        Assert.Equal("api/posts", access.GetProperty("routePattern").GetString());

        await OkData(await admin.PutAsJsonAsync($"/identity/features/{childId}/accesses", new { accessIds = new[] { accessId } }));
        var linked = await OkData(await admin.GetAsync($"/identity/features/{childId}/accesses"));
        Assert.Single(linked.EnumerateArray());

        await OkData(await admin.PostAsync($"/identity/role-feature/{roleId}/features/{parentId}/tree", null));
        var selection = await OkData(await admin.GetAsync($"/identity/role-feature/{roleId}/all-features-with-selection"));
        Assert.True(selection.EnumerateArray().Where(item => item.GetProperty("featureId").GetInt64() is var id && (id == parentId || id == childId))
            .All(item => item.GetProperty("isSelected").GetBoolean()));

        var hasChildren = await admin.DeleteAsync($"/identity/features/{parentId}");
        Assert.Equal(HttpStatusCode.Conflict, hasChildren.StatusCode);

        await OkData(await admin.DeleteAsync($"/identity/role-feature/{roleId}/features/{parentId}/tree"));
        Assert.Empty((await OkData(await admin.GetAsync($"/identity/role-feature/{roleId}/features"))).EnumerateArray());

        await OkData(await admin.DeleteAsync($"/identity/features/{childId}"));
        await OkData(await admin.DeleteAsync($"/identity/features/{parentId}"));
        await OkData(await admin.DeleteAsync($"/identity/accesses/{accessId}"));
        await OkData(await admin.DeleteAsync($"/identity/roles/{roleId}"));
    }

    [SqlServerFact]
    public async Task UsersWithoutPermission_Get403_AndInactiveRolesOrUsersGrantNothing()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userId = await CreateUserAsync(admin);
        var user = fixture.CreateClient(userId);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/identity/users")).StatusCode);

        var roleId = await CreateRoleAsync(admin, IdentityPermissions.UsersView);
        await OkData(await admin.PostAsync($"/identity/users/{userId}/roles/{roleId}", null));
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/identity/users")).StatusCode);

        await OkData(await admin.PostAsync($"/identity/roles/{roleId}/deactivate", null));
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/identity/users")).StatusCode);

        await OkData(await admin.PostAsync($"/identity/roles/{roleId}/activate", null));
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/identity/users")).StatusCode);

        await OkData(await admin.PostAsync($"/identity/users/{userId}/deactivate", null));
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/identity/users")).StatusCode);
    }

    [SqlServerFact]
    public async Task DeveloperRole_HasFullAccess_AndOnlyDevelopersManageIt()
    {
        var rootId = await AdminIdAsync();
        var root = fixture.CreateClient(rootId);
        var roles = (await OkData(await root.GetAsync("/identity/roles"))).EnumerateArray()
            .ToDictionary(role => role.GetProperty("name").GetString()!, role => role.GetProperty("id").GetInt64(), StringComparer.Ordinal);
        var developerRole = roles["developer"];

        async Task<string?> Code(HttpResponseMessage response)
        {
            Assert.False(response.IsSuccessStatusCode);
            return (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString();
        }

        var adminId = await CreateUserAsync(root);
        var developerId = await CreateUserAsync(root);
        var targetId = await CreateUserAsync(root);
        await OkData(await root.PostAsync($"/identity/users/{adminId}/roles/{roles["admin"]}", null));
        var admin = fixture.CreateClient(adminId);

        // An administrator cannot touch the developer role or its members.
        Assert.Equal("Identities.Permission.DeveloperRole.Forbidden", await Code(await admin.PostAsync($"/identity/users/{targetId}/roles/{developerRole}", null)));
        Assert.Equal("Identities.Permission.DeveloperRole.Forbidden", await Code(await admin.PutAsJsonAsync($"/identity/users/{rootId}", new { firstName = "X", lastName = "Y", email = (string?)null })));
        Assert.Equal("Identities.Permission.DeveloperRole.Forbidden", await Code(await admin.PostAsync($"/identity/users/{rootId}/deactivate", null)));
        Assert.Equal("Identities.Permission.DeveloperRole.Forbidden", await Code(await admin.PutAsJsonAsync($"/identity/roles/{developerRole}", new { name = "developer", description = "x" })));

        // A developer can make another developer, who then has full access.
        await OkData(await root.PostAsync($"/identity/users/{developerId}/roles/{developerRole}", null));
        var developer = fixture.CreateClient(developerId);
        var accesses = await OkData(await developer.GetAsync("/identity/me/accesses"));
        Assert.True(accesses.GetProperty("isDeveloper").GetBoolean());
        Assert.True(accesses.GetProperty("isAdministrator").GetBoolean());
        await OkData(await developer.GetAsync("/identity/features"));

        // The last developer cannot be removed, and the developer role cannot be deactivated.
        await OkData(await developer.DeleteAsync($"/identity/users/{rootId}/roles/{developerRole}"));
        Assert.Equal("Identities.User.LastDeveloper.Conflict", await Code(await developer.PostAsync($"/identity/roles/{developerRole}/deactivate", null)));
        Assert.Equal("Identities.Permission.DeveloperRole.Forbidden", await Code(await root.DeleteAsync($"/identity/users/{developerId}/roles/{developerRole}")));

        await OkData(await developer.PostAsync($"/identity/users/{rootId}/roles/{developerRole}", null));
        foreach (var id in new[] { developerId, adminId, targetId })
        {
            await OkData(await root.DeleteAsync($"/identity/users/{id}"));
        }
    }

    [SqlServerFact]
    public async Task Escalation_IsBlocked()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var adminRoleId = (await OkData(await admin.GetAsync("/identity/roles?search=admin")))
            .EnumerateArray().Single(role => role.GetProperty("name").GetString() == "admin").GetProperty("id").GetInt64();

        var managerRole = await CreateRoleAsync(admin, IdentityPermissions.UsersManageRoles, IdentityPermissions.RolesManageFeatures, IdentityPermissions.UsersView);
        var strongerRole = await CreateRoleAsync(admin, IdentityPermissions.UsersDelete);
        var managerId = await CreateUserAsync(admin);
        var targetId = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{managerId}/roles/{managerRole}", null));
        var manager = fixture.CreateClient(managerId);

        async Task<string?> Code(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            return (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString();
        }

        Assert.Equal("Identities.Permission.AdministratorRole.Forbidden", await Code(await manager.PostAsync($"/identity/users/{targetId}/roles/{adminRoleId}", null)));
        Assert.Equal("Identities.Permission.RoleEscalation.Forbidden", await Code(await manager.PostAsync($"/identity/users/{targetId}/roles/{strongerRole}", null)));
        Assert.Equal("Identities.Permission.SelfRoleChange.Forbidden", await Code(await manager.PostAsync($"/identity/users/{managerId}/roles/{managerRole}", null)));

        var deleteFeatureId = (await OkData(await admin.GetAsync("/identity/features"))).EnumerateArray()
            .Single(feature => feature.GetProperty("key").GetString() == IdentityPermissions.UsersDelete).GetProperty("id").GetInt64();
        Assert.Equal("Identities.Permission.FeatureEscalation.Forbidden", await Code(await manager.PostAsync($"/identity/role-feature/{managerRole}/features/{deleteFeatureId}", null)));

        // Allowed: a role whose features the manager holds.
        var weakerRole = await CreateRoleAsync(admin, IdentityPermissions.UsersView);
        await OkData(await manager.PostAsync($"/identity/users/{targetId}/roles/{weakerRole}", null));
    }

    [SqlServerFact]
    public async Task NonAdministrator_CannotManageAdministratorAccount()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var adminRoleId = (await OkData(await admin.GetAsync("/identity/roles?search=admin")))
            .EnumerateArray().Single(role => role.GetProperty("name").GetString() == "admin").GetProperty("id").GetInt64();
        var adminId = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{adminId}/roles/{adminRoleId}", null));
        var managerRole = await CreateRoleAsync(
            admin,
            IdentityPermissions.UsersUpdate,
            IdentityPermissions.UsersDelete,
            IdentityPermissions.UsersActivate,
            IdentityPermissions.UsersDeactivate,
            IdentityPermissions.UsersResetPassword);
        var managerId = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{managerId}/roles/{managerRole}", null));
        var manager = fixture.CreateClient(managerId);

        async Task AssertBlocked(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(
                "Identities.Permission.UserManagement.Forbidden",
                (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());
        }

        await AssertBlocked(await manager.PutAsJsonAsync($"/identity/users/{adminId}", new
        {
            firstName = "Compromised",
            lastName = "Administrator",
            email = "compromised@example.com"
        }));
        await AssertBlocked(await manager.PostAsJsonAsync($"/identity/users/{adminId}/reset-password", new
        {
            newPassword = "Compromised-Pass-2026"
        }));
        await AssertBlocked(await manager.PostAsync($"/identity/users/{adminId}/deactivate", null));
        await AssertBlocked(await manager.DeleteAsync($"/identity/users/{adminId}"));

        // Activation is guarded too, including when it would otherwise be a harmless no-op.
        await AssertBlocked(await manager.PostAsync($"/identity/users/{adminId}/activate", null));

        await OkData(await admin.DeleteAsync($"/identity/users/{adminId}"));
    }

    [SqlServerFact]
    public async Task NonAdministrator_CannotManageUserWithStrongerFeatures()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var managerRole = await CreateRoleAsync(admin, IdentityPermissions.UsersUpdate);
        var strongerRole = await CreateRoleAsync(admin, IdentityPermissions.UsersDelete);
        var managerId = await CreateUserAsync(admin);
        var targetId = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{managerId}/roles/{managerRole}", null));
        await OkData(await admin.PostAsync($"/identity/users/{targetId}/roles/{strongerRole}", null));

        var response = await fixture.CreateClient(managerId).PutAsJsonAsync($"/identity/users/{targetId}", new
        {
            firstName = "Blocked",
            lastName = "Update",
            email = (string?)null
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            "Identities.Permission.UserFeatureEscalation.Forbidden",
            (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());
    }

    [SqlServerFact]
    public async Task NonAdministrator_CannotRewriteAccessOrFeaturePolicy()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var managerRole = await CreateRoleAsync(
            admin,
            IdentityPermissions.PermissionsView,
            IdentityPermissions.PermissionsCreate,
            IdentityPermissions.PermissionsUpdate,
            IdentityPermissions.PermissionsDelete);
        var managerId = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{managerId}/roles/{managerRole}", null));
        var manager = fixture.CreateClient(managerId);

        async Task AssertBlocked(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(
                "Identities.Permission.Administration.Forbidden",
                (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());
        }

        var access = await OkData(await admin.PostAsJsonAsync("/identity/accesses", new
        {
            key = Unique("Protected.Access"),
            title = "Protected access",
            httpMethod = "GET",
            routePattern = Unique("api/protected"),
            mode = 1
        }));
        var accessId = access.GetProperty("id").GetInt64();
        var permissionsUpdateFeatureId = (await OkData(await admin.GetAsync("/identity/features")))
            .EnumerateArray()
            .Single(feature => feature.GetProperty("key").GetString() == IdentityPermissions.PermissionsUpdate)
            .GetProperty("id").GetInt64();

        // A delegated Permissions.Update cannot make an endpoint public or attach it to its own feature.
        await AssertBlocked(await manager.PutAsJsonAsync($"/identity/accesses/{accessId}", new
        {
            title = "Public access",
            httpMethod = "GET",
            routePattern = Unique("api/public"),
            mode = 3,
            isEnabled = true
        }));
        await AssertBlocked(await manager.PutAsJsonAsync($"/identity/features/{permissionsUpdateFeatureId}/accesses", new
        {
            accessIds = new[] { accessId }
        }));

        // Create/delete paths use the same policy guard.
        await AssertBlocked(await manager.PostAsJsonAsync("/identity/features", new
        {
            key = Unique("Escalated.Feature"),
            title = "Escalated feature"
        }));
        await AssertBlocked(await manager.DeleteAsync($"/identity/accesses/{accessId}"));
    }

    [SqlServerFact]
    public async Task LastAdministrator_CannotBeRemoved()
    {
        var adminId = await AdminIdAsync();
        var admin = fixture.CreateClient(adminId);
        var adminRoleId = (await OkData(await admin.GetAsync("/identity/roles?search=admin")))
            .EnumerateArray().Single(role => role.GetProperty("name").GetString() == "admin").GetProperty("id").GetInt64();

        var deactivateSelf = await admin.PostAsync($"/identity/users/{adminId}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, deactivateSelf.StatusCode);
        Assert.Equal("Identities.User.LastAdministrator.Conflict", (await IdentitiesHostFixture.ReadAsync(deactivateSelf)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/identity/roles/{adminRoleId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/identity/roles/{adminRoleId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/identity/users/{adminId}")).StatusCode);
    }

    [SqlServerFact]
    public async Task LastAdministrator_ConcurrentRemovals_NeverBothSucceed()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var adminRoleId = (await OkData(await admin.GetAsync("/identity/roles?search=admin")))
            .EnumerateArray().Single(role => role.GetProperty("name").GetString() == "admin").GetProperty("id").GetInt64();

        // Leave exactly two administrators (first, second): the root admin hands over and is removed from the role.
        // Root is also a developer, so only another developer (a temporary helper) may remove its admin role.
        var rootId = await AdminIdAsync();
        var developerRoleId = (await OkData(await admin.GetAsync("/identity/roles?search=developer")))
            .EnumerateArray().Single(role => role.GetProperty("name").GetString() == "developer").GetProperty("id").GetInt64();
        var first = await CreateUserAsync(admin);
        var second = await CreateUserAsync(admin);
        var helper = await CreateUserAsync(admin);
        await OkData(await admin.PostAsync($"/identity/users/{first}/roles/{adminRoleId}", null));
        await OkData(await admin.PostAsync($"/identity/users/{second}/roles/{adminRoleId}", null));
        await OkData(await admin.PostAsync($"/identity/users/{helper}/roles/{developerRoleId}", null));
        await OkData(await fixture.CreateClient(helper).DeleteAsync($"/identity/users/{rootId}/roles/{adminRoleId}"));
        await OkData(await admin.DeleteAsync($"/identity/users/{helper}"));

        try
        {
            // Each removes the other at the same time: exactly one may win.
            var results = await Task.WhenAll(
                fixture.CreateClient(first).PostAsync($"/identity/users/{second}/deactivate", null),
                fixture.CreateClient(second).PostAsync($"/identity/users/{first}/deactivate", null));

            Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
            await using var scope = fixture.Host.Services.CreateAsyncScope();
            Assert.Single(await scope.ServiceProvider.GetRequiredService<IIdentityUserReader>().GetUserIdsInRoleAsync("admin"));
        }
        finally
        {
            // Restore the root administrator for the other tests (bypassing the API: whichever admin survived may vary).
            await using (var connection = new SqlConnection(fixture.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    IF NOT EXISTS (SELECT 1 FROM [identity].[UserRoles] WHERE [UserId] = @user AND [RoleId] = @role)
                        INSERT INTO [identity].[UserRoles] ([UserId], [RoleId]) VALUES (@user, @role);
                    UPDATE [identity].[AccessStamps] SET [Version] = [Version] + 1;
                    """;
                command.Parameters.AddWithValue("@user", rootId);
                command.Parameters.AddWithValue("@role", adminRoleId);
                await command.ExecuteNonQueryAsync();
            }

            fixture.Host.Services.GetRequiredService<Poshteh.Identities.Infrastructure.Caching.AccessCache>().InvalidateLocal();
            foreach (var id in new[] { first, second })
            {
                await admin.PostAsync($"/identity/users/{id}/activate", null);
                await admin.DeleteAsync($"/identity/users/{id}/roles/{adminRoleId}");
            }
        }
    }

    [SqlServerFact]
    public async Task Me_Endpoints_WorkForAnyUser()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userId = await CreateUserAsync(admin);
        var me = fixture.CreateClient(userId);

        var profile = await OkData(await me.GetAsync("/identity/me"));
        Assert.Equal(userId, profile.GetProperty("id").GetInt64());

        await OkData(await me.PutAsJsonAsync("/identity/me", new { firstName = "New", lastName = "Name" }));

        var wrongCurrent = await me.PostAsJsonAsync("/identity/me/change-password", new { currentPassword = "wrong", newPassword = "Another-Pass-2026" });
        Assert.Equal("Identities.User.PasswordMismatch", (await IdentitiesHostFixture.ReadAsync(wrongCurrent)).GetProperty("code").GetString());
        await OkData(await me.PostAsJsonAsync("/identity/me/change-password", new { currentPassword = StrongPassword, newPassword = "Another-Pass-2026" }));

        var before = (await OkData(await me.GetAsync("/identity/me/access-version"))).GetProperty("version").GetInt64();
        var roleId = await CreateRoleAsync(admin, IdentityPermissions.RolesView);
        await OkData(await admin.PostAsync($"/identity/users/{userId}/roles/{roleId}", null));
        var after = (await OkData(await me.GetAsync("/identity/me/access-version"))).GetProperty("version").GetInt64();
        Assert.True(after > before);

        var accesses = await OkData(await me.GetAsync("/identity/me/accesses"));
        Assert.False(accesses.GetProperty("isAdministrator").GetBoolean());
        Assert.Contains(IdentityPermissions.RolesView, accesses.GetProperty("permissions").EnumerateArray().Select(key => key.GetString()));
    }

    [SqlServerFact]
    public async Task Contracts_CredentialsReaderAccountAndEndpointChecks()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var credentials = services.GetRequiredService<IIdentityCredentialValidator>();
        var accounts = services.GetRequiredService<IIdentityAccountService>();
        var reader = services.GetRequiredService<IIdentityUserReader>();
        var permissions = services.GetRequiredService<IIdentityPermissionService>();

        var userName = Unique("contract");
        var created = await accounts.CreateAccountAsync(new CreateIdentityAccountRequest(userName, StrongPassword, "Contract", "User"));
        Assert.True(created.IsSuccess);
        var userId = created.Value;

        Assert.Equal(IdentityCredentialStatus.Succeeded, (await credentials.ValidateAsync(userName, StrongPassword)).Status);
        Assert.Equal(IdentityCredentialStatus.InvalidCredentials, (await credentials.ValidateAsync(userName, "wrong")).Status);
        Assert.Equal(IdentityCredentialStatus.InvalidCredentials, (await credentials.ValidateAsync("nobody-" + userName, StrongPassword)).Status);

        await accounts.RecordSignInAsync(userId);
        var info = await reader.FindByUserNameAsync(userName);
        Assert.NotNull(info!.LastSignInAt);
        Assert.True(await reader.IsActiveAsync(userId));

        Assert.Equal(IdentityEndpointAccessDecision.Allowed, await permissions.CheckEndpointAccessAsync(null, "GET", "/api/catalog"));
        Assert.Equal(IdentityEndpointAccessDecision.Denied, await permissions.CheckEndpointAccessAsync(null, "GET", "api/profile"));
        Assert.Equal(IdentityEndpointAccessDecision.Allowed, await permissions.CheckEndpointAccessAsync(userId, "GET", "api/profile"));
        Assert.Equal(IdentityEndpointAccessDecision.Denied, await permissions.CheckEndpointAccessAsync(userId, "GET", "api/orders"));
        Assert.Equal(IdentityEndpointAccessDecision.NotRegistered, await permissions.CheckEndpointAccessAsync(userId, "DELETE", "api/orders"));
        Assert.Equal(IdentityEndpointAccessDecision.Allowed, await permissions.CheckEndpointAccessAsync(await AdminIdAsync(), "GET", "api/orders"));

        // Lockout after repeated failures (ASP.NET Identity default: 5).
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await credentials.ValidateAsync(userName, "wrong");
        }

        Assert.Equal(IdentityCredentialStatus.LockedOut, (await credentials.ValidateAsync(userName, StrongPassword)).Status);
    }

    [SqlServerFact]
    public async Task LockedOutUser_IsReportedOnlyWithTheRightPassword()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var credentials = scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>();
        var userName = Unique("locked");
        await CreateUserAsync(fixture.CreateClient(await AdminIdAsync()), userName);

        // Every wrong attempt, including the one that locks the account and those after it, looks like an unknown user.
        for (var attempt = 0; attempt < 7; attempt++)
        {
            Assert.Equal(IdentityCredentialStatus.InvalidCredentials, (await credentials.ValidateAsync(userName, "wrong")).Status);
        }

        Assert.Equal(IdentityCredentialStatus.LockedOut, (await credentials.ValidateAsync(userName, StrongPassword)).Status);
    }

    [SqlServerFact]
    public async Task UnknownUser_TakesAboutAsLongAsAWrongPassword()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var credentials = scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>();
        var userName = Unique("timing");
        await CreateUserAsync(fixture.CreateClient(await AdminIdAsync()), userName);

        async Task<TimeSpan> Measure(string name)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            await credentials.ValidateAsync(name, "wrong-password");
            return watch.Elapsed;
        }

        // Warm-up (first hash, query plans), then alternate so drift affects both sides equally.
        await Measure(userName);
        await Measure("nobody-" + userName);
        var existing = TimeSpan.Zero;
        var unknown = TimeSpan.Zero;
        const int rounds = 10;
        for (var round = 0; round < rounds; round++)
        {
            existing += await Measure(userName);
            unknown += await Measure("nobody-" + userName);
        }

        // Without the dummy hash an unknown user answers in a small fraction of the hashing time.
        var ratio = unknown.TotalMilliseconds / existing.TotalMilliseconds;
        Assert.True(ratio is > 0.5 and < 2, $"unknown {unknown.TotalMilliseconds / rounds:F1} ms vs existing {existing.TotalMilliseconds / rounds:F1} ms");
    }

    [SqlServerFact]
    public async Task Me_ProfileCannotChangeEmail_ChangeEmailRequiresCurrentPassword()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userId = await CreateUserAsync(admin);
        var me = fixture.CreateClient(userId);

        // An email in the profile request is not part of the contract and is ignored.
        var profile = await OkData(await me.PutAsJsonAsync("/identity/me", new { firstName = "New", lastName = "Name", email = "attacker@example.com" }));
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("email").ValueKind);

        var wrong = await me.PostAsJsonAsync("/identity/me/change-email", new { currentPassword = "wrong", newEmail = "attacker@example.com" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("Identities.User.PasswordMismatch", (await IdentitiesHostFixture.ReadAsync(wrong)).GetProperty("code").GetString());

        var missing = await me.PostAsJsonAsync("/identity/me/change-email", new { newEmail = "attacker@example.com" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var changed = await IdentitiesHostFixture.ReadAsync(await me.PostAsJsonAsync("/identity/me/change-email", new { currentPassword = StrongPassword, newEmail = "owner@example.com" }));
        Assert.Equal("Identities.User.EmailChanged", changed.GetProperty("code").GetString());
        Assert.Equal("owner@example.com", (await OkData(await me.GetAsync("/identity/me"))).GetProperty("email").GetString());
    }

    [SqlServerFact]
    public async Task ProfilePictureUrl_MustBeAbsoluteHttps()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userId = await CreateUserAsync(admin);
        var me = fixture.CreateClient(userId);

        foreach (var url in new[] { "javascript:alert(document.cookie)", "http://cdn.example.com/a.png" })
        {
            foreach (var response in new[]
            {
                await me.PutAsJsonAsync("/identity/me", new { firstName = "A", lastName = "B", profilePictureUrl = url }),
                await admin.PutAsJsonAsync($"/identity/users/{userId}", new { firstName = "A", lastName = "B", profilePictureUrl = url })
            })
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                Assert.Equal("Identities.Validation.ProfilePictureUrlInvalid", (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());
            }
        }

        var saved = await OkData(await me.PutAsJsonAsync("/identity/me", new { firstName = "A", lastName = "B", profilePictureUrl = "https://cdn.example.com/a.png" }));
        Assert.Equal("https://cdn.example.com/a.png", saved.GetProperty("profilePictureUrl").GetString());
    }

    [SqlServerFact]
    public async Task ResetPassword_OnOwnAccount_IsForbiddenEvenForAdministrator()
    {
        var adminId = await AdminIdAsync();
        var response = await fixture.CreateClient(adminId).PostAsJsonAsync($"/identity/users/{adminId}/reset-password", new { newPassword = "Self-Reset-2026x" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Identities.Permission.SelfPasswordReset.Forbidden", (await IdentitiesHostFixture.ReadAsync(response)).GetProperty("code").GetString());

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        Assert.Equal(IdentityCredentialStatus.Succeeded,
            (await scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>().ValidateAsync(IdentitiesHostFixture.AdminUserName, IdentitiesHostFixture.AdminPassword)).Status);
    }

    [SqlServerFact]
    public async Task InactiveUser_CredentialsReportInactiveOnlyWithTheRightPassword()
    {
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userName = Unique("inactive");
        var userId = await CreateUserAsync(admin, userName);
        await OkData(await admin.PostAsync($"/identity/users/{userId}/deactivate", null));

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var credentials = scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>();

        Assert.Equal(IdentityCredentialStatus.Inactive, (await credentials.ValidateAsync(userName, StrongPassword)).Status);
        Assert.Equal(IdentityCredentialStatus.InvalidCredentials, (await credentials.ValidateAsync(userName, "wrong")).Status);
    }

    [SqlServerFact]
    public async Task ModuleCommands_DoNotCommitTheHostUnitOfWork_HostCommandsStillDo()
    {
        var unitOfWork = fixture.Host.Services.GetRequiredService<CountingUnitOfWork>();
        var admin = fixture.CreateClient(await AdminIdAsync());

        var before = unitOfWork.Commits;
        await CreateUserAsync(admin);
        Assert.Equal(before, unitOfWork.Commits);

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Send(new HostPingCommand());
        Assert.True(result.IsSuccess);
        Assert.Equal(before + 1, unitOfWork.Commits);
    }

    [SqlServerFact]
    public async Task AuditAndPasswordReset_AreRecordedAfterCommit()
    {
        var adminId = await AdminIdAsync();
        var admin = fixture.CreateClient(adminId);
        var userId = await CreateUserAsync(admin);
        var audit = fixture.Host.Services.GetRequiredService<RecordingAuditSink>();

        await OkData(await admin.PostAsJsonAsync($"/identity/users/{userId}/reset-password", new { newPassword = "Reset-Pass-2026x" }));

        Assert.Contains(audit.Entries, entry => entry.Action == "User.PasswordReset" && entry.ActorUserId == adminId && entry.TargetId == userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var info = await scope.ServiceProvider.GetRequiredService<IIdentityUserReader>().GetByIdAsync(userId);
        Assert.Equal(IdentityCredentialStatus.Succeeded,
            (await scope.ServiceProvider.GetRequiredService<IIdentityCredentialValidator>().ValidateAsync(info!.UserName, "Reset-Pass-2026x")).Status);
    }

    [SqlServerFact]
    public async Task PermissionChanges_ReachOtherInstances_WithinThePollInterval()
    {
        var second = await fixture.StartAdditionalHostAsync(TimeSpan.FromMilliseconds(200));
        var admin = fixture.CreateClient(await AdminIdAsync());
        var userId = await CreateUserAsync(admin);
        var onSecond = fixture.CreateClient(userId, host: second);

        Assert.Equal(HttpStatusCode.Forbidden, (await onSecond.GetAsync("/identity/roles")).StatusCode);

        var roleId = await CreateRoleAsync(admin, IdentityPermissions.RolesView);
        await OkData(await admin.PostAsync($"/identity/users/{userId}/roles/{roleId}", null));
        await Task.Delay(TimeSpan.FromMilliseconds(400));

        Assert.Equal(HttpStatusCode.OK, (await onSecond.GetAsync("/identity/roles")).StatusCode);
    }
}
