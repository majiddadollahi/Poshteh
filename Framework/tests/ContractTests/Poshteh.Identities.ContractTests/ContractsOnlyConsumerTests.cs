using Poshteh.Identities.Contracts.Extensibility;
using Poshteh.Identities.Contracts.Permissions;
using Poshteh.Identities.Contracts.Users;

namespace Poshteh.Identities.ContractTests;

public sealed class ContractsOnlyConsumerTests
{
    [Fact]
    public void ConsumerAndContracts_HaveNoEfCoreOrAspNetIdentityDependency()
    {
        var forbidden = new[] { "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Microsoft.Extensions.Identity", "Poshteh.Core.ApplicationService", "Poshteh.Identities," };
        var assemblies = new[] { typeof(SampleOrdersModule).Assembly, typeof(IIdentityUserReader).Assembly };

        foreach (var reference in assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies()))
        {
            Assert.DoesNotContain(forbidden, prefix => (reference.FullName).StartsWith(prefix, StringComparison.Ordinal));
        }

        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "Poshteh.Identities");
    }

    [Fact]
    public async Task Consumer_WorksAgainstContractFakes()
    {
        var module = new SampleOrdersModule(new FakeUsers(), new FakePermissions());

        Assert.Equal("Sara Ahmadi", await module.DescribeOwnerAsync(1));
        Assert.Null(await module.DescribeOwnerAsync(2));
        Assert.True(await module.CanViewAsync(1));
        Assert.False(await module.CanViewAsync(2));
    }

    [Fact]
    public void Consumer_CanDeclareItsCatalog()
    {
        var builder = new RecordingBuilder();
        new SampleOrdersModule(new FakeUsers(), new FakePermissions()).Contribute(builder);

        Assert.Equal(["Orders.View"], builder.Features);
        Assert.Equal(["Orders.List"], builder.Accesses);
    }

    private sealed class FakeUsers : IIdentityUserReader
    {
        private static readonly IdentityUserInfo[] Users =
        [
            new(1, "sara", null, null, "Sara", "Ahmadi", "Sara Ahmadi", true, null, null),
            new(2, "old", null, null, "Old", "User", "Old User", false, null, null)
        ];

        public Task<IdentityUserInfo?> GetByIdAsync(long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

        public Task<IReadOnlyList<IdentityUserInfo>> GetByIdsAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IdentityUserInfo>>(Users.Where(user => userIds.Contains(user.Id)).ToList());

        public Task<IdentityUserInfo?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(user => user.UserName == userName));

        public Task<bool> IsActiveAsync(long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(user => user.Id == userId && user.IsActive));

        public Task<IReadOnlyList<long>> GetUserIdsInRoleAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<long>>([]);
    }

    private sealed class FakePermissions : IIdentityPermissionService
    {
        public Task<bool> IsAdministratorAsync(long userId, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<bool> HasPermissionAsync(long userId, string permissionKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == 1 && permissionKey == SampleOrdersModule.ViewOrders);

        public Task<bool> HasAnyPermissionAsync(long userId, IEnumerable<string> permissionKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == 1 && permissionKeys.Contains(SampleOrdersModule.ViewOrders));

        public Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());

        public Task<IdentityEndpointAccessDecision> CheckEndpointAccessAsync(long? userId, string httpMethod, string routePattern, CancellationToken cancellationToken = default) =>
            Task.FromResult(IdentityEndpointAccessDecision.NotRegistered);

        public Task<long> GetAccessVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult(0L);
    }

    private sealed class RecordingBuilder : IIdentityPermissionCatalogBuilder
    {
        public List<string> Features { get; } = [];

        public List<string> Accesses { get; } = [];

        public IIdentityPermissionCatalogBuilder AddFeature(string key, string title, string? parentKey = null)
        {
            Features.Add(key);
            return this;
        }

        public IIdentityPermissionCatalogBuilder AddAccess(string key, string title, string httpMethod, string routePattern, IdentityAccessMode mode, params string[] featureKeys)
        {
            Accesses.Add(key);
            return this;
        }
    }
}
