namespace Aether.Core;

/// <summary>Part of its owner's region state (ADR 0017): when due, the timer only posts a check, which <see cref="Frames"/>
/// runs in a step of that region on the latest receive time, by the clock as the check was posted; a region already stopped
/// drops it.</summary>
internal sealed class QuietTimer : IDisposable
{
    // The quiet that ends a 一轮送礼, and a 一轮盲盒.
    private static readonly TimeSpan RoundWindow = TimeSpan.FromSeconds(3);
    private readonly Frames frames;
    private readonly TimeProvider time;
    private readonly TimeSpan window;
    private readonly Action quiet;
    private readonly ITimer timer;

    public QuietTimer(Frames frames, Action quiet) : this(frames, RoundWindow, quiet) { }

    /// <summary>Runs <paramref name="quiet"/> once nothing was received for <paramref name="window"/>, once per reset.</summary>
    public QuietTimer(Frames frames, TimeSpan window, Action quiet)
    {
        this.frames = frames;
        time = frames.Timers.Time;
        this.window = window;
        this.quiet = quiet;
        timer = frames.Timers.Start(Timeout.InfiniteTimeSpan, posted => frames.Check(this, posted));
    }

    /// <summary>When the last was received.</summary>
    public long LastReceived { get; private set; }

    /// <summary>Whether the window was already over when <paramref name="receivedAt"/> was received, by the two receive times
    /// alone: however late its check runs, or whether it has.</summary>
    public bool IsOverBy(long receivedAt) => RemainingAt(receivedAt) <= TimeSpan.Zero;

    /// <summary>How long from <paramref name="at"/> until the window is over, none or less once it is.</summary>
    public TimeSpan RemainingAt(long at) => window - time.GetElapsedTime(LastReceived, at);

    public void Reset(long receivedAt)
    {
        LastReceived = receivedAt;
        frames.Watch(this);
    }

    /// <summary>Checks again once <paramref name="remaining"/> has passed, at once if none is left.</summary>
    public void Arm(TimeSpan remaining) => timer.Change(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, Timeout.InfiniteTimeSpan);

    /// <summary>The window is over, as <see cref="Frames"/> found.</summary>
    public void End() => quiet();

    public void Dispose()
    {
        frames.Forget(this);
        timer.Dispose();
    }
}
