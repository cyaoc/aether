using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Aether.Core.Tests.Support;

namespace Aether.Core.Tests;

/// <summary>一轮送礼 replayed from room messages on a fake clock, played on a fake 送礼动画页 (#449, #450).</summary>
public sealed class GiftAnimationTests
{
    private static readonly (string, string) On = ("gift_animation.enabled", "true");

    [Fact]
    public async Task Rounds_use_the_settings_at_their_end_and_the_same_viewer_plays_twice()
    {
        await using var s = await Session.StartAsync();
        await s.PushAsync(Gift("t1", 10000));
        await s.H.ApplySettingsAsync(On, ("gift_animation.tier_30_spend", "50"));
        await s.EndRoundAsync();
        var first = await s.Page.NextAsync();
        await s.PushAsync(Gift("t2", 10000));
        await s.EndRoundAsync();
        await s.Page.AssertNoBatchAsync();
        await s.Page.LitAsync(first);
        var second = await s.Page.NextAsync();
        Assert.Equal((first.Run, 2, 30, "测试观众"), (second.Run, second.Batch, second.Tier, Assert.Single(second.Names)));
        await s.Page.PlayOutAsync(second);
        await s.Results.WaitAsync(update => update.State == PlaybackState.Completed, 2);
        await s.H.ApplySettingsAsync(("gift_animation.enabled", "false"));
        await s.PushAsync(Gift("t3", 10000));
        await s.EndRoundAsync();
        await s.Page.AssertNoBatchAsync();
    }

