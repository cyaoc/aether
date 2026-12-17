namespace Aether.Core;

/// <summary>Part of a room connection region's state (ADR 0017): its timers, and the frame being handled, from the step the
/// receive loop queues as it stamps one until all of it is handled or it is cut short. Each message is a step of its own, and
/// a step in between sees half a frame: a <see cref="QuietTimer"/> checked or reset amid one is checked again once it is all
/// in. A frame handled late would otherwise end a round without the gift of it that the frame brings (#436).</summary>
internal sealed class Frames(StepTimers timers)
{
    // Checked or reset amid the frame being handled, in that order.
    private readonly List<QuietTimer> checks = [];

    public StepTimers Timers => timers;

    public bool Handling { get; private set; }

    public void Begin() => Handling = true;

    /// <summary>Checks <paramref name="timer"/> again once the frame is all in.</summary>
    public void Defer(QuietTimer timer)
    {
        if (!checks.Contains(timer)) checks.Add(timer);
    }

    public void End()
    {
        Handling = false;
        foreach (var timer in checks) timer.Check();
        checks.Clear();
    }
}
