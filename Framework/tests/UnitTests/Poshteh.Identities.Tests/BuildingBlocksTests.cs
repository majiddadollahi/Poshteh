using System.Globalization;
using System.Resources;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Poshteh.Core.ApplicationService.Validations;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Application.Catalog;
using Poshteh.Identities.Application.Features.Queries;
using Poshteh.Identities.Application.Users.Commands;
using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Domain;
using Poshteh.Identities.Domain.Features;
using Poshteh.Identities.Infrastructure.Caching;
using Poshteh.Identities.Infrastructure.Identity;
using Poshteh.Identities.Localization;

namespace Poshteh.Identities.Tests;

public sealed class BuildingBlocksTests
{
    [Fact]
    public void IdentityResultMapper_GroupsPasswordRulesIntoOneErrorWithRuleCodes()
    {
        var error = IdentityResultMapper.ToError(IdentityResult.Failed(
            new IdentityError { Code = "PasswordTooShort" },
            new IdentityError { Code = "PasswordRequiresUpper" },
            new IdentityError { Code = "Host.Password.Banned" }));

        Assert.Equal("Identities.User.PasswordInvalid", error.Code);
        Assert.Equal(["Identities.Password.PasswordTooShort", "Identities.Password.PasswordRequiresUpper", "Host.Password.Banned"], error.Args);
    }

    [Theory]
    [InlineData("DuplicateUserName", "Identities.User.AlreadyExists")]
    [InlineData("DuplicateEmail", "Identities.User.EmailAlreadyExists")]
    [InlineData("PasswordMismatch", "Identities.User.PasswordMismatch")]
    [InlineData("SomethingElse", "Identities.OperationFailed")]
    public void IdentityResultMapper_MapsKnownCodes(string identityCode, string expected)
    {
        Assert.Equal(expected, IdentityResultMapper.ToError(IdentityResult.Failed(new IdentityError { Code = identityCode })).Code);
    }

    [Fact]
    public void CatalogBuilder_RejectsDuplicatesAndUnknownReferences()
    {
        var builder = new PermissionCatalogBuilder { CurrentSource = "A" };
        builder.AddFeature("Orders", "Orders");

        builder.CurrentSource = "B";
        Assert.Throws<InvalidOperationException>(() => builder.AddFeature("Orders", "Again"));

        builder.AddFeature("Orders.View", "View", parentKey: "Missing");
        Assert.Throws<InvalidOperationException>(builder.Validate);
    }

    [Fact]
    public void CatalogBuilder_NormalizesAccesses()
    {
        var builder = new PermissionCatalogBuilder { CurrentSource = "Shop" };
        builder.AddFeature("Orders.View", "View orders");
        builder.AddAccess("Orders.List", "List orders", "get", "/api/orders/", IdentityAccessMode.FeatureGated, "Orders.View");
        builder.Validate();

        var access = Assert.Single(builder.Accesses);
        Assert.Equal("GET", access.HttpMethod);
        Assert.Equal("api/orders", access.RoutePattern);
        Assert.Equal("Shop", access.Source);
    }

    [Fact]
    public void ModuleContributor_DeclaresEveryPermissionKey()
    {
        var builder = new PermissionCatalogBuilder();
        new IdentitiesCatalogContributor().Contribute(builder);
        builder.Validate();

        var keys = builder.Features.Select(feature => feature.Key).ToHashSet(StringComparer.Ordinal);
        Assert.All(IdentityPermissions.All, key => Assert.Contains(key, keys));
    }

    [Fact]
    public void EndpointRegistry_MatchesMethodAndRouteCaseInsensitively()
    {
        var registry = new EndpointRegistry(new Dictionary<string, EndpointRegistry.Entry>
        {
            [EndpointRegistry.IdentityOf("GET", "api/Orders/{id}")] = new(IdentityAccessMode.Public, new HashSet<string>())
        });

        Assert.True(registry.TryGet("get", "/API/orders/{id}/", out _));
        Assert.False(registry.TryGet("POST", "api/orders/{id}", out _));
    }

