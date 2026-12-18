using Aether.Core.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Aether.Core.Tests;

public sealed class GiftRoundTests
{
    [Fact]
    public async Task Ordinary_paid_gifts_form_a_round_after_three_seconds_of_silence()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        static string Gift(string tid) => BlindGiftFixture.With(d => { d["blind_gift"] = null; d["total_coin"] = 1234; d["tid"] = tid; });
        await h.PushAndSyncAsync(updates, Gift("t1"));
        h.Time.Advance(TimeSpan.FromSeconds(2));
        await h.PushAndSyncAsync(updates, Gift("t2"));
        h.Time.Advance(TimeSpan.FromMilliseconds(2999));
        await h.PushAndSyncAsync(updates);
        h.Time.Advance(TimeSpan.FromMilliseconds(1));
        var round = Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates));
        Assert.Equal(2468, round.Spend);
        Assert.Equal(10001, round.Uid);
        Assert.Equal(7734200, round.RoomId);
    }

    // A room connection behind on its steps (#436): 甲 gives at 0 ms and 乙 at 100, the check ending 甲's round is due at 3000 and
    // runs at 3101, and the gift 乙 gave again at 3050, 2.95 s after the last, was received by then and waits its turn behind it.
    // 乙's round is quiet by when its own check is due, not by when another's happens to run: it takes the gift and ends once.
    // 甲's round ends once a frame is all in after it was due: the frame of that gift, amid which its check runs, or the frame
    // before it, should that end only after the clock moved on. Each viewer is told of their rounds in order either way.
    [Fact]
    public async Task A_gift_received_within_three_seconds_joins_its_round_though_another_rounds_end_runs_late_before_it_is_handled()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", tid: "a1"));
        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", price: 5000, tid: "b1"));
        // A round's timer is made unarmed. Held, its check is posted when told to, as late as a room connection behind runs it.
        h.Time.HoldCallbacksFor = Timeout.InfiniteTimeSpan;
        h.Time.Advance(TimeSpan.FromMilliseconds(2950));
        // Received at 3050 ms and stopped where the decoder logs it, before the step that handles it is posted.
        var again = h.Logger.Hold = new("\"b2\"");
        await h.Server.PushRoomMessageAsync(BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", price: 5000, tid: "b2"));
        await again.Reached.Task;
        h.Time.Advance(TimeSpan.FromMilliseconds(51));

        // 甲's check, then the gift behind it, then 乙's own check, which came due at 3100.
        h.Time.RunHeldCallbacks(1);
        await h.Client.IdleAsync();
        again.Release.SetResult();
        var ended = await h.PushAndCollectAsync(updates);
        h.Time.HoldCallbacksFor = null;
        h.Time.RunHeldCallbacks();
        // Read before the clock moves 5 s past what the 桌宠页 was told at 0 s: a write still on its way by then is dropped.
        var told = await pet.RoundsToldAsync(4);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        ended.Add(await h.NextAsync(updates));
        ended.AddRange(await h.PushAndCollectAsync(updates));

        told.AddRange(await pet.RoundsToldAsync(1));
        Assert.Multiple(
            () => Assert.Equal([(10001L, 1500L), (20002L, 10000L)],
                ended.Select(update => Assert.IsType<GiftRoundEnded>(update)).Select(round => (round.Uid, round.Spend))),
            () => Assert.Equal([false, true], told.Where(round => round.Uid == 10001).Select(round => round.Ended)),
            () => Assert.Equal([false, false, true], told.Where(round => round.Uid == 20002).Select(round => round.Ended)));
    }

    // Two rounds come due while a frame is handled late (#436): 甲 gives at 0 s, due to end at 3; 乙 gives at 2.8 s in a frame the
    // room connection stops in after that gift until 5.9 s, so 乙's round, due at 5.8, waits for the frame's end before 甲's check
    // does. Once the frame is all in they end in the order they were due: 甲's, then 乙's.
    [Fact]
    public async Task Rounds_due_while_a_frame_is_handled_end_in_the_order_they_were_due_once_it_is_all_in()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", tid: "a1"));
        h.Time.Advance(TimeSpan.FromMilliseconds(2800));
        var held = h.Logger.Hold = new("\"b2\"");
        await h.Server.PushRoomMessagesAsync(BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", tid: "b1"),
            BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", tid: "b2"));
        await held.Reached.Task;
        h.Time.Advance(TimeSpan.FromMilliseconds(3100));
        await h.Client.IdleAsync();
        held.Release.SetResult();
        var ended = await h.PushAndCollectAsync(updates);
        Assert.Equal([10001L, 20002L], ended.Select(update => Assert.IsType<GiftRoundEnded>(update).Uid));
    }

    // A round waits for the rest of the frame that brought its gift (#436), and here the rest never comes: held up for a minute
    // after 甲's gift, the room connection has idled out by the time it gets to the frame's second message. The frame ends there,
    // so 甲's round, quiet for longer than three seconds, ends before the reconnect, not never.
    [Fact]
    public async Task A_round_ends_though_the_frame_that_brought_its_gift_is_cut_short()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        var held = h.Logger.Hold = new("\"b1\"");
        await h.Server.PushRoomMessagesAsync(BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", tid: "a1"),
            BlindGiftFixture.Ordinary(uid: 20002, nickname: "乙", tid: "b1"));
        await held.Reached.Task;
        h.Time.Advance(TimeSpan.FromSeconds(60));
        held.Release.SetResult();
        var ended = Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates));
        Assert.Equal((10001L, 1500L), (ended.Uid, ended.Spend));
        Assert.IsType<Reconnecting>(await h.NextAsync(updates));
    }

    [Fact]
    public async Task A_guard_purchase_joins_the_viewers_round_and_counts_once_when_pushed_twice()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        await h.PushAndSyncAsync(updates, BlindGiftFixture.With(d => { d["blind_gift"] = null; d["total_coin"] = 1234; }));
        h.Time.Advance(TimeSpan.FromSeconds(2));
        await h.PushAndSyncAsync(updates, UserToastFixture.Message(), UserToastFixture.Message(source: 2));
        h.Time.Advance(TimeSpan.FromSeconds(3));
        var round = Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates));
        Assert.Equal((10001L, 199234L), (round.Uid, round.Spend));
    }

    [Fact]
    public async Task A_guard_purchase_by_uid_0_is_only_logged()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        await h.PushAndSyncAsync(updates, UserToastFixture.Message(uid: 0));
        await h.WaitForLogAsync(LogLevel.Information, "uid 为 0");
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.PushAndSyncAsync(updates);
    }

    [Theory]
    [InlineData("sender_uinfo")]
    [InlineData("guard_info")]
    [InlineData("pay_info")]
    [InlineData("gift_info")]
    public async Task A_guard_purchase_missing_a_field_is_warned_without_losing_the_next_one(string field)
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        await h.PushAndSyncAsync(updates, UserToastFixture.Message(edit: data => data.Remove(field)), UserToastFixture.Message());
        h.Time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(198000, Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates)).Spend);
        var warning = Assert.Single(h.Logger.Entries, e => e.Level == LogLevel.Warning).Message;
        Assert.Contains("跳过无法解析的直播间消息", warning);
        Assert.Contains("USER_TOAST_MSG_V2", warning);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task V2_paid_items_use_total_coin_and_silver_is_ignored(bool capture)
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        var message = capture
            ? FixtureFile.Lines("gifts-v2-20261009.jsonl")[0]
            : BlindGiftV2Fixture.Message(BlindGiftV2Fixture.Broadcast([
                BlindGiftV2Fixture.Item(num: 3, price: 1000, spend: 2100),
                BlindGiftV2Fixture.Item(coin: "silver", spend: 9999)], blindId: 0));
        await h.PushAndSyncAsync(updates, message);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        var round = Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates));
        Assert.Equal(capture ? 100 : 2100, round.Spend);
    }

    [Fact]
    public async Task Gift_rounds_are_independent_by_viewer_and_count_a_push_repeated_in_the_room_connection_once()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        Settings.Save(h.DataDirectory, new Dictionary<string, string> { ["blind_box.announce"] = "false" });
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Json, BlindGiftFixture.Json, BlindGiftFixture.With(d => d.Remove("tid")),
            BlindGiftFixture.With(d => d.Remove("tid")), BlindGiftFixture.With(d => { d["uid"] = 20002; d["tid"] = "t2"; }),
            BlindGiftFixture.With(d => { d["uid"] = 0; d["tid"] = "t3"; }));
        h.Time.Advance(TimeSpan.FromSeconds(3));
        var rounds = new[] { Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates)),
            Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates)) };
        // A push without a tid cannot be told from another, so each counts.
        Assert.Equal(15000, rounds.Single(r => r.Uid == 10001).Spend);
        Assert.Equal(5000, rounds.Single(r => r.Uid == 20002).Spend);
        await h.PushAndSyncAsync(updates);
        // Repeated after its round ended, it still counts once: the 收礼记录 wrote it then.
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Json, BlindGiftFixture.With(d => d["tid"] = "t4"));
        h.Time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(5000, Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates)).Spend);
    }
    [Fact]
    public async Task Reconnect_keeps_the_deadline_but_ending_the_room_discards_the_round()
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        Settings.Save(h.DataDirectory, new Dictionary<string, string> { ["blind_box.announce"] = "false" });
        await using (var updates = await h.WatchConnectedAsync(includeGiftRounds: true))
        {
            await h.PushAndSyncAsync(updates, BlindGiftFixture.Json);
            h.Time.Advance(TimeSpan.FromSeconds(1));
            await h.Server.DisconnectAsync();
            Assert.IsType<Reconnecting>(await h.NextAsync(updates));
            await h.AdvanceRetryAsync(updates, 1);
            Assert.IsType<Connected>(updates.Current);
            h.Time.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(5000, Assert.IsType<GiftRoundEnded>(await h.NextAsync(updates)).Spend);
            await h.PushAndSyncAsync(updates, BlindGiftFixture.Json);
        }
        await using var next = await h.WatchConnectedAsync(includeGiftRounds: true);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.PushAndSyncAsync(next);
    }
}
