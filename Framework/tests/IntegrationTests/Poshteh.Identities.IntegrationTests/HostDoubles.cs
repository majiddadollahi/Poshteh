using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Poshteh.Core.ApplicationService.Commands;
using Poshteh.Core.Domain;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.IntegrationTests;

/// <summary>The host's Unit of Work; counts commits made by <c>TransactionBehavior</c>.</summary>
public sealed class CountingUnitOfWork : IUnitOfWork
{
    private int _commits;

    public int Commits => _commits;

    public Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commits);
        return Task.FromResult(0);
    }
}

/// <summary>A host command that goes through the same pipeline and must still commit the host's Unit of Work.</summary>
public sealed record HostPingCommand : ICommand;

public sealed class HostPingCommandHandler : ICommandHandler<HostPingCommand>
{
    public Task<Result<Poshteh.Core.ApplicationService.Unit>> Handle(HostPingCommand command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(Poshteh.Core.ApplicationService.Unit.Value));
}

/// <summary>The host declares its own features and endpoint accesses (catalog extension point).</summary>
public sealed class ShopCatalogContributor : IIdentityPermissionCatalogContributor
{
    public string Source => "Shop";

    public void Contribute(IIdentityPermissionCatalogBuilder builder)
    {
        builder
            .AddFeature("Shop", "Shop")
            .AddFeature("Shop.Orders.View", "View orders", "Shop")
            .AddAccess("Shop.Orders.List", "List orders", "GET", "api/orders", IdentityAccessMode.FeatureGated, "Shop.Orders.View")
            .AddAccess("Shop.Catalog.Browse", "Browse catalog", "GET", "api/catalog", IdentityAccessMode.Public)
            .AddAccess("Shop.Profile", "My profile", "GET", "api/profile", IdentityAccessMode.Authenticated);
    }
}

/// <summary>A host controller for endpoint discovery: the contributor above already declares <c>GET api/orders</c>.</summary>
[ApiController]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok();

    [HttpPost]
    public IActionResult Create() => Ok();

    [HttpGet("{id:long}/receipt")]
    [AllowAnonymous]
    public IActionResult Receipt(long id) => Ok(id);
}

public sealed class RecordingAuditSink : IIdentityAuditSink
{
    public ConcurrentQueue<IdentityAuditEntry> Entries { get; } = new();

    public Task RecordAsync(IdentityAuditEntry entry, CancellationToken cancellationToken = default)
    {
        Entries.Enqueue(entry);
        return Task.CompletedTask;
    }
}