    [Fact]
    public async Task Gifts_less_than_three_seconds_apart_play_as_one_round()
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Gift("t1", 5000));
        s.H.Time.Advance(TimeSpan.FromSeconds(2));
        await s.PushAsync(Gift("t2", 5000));
        s.H.Time.Advance(TimeSpan.FromMilliseconds(2999));
        await s.PushAsync();
        await s.Page.AssertNoBatchAsync();
        s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(10000, Assert.IsType<GiftRoundEnded>(await s.H.NextAsync(s.Updates)).Spend);
        Assert.Equal(30, (await s.Page.NextAsync()).Tier);
    }

    [Theory]
    [InlineData(9999, null)]
    [InlineData(10000, 30)]
    [InlineData(50000, 40)]
    [InlineData(200001, 50)]
    [InlineData(1000000, 60)]
    public Task A_round_plays_the_highest_scene_its_spend_reaches_whatever_the_animation_list_says(long coins, int? tier) =>
        AssertSceneAsync([Gift("t1", coins)], tier);

    // 198000 金瓜子 is 1980 电池: past the default 500 of 蝶恋星月, short of the 2000 of 星海鲸梦.
    [Fact]
    public Task A_guard_purchase_plays_for_what_it_cost() => AssertSceneAsync([UserToastFixture.Message()], 40);

    // Another 20 电池 in the same round reach the 2000 of 星海鲸梦 that neither reaches alone.
    [Fact]
    public Task Different_gifts_in_one_round_add_up_to_a_higher_scene() => AssertSceneAsync([Gift("t1", 2000), UserToastFixture.Message()], 50);

    [Theory]
    [InlineData(10, 1)]
    [InlineData(1, 10)]
    public Task Ten_gifts_play_as_one_gift_of_ten(int pushes, int each) =>
        AssertSceneAsync([.. Enumerable.Range(0, pushes).Select(i => BlindGiftFixture.Ordinary(price: 1000, num: each, tid: $"t{i}"))], 30);

    // 50 电池 counted once stays short of the 100 of 花开为你.
    [Fact]
    public Task A_push_repeated_counts_once() => AssertSceneAsync([Gift("t1", 5000), Gift("t1", 5000)], null);

    [Fact]
    public async Task Viewers_of_the_same_name_play_one_each()
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(10001, "同名"), Viewer(20002, "同名"));
        await s.EndRoundAsync(2);
        var batch = await s.Page.NextAsync();
        Assert.Equal(["同名", "同名"], batch.Names);
        await s.Page.PlayOutAsync(batch);
        await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Completed });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.Completed });
    }

    // Nothing plays and nothing holds the page: the rounds end in one step of the room connection, which hands them to the 送礼动画
    // together, so the run they open picks its first batch from all of them, in the order they gave.
    [Fact]
    public async Task Ten_viewers_whose_rounds_end_at_the_same_moment_open_a_run_together()
    {
        await using var s = await Session.StartAsync(On);
        string[] names = [.. Enumerable.Range(1, 10).Select(i => $"观众{i}")];
        await s.PushAsync([.. names.Select((name, i) => Viewer(10001 + i, name))]);
        await s.EndRoundAsync(names.Length);
        Assert.Equal(names, (await s.Page.NextAsync()).Names);
    }

    // One frame carries 甲's two gifts of 50 电池 and 乙's of 100 (#436), and the room connection, behind, gets to the message
    // logged as heldAt only `late` ms after the frame was received: before any of it, or between 甲's two. The three seconds
    // count from when the frame was received, and no round ends until all of it is in: 甲's two gifts are one round of 100, which
    // ends with 乙's in one step, so both open the run; the 桌宠 is told each round's end once, after the frame's gifts.
    [Theory]
    [InlineData("a1", 0)]
    [InlineData("a1", 2999)]
    [InlineData("a1", 3000)]
    [InlineData("a1", 3100)]
    [InlineData("a2", 3000)]
    public async Task Gifts_of_one_frame_join_their_rounds_before_any_of_them_ends_however_late_the_frame_is_handled(string heldAt, int late)
    {
        await using var s = await Session.StartAsync(On, ("desktop_pet.enabled", "true"));
        using var pet = await DesktopPetEvents.OpenAsync(s.H);
        // A check that came due meanwhile, queued as it did, runs before the rest of the frame is handled.
        await s.H.PushHeldAsync($"\"{heldAt}\"", TimeSpan.FromMilliseconds(late),
            BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", price: 5000, tid: "a1"),
            BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", price: 5000, tid: "a2"),
            BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", price: 10000, tid: "b1"));
        var (ended, told, first) = await s.AfterLateFrameAsync(pet, 3);
        Assert.Multiple(
            () => Assert.Equal([(10001L, 10000L), (20002L, 10000L)], Spends(ended)),
            () => Assert.Equal(["甲", "乙"], first.Names),
            () => Assert.Equal([(10001L, false), (10001L, false), (20002L, false), (10001L, true), (20002L, true)], told));
    }

    // Two frames (#436): 甲 and 乙 give 50 电池 each in one at 0 s, and again in one received at 2.9 s, which the room connection,
    // behind, handles with a pause of `pause` ms between the two gifts; `swapped`, 乙 gives first in both. Both rounds' checks come
    // due at 3 s, amid that frame, before the gift of the one handled second, which was received in time: nothing quiet ends
    // until the frame is all in, so each gives one round of 100, which end together and open the run.
    [Theory]
    [InlineData(0, false)]
    [InlineData(99, false)]
    [InlineData(100, false)]
    [InlineData(200, false)]
    [InlineData(200, true)]
    public async Task A_frame_received_within_three_seconds_joins_its_gifts_to_their_rounds_however_late_they_are_handled(int pause, bool swapped)
    {
        await using var s = await Session.StartAsync(On, ("desktop_pet.enabled", "true"));
        using var pet = await DesktopPetEvents.OpenAsync(s.H);
        (long Uid, string Name)[] viewers = swapped ? [(20002, "乙"), (10001, "甲")] : [(10001, "甲"), (20002, "乙")];
        string[] Frame(int frame) => [.. viewers.Select(viewer => BlindGiftFixture.Ordinary(uid: viewer.Uid, nickname: viewer.Name, price: 5000, tid: $"{viewer.Uid}-{frame}"))];
        await s.H.Server.PushRoomMessagesAsync(Frame(1));
        await s.PushAsync();
        s.H.Time.Advance(TimeSpan.FromMilliseconds(2900));
        await s.H.PushHeldAsync($"\"{viewers[1].Uid}-2\"", TimeSpan.FromMilliseconds(pause), Frame(2));
        var (ended, told, first) = await s.AfterLateFrameAsync(pet, 4);
        Assert.Multiple(
            () => Assert.Equal(viewers.Select(viewer => (viewer.Uid, 10000L)), Spends(ended)),
            () => Assert.Equal(viewers.Select(viewer => viewer.Name), first.Names),
            () => Assert.Equal([.. viewers.Select(viewer => (viewer.Uid, false)), .. viewers.Select(viewer => (viewer.Uid, false)),
                .. viewers.Select(viewer => (viewer.Uid, true))], told));
    }

    // 甲 and 乙 give 100 电池 each at 0 s, and their checks, due at 3 s, are held up past 3.1 s, when a gift of 乙's is received.
    // Three seconds after the last of its round, it starts a new one: the old round ends first, as it would have had its check
    // run in time, and with 甲's, last given at the same moment, so the two open the run together.
    [Fact]
    public async Task A_gift_received_three_seconds_after_the_last_of_its_round_starts_a_new_one_though_the_old_ones_check_has_not_run()
    {
        await using var s = await Session.StartAsync(On, ("desktop_pet.enabled", "true"));
        using var pet = await DesktopPetEvents.OpenAsync(s.H);
        await s.H.Server.PushRoomMessagesAsync(Viewer(10001, "甲"), Viewer(20002, "乙"));
        await s.PushAsync();
        s.H.Time.HoldCallbacksFor = Timeout.InfiniteTimeSpan;
        s.H.Time.Advance(TimeSpan.FromMilliseconds(3100));
        var ended = await s.H.PushAndCollectAsync(s.Updates, BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", price: 5000, tid: "again"));
        s.H.Time.HoldCallbacksFor = null;
        s.H.Time.RunHeldCallbacks();
        // Read before the clock moves 5 s past what the 桌宠页 was told at 0 s: a write still on its way by then is dropped.
        var told = await pet.RoundsToldAsync(5);
        s.H.Time.Advance(TimeSpan.FromSeconds(3));
        ended.Add(await s.H.NextAsync(s.Updates));
        Assert.Equal([(10001L, 10000L), (20002L, 10000L), (20002L, 5000L)], Spends(ended));

        told.AddRange(await pet.RoundsToldAsync(1));
        var first = await s.Page.NextAsync();
        Assert.Multiple(
            () => Assert.Equal(["甲", "乙"], first.Names),
            () => Assert.Equal([(10001L, false), (20002L, false), (10001L, true), (20002L, true), (20002L, false), (20002L, true)], told));
    }

    // 甲 gives at 0 ms and 乙 at 1 (#436), and the check ending 甲's round, due at 3000 ms, comes only after 乙's, due at 3001, as
    // a room connection behind may post it; `amidFrame`, both come due while a frame received at 2999 ms is handled. Whichever
    // ends 乙's round ends 甲's first, as it was due first, and apart: 甲 alone opens the run. 甲's check, once it comes, ends nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rounds_end_in_the_order_they_were_due_however_late_the_check_of_the_earlier_comes(bool amidFrame)
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(10001, "甲"));
        s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
        await s.PushAsync(Viewer(20002, "乙"));
        s.H.Time.Advance(TimeSpan.FromMilliseconds(2998));
        // A round's timer is made unarmed: held, 甲's check waits to be posted, and 乙's, due a millisecond later, is not held.
        Task ComeDue()
        {
            s.H.Time.HoldCallbacksFor = Timeout.InfiniteTimeSpan;
            s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
            s.H.Time.HoldCallbacksFor = null;
            s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
            return Task.CompletedTask;
        }
        if (amidFrame) await s.H.PushHeldAsync("WATCHED_CHANGE", ComeDue, """{"cmd":"WATCHED_CHANGE","data":{"num":1}}""");
        else await ComeDue();
        var ended = await s.H.PushAndCollectAsync(s.Updates);
        s.H.Time.RunHeldCallbacks();
        ended.AddRange(await s.H.PushAndCollectAsync(s.Updates));

        var first = await s.Page.NextAsync();
        Assert.Multiple(
            () => Assert.Equal([(10001L, 10000L), (20002L, 10000L)], Spends(ended)),
            () => Assert.Equal(["甲"], first.Names));
    }

    // 乙 gives 100 电池 at 0 ms and 甲 at 1 (#436), their checks both held up past 3.5 s, when 甲 gives 50 more. 甲's round, over by
    // then, ends before the gift starts a new one, but after 乙's, due a millisecond earlier: 乙 alone opens the run.
    [Fact]
    public async Task A_gift_received_after_its_round_is_over_ends_it_after_the_rounds_due_before_it()
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(20002, "乙"));
        s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
        await s.PushAsync(Viewer(10001, "甲"));
        s.H.Time.HoldCallbacksFor = Timeout.InfiniteTimeSpan;
        s.H.Time.Advance(TimeSpan.FromMilliseconds(3499));
        var ended = await s.H.PushAndCollectAsync(s.Updates, BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", price: 5000, tid: "again"));
        s.H.Time.HoldCallbacksFor = null;
        s.H.Time.RunHeldCallbacks();
        ended.AddRange(await s.H.PushAndCollectAsync(s.Updates));
        var first = await s.Page.NextAsync();
        s.H.Time.Advance(TimeSpan.FromSeconds(3));
        ended.Add(await s.H.NextAsync(s.Updates));

        Assert.Multiple(
            () => Assert.Equal([(20002L, 10000L), (10001L, 10000L), (10001L, 5000L)], Spends(ended)),
            () => Assert.Equal(["乙"], first.Names));
    }

    private static IEnumerable<(long Uid, long Spend)> Spends(IEnumerable<WatchUpdate> ended) =>
        ended.Select(update => Assert.IsType<GiftRoundEnded>(update)).Select(round => (round.Uid, round.Spend));

    [Theory]
    [InlineData(13, 10000, "10,3")]
    [InlineData(4, 200000, "3,1")]
    [InlineData(2, 1000000, "1,1")]
    public async Task Rounds_of_one_scene_play_in_batches_up_to_its_limit(int viewers, int price, string runs)
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync([.. Enumerable.Range(1, viewers).Select(i => Viewer(10000 + i, $"观众{i}", price))]);
        await s.EndRoundAsync(viewers);
        foreach (var sizes in runs.Split('|').Select(run => run.Split(',').Select(int.Parse).ToArray()))
            Assert.Equal(sizes, (await s.Page.PlayBatchesAsync(await s.Page.NextAsync(), sizes.Length)).Select(each => each.Names.Length));
        await s.Page.AssertNoBatchAsync();
        await s.Results.WaitAsync(update => update is { IsTest: false, State: PlaybackState.Completed }, viewers);
        Assert.Equal(viewers, s.Results.Items.Where(update => update is { IsTest: false, State: PlaybackState.Completed }).DistinctBy(update => update.Uid).Count());
    }

    [Fact]
    public async Task Rounds_ending_while_a_batch_waits_to_be_lit_are_the_next_batch()
    {
        await using var s = await Session.StartAsync(On);
        var first = await s.EndTwoRoundsAsync(10000);
        await s.Page.LitAsync(first);
        var second = await s.Page.NextAsync();
        await s.PushAsync(Viewer(30003, "再送"));
        await s.EndRoundAsync();
        await s.Page.LitAsync(second);
        var third = await s.Page.NextAsync();
        await s.Page.PlayOutAsync(third);
        Assert.Equal([(first.Run, 2, "后送"), (first.Run, 3, "再送")],
            [(second.Run, second.Batch, Assert.Single(second.Names)), (third.Run, third.Batch, Assert.Single(third.Names))]);
    }

    // The 30 seconds count from the round's end, however long the batch in front of it takes.
    [Theory]
    [InlineData(30000, true)]
    [InlineData(30001, false)]
    public async Task A_round_joins_a_batch_only_within_30_seconds_of_its_end(int milliseconds, bool joins)
    {
        await using var s = await Session.StartAsync(On);
        var first = await s.EndTwoRoundsAsync(10000);
        s.H.Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await s.Page.LitAsync(first);
        if (joins) Assert.Equal("后送", Assert.Single((await s.Page.NextAsync()).Names));
        else
        {
            Assert.Equal(first.Run, await s.Page.NextLastAsync());
            await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Skipped, Reason: "排队超过 30 秒" });
        }
    }

    // 花开为你 ended first, yet 蝶恋星月 is lit first, and 花开为你 follows in the same run.
    [Fact]
    public async Task A_run_lights_the_highest_scene_first_and_the_next_scene_follows_in_it()
    {
        await using var s = await Session.StartAsync(On);
        var test = await s.TestPlayAsync(GiftTier.All[0]);
        await s.PushAsync(Viewer(20002, "玫瑰"), Viewer(30003, "又一朵"));
        await s.EndRoundAsync(2);
        await s.PushAsync(Viewer(10001, "月光", 50000));
        await s.EndRoundAsync();
        await s.PushAsync(Viewer(40004, "又一束", 50000));
        await s.EndRoundAsync();
        await s.Page.PlayOutAsync(test);
        var first = await s.Page.NextAsync();
        Assert.Equal((40, "月光,又一束"), (first.Tier, string.Join(',', first.Names)));
        var batches = await s.Page.PlayBatchesAsync(first, 2);
        Assert.Equal((30, "玫瑰,又一朵"), (batches[1].Tier, string.Join(',', batches[1].Names)));
    }

    // 15 s is a priority, not a promise: the 30 seconds still skip a round the page never got to.
    [Theory]
    [InlineData(14999, "大哥二")]
    [InlineData(15000, "小妹")]
    [InlineData(30001, "大哥二")]
    public async Task A_round_behind_big_gifts_that_keep_coming_goes_next_once_it_has_waited_15_seconds(int waited, string next)
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(10001, "小妹"), Viewer(20002, "大哥一", 1000000));
        await s.EndRoundAsync(2);
        var first = await s.Page.NextAsync();
        Assert.Equal("大哥一", Assert.Single(first.Names));
        await s.PushAsync(Viewer(30003, "大哥二", 1000000));
        await s.EndRoundAsync();
        await s.H.AdvanceAsync(s.Updates, TimeSpan.FromMilliseconds(waited - 3000));
        await s.Page.LitAsync(first);
        Assert.Equal(next, Assert.Single((await s.Page.NextAsync()).Names));
        if (waited > 30000) await s.Results.WaitAsync(update => update is { Uid: 10001, State: PlaybackState.Skipped, Reason: "排队超过 30 秒" });
    }

    // #436's 混送基准场景 at the default thresholds, the page lighting each batch at the design package's moments (its check.mjs):
    // 栗子's ten gifts are one round, 南风's fifty one gift, 云海's two gifts one round of 星海鲸梦, and 月落星河 ends after the first
    // batch is lit, so 星海鲸梦 comes first; by the fourth batch 星眠 has waited 15 s, and 花开为你 goes before 蝶恋星月.
    [Fact]
    public async Task The_mixed_replay_lights_its_batches_by_scene_and_wait_and_every_round_once()
    {
        await using var s = await Session.StartAsync(On);
        var batches = await ReplayMixedGiftsAsync(s);
        Assert.Equal([(30, 10), (50, 3), (60, 1), (30, 3), (40, 6)], batches.Select(each => (each.Tier, each.Names.Length)));
        Assert.Equal(["潮汐,远山,云海", "月落星河", "星眠,清霜,栗子", "南风,初雪,晚霞,青禾,听雨,夏夜"], batches.Skip(1).Select(each => string.Join(',', each.Names)));
        Assert.All(batches, each => Assert.Equal(batches[0].Run, each.Run));
        await s.Results.WaitAsync(update => update is { IsTest: false, State: PlaybackState.Completed }, 23);
        var results = s.Results.Items.Where(update => update is { IsTest: false, State: not (PlaybackState.Queued or PlaybackState.Playing) }).ToArray();
        Assert.Equal(23, results.DistinctBy(update => update.Uid).Count());
        Assert.Equal(23, results.Length);
        Assert.Equal(23, batches.SelectMany(each => each.Names).Distinct().Count());
    }

    // The lit batch has played and the batch on the page gets what ended the run; a round not picked yet opens the next run.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_run_given_up_midway_keeps_the_batches_lit_and_the_rest_play_next(bool failed)
    {
        await using var s = await Session.StartAsync(On);
        var first = await s.EndTwoRoundsAsync(10000);
        await s.Page.LitAsync(first);
        var second = await s.Page.NextAsync();
        Assert.Equal((first.Run, 2), (second.Run, second.Batch));
        // The 2 minutes start once the region has told the batch, which must be before the clock moves.
        await s.H.Client.IdleAsync();
        // Late enough to be within its 30 seconds when the batch in front of it waits out its 2 minutes.
        if (!failed) await s.H.AdvanceAsync(s.Updates, TimeSpan.FromSeconds(100));
        await s.PushAsync(Viewer(30003, "下一场", 50000));
        await s.EndRoundAsync();
        if (failed) await s.Page.ReportAsync(new { @event = "failed", run = first.Run, reason = "模拟绘制失败" });
        else await s.H.AdvanceAsync(s.Updates, TimeSpan.FromSeconds(17));
        Assert.Equal(first.Run, await s.Page.NextStopAsync());
        var next = await s.Page.NextAsync();
        Assert.Equal((40, "下一场"), (next.Tier, Assert.Single(next.Names)));
        // The results come by a way of their own: all that came before the next run's are in once it plays.
        await s.Results.WaitAsync(update => update is { Uid: 30003, State: PlaybackState.Playing });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.Completed });
        var given = s.Results.Items.Last(update => update.Uid == 20002);
        Assert.Equal(failed ? (PlaybackState.Failed, "模拟绘制失败") : (PlaybackState.NoReport, "等了 2 分钟"), (given.State, given.Reason));
    }

    // Pages all gone midway: the lit batch has played and the batch on the page got no answer; the round not picked yet finds no
    // page at the next pick, or has waited out its 30 seconds while the heartbeats found the page gone.
    [Fact]
    public async Task A_run_whose_pages_all_go_midway_keeps_the_batch_lit()
    {
        await using var s = await Session.StartAsync(On);
        var first = await s.EndTwoRoundsAsync(10000);
        await s.Page.LitAsync(first);
        await s.Page.NextAsync();
        await s.PushAsync(Viewer(30003, "下一场", 50000));
        await s.EndRoundAsync();
        s.Page.Close();
        await DesktopPetEvents.BeatUntilAsync(s.H, () => s.Results.Items.Any(update => update.State == PlaybackState.NoReport));
        await s.Results.WaitAsync(update => update is { Uid: 30003, State: PlaybackState.Skipped });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.Completed });
        Assert.Single(s.Results.Items, update => update is { Uid: 20002, State: PlaybackState.NoReport, Reason: "推流软件已全部断开" });
    }

    [Theory]
    [InlineData(30000, true)]
    [InlineData(30001, false)]
    public async Task A_round_waits_at_most_30_seconds_from_its_end(int milliseconds, bool plays)
    {
        await using var s = await Session.StartAsync(On);
        var test = await s.TestPlayAsync(GiftTier.All[3]);
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        s.H.Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await s.Page.PlayOutAsync(test);
        if (plays) Assert.Equal(30, (await s.Page.NextAsync()).Tier);
        else
        {
            await s.Results.WaitAsync(update => update is { Uid: 10001, State: PlaybackState.Skipped, Reason: "排队超过 30 秒" });
            await s.Page.AssertNoBatchAsync();
        }
    }

    [Fact]
    public async Task A_round_from_an_ended_room_connection_is_dropped_at_its_turn()
    {
        await using var s = await Session.StartAsync(On);
        var test = await s.TestPlayAsync(GiftTier.All[0]);
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        await s.Updates.DisposeAsync();
        await s.H.Client.IdleAsync();
        await s.Page.PlayOutAsync(test);
        await s.Results.WaitAsync(update => update is { Uid: 10001, State: PlaybackState.Skipped, Reason: "直播间连接结束" });
        await s.Page.AssertNoBatchAsync();
    }

    [Fact]
    public async Task A_test_play_ignores_the_switch_stops_midway_and_rounds_ending_meanwhile_wait_for_it()
    {
        await using var s = await Session.StartAsync(("gift_animation.volume", "37"));
        var test = await s.TestPlayAsync(GiftTier.All[1]);
        Assert.Equal((40, "试播昵称", 37), (test.Tier, Assert.Single(test.Names), test.Volume));
        await s.H.ApplySettingsAsync(On);
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        await s.Page.AssertNoBatchAsync();
        await s.H.Client.GiftAnimation.StopTestPlayAsync(s.Results.Items.First(update => update.IsTest).Id);
        Assert.Equal(test.Run, await s.Page.NextStopAsync());
        Assert.Equal(30, (await s.Page.NextAsync()).Tier);
        await s.Results.WaitAsync(update => update is { IsTest: true, State: PlaybackState.Stopped, ContentSummary: "蝶恋星月", TriggerReason: "试播昵称" });
    }

    // 试播 clicked before the GUI had heard of the run (#436): Core plays no test play behind what plays or waits, another test
    // play's included, and says so.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_test_play_asked_for_while_a_run_plays_is_not_played(bool test)
    {
        await using var s = await Session.StartAsync(On);
        var playing = test ? await s.TestPlayAsync(GiftTier.All[0]) : await s.EndTwoRoundsAsync();
        await s.H.Client.GiftAnimation.TestPlayAsync(GiftTier.All[1], "又点一次");
        await s.Results.WaitAsync(update => update is { TriggerReason: "又点一次", State: PlaybackState.Skipped, Reason: "有送礼动画在播或在排队" });
        await s.Page.PlayBatchesAsync(playing, test ? 1 : 2);
        await s.Page.AssertNoBatchAsync();
        Assert.DoesNotContain(s.Results.Items, update => update is { TriggerReason: "又点一次", State: not PlaybackState.Skipped });
    }

    // Rounds that end in one step ended at one moment (#436), however long each took to end: on a clock a millisecond on at
    // every reading, the 30 seconds of both count from the same.
    [Fact]
    public async Task Rounds_ending_together_ended_at_the_same_moment_though_the_clock_moves_at_every_reading()
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(10001, "先送"), Viewer(20002, "同送"));
        s.H.Time.AutoAdvanceAmount = TimeSpan.FromMilliseconds(1);
        s.H.Time.Advance(TimeSpan.FromSeconds(3));
        var first = Assert.IsType<GiftRoundEnded>(await s.H.NextAsync(s.Updates));
        var second = Assert.IsType<GiftRoundEnded>(await s.H.NextAsync(s.Updates));
        s.H.Time.AutoAdvanceAmount = TimeSpan.Zero;
        Assert.Equal((first.EndedAt, first.EndedTimestamp), (second.EndedAt, second.EndedTimestamp));
    }

    // The streaming software reloads the page as a run plays (#436): the new page is there before the old one is found gone, and
    // leaves alone the run it never saw begin. Once the old page is found gone, nothing more can come of that run: it is given
    // up then, not after its 2 minutes, and the next plays on the new page. Not while another page that was sent the run's first
    // batch is still there, which plays it out.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_run_is_given_up_once_the_pages_that_saw_it_begin_are_all_gone_though_one_that_came_later_stays(bool another)
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.ApplySettingsAsync(On);
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        using var old = await GiftPage.ConnectAsync(h);
        using var other = another ? await GiftPage.ConnectAsync(h) : null;
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "刷新前");
        var first = await old.NextAsync();
        using var reloaded = await GiftPage.ConnectAsync(h);
        old.Close();
        if (other is not null)
        {
            await DesktopPetEvents.BeatUntilAsync(h, () => h.Client.WebService.Status.GiftAnimationConnections == 2);
            await h.Client.IdleAsync();
            Assert.DoesNotContain(results.Items, update => update.State == PlaybackState.NoReport);
            await other.PlayOutAsync(first);
            await results.WaitAsync(update => update.State == PlaybackState.Completed);
            return;
        }
        await DesktopPetEvents.BeatUntilAsync(h, () => results.Items.Any(update => update.State == PlaybackState.NoReport));
        Assert.Equal("播这一场的推流软件已断开", results.Items.Single(update => update.State == PlaybackState.NoReport).Reason);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[1], "刷新后");
        Assert.Equal("刷新后", Assert.Single((await reloaded.NextAsync()).Names));
    }

    // Every streaming software leaves the 送礼动画页 and another comes while the 送礼动画 region has yet to get to a run it was
    // asked for before (#436): what it then pushes for that run is for those that left, and reaches none that came after, which
    // is only told to stop it as the region hears the others have gone.
    [Fact]
    public async Task A_run_begun_for_pages_all_gone_by_then_reaches_no_page_that_came_after()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.ApplySettingsAsync(On);
        using var gone = await GiftPage.ConnectAsync(h);
        // The region stops where it logs the test play queued, before it opens the run.
        var held = h.Logger.Hold = new("旧的一场");
        Task asked;
        GiftPage page;
        try
        {
            asked = h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "旧的一场");
            await held.Reached.Task.WaitAsync(TimeSpan.FromSeconds(5), h.Stop.Token);
            await h.Client.WebService.StopAsync();
            await h.ApplySettingsAsync(On);
            page = await GiftPage.ConnectAsync(h);
        }
        finally { held.Release.SetResult(); }
        using var _ = page;
        await asked;
        await page.NextStopAsync();
        await page.AssertNoBatchAsync();
    }

    // Rounds play by the switch and thresholds as they end (#436), not by those a shell saves on hearing of the first of them:
    // the rounds ending together are with the 送礼动画 before anyone hears of an end. With 300 of them, telling of them all
    // takes the room connection long enough for the switch to be off before the last is told.
    [Fact]
    public async Task Rounds_ended_together_play_by_the_settings_at_their_end_though_new_ones_are_applied_as_the_first_is_told()
    {
        await using var s = await Session.StartAsync(On);
        Settings.Save(s.H.DataDirectory, new Dictionary<string, string> { ["gift_animation.enabled"] = "false" });
        var off = Settings.Load(s.H.DataDirectory);
        await s.PushAsync([.. Enumerable.Range(1, 300).Select(viewer => Viewer(10000 + viewer, "观众" + viewer))]);
        // Waiting already as the rounds end.
        var told = Task.Run(async () =>
        {
            Assert.IsType<GiftRoundEnded>(await s.H.NextAsync(s.Updates));
            await s.H.Client.WebService.ApplySettingsAsync(off);
        }, TestContext.Current.CancellationToken);
        s.H.Time.Advance(TimeSpan.FromSeconds(3));
        await told;
        Assert.Equal(10, (await s.Page.NextAsync()).Names.Length);
    }

    // A shell test-plays the moment it is told the 送礼动画页 has connected (#436): the 送礼动画 region has been told by then, as
    // the web service tells it before those who follow its status. With 300 more of them waiting to be told after the first,
    // telling them all takes the web service long enough for the first to have asked meanwhile.
    [Fact]
    public async Task A_test_play_asked_for_the_moment_the_page_is_said_to_have_connected_plays()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.ApplySettingsAsync(On);
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var updates = h.Client.WebService.GetUpdatesAsync(h.Stop.Token).GetAsyncEnumerator(h.Stop.Token);
        Assert.True(await updates.MoveNextAsync());
        var following = 0;
        for (var other = 0; other < 300; other++)
            _ = Task.Run(async () =>
            {
                try { await foreach (var _ in h.Client.WebService.GetUpdatesAsync(h.Stop.Token)) Interlocked.Increment(ref following); }
                catch (OperationCanceledException) { }
            }, TestContext.Current.CancellationToken);
        await Eventually.TrueAsync(() => Volatile.Read(ref following) >= 300);
        // Waiting already as the page connects.
        var told = Task.Run(async () =>
        {
            while (updates.Current is not WebServiceStatus { GiftAnimationConnections: 1 }) Assert.True(await updates.MoveNextAsync());
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "试播昵称");
        }, TestContext.Current.CancellationToken);
        // (opened bare: the batch may reach the page ahead of the first line a page is sent)
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false });
        using var page = await http.GetAsync(h.Client.WebService.Status.GiftAnimationAddress + "/events", HttpCompletionOption.ResponseHeadersRead,
            TestContext.Current.CancellationToken);
        await told;
        await results.WaitAsync(update => update.State is PlaybackState.Playing or PlaybackState.Skipped);
        Assert.DoesNotContain(results.Items, update => update.State == PlaybackState.Skipped);
    }

    // The service started and 试播 asked for before any settings were applied (#436): nothing plays by none, then or among the
    // rounds that end once the settings are in.
    [Fact]
    public async Task A_test_play_asked_for_before_any_settings_were_applied_is_not_played()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.Client.WebService.StartAsync(WelcomeAnimationTests.FreePort());
        using var page = await GiftPage.ConnectAsync(h);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "试播昵称");
        await h.ApplySettingsAsync(On);
        h.Client.GiftAnimation.Enqueue([new(6, 10001, "测试观众", 10000, h.Time.GetUtcNow(), h.Time.GetTimestamp())], CancellationToken.None);
        Assert.Equal("测试观众", Assert.Single((await page.NextAsync()).Names));
    }

    // The batch lit last plays on through the run's exit until the page says it ended; a test play's 停止 cuts the exit short and
    // leaves it played, and the round ended meanwhile plays next.
    [Fact]
    public async Task A_run_plays_until_the_page_says_it_ended_and_stopping_its_exit_keeps_what_was_lit()
    {
        await using var s = await Session.StartAsync(On);
        var test = await s.TestPlayAsync(GiftTier.All[0]);
        await s.Page.LitAsync(test);
        Assert.Equal(test.Run, await s.Page.NextLastAsync());
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        await s.Results.WaitAsync(update => update is { IsTest: false, State: PlaybackState.Queued });
        Assert.DoesNotContain(s.Results.Items, update => update is { IsTest: true, State: not (PlaybackState.Queued or PlaybackState.Playing) });
        await s.Page.AssertNoBatchAsync();
        await s.H.Client.GiftAnimation.StopTestPlayAsync(s.Results.Items.First(update => update.IsTest).Id);
        Assert.Equal(test.Run, await s.Page.NextStopAsync());
        Assert.Equal(30, (await s.Page.NextAsync()).Tier);
        await s.Results.WaitAsync(update => update is { IsTest: true, State: PlaybackState.Completed });
    }

    // A run plays at the volume, frame rate and wording it began with; the 进场动画's volume is not the 送礼动画's.
    [Fact]
    public async Task A_run_takes_the_volume_frame_rate_and_wording_saved_before_it_and_newer_ones_wait_for_the_next()
    {
        await using var s = await Session.StartAsync(On, ("entry_animation.volume", "90"));
        var test = await s.TestPlayAsync(GiftTier.All[0]);
        Assert.Equal((80, 30, "谢谢你的礼物", "谢谢你们的礼物", "愿世间所有的美好，都向你奔赴"),
            (test.Volume, test.Fps, test.ThanksSingle, test.ThanksJoint, test.Blessing));
        await s.H.ApplySettingsAsync(("gift_animation.volume", "25"), ("gift_animation.fps", "60"), ("gift_animation.thanks_single", "感谢老板"),
            ("gift_animation.thanks_joint", "感谢各位老板"), ("gift_animation.blessing_60", "新年快乐"));
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        await s.Page.AssertNoBatchAsync();
        await s.Page.PlayOutAsync(test);
        var next = await s.Page.NextAsync();
        Assert.Equal((25, 60, "感谢老板", "感谢各位老板", "新年快乐"), (next.Volume, next.Fps, next.ThanksSingle, next.ThanksJoint, next.Blessing));
    }

    [Fact]
    public async Task A_round_queued_before_the_switch_is_turned_off_still_plays()
    {
        await using var s = await Session.StartAsync(On);
        var test = await s.TestPlayAsync(GiftTier.All[0]);
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        await s.H.ApplySettingsAsync(("gift_animation.enabled", "false"));
        await s.Page.PlayOutAsync(test);
        Assert.Equal(30, (await s.Page.NextAsync()).Tier);
    }

    [Fact]
    public async Task Nothing_plays_while_no_streaming_software_has_the_page_open()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync();
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "试播昵称");
        await results.WaitAsync(update => update is { State: PlaybackState.Skipped, Reason: "没有推流软件连着" });
    }

    [Fact]
    public async Task A_failed_round_reports_why_and_the_next_one_plays()
    {
        await using var s = await Session.StartAsync(On);
        var first = await s.EndTwoRoundsAsync();
        await s.Page.ReportAsync(new { @event = "failed", run = first.Run, reason = "模拟绘制失败" });
        Assert.Equal(first.Run, await s.Page.NextStopAsync());
        var next = await s.Page.NextAsync();
        Assert.Equal("后送", Assert.Single(next.Names));
        await s.Page.PlayOutAsync(next);
        await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Completed });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.Failed, Reason: "模拟绘制失败" });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_minutes_without_an_answer_give_the_run_up_and_the_next_one_plays(bool lit)
    {
        await using var s = await Session.StartAsync(On);
        await s.PushAsync(Viewer(10001, "先送"));
        await s.EndRoundAsync();
        var first = await s.Page.NextAsync();
        if (lit)
        {
            await s.Page.LitAsync(first);
            // Read before the clock moves: a write to the page still on its way has 5 seconds of that clock.
            Assert.Equal(first.Run, await s.Page.NextLastAsync());
        }
        // The 2 minutes start when the region takes the batch or the report, which must be before the clock moves.
        await s.H.Client.IdleAsync();
        // The next round ends late enough to be within its 30 seconds when the first gives up.
        await s.H.AdvanceAsync(s.Updates, TimeSpan.FromSeconds(100));
        await s.PushAsync(Viewer(20002, "后送"));
        await s.EndRoundAsync();
        await s.H.AdvanceAsync(s.Updates, TimeSpan.FromSeconds(17) - TimeSpan.FromMilliseconds(1));
        await s.Page.AssertNoBatchAsync();
        s.H.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(first.Run, await s.Page.NextStopAsync());
        Assert.Equal("后送", Assert.Single((await s.Page.NextAsync()).Names));
        await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Playing });
        var result = Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: not (PlaybackState.Queued or PlaybackState.Playing) });
        Assert.Equal(lit ? (PlaybackState.Completed, null) : (PlaybackState.NoReport, "等了 2 分钟"), (result.State, result.Reason));
    }

    [Fact]
    public async Task Pages_all_gone_leave_the_round_unreported_and_a_page_back_plays_the_next()
    {
        await using var s = await Session.StartAsync(On);
        await s.EndTwoRoundsAsync();
        s.Page.Close();
        await DesktopPetEvents.BeatUntilAsync(s.H, () => s.Results.Items.Any(update => update.State == PlaybackState.NoReport));
        // Skipped as nobody has the page open, or as its 30 seconds ran out while the heartbeats found the page gone.
        await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Skipped });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.NoReport, Reason: "推流软件已全部断开" });
        using var back = await GiftPage.ConnectAsync(s.H);
        await s.PushAsync(Viewer(30003, "回来了"));
        await s.EndRoundAsync();
        Assert.Equal("回来了", Assert.Single((await back.NextAsync()).Names));
    }

    [Fact]
    public async Task Only_the_first_answer_to_the_current_batch_counts()
    {
        await using var s = await Session.StartAsync(On);
        using var other = await GiftPage.ConnectAsync(s.H);
        await s.PushAsync(Viewer(10001, "先送"));
        await s.EndRoundAsync();
        var first = await s.Page.NextAsync();
        Assert.Equal(first.Run, (await other.NextAsync()).Run);
        await other.LitAsync(first);
        Assert.Equal(first.Run, await other.NextLastAsync());
        Assert.Equal(first.Run, await s.Page.NextLastAsync());
        await s.Page.LitAsync(first);
        // Ended after the first batch is lit, 后送 opens a run of its own.
        await s.PushAsync(Viewer(20002, "后送", 50000));
        await s.EndRoundAsync();
        await s.Page.ReportAsync(new { @event = "ended", run = first.Run });
        var second = await s.Page.NextAsync();
        Assert.Equal(second.Run, (await other.NextAsync()).Run);
        await other.ReportAsync(new { @event = "ended", run = first.Run });
        await s.Page.LitAsync(first);
        await s.Page.ReportAsync(new { @event = "failed", run = first.Run, reason = "过时的失败" });
        await s.Page.AssertNoLastAsync();
        await s.Page.AssertNoBatchAsync();
        await other.PlayOutAsync(second);
        await s.Results.WaitAsync(update => update is { Uid: 20002, State: PlaybackState.Completed });
        Assert.Single(s.Results.Items, update => update is { Uid: 10001, State: PlaybackState.Completed });
        Assert.DoesNotContain(s.Results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
    }

    [Fact]
    public async Task Reports_are_checked_like_the_video_page_reports()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync();
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(h.Client.WebService.Status.Origin) };
        Assert.Contains("background: transparent", await http.GetStringAsync("/gift-animation", h.Stop.Token));
        foreach (var (body, status) in new (object, HttpStatusCode)[]
        {
            (new { }, HttpStatusCode.BadRequest), (new { @event = "lit", run = "r" }, HttpStatusCode.BadRequest),
            (new { @event = "failed", run = "r", reason = new string('错', 301) }, HttpStatusCode.BadRequest),
            (new { @event = "played", run = "r" }, HttpStatusCode.BadRequest), (new { @event = "ended", run = "r" }, HttpStatusCode.NoContent),
        })
        {
            using var reply = await http.PostAsJsonAsync("/gift-animation/report", body, h.Stop.Token);
            Assert.Equal(status, reply.StatusCode);
        }
        using var text = await http.PostAsync("/gift-animation/report", new StringContent("""{"event":"ended","run":"r"}""", Encoding.UTF8, "text/plain"), h.Stop.Token);
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        using var crossOrigin = new HttpRequestMessage(HttpMethod.Post, "/gift-animation/report") { Content = JsonContent.Create(new { @event = "ended", run = "r" }) };
        crossOrigin.Headers.Add("Origin", "https://evil.example");
        using var forbidden = await http.SendAsync(crossOrigin, h.Stop.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task A_gift_and_an_entry_play_at_once_on_their_own_pages()
    {
        await using var s = await Session.StartAsync(On, ("entry_animation.enabled", "true"));
        Directory.CreateDirectory(Settings.VideoDirectory(s.H.DataDirectory));
        File.WriteAllText(Path.Combine(Settings.VideoDirectory(s.H.DataDirectory), "10001.mp4"), "10001");
        await s.H.ApplySettingsAsync(("entry_animation_viewers.20002", "10001.mp4"));
        using var video = await FakePage<JsonElement>.ConnectAsync(s.H, "video", (_, _, data, _) => Task.FromResult(data.Clone()));
        await s.PushAsync(Gift("t1", 10000));
        await s.EndRoundAsync();
        var batch = await s.Page.NextAsync();
        await s.PushAsync(EntryEffectFixture.Message("ENTRY_EFFECT", fanClubLevel: 39));
        var entry = await video.NextAsync();
        Assert.Equal("general-30", entry.GetProperty("animation").GetString());
        await video.ReportAsync(new { id = entry.GetProperty("id").GetString(), success = true });
        await s.H.Client.WebService.TestPlayWelcomeAsync(20002);
        Assert.False((await video.NextAsync()).TryGetProperty("animation", out _));
        await s.Page.AssertNoBatchAsync();
        await s.Page.PlayOutAsync(batch);
    }

    private static string Gift(string tid, long coins) => BlindGiftFixture.Ordinary(price: coins, tid: tid);

    /// <summary>Pushes the 混送基准场景's gifts at their moments, the ten rounds ending at 3 s opening the run together; the page
    /// lights each batch at the design package's lit moments and ends the run with it. Returns the batches it was told.</summary>
    private static async Task<List<GiftBatch>> ReplayMixedGiftsAsync(Session s)
    {
        var (gifts, moments) = await MixedReplayAsync();
        var start = s.H.Time.GetUtcNow();
        List<GiftBatch> batches = [];
        foreach (var (at, gift) in gifts.Select(gift => (Milliseconds(gift.At), (string?)gift.Message())).Concat(moments.Select(at => (at, (string?)null))).OrderBy(each => each.Item1))
        {
            s.H.Time.Advance(start.AddMilliseconds(at) - s.H.Time.GetUtcNow());
            await s.H.PushAndCollectAsync(s.Updates, gift is null ? [] : [gift]);
            if (gift is not null) continue;
            if (at == moments[^1]) await s.Page.ReportAsync(new { @event = "ended", run = batches[^1].Run });
            else if (batches is [.., var lit]) await s.Page.LitAsync(lit);
            if (at == moments[^2]) Assert.Equal(batches[^1].Run, await s.Page.NextLastAsync());
            else if (at < moments[^2]) batches.Add(await s.Page.NextAsync());
        }
        return batches;
    }

    /// <summary>The design package's 混送基准场景 as its check.mjs arranges it, in Node from the 送礼动画页's timeline and mixed.js:
    /// its gifts, and the millisecond its first run opens, each batch is lit and the run ends.</summary>
    private static async Task<(ReplayGift[] Gifts, int[] Moments)> MixedReplayAsync()
    {
        using var node = Node.Start("-e", """
            const {readFileSync}=require('node:fs'), vm=require('node:vm'), [pages,mixed]=process.argv.slice(1);
            const source=['whale','ocean','garden','tree','score','timeline'].map(name=>readFileSync(pages+'/'+name+'.js','utf8')).join('\n');
            console.log(JSON.stringify(vm.runInNewContext(source+'\n'+readFileSync(mixed,'utf8')+`
              const replay=arrange(), {gifts}=mixedShow('original',replay), {scenes,groups,total}=replay.timeline;
              ({gifts,moments:[scenes[0].start,...groups.map(group=>group.shown),total]})`)));
            """, FixtureFile.InRepository("src/Aether.Core/Pages/gift-animation"), FixtureFile.InRepository("docs/design/gift-animation/mixed.js"));
        var replay = JsonDocument.Parse(await node.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)).RootElement;
        await node.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (Assert.IsType<ReplayGift[]>(replay.GetProperty("gifts").Deserialize<ReplayGift[]>(WebServer.Json)),
            [.. replay.GetProperty("moments").EnumerateArray().Select(at => Milliseconds(at.GetDouble()))]);
    }

    private static int Milliseconds(double seconds) => (int)Math.Round(seconds * 1000);

    /// <summary>A round from <paramref name="uid"/>: 100 电池, 花开为你 on its own, unless <paramref name="price"/> says otherwise.</summary>
    private static string Viewer(long uid, string nickname, long price = 10000) => BlindGiftFixture.Ordinary(uid: uid, nickname: nickname, price: price, tid: $"t{uid}");

    private static async Task AssertSceneAsync(string[] gifts, int? tier)
    {
        await using var s = await Session.StartAsync(On, ("entry_animation_viewers.10001", "0"));
        await s.PushAsync(gifts);
        await s.EndRoundAsync();
        if (tier is null)
        {
            await s.Page.AssertNoBatchAsync();
            return;
        }
        var batch = await s.Page.NextAsync();
        Assert.Equal(tier, batch.Tier);
        await s.Page.PlayOutAsync(batch);
    }

    /// <summary>Logged in with the given settings, the 送礼动画页 open, room 6 watched with its 一轮送礼, and every round's result
    /// followed; disposed in the reverse order.</summary>
    private sealed class Session(WatchHarness h, GiftPage page, Observations<SourcePlayback> results, IAsyncEnumerator<WatchUpdate> updates) : IAsyncDisposable
    {
        public WatchHarness H => h;
        public GiftPage Page => page;
        public Observations<SourcePlayback> Results => results;
        public IAsyncEnumerator<WatchUpdate> Updates => updates;

        public static async Task<Session> StartAsync(params (string Name, string Value)[] settings)
        {
            var h = new WatchHarness(enableStreamOverlay: true);
            await h.LoginAsync();
            await h.ApplySettingsAsync(settings);
            var page = await GiftPage.ConnectAsync(h);
            return new(h, page, new(h, h.Client.GiftAnimation.GetUpdatesAsync), await h.WatchConnectedAsync(includeGiftRounds: true));
        }

        public Task PushAsync(params string[] messages) => h.PushAndSyncAsync(updates, messages);

        /// <summary>Three quiet seconds end <paramref name="rounds"/> rounds, and the 送礼动画 region has taken them.</summary>
        public async Task EndRoundAsync(int rounds = 1)
        {
            h.Time.Advance(TimeSpan.FromSeconds(3));
            for (var i = 0; i < rounds; i++) Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates));
            await h.Client.IdleAsync();
        }

        /// <summary>A test play of <paramref name="tier"/>, pushed to the page and playing.</summary>
        public async Task<GiftBatch> TestPlayAsync(GiftTier tier)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, "试播昵称");
            var batch = await page.NextAsync();
            await results.WaitAsync(update => update is { IsTest: true, State: PlaybackState.Playing });
            return batch;
        }

        /// <summary>What a frame handled late leaves once it is all in and three quiet seconds have passed: the rounds ended, what
        /// the 桌宠页 was told of them, of <paramref name="gifts"/> gifts and then of two ends, and the batch that opens the run.</summary>
        public async Task<(List<WatchUpdate> Rounds, List<(long Uid, bool Ended)> Told, GiftBatch First)> AfterLateFrameAsync(DesktopPetEvents pet, int gifts)
        {
            var ended = await h.PushAndCollectAsync(updates);
            // Read before the clock moves 5 s past what the 桌宠页 was told at 0 s: a write still on its way by then is dropped.
            var told = await pet.RoundsToldAsync(gifts);
            h.Time.Advance(TimeSpan.FromSeconds(3));
            await h.Client.IdleAsync();
            ended.AddRange(await h.PushAndCollectAsync(updates));
            told.AddRange(await pet.RoundsToldAsync(2));
            return (ended, told, await page.NextAsync());
        }

        /// <summary>先送 ends a round of 花开为你, then 后送 one of <paramref name="later"/> 金瓜子, by default 蝶恋星月's, waiting to
        /// follow it; 先送's is pushed.</summary>
        public async Task<GiftBatch> EndTwoRoundsAsync(long later = 50000)
        {
            await PushAsync(Viewer(10001, "先送"));
            await EndRoundAsync();
            await PushAsync(Viewer(20002, "后送", later));
            await EndRoundAsync();
            var first = await page.NextAsync();
            Assert.Equal("先送", Assert.Single(first.Names));
            return first;
        }

        public async ValueTask DisposeAsync()
        {
            await updates.DisposeAsync();
            await results.DisposeAsync();
            page.Dispose();
            await h.DisposeAsync();
        }
    }
}
