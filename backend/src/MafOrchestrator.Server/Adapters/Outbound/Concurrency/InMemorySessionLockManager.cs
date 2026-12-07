using System.Collections.Concurrent;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Server.Adapters.Outbound.Concurrency;

public sealed class InMemorySessionLockManager : ISessionLockManager
{
    private sealed class LockEntry
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int RefCount;
    }

    private readonly ConcurrentDictionary<string, LockEntry> _locks = new(StringComparer.Ordinal);

    public async Task<IAsyncDisposable> AcquireAsync(string lockKey, CancellationToken ct = default)
    {
        var entry = _locks.GetOrAdd(lockKey, _ => new LockEntry());
        Interlocked.Increment(ref entry.RefCount);

        try
        {
            await entry.Semaphore.WaitAsync(ct);
            return new Releaser(this, lockKey, entry);
        }
        catch
        {
            ReleaseRef(lockKey, entry);
            throw;
        }
    }

    private void ReleaseRef(string lockKey, LockEntry entry)
    {
        if (Interlocked.Decrement(ref entry.RefCount) == 0)
        {
            _locks.TryRemove(new KeyValuePair<string, LockEntry>(lockKey, entry));
        }
    }

    private sealed class Releaser(
        InMemorySessionLockManager owner,
        string lockKey,
        LockEntry entry) : IAsyncDisposable
    {
        private int _disposed;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                entry.Semaphore.Release();
                owner.ReleaseRef(lockKey, entry);
            }
            return ValueTask.CompletedTask;
        }
    }
}
