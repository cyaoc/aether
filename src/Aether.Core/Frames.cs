namespace Aether.Core;

/// <summary>Part of a room connection region's state (ADR 0017): its timers, the <see cref="QuietTimer"/>s waiting out their
/// window, and the frame being handled, from the step the receive loop queues as it stamps one until all of it is handled or it
/// is cut short. Each message is a step of its own, and a step in between sees half a frame: a quiet timer checked or reset amid
/// one is checked again once it is all in, and a 盲盒播报 takes no boxes amid one (<see cref="SendQueue.TakeTurn"/>). A frame
/// handled late would otherwise end a round, or announce it, without the gift of it that the frame brings (#436). However late
/// their checks come, quiet timers end in the order they were due.</summary>
internal sealed class Frames(StepTimers timers)
{
    // Reset and neither over nor disposed since: the rounds going on.
    private readonly List<QuietTimer> waiting = [];
    // Checked or reset amid the frame being handled.
    private readonly HashSet<QuietTimer> checks = [];
    private TaskCompletionSource? ended;

    public StepTimers Timers => timers;

    public bool Handling { get; private set; }

    /// <summary>What an outside flow awaits, amid a frame, until it is all in. Only the wait goes out.</summary>
    public Func<CancellationToken, Task> WaitForEnd() =>
        (ended ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync;

    public void Begin() => Handling = true;

    /// <summary>Has <paramref name="timer"/>, just reset, wait out its window, and checks it.</summary>
    public void Watch(QuietTimer timer)
    {
        if (!waiting.Contains(timer)) waiting.Add(timer);
        Check(timer);
    }

    public void Forget(QuietTimer timer) => waiting.Remove(timer);

    /// <summary>Ends <paramref name="timer"/> once its window is over, after the waiting ones due before it.</summary>
    public void Check(QuietTimer timer) => Check(timer, timers.Time.GetTimestamp());

    public void End()
    {
        Handling = false;
        // One moment for all, so the order they were due in does not shift as the clock moves on.
        var now = timers.Time.GetTimestamp();
        foreach (var timer in checks.OrderBy(timer => timer.RemainingAt(now))) Check(timer, now);
        checks.Clear();
        ended?.SetResult();
        ended = null;
    }

    private void Check(QuietTimer timer, long now)
    {
        // A check posted before the timer was over or disposed still runs while the region does.
        if (!waiting.Contains(timer)) return;
        if (Handling)
        {
            checks.Add(timer);
            return;
        }
        var remaining = timer.RemainingAt(now);
        if (remaining > TimeSpan.Zero) timer.Arm(remaining);
        else EndBy(timer, now, waiting);
    }

    /// <summary>Ends <paramref name="over"/>, its window over by <paramref name="at"/>, after those of <paramref name="among"/> still
    /// waiting that were due before it, the earliest due first: a round whose check is late still ends before one due after it
    /// (#436). None due later, as such a round may have a gift received in time waiting its turn behind this step.</summary>
    public void EndBy(QuietTimer over, long at, IEnumerable<QuietTimer> among)
    {
        var remaining = over.RemainingAt(at);
        foreach (var timer in among.Where(timer => timer.RemainingAt(at) <= remaining).OrderBy(timer => timer.RemainingAt(at)).ToArray())
            // One that ended with another, as rounds last given at the same moment do, is gone by its turn.
            if (waiting.Remove(timer)) timer.End();
    }
}
