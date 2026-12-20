using System.Text.Json;
using System.Threading.Channels;
using Aether.Core.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Aether.Core.Tests;

/// <summary>How the 送礼动画 region picks the next 一批 from the rounds still worth playing, in the order they ended (#450, #451):
/// the highest 送礼档 first, unless the earliest round has waited 15 s, whether a run opens or a batch has just been lit.</summary>
public sealed class GiftAnimationPickTests
{
    private readonly FakeTimeProvider time = new();

    [Theory]
    [InlineData(new[] { 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
    [InlineData(new[] { 50, 50, 50, 50 }, new[] { 0, 1, 2 })]
    [InlineData(new[] { 60, 60 }, new[] { 0 })]
    [InlineData(new[] { 40, 30, 40, 50, 40, 50 }, new[] { 3, 5 })]
    [InlineData(new[] { 30, 40, 30, 40 }, new[] { 1, 3 })]
    [InlineData(new int[0], new int[0])]
    public void A_batch_takes_the_highest_scene_waiting_up_to_its_limit_in_the_order_the_rounds_ended(int[] tiers, int[] picked)
    {
        var waiting = Rounds(tiers);
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, time, time.GetTimestamp()));
    }

    // 星愿之树 lit, the next batch may be another 星愿之树, which the page plays whole as a scene of its own.
    [Fact]
    public void A_lit_wishing_tree_is_followed_by_whatever_waits_another_wishing_tree_too()
    {
        var waiting = Rounds([60, 30, 60]);
        Assert.Equal([waiting[0]], GiftAnimation.Pick(waiting, time, time.GetTimestamp()));
    }

    // 15 s is a priority, not a promise: a round only goes first once it has waited that long behind a higher 送礼档.
    [Theory]
    [InlineData(14999, new[] { 1 })]
    [InlineData(15000, new[] { 0, 2 })]
    public void The_earliest_round_goes_first_with_its_scene_once_it_has_waited_15_seconds(int milliseconds, int[] picked)
    {
        var waiting = Rounds([30]);
        time.Advance(TimeSpan.FromMilliseconds(1));
        waiting = [.. waiting, .. Rounds([60, 30])];
        time.Advance(TimeSpan.FromMilliseconds(milliseconds - 1));
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, time, time.GetTimestamp()));
    }

    // One pick is one moment (#436): two rounds ended together, exactly their 30 seconds ago, are both still picked when the
    // clock is a millisecond on at every reading, not the first alone for the second having been read later.
    [Fact]
    public async Task A_batch_is_picked_at_one_moment_though_the_clock_moves_at_every_reading()
    {
        await using var h = new WatchHarness();
        Settings.Save(h.DataDirectory, new Dictionary<string, string> { ["gift_animation.enabled"] = "true" });
        var clock = new FakeTimeProvider();
        var page = Channel.CreateUnbounded<GiftAnimationPush>();
        var region = new GiftAnimation(new StepTimers(clock, step => step()), NullLogger.Instance, page.Writer);
        region.Apply(Settings.Load(h.DataDirectory));
        region.SetPage(new WebServiceStatus(true, 1, 0, 0, 0) { GiftAnimationConnections = 1 }, 0);
        // The rounds wait behind a test play, which plays alone.
        region.TestPlay(GiftTier.All[0], "试播");
        var test = Told().GetProperty("run").GetString()!;
        region.Enqueue([Ended(10001, "先送"), Ended(10002, "后送")], CancellationToken.None);
        region.Lit(test, 1);
        Told();
        clock.Advance(TimeSpan.FromSeconds(30));
        clock.AutoAdvanceAmount = TimeSpan.FromMilliseconds(1);
        region.Ended(test);
        Assert.Equal(["先送", "后送"], Told().GetProperty("names").EnumerateArray().Select(name => name.GetString()));

        GiftRoundEnded Ended(long uid, string name) => new(6, uid, name, 10000, clock.GetUtcNow(), clock.GetTimestamp());
        JsonElement Told() => page.Reader.TryRead(out var told) ? JsonSerializer.SerializeToElement(told.Message.Data, WebServer.Json) : throw new InvalidOperationException();
    }

    private GiftAnimation.Round[] Rounds(int[] tiers) => [.. tiers.Select(Round)];

    private GiftAnimation.Round Round(int tier)
    {
        var scene = GiftTier.All.Single(each => each.Value == tier);
        return new(new(Ids.New(), 0, scene.Scene, false, PlaybackState.Queued), scene, "观众", time.GetTimestamp(), CancellationToken.None);
    }
}
