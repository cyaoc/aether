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
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, null, time));
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, Round(30), time));
    }

    // 星愿之树 lit, the next batch may be another 星愿之树, which the page plays whole as a scene of its own.
    [Fact]
    public void A_lit_wishing_tree_is_followed_by_whatever_waits_another_wishing_tree_too()
    {
        var waiting = Rounds([60, 30, 60]);
        Assert.Equal([waiting[0]], GiftAnimation.Pick(waiting, Round(60), time));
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
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, Round(50), time));
    }

    [Fact]
    public void A_test_play_plays_alone_and_nothing_joins_it()
    {
        var test = Round(30, isTest: true);
        GiftAnimation.Round[] after = [Round(30), Round(60)];
        Assert.Equal([test], GiftAnimation.Pick([test, .. after], null, time));
        Assert.Empty(GiftAnimation.Pick(after, test, time));
        Assert.Equal([after[1]], GiftAnimation.Pick([after[0], test, after[1]], null, time));
    }

    private GiftAnimation.Round[] Rounds(int[] tiers) => [.. tiers.Select(tier => Round(tier))];

    private GiftAnimation.Round Round(int tier, bool isTest = false)
    {
        var scene = GiftTier.All.Single(each => each.Value == tier);
        return new(new(Ids.New(), 0, scene.Scene, isTest, PlaybackState.Queued), scene, "观众", time.GetTimestamp(), CancellationToken.None);
    }
}
