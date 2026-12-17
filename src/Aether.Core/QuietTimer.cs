namespace Aether.Core;

/// <summary>Part of its owner's region state (ADR 0017): when due, the timer only posts a check, which reads the latest receive
/// time in a step of that region; a region already stopped drops it. None ends amid a frame (<see cref="Frames"/>).</summary>
internal sealed class QuietTimer : IDisposable
{
    // The quiet that ends a 一轮送礼, and a 一轮盲盒.
    private static readonly TimeSpan RoundWindow = TimeSpan.FromSeconds(3);
    private readonly Frames frames;
    private readonly TimeProvider time;
    private readonly TimeSpan window;
    private readonly Action quiet;
    private readonly ITimer timer;
    private bool disposed;

    public QuietTimer(Frames frames, Action quiet) : this(frames, RoundWindow, quiet) { }

    /// <summary>Runs <paramref name="quiet"/> once nothing was received for <paramref name="window"/>.</summary>
    public QuietTimer(Frames frames, TimeSpan window, Action quiet)
    {
        this.frames = frames;
        time = frames.Timers.Time;
        this.window = window;
        this.quiet = quiet;
        timer = frames.Timers.Start(Timeout.InfiniteTimeSpan, Check);
    }

    /// <summary>When the last was received.</summary>
    public long LastReceived { get; private set; }

    /// <summary>Whether the window was already over when <paramref name="receivedAt"/> was received, by the two receive times
    /// alone: however late its check runs, or whether it has.</summary>
    public bool IsOverBy(long receivedAt) => time.GetElapsedTime(LastReceived, receivedAt) >= window;

    /// <summary>How long until the window is over from now, none or less once it is.</summary>
    public TimeSpan Remaining => window - time.GetElapsedTime(LastReceived);

    public void Reset(long receivedAt)
    {
        LastReceived = receivedAt;
        Check();
    }

    public void Check()
    {
        // A check posted before its owner disposed it still runs while the region does.
        if (disposed) return;
        if (frames.Handling)
        {
            frames.Defer(this);
            return;
        }
        var remaining = Remaining;
        if (remaining > TimeSpan.Zero) timer.Change(remaining, Timeout.InfiniteTimeSpan);
        else quiet();
    }

    public void Dispose()
    {
        disposed = true;
        timer.Dispose();
    }
}
