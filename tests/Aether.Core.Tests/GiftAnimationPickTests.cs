namespace Aether.Core.Tests;

/// <summary>How the 送礼动画 region picks the next 一批 from the rounds still worth playing, in the order they ended (#450).</summary>
public sealed class GiftAnimationPickTests
{
    [Theory]
    [InlineData(new[] { 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
    [InlineData(new[] { 50, 50, 50, 50 }, new[] { 0, 1, 2 })]
    [InlineData(new[] { 60, 60 }, new[] { 0 })]
    [InlineData(new[] { 40, 30, 40, 50, 40 }, new[] { 0, 2, 4 })]
    [InlineData(new int[0], new int[0])]
    public void A_run_opens_with_the_scene_of_the_round_that_ended_first_up_to_its_limit(int[] tiers, int[] picked)
    {
        var waiting = Rounds(tiers);
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, null));
    }

    [Theory]
    [InlineData(30, new[] { 40, 30, 50, 30 }, new[] { 1, 3 })]
    [InlineData(50, new[] { 50, 50, 50, 50 }, new[] { 0, 1, 2 })]
    [InlineData(40, new[] { 30, 50 }, new int[0])]
    [InlineData(60, new[] { 60, 60 }, new int[0])]
    public void A_lit_batch_turns_to_the_waiting_rounds_of_its_scene_and_a_wishing_tree_never_turns(int lit, int[] tiers, int[] picked)
    {
        var waiting = Rounds(tiers);
        Assert.Equal(picked.Select(i => waiting[i]), GiftAnimation.Pick(waiting, Round(lit)));
    }

    [Fact]
    public void A_test_play_plays_alone_and_nothing_joins_it()
    {
        var test = Round(30, isTest: true);
        GiftAnimation.Round[] after = [Round(30), Round(30)];
        Assert.Equal([test], GiftAnimation.Pick([test, .. after], null));
        Assert.Empty(GiftAnimation.Pick(after, test));
        Assert.Equal(after, GiftAnimation.Pick([after[0], test, after[1]], null));
    }

    private static GiftAnimation.Round[] Rounds(int[] tiers) => [.. tiers.Select(tier => Round(tier))];

    private static GiftAnimation.Round Round(int tier, bool isTest = false)
    {
        var scene = GiftTier.All.Single(each => each.Value == tier);
        return new(new(Ids.New(), 0, scene.Scene, isTest, PlaybackState.Queued), scene, "观众", 0, CancellationToken.None);
    }
}
