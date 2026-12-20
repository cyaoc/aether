using Microsoft.Extensions.Time.Testing;

namespace Aether.Core.Tests;

/// <summary>A room connection region's quiet timers (#436), without the region: each step runs as it is posted, or as the test runs
/// those it queued.</summary>
public sealed class QuietTimerTests
{
    private readonly FakeTimeProvider time = new();
    // Steps queued as a region queues them, for the frames made with steps.Enqueue.
    private readonly Queue<Action> steps = new();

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

    // 甲 gives at 0 ms and 乙 at 2900 in a frame handled until 3050 (#436): once it is all in, 甲's round ends first, and takes 80
    // ms to. 乙's round still ends at 5900, 3 s after its gift was received, not 80 ms later.
    [Fact]
    public void A_round_ends_three_seconds_after_its_last_gift_however_long_the_round_before_it_takes_to_end()
    {
        var frames = new Frames(new(time, step => step()));
        var start = time.GetTimestamp();
        List<(string Who, TimeSpan At)> ended = [];
        using var first = new QuietTimer(frames, () =>
        {
            ended.Add(("甲", time.GetElapsedTime(start)));
            time.Advance(TimeSpan.FromMilliseconds(80));
        });
        using var second = new QuietTimer(frames, () => ended.Add(("乙", time.GetElapsedTime(start))));
        GiveAmidAFrame(frames, first, second);
        frames.End();
        time.Advance(TimeSpan.FromMilliseconds(5900) - time.GetElapsedTime(start));
        Assert.Equal([("甲", TimeSpan.FromMilliseconds(3050)), ("乙", TimeSpan.FromMilliseconds(5900))], ended);
    }

    // As above, with steps queued as a region queues them, and 甲's round taking until 6050 ms to end, past 乙's due at 5900 (#436).
    // 乙's round ends then, in that same step, not by a check that queues behind the next frame and waits for it to be all in.
    [Fact]
    public void A_round_due_while_the_round_before_it_ends_ends_in_that_step_not_behind_the_next_frame()
    {
        var frames = new Frames(new(time, steps.Enqueue));
        List<string> ended = [];
        using var first = new QuietTimer(frames, () =>
        {
            ended.Add("甲");
            time.Advance(TimeSpan.FromMilliseconds(3000));
        });
        using var second = new QuietTimer(frames, () => ended.Add("乙"));
        GiveAmidAFrame(frames, first, second);
        frames.End();
        frames.Begin();
        RunSteps();
        Assert.Equal(["甲", "乙"], ended);
    }

    // 乙 gives at 2900 ms in a frame of its own, the round due at 5900, and its check comes late (#436): a frame handled from 5899
    // to 5902 ends before the check is posted. 乙's round, over by then, ends as that frame ends, not by its check queued behind the
    // next frame.
    [Fact]
    public void A_round_over_as_a_frame_ends_ends_then_though_its_check_has_not_come()
    {
        var frames = new Frames(new(time, steps.Enqueue));
        List<string> ended = [];
        using var round = new QuietTimer(frames, () => ended.Add("乙"));
        time.Advance(TimeSpan.FromMilliseconds(2900));
        Frame(frames, round);
        time.Advance(TimeSpan.FromMilliseconds(2999));
        frames.Begin();
        time.Advance(TimeSpan.FromMilliseconds(3));
        frames.End();
        frames.Begin();
        RunSteps();
        Assert.Equal(["乙"], ended);
    }

    // 甲 gives at 3100 ms and 乙 at 3101, each in a frame of its own (#436). A frame that brings neither a gift ends at 6100, when
    // 甲's round is over and takes 2 ms to end; 乙's, due at 6101, comes due meanwhile, and its check comes late. It ends in that
    // same step as well, not by its check queued behind the next frame.
    [Fact]
    public void A_round_of_an_earlier_frame_due_while_the_round_before_it_ends_ends_in_that_step_too()
    {
        var frames = new Frames(new(time, steps.Enqueue));
        List<string> ended = [];
        using var first = new QuietTimer(frames, () =>
        {
            ended.Add("甲");
            time.Advance(TimeSpan.FromMilliseconds(2));
        });
        using var second = new QuietTimer(frames, () => ended.Add("乙"));
        time.Advance(TimeSpan.FromMilliseconds(3100));
        Frame(frames, first);
        time.Advance(TimeSpan.FromMilliseconds(1));
        Frame(frames, second);
        time.Advance(TimeSpan.FromMilliseconds(2998));
        frames.Begin();
        time.Advance(TimeSpan.FromMilliseconds(1));
        frames.End();
        frames.Begin();
        RunSteps();
        Assert.Equal(["甲", "乙"], ended);
    }

    // A viewer gives at 0, 2900 and 5800 ms (#436). The check of the first deadline is posted at 3000 and run only at 5900, as a
    // room connection behind on its steps runs it, with the frame of the third gift, received at 5800, waiting behind it. The
    // round was not over when that check was posted, and what came since may wait behind it: it ends nothing. The round ends
    // once, 3 s after the third gift, not at 5900 without it.
    [Fact]
    public void A_check_run_late_ends_no_round_whose_next_gift_waits_behind_it()
    {
        var frames = new Frames(new(time, steps.Enqueue));
        var start = time.GetTimestamp();
        List<TimeSpan> ended = [];
        using var round = new QuietTimer(frames, () => ended.Add(time.GetElapsedTime(start)));
        Frame(frames, round);
        time.Advance(TimeSpan.FromMilliseconds(2900));
        frames.Begin();
        round.Reset(time.GetTimestamp());
        time.Advance(TimeSpan.FromMilliseconds(100));
        frames.End();
        time.Advance(TimeSpan.FromMilliseconds(2800));
        var third = time.GetTimestamp();
        time.Advance(TimeSpan.FromMilliseconds(100));
        // The check posted at 3000, then the frame received at 5800, then the checks posted since.
        steps.Dequeue()();
        frames.Begin();
        round.Reset(third);
        frames.End();
        RunSteps();
        Assert.Empty(ended);
        time.Advance(TimeSpan.FromMilliseconds(2900));
        RunSteps();
        Assert.Equal([TimeSpan.FromMilliseconds(8800)], ended);
    }

    /// <summary>甲 gives at 0 ms; 乙 at 2900 in a frame handled until 3050, amid which 甲's check, due at 3000, comes.</summary>
    private void GiveAmidAFrame(Frames frames, QuietTimer first, QuietTimer second)
    {
        Frame(frames, first);
        time.Advance(TimeSpan.FromMilliseconds(2900));
        frames.Begin();
        second.Reset(time.GetTimestamp());
        time.Advance(TimeSpan.FromMilliseconds(150));
        RunSteps();
    }

    private void RunSteps()
    {
        while (steps.TryDequeue(out var step)) step();
    }

    /// <summary>A frame received now, which resets <paramref name="reset"/>.</summary>
    private void Frame(Frames frames, params QuietTimer[] reset)
    {
        frames.Begin();
        foreach (var timer in reset) timer.Reset(time.GetTimestamp());
        frames.End();
    }
}
