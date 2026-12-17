namespace Aether.Core;

/// <summary>Part of its owner's region state (ADR 0017): when due, the timer only posts a check, which reads the latest receive
/// time in a step of that region; a region already stopped drops it. What resets it is a message of a frame, which the room
/// connection handles a message a step, and nothing ends while that frame is still being handled: its owner says once it is all
/// in (<see cref="EndFrame"/>). A frame the room connection got to a window late would otherwise end the quiet on its first
/// message, without what the rest of it brings (#436).</summary>
internal sealed class QuietTimer : IDisposable
{
    // The quiet that ends a 一轮送礼, and a 一轮盲盒.
    private static readonly TimeSpan RoundWindow = TimeSpan.FromSeconds(3);
    private readonly TimeProvider time;
    private readonly TimeSpan window;
    private readonly Action quiet;
    private readonly ITimer timer;
    // Reset by a message of a frame not all handled yet.
    private bool inFrame;
    private bool disposed;

    public QuietTimer(StepTimers timers, Action quiet) : this(timers, RoundWindow, quiet) { }

    /// <summary>Runs <paramref name="quiet"/> once nothing was received for <paramref name="window"/>.</summary>
    public QuietTimer(StepTimers timers, TimeSpan window, Action quiet)
    {
        time = timers.Time;
        this.window = window;
        this.quiet = quiet;
        timer = timers.Start(Timeout.InfiniteTimeSpan, Check);
    }

    /// <summary>When the last was received.</summary>
    public long LastReceived { get; private set; }

    public void Reset(long receivedAt)
    {
        LastReceived = receivedAt;
        inFrame = true;
    }

    /// <summary>The frame that reset it is all in: the window counts from when that frame was received, and may be over.</summary>
    public void EndFrame()
    {
        if (!inFrame) return;
        inFrame = false;
        Check();
    }

    public void Check()
    {
        // A check posted before its owner disposed it still runs while the region does; one due amid a frame waits for EndFrame.
        if (disposed || inFrame) return;
        var remaining = window - time.GetElapsedTime(LastReceived);
        if (remaining > TimeSpan.Zero) timer.Change(remaining, Timeout.InfiniteTimeSpan);
        else quiet();
    }

    public void Dispose()
    {
        disposed = true;
        timer.Dispose();
    }
}
