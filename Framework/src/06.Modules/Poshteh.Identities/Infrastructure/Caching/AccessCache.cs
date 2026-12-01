using System.Collections.Concurrent;

namespace Poshteh.Identities.Infrastructure.Caching;

/// <summary>
/// Process-wide permission cache. Writes made in this instance call <see cref="InvalidateLocal"/> right after
/// commit; writes made in other instances are picked up by polling the persisted access stamp at most every
/// poll interval. Every entry carries the generation it was computed for, so a value computed before an
/// invalidation can never be stored after it.
/// </summary>
internal sealed class AccessCache(TimeProvider timeProvider) : IDisposable
{
    private readonly ConcurrentDictionary<long, PermissionSnapshot> _users = new();
    private readonly SemaphoreSlim _stampGate = new(1, 1);
    private EndpointRegistry? _registry;
    private long _generation;
    private long _knownStamp = -1;
    private DateTimeOffset _lastStampCheck = DateTimeOffset.MinValue;

    public long Generation => Interlocked.Read(ref _generation);

    public long KnownStamp => Interlocked.Read(ref _knownStamp);

    public void InvalidateLocal()
    {
        Interlocked.Increment(ref _generation);
        _users.Clear();
        _registry = null;
        // Force the next request to re-read the stamp this instance just bumped.
        _lastStampCheck = DateTimeOffset.MinValue;
    }

    /// <summary>Re-reads the persisted stamp when the poll interval elapsed and clears everything if it moved.</summary>
    public async Task EnsureFreshAsync(Func<CancellationToken, Task<long>> readStamp, TimeSpan pollInterval, CancellationToken cancellationToken)
    {
        if (timeProvider.GetUtcNow() - _lastStampCheck < pollInterval)
        {
            return;
        }

        await _stampGate.WaitAsync(cancellationToken);
        try
        {
            var now = timeProvider.GetUtcNow();
            if (now - _lastStampCheck < pollInterval)
            {
                return;
            }

            var stamp = await readStamp(cancellationToken);
            if (stamp != KnownStamp)
            {
                Interlocked.Increment(ref _generation);
                _users.Clear();
                _registry = null;
                Interlocked.Exchange(ref _knownStamp, stamp);
            }

            _lastStampCheck = now;
        }
        finally
        {
            _stampGate.Release();
        }
    }

    public bool TryGetUser(long userId, out PermissionSnapshot snapshot) => _users.TryGetValue(userId, out snapshot!);

    public void SetUser(long userId, PermissionSnapshot snapshot, long computedForGeneration)
    {
        if (computedForGeneration == Generation)
        {
            _users[userId] = snapshot;
        }
    }

    public EndpointRegistry? Registry => _registry;

    public void Dispose() => _stampGate.Dispose();

    public void SetRegistry(EndpointRegistry registry, long computedForGeneration)
    {
        if (computedForGeneration == Generation)
        {
            _registry = registry;
        }
    }
}
