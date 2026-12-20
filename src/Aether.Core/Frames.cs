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
        Check(timer, timer.LastReceived);
    }

    public void Forget(QuietTimer timer)
    {
        waiting.Remove(timer);
        checks.Remove(timer);
    }

    /// <summary>Ends <paramref name="timer"/> if its window was over by <paramref name="posted"/>, when this check was posted,
    /// after the waiting ones due before it. Not by the clock now: a room connection behind on its steps runs the check late,
    /// and a frame received since, a gift of the round in it, waits its turn behind this step (#436). A timer not over by then
    /// is checked again once what is left now has passed, at once if nothing is, behind all that has been received.</summary>
    public void Check(QuietTimer timer, long posted)
    {
        // A check posted before the timer was over or disposed still runs while the region does.
        if (!waiting.Contains(timer)) return;
        if (Handling)
        {
            checks.Add(timer);
            return;
        }
        if (timer.RemainingAt(posted) <= TimeSpan.Zero) EndBy(timer, posted, waiting);
        else timer.Arm(timer.RemainingAt(timers.Time.GetTimestamp()));
    }

    public void End()
    {
        Handling = false;
        // Those over by now, whether or not their checks have come: all received is handled, so none waits for a check that may
        // queue behind the next frame (#436). In the order they are due by one reading of the clock, which the clock moving on
        // does not shift; each then by the clock at its turn, so a round that ended before it does not put it off: one checked
        // amid the frame and not over yet waits out what is left by then. Then again those that came due while these ended,
        // until none has.
        bool again;
        do
        {
            again = false;
            var now = timers.Time.GetTimestamp();
            QuietTimer[] inOrder = [.. waiting.OrderBy(timer => timer.RemainingAt(now))];
            var first = 0;
            foreach (var (turn, timer) in inOrder.Index())
            {
                var remaining = timer.RemainingAt(timers.Time.GetTimestamp());
                if (remaining > TimeSpan.Zero)
                {
                    if (checks.Contains(timer)) timer.Arm(remaining);
                    continue;
                }
                // After those due before it, not over when their turn came. One that ended with another is gone by its turn.
                for (; first <= turn; first++)
                    if (waiting.Remove(inOrder[first]))
                    {
                        inOrder[first].End();
                        again = true;
                    }
            }
            checks.Clear();
        } while (again);
        ended?.SetResult();
        ended = null;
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
