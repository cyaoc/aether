using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Aether.Core.Tests.Support;

internal sealed class RecordingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
{
    private readonly ConcurrentQueue<(TimeSpan Delay, DateTimeOffset Due)> timers = new();
    public TimeSpan? HoldCallbacksFor { get; set; }
    private readonly ConcurrentQueue<Action> heldCallbacks = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(value =>
        {
            if (HoldCallbacksFor == dueTime) heldCallbacks.Enqueue(() => callback(value));
            else callback(value);
        }, state, dueTime, period);
        timers.Enqueue((dueTime, GetUtcNow() + dueTime));
        return timer;
    }

    /// <summary>Runs the callbacks held so far in the order they came due, only the first <paramref name="count"/> when given.</summary>
    public void RunHeldCallbacks(int count = int.MaxValue)
    {
        while (count-- > 0 && heldCallbacks.TryDequeue(out var callback)) callback();
    }

    // A background loop can report its status before it arms its delay; advancing sooner shifts the timer's deadline.
    // count includes earlier timers of the same length, such as each room connection's 60 s idle timeout.
    public Task WaitForTimerAsync(TimeSpan dueTime, int count = 1) =>
        Eventually.TrueAsync(() => TimerCount(dueTime) >= count);

    /// <summary>How many timers of <paramref name="dueTime"/> were created so far.</summary>
    public int TimerCount(TimeSpan dueTime) => timers.Count(timer => timer.Delay == dueTime);

    /// <summary>Whether the timer of <paramref name="dueTime"/> created last is due once the clock has moved on by
    /// <paramref name="step"/>.</summary>
    public bool DueWithin(TimeSpan dueTime, TimeSpan step) =>
        timers.LastOrDefault(timer => timer.Delay == dueTime) is var last && last.Delay == dueTime && last.Due <= GetUtcNow() + step;
}