    [Fact]
    public async Task AccessCache_PollsStampAndDropsStaleValues()
    {
        var time = new ManualTimeProvider();
        using var cache = new AccessCache(time);
        var stamp = 1L;
        var reads = 0;
        Task<long> Read(CancellationToken _) { reads++; return Task.FromResult(stamp); }
        var interval = TimeSpan.FromSeconds(5);

        await cache.EnsureFreshAsync(Read, interval, CancellationToken.None);
        var generation = cache.Generation;
        cache.SetUser(7, PermissionSnapshot.None, generation);
        Assert.True(cache.TryGetUser(7, out _));

        // Another instance bumps the stamp; within the interval nothing is re-read.
        stamp = 2;
        await cache.EnsureFreshAsync(Read, interval, CancellationToken.None);
        Assert.Equal(1, reads);
        Assert.True(cache.TryGetUser(7, out _));

        time.Advance(TimeSpan.FromSeconds(6));
        await cache.EnsureFreshAsync(Read, interval, CancellationToken.None);
        Assert.Equal(2, reads);
        Assert.False(cache.TryGetUser(7, out _));

        // A value computed for an older generation is never stored.
        cache.SetUser(7, PermissionSnapshot.None, generation);
        Assert.False(cache.TryGetUser(7, out _));

        cache.SetUser(7, PermissionSnapshot.None, cache.Generation);
        cache.InvalidateLocal();
        Assert.False(cache.TryGetUser(7, out _));
    }

    [Fact]
    public void FeatureTree_NestsChildrenInSortOrder()
    {
        var tree = GetFeatureTreeQueryHandler.BuildTree(
        [
            new Feature { Id = 1, Key = "Root", Title = "Root" },
            new Feature { Id = 2, Key = "Root.B", Title = "B", ParentId = 1, SortOrder = 2 },
            new Feature { Id = 3, Key = "Root.A", Title = "A", ParentId = 1, SortOrder = 1 }
        ]);

        var root = Assert.Single(tree);
        Assert.Equal(["Root.A", "Root.B"], root.Children.Select(child => child.Key));
    }

    [Theory]
    [InlineData("42", 42L)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("abc", null)]
    public void Claims_ReadPositiveNumericUserId(string value, long? expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, value)], "Test"));

        Assert.Equal(expected, IdentitiesClaims.GetUserId(principal, ClaimTypes.NameIdentifier));
    }

    [Fact]
    public async Task PasswordRuleValidator_ReturnsHostRuleCodes()
    {
        var validator = new PasswordRuleValidator([new NoUserNameRule()]);

        var result = await validator.ValidateAsync(null!, new Domain.Users.User { UserName = "ali" }, "ali-Secret123");

        Assert.Equal(["Host.Password.ContainsUserName"], result.Errors.Select(error => error.Code));
    }

    [Theory]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("JavaScript:alert(1)", false)]
    [InlineData("data:image/png;base64,AAAA", false)]
    [InlineData("http://cdn.example.com/a.png", false)]
    [InlineData("//cdn.example.com/a.png", false)]
    [InlineData("/avatars/a.png", false)]
    [InlineData("https://cdn.example.com/a.png", true)]
    [InlineData(" https://cdn.example.com/a.png ", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    public void ProfilePictureUrl_AcceptsOnlyAbsoluteHttps(string? url, bool valid)
    {
        var profile = new UpdateMyProfileCommand(1, "A", "B", null, url);
        var admin = new UpdateUserCommand(1, 2, "A", "B", null, null, url);

        foreach (var validate in new Action[] { () => new UpdateMyProfileCommandValidator().Validate(profile), () => new UpdateUserCommandValidator().Validate(admin) })
        {
            if (valid)
            {
                validate();
            }
            else
            {
                var exception = Assert.Throws<ValidationException>(validate);
                Assert.Contains(exception.Errors, error => error.ErrorMessage == "Identities.Validation.ProfilePictureUrlInvalid");
            }
        }
    }

    [Fact]
    public void Resources_EnglishAndPersian_HaveTheSameKeys_ForEveryErrorCode()
    {
        var manager = new ResourceManager(typeof(IdentitiesMessages));
        var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!
            .Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key).ToHashSet(StringComparer.Ordinal);
        var persian = manager.GetResourceSet(CultureInfo.GetCultureInfo("fa"), true, false)!
            .Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(english.Order(), persian.Order());

        var errorCodes = typeof(IdentitiesErrors).GetFields()
            .Select(field => field.GetValue(null))
            .OfType<Poshteh.Core.Domain.Error>()
            .Select(error => error.Code);
        Assert.All(errorCodes, code => Assert.Contains(code, english));
    }

    private sealed class NoUserNameRule : IIdentityPasswordRule
    {
        public IReadOnlyList<string> Validate(string password, string userName) =>
            password.Contains(userName, StringComparison.OrdinalIgnoreCase) ? ["Host.Password.ContainsUserName"] : [];
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
