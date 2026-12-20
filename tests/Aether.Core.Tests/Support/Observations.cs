using System.Collections.Concurrent;

namespace Aether.Core.Tests.Support;

/// <summary>What a subscription to Core reports, collected from now until disposed.</summary>
internal sealed class Observations<T> : IAsyncDisposable
{
    private readonly CancellationTokenSource stop;
    private readonly Task reading;

    public Observations(WatchHarness h, Func<CancellationToken, IAsyncEnumerable<T>> subscribe)
    {
        stop = CancellationTokenSource.CreateLinkedTokenSource(h.Stop.Token);
        reading = ReadAsync(subscribe(stop.Token));
    }

    public ConcurrentQueue<T> Items { get; } = new();

    private async Task ReadAsync(IAsyncEnumerable<T> updates)
    {
        try { await foreach (var item in updates) Items.Enqueue(item); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    public Task WaitAsync(Func<T, bool> match) => Eventually.TrueAsync(() => Items.Any(match));

    /// <summary>Waits until exactly <paramref name="count"/> of what came so far <paramref name="match"/>.</summary>
    public Task WaitAsync(Func<T, bool> match, int count) => Eventually.TrueAsync(() => Items.Count(match) == count);

    public async ValueTask DisposeAsync() { await stop.CancelAsync(); await reading; stop.Dispose(); }
}
