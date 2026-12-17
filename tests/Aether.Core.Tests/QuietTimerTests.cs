using Microsoft.Extensions.Time.Testing;

namespace Aether.Core.Tests;

/// <summary>A room connection region's quiet timers (#436), without the region: each step runs as it is posted.</summary>
public sealed class QuietTimerTests
{
    private readonly FakeTimeProvider time = new();

    // The PK's 10 minutes end it once, though a round ends after them and the frames go on, and a timer never reset, as the PK's
    // is until a PK message comes, never ends.
    [Fact]
    public void A_quiet_timer_ends_once_a_reset_and_not_before_one()
    {
        var frames = new Frames(new(time, step => step()));
        List<string> ended = [];
        using var never = new QuietTimer(frames, TimeSpan.FromMinutes(10), () => ended.Add("never"));
        using var pk = new QuietTimer(frames, TimeSpan.FromMinutes(10), () => ended.Add("pk"));
        using var round = new QuietTimer(frames, () => ended.Add("round"));
        Frame(frames, pk);
        time.Advance(TimeSpan.FromMinutes(10));
        Frame(frames, round);
        time.Advance(TimeSpan.FromSeconds(3));
        Frame(frames);
        Assert.Equal(["pk", "round"], ended);
    }

    /// <summary>A frame received now, which resets <paramref name="reset"/>.</summary>
    private void Frame(Frames frames, params QuietTimer[] reset)
    {
        frames.Begin();
        foreach (var timer in reset) timer.Reset(time.GetTimestamp());
        frames.End();
    }
}
