using System.Net;
using System.Text.Json;
using Aether.Core.Tests.Support;
using static Aether.Core.Tests.Support.GiftBoardStates;

namespace Aether.Core.Tests;

public sealed class DesktopPetPageTests
{
    [Fact]
    public async Task The_page_gets_its_state_first_and_the_web_service_counts_and_logs_its_connections()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        var status = h.Client.WebService.Status;
        Assert.Equal((0, $"{status.Origin}/desktop-pet"), (status.DesktopPetConnections, status.DesktopPetAddress));

        using var pet = await DesktopPetEvents.OpenAsync(h);

        status = h.Client.WebService.Status;
        Assert.Equal((1, 0, 0, 0), (status.DesktopPetConnections, status.VideoConnections, status.LotteryConnections, status.GiftBoardConnections));
        Assert.Contains(h.Logger.Entries, entry => entry.Message.Contains("桌宠页 1 个推流软件"));
        var (name, state) = await pet.NextAsync();
        Assert.Equal("state", name);
        Assert.True(state.GetProperty("enabled").GetBoolean());
        Assert.False(state.GetProperty("roomConnected").GetBoolean());
    }

    [Fact]
    public async Task The_switch_is_off_by_default_and_read_and_checked_like_any_setting()
    {
        await using var h = new WatchHarness();
        Assert.False(Settings.Load(h.DataDirectory).DesktopPetEnabled.Value);
        Assert.Contains("desktop_pet:\n  # true 或 false", File.ReadAllText(Settings.FilePath(h.DataDirectory)).ReplaceLineEndings("\n"));

        File.WriteAllText(Settings.FilePath(h.DataDirectory), "desktop_pet:\n  enabled: true\n");
        Assert.True(Settings.Load(h.DataDirectory).DesktopPetEnabled.Value);
        File.WriteAllText(Settings.FilePath(h.DataDirectory), "desktop_pet:\n  enabled: 开\n");
        var error = Settings.Load(h.DataDirectory).Error;
        Assert.Equal(("desktop_pet.enabled", 2L), (error?.SettingName, error?.LineNumber));
    }

    [Fact]
    public async Task The_state_has_the_settings_and_her_lines_with_the_changed_kinds_and_comes_again_once_saved()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"), ("desktop_pet.mid_gift_spend", "2000"));
        using var pet = await DesktopPetEvents.OpenAsync(h);
        var state = await pet.NextAsync("state");
        Assert.Equal("""{"off":[],"midGift":200000,"bigGift":1000000,"boredMinutes":15,"gloomyMinutes":40,"sleepyMinutes":60,"dailyMinSeconds":20,"dailyMaxSeconds":40,"mishapPercent":25,"pranksterMinutes":30,"luckyPercent":30}""",
            state.GetProperty("settings").GetRawText());
        Assert.Equal(["哇！{昵称}送了{礼物}！", "这么贵重的{礼物}…谢谢{昵称}！", "心跳好快…谢谢{昵称}！", "我会好好珍惜的！"], Lines(state, "bigGift"));

        Settings.SaveDesktopPet(h.DataDirectory, new Dictionary<string, string> { ["desktop_pet.shows_off"] = "[entry]" },
            new Dictionary<string, IReadOnlyList<string>> { ["bigGift"] = ["{昵称}，谢谢你～"] }, Settings.Load(h.DataDirectory));
        await h.Client.WebService.ApplySettingsAsync(Settings.Load(h.DataDirectory));

        var saved = await pet.NextAsync("state");
        Assert.Equal(["entry"], saved.GetProperty("settings").GetProperty("off").EnumerateArray().Select(id => id.GetString()));
        Assert.Equal(["{昵称}，谢谢你～"], Lines(saved, "bigGift"));
        Assert.Equal(Character.Current.Lines["gift"], Lines(saved, "gift"));
        Assert.Equal(ShowTable.Current.Lines.Select(kind => kind.Id).Order(), saved.GetProperty("lines").EnumerateObject().Select(kind => kind.Name).Order());

        static string[] Lines(JsonElement state, string kind) => [.. state.GetProperty("lines").GetProperty(kind).EnumerateArray().Select(line => line.GetString()!)];
    }

    [Fact]
    public async Task While_the_desktop_pet_is_off_the_page_is_told_only_that()
    {
        await using var h = new WatchHarness();
        await h.LoginAsync();
        await h.ApplySettingsAsync();
        h.EnableStreamOverlay = true;
        await using var updates = await h.WatchConnectedAsync();
        using var pet = await DesktopPetEvents.OpenAsync(h);
        Assert.Equal("""{"enabled":false,"roomConnected":false,"pk":false,"lottery":null,"giftBoard":null,"settings":null,"lines":null,"run":0}""", (await pet.NextAsync()).Data.GetRawText());

        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary(), BlindGiftFixture.Json, UserToastFixture.Message(), EntryV2Fixture.Message());
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));

        // Nothing that happened while it was off comes before the state that turns it on.
        var (name, state) = await pet.NextAsync();
        Assert.Equal("state", name);
        Assert.True(state.GetProperty("enabled").GetBoolean());
        Assert.True(state.GetProperty("roomConnected").GetBoolean());
        await h.ApplySettingsAsync(("desktop_pet.enabled", "false"));
        Assert.Equal("""{"enabled":false,"roomConnected":false,"pk":false,"lottery":null,"giftBoard":null,"settings":null,"lines":null,"run":1}""", (await pet.NextAsync("state")).GetRawText());
    }

    [Fact]
    public async Task Entries_are_told_with_both_welcomes_off_and_a_danmaku_without_what_it_says()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await using var __ = updates;

        await h.Server.PushRoomMessageAsync(EntryV2Fixture.Message(uid: 20002, nickname: "进场观众"));
        await h.Server.PushRoomMessageAsync(EntryV2Fixture.Message(uid: 20003, nickname: "别家粉丝", fanClubRoom: 1));
        await h.Server.PushRoomMessageAsync(EntryV2Fixture.Message(uid: 20004, nickname: "路人", fanClubRoom: 0, fanClubLevel: 0));
        await h.Server.PushRoomMessageAsync("""{"cmd":"DANMU_MSG","info":[[],"不该上直播画面的话",[30003,"观众"]]}""");

        // she waves only at a viewer wearing this room's 粉丝团; anyone else is told all the same, for 犯困 (#401)
        foreach (var (uid, nickname, wave) in new[] { (20002L, "进场观众", true), (20003L, "别家粉丝", false), (20004L, "路人", false) })
        {
            var (name, entry) = await pet.NextAsync();
            Assert.Equal(("entry", uid, nickname, wave),
                (name, entry.GetProperty("uid").GetInt64(), entry.GetProperty("nickname").GetString(), entry.GetProperty("wave").GetBoolean()));
        }
        Assert.Equal(("danmaku", """{"uid":30003,"nickname":"\u89C2\u4F17","side":0}"""),
            (await pet.NextAsync()) is var (danmaku, data) ? (danmaku, data.GetRawText()) : default);
    }

    [Fact]
    public async Task A_query_reply_tells_the_tally_card_with_the_result_by_name_and_the_numbers_as_text()
    {
        await using var h = new WatchHarness();
        SentDanmaku.CaptureSends(h);
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h, ("blind_box.announce", "false"));
        using var _ = pet;
        await using var __ = updates;
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Gift(h.Time.GetUtcNow(), spend: 1500, price: 1950));

        await SentDanmaku.DanmakuAsync(h, updates);

        Assert.Equal("""{"uid":10001,"nickname":"\u89C2\u4F17","period":"\u4ECA\u65E5","result":"Gain","spend":"15","profit":"4.5"}""",
            (await pet.NextAsync(DesktopPet.BlindBoxQuery)).GetRawText());
    }

    [Fact]
    public async Task A_danmaku_that_is_all_1_or_2_takes_her_side_or_the_pranksters_and_the_accounts_own_is_not_told()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await using var __ = updates;

        // The bot's own thanks, welcomes and 盲盒播报 come back from B站 as the account's danmaku.
        await h.Server.PushRoomMessageAsync("""{"cmd":"DANMU_MSG","info":[[],"1",[9876543210,"主播的号"]]}""");
        foreach (var (uid, said) in new[] { (30003, "1"), (30004, "2"), (30005, " 1 "), (30006, "111") })
            await h.Server.PushRoomMessageAsync($$"""{"cmd":"DANMU_MSG","info":[[],"{{said}}",[{{uid}},"观众"]]}""");

        foreach (var told in new[] { (30003L, 1), (30004L, -1), (30005L, 1), (30006L, 0) })
            Assert.Equal(told, Side(await pet.NextAsync(DesktopPet.Danmaku)));

        static (long, int) Side(JsonElement danmaku) => (danmaku.GetProperty("uid").GetInt64(), danmaku.GetProperty("side").GetInt32());
    }

    [Fact]
    public async Task The_state_has_the_lottery_as_on_air_with_when_a_draw_is_revealed_but_no_example_nor_what_is_kept_off_air()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await using var __ = updates;
        var lottery = h.Client.Lottery;
        await lottery.StartAsync([new("贴纸", 1, Grade.Third)], "停");
        await lottery.StopAsync();
        var drawn = (await pet.NextStateAsync(state => state.GetProperty("lottery") is { ValueKind: JsonValueKind.Object } on
            && on.GetProperty("draws").GetArrayLength() == 1)).GetProperty("lottery");
        Assert.Equal(lottery.State.Lottery?.DrawUntil, drawn.GetProperty("drawUntil").GetDateTimeOffset());

        await h.Client.WebService.Lottery.PlayExampleAsync();
        await lottery.HideAllDrawsFromStreamAsync();

        // The example's frames are never told; the change that ends it is, without the draw kept off air.
        var hidden = (await pet.NextAsync("state")).GetProperty("lottery");
        Assert.Equal((drawn.GetProperty("id").GetString(), 0), (hidden.GetProperty("id").GetString(), hidden.GetProperty("draws").GetArrayLength()));
        h.Time.Advance(LotteryController.DrawDuration);
        await lottery.NewAsync(LotteryMode.Entry);
        await lottery.StartEntryAsync([new("一等奖", "贴纸", 1, Grade.Grand)], "参加");
        await lottery.CloseEntriesAsync();
        await lottery.EndEntryAsync();
        await lottery.SetEntryHiddenAsync(true);
        await pet.NextStateAsync(state => state.GetProperty("lottery") is { ValueKind: JsonValueKind.Object } on
            && on.GetProperty("phase").GetString() == "Ended");
        Assert.Equal(JsonValueKind.Null, (await pet.NextAsync("state")).GetProperty("lottery").ValueKind);
    }

    [Fact]
    public async Task The_state_has_the_gift_board_only_while_it_runs()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await using var __ = updates;
        var board = h.Client.GiftBoard;
        await board.SetOptionsAsync(RoomId, GiftBoardOptions.Default with { Threshold = 1 });
        await board.StartNewPeriodAsync(RoomId);
        await pet.NextStateAsync(state => state.GetProperty("giftBoard").ValueKind == JsonValueKind.Object);

        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary());
        var gifted = (await pet.NextAsync("state")).GetProperty("giftBoard");
        Assert.Equal((1, true), (gifted.GetProperty("rows").GetArrayLength(), gifted.GetProperty("fromGift").GetBoolean()));
        await board.EndPeriodAsync(RoomId);
        Assert.Equal(JsonValueKind.Null, (await pet.NextAsync("state")).GetProperty("giftBoard").ValueKind);
        await h.SetOptionsAsync(options => options with { Mascot = false });
        await board.StartNewPeriodAsync(RoomId);

        // Nothing is told of the ended board's new options; the next state is the new 期.
        var next = (await pet.NextAsync("state")).GetProperty("giftBoard");
        Assert.Equal((true, false), (next.GetProperty("running").GetBoolean(), next.GetProperty("options").GetProperty("mascot").GetBoolean()));
    }

    [Fact]
    public async Task A_test_show_is_told_over_with_why_until_a_page_can_play_it_and_can_be_stopped()
    {
        await using var h = new WatchHarness();
        var service = h.Client.WebService;
        await using var updates = service.GetUpdatesAsync(h.Stop.Token).GetAsyncEnumerator(h.Stop.Token);
        Assert.True(await updates.MoveNextAsync());
        async Task<string?> RefusedAsync()
        {
            await service.TestShowAsync("castle", null, "星河");
            while (await updates.MoveNextAsync())
                if (updates.Current is DesktopPetTestEnded ended) return ended.Refused;
            return null;
        }

        Assert.Equal("桌宠没有打开。", await RefusedAsync());
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        Assert.Equal("桌宠页没有推流软件连着。", await RefusedAsync());
        await service.StopAsync();
        Assert.Equal(WebService.NotRunning, await RefusedAsync());
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        using var pet = await DesktopPetEvents.OpenAsync(h);
        await pet.NextAsync("state");

        await service.TestShowAsync("blindBoxLarge", "Loss", "星河");
        await service.StopTestShowAsync();

        var (name, show) = await pet.NextAsync();
        Assert.Equal((DesktopPet.Test, "blindBoxLarge", "Loss", "星河"), (name, show.GetProperty("show").GetString(),
            show.GetProperty("variant").GetString(), show.GetProperty("nickname").GetString()));
        Assert.Equal(DesktopPet.StopTest, (await pet.NextAsync()).Name);
    }

    [Fact]
    public async Task A_test_show_is_over_once_every_page_told_it_is_gone_such_as_one_reloaded()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        var first = await DesktopPetEvents.OpenAsync(h);
        await first.NextAsync("state");
        await using var updates = h.Client.WebService.GetUpdatesAsync(h.Stop.Token).GetAsyncEnumerator(h.Stop.Token);
        Assert.True(await updates.MoveNextAsync());
        // What ended the 试演, and how many pages were left as it did: the status of a change goes out just before it.
        var ended = Task.Run(async () =>
        {
            var pages = -1;
            while (await updates.MoveNextAsync())
                if (updates.Current is WebServiceStatus status) pages = status.DesktopPetConnections;
                else if (updates.Current is DesktopPetTestEnded over) return (over, pages);
            return default;
        });
        await h.Client.WebService.TestShowAsync("castle", null, "星河");

        // The streaming software reloads the page: the new one opens before the old one is found gone, and plays no 试演.
        using var reloaded = await DesktopPetEvents.OpenAsync(h);
        await Task.Delay(200, h.Stop.Token);
        Assert.False(ended.IsCompleted);
        first.Dispose();
        await DesktopPetEvents.BeatUntilAsync(h, () => ended.IsCompleted);

        var (over, left) = await ended.WaitAsync(TimeSpan.FromSeconds(5), h.Stop.Token);
        Assert.Null(over!.Refused);
        Assert.Equal(1, left);
    }

    [Fact]
    public async Task The_page_reports_a_test_show_over_by_its_number_only_from_its_own_origin_and_only_the_one_that_plays_ends()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        using var pet = await DesktopPetEvents.OpenAsync(h);
        await pet.NextAsync("state");
        await using var updates = h.Client.WebService.GetUpdatesAsync(h.Stop.Token).GetAsyncEnumerator(h.Stop.Token);
        Assert.True(await updates.MoveNextAsync());
        async Task<int> TestShowAsync()
        {
            await h.Client.WebService.TestShowAsync("entry", null, "星河");
            return (await pet.NextAsync(DesktopPet.Test)).GetProperty("id").GetInt32();
        }

        var first = await TestShowAsync();
        Assert.Equal(HttpStatusCode.Forbidden, await pet.ReportAsync($"?trial={first}", "https://evil.example"));
        Assert.Equal(HttpStatusCode.BadRequest, await pet.ReportAsync(""));
        Assert.Equal(HttpStatusCode.BadRequest, await pet.ReportAsync("?trial=-1"));
        Assert.Equal(HttpStatusCode.NoContent, await pet.ReportAsync($"?trial={first}"));
        // A second page reports the first 试演 after the next one started: that one plays on until it is reported. A page opened
        // in between marks which report ended it.
        var second = await TestShowAsync();
        Assert.NotEqual(first, second);
        Assert.Equal(HttpStatusCode.NoContent, await pet.ReportAsync($"?trial={first}"));
        using var another = await DesktopPetEvents.OpenAsync(h);
        Assert.Equal(HttpStatusCode.NoContent, await pet.ReportAsync($"?trial={second}"));
        await h.ApplySettingsAsync(("desktop_pet.enabled", "false"));
        await h.Client.WebService.TestShowAsync("entry", null, "星河");

        var seen = new List<string>();
        while (await updates.MoveNextAsync() && updates.Current is not DesktopPetTestEnded { Refused: not null })
            if (updates.Current is DesktopPetTestEnded) seen.Add("ended");
            else if (updates.Current is WebServiceStatus { DesktopPetConnections: 2 } && !seen.Contains("opened")) seen.Add("opened");
        Assert.Equal(["ended", "opened", "ended"], seen);
    }

    [Fact]
    public async Task The_state_tells_when_the_room_connection_starts_and_ends_but_not_a_reconnect()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await h.Server.DisconnectAsync();
        Assert.IsType<Reconnecting>(await h.NextAsync(updates));
        await h.AdvanceRetryAsync(updates, 1);
        Assert.IsType<Connected>(updates.Current);

        await updates.DisposeAsync();

        Assert.False((await pet.NextAsync("state")).GetProperty("roomConnected").GetBoolean());
    }

    [Theory]
    [InlineData("PK_BATTLE_PRE_NEW")]
    [InlineData("PK_BATTLE_START")]
    [InlineData("PK_BATTLE_START_NEW")]
    [InlineData("PK_BATTLE_PROCESS")]
    [InlineData("PK_BATTLE_PROCESS_NEW")]
    [InlineData("PK_BATTLE_FINAL_PROCESS")]
    public async Task A_pk_message_by_its_command_alone_puts_the_streamer_in_a_pk(string command)
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;

        await h.PushAndSyncAsync(updates, Pk(command));

        Assert.True(InPk(await pet.NextAsync("state")));
    }

    [Theory]
    [InlineData("PK_BATTLE_END")]
    [InlineData("PK_BATTLE_SETTLE")]
    [InlineData("PK_BATTLE_SETTLE_V2")]
    [InlineData("PK_BATTLE_SETTLE_NEW")]
    [InlineData("PK_BATTLE_SETTLE_USER")]
    [InlineData("PK_BATTLE_ABNORMAL")]
    public async Task A_pk_end_message_by_its_command_alone_ends_the_pk(string command)
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await h.PushAndSyncAsync(updates, Pk("PK_BATTLE_START"));
        Assert.True(InPk(await pet.NextAsync("state")));

        await h.PushAndSyncAsync(updates, Pk(command));

        Assert.False(InPk(await pet.NextAsync("state")));
    }

    [Fact]
    public async Task A_reconnect_does_not_know_of_a_pk()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        using var _ = pet;
        await h.PushAndSyncAsync(updates, Pk("PK_BATTLE_PROCESS_NEW"));
        Assert.True(InPk(await pet.NextAsync("state")));

        await h.Server.DisconnectAsync();
        Assert.IsType<Reconnecting>(await h.NextAsync(updates));
        await h.AdvanceRetryAsync(updates, 1);
        Assert.IsType<Connected>(updates.Current);

        Assert.False(InPk(await pet.NextAsync("state")));
    }

    [Fact]
    public async Task Ten_minutes_without_a_pk_message_end_the_pk()
    {
        await using var h = new WatchHarness();
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        await h.PushAndSyncAsync(updates, Pk("PK_BATTLE_START_NEW"));
        Assert.True(InPk(await pet.NextAsync("state")));
        // Closed while the clock jumps: a write to it still in flight would outlast its 5-second timeout and drop the page.
        pet.Dispose();

        // A danmaku every half minute keeps the room connected: only a PK message would keep the PK on.
        for (var i = 1; i <= 20; i++)
        {
            h.Time.Advance(i < 20 ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(30) - TimeSpan.FromMilliseconds(1));
            await h.PushAndSyncAsync(updates);
        }
        using var reopened = await DesktopPetEvents.OpenAsync(h);
        Assert.True(InPk(await reopened.NextAsync("state")));
        h.Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.False(InPk(await reopened.NextAsync("state")));
    }

    // A PK's 10 minutes run out at 600 s, their check held up (#436), and 甲, who gave at 598 s, gives again at 601.5 s, after his
    // round was due to end, in a frame with a danmaku behind the gift. Amid that frame the gift ends his round, not the PK, whose
    // quiet comes to no end before the frame is all in: the 桌宠页 is told the danmaku while the PK is on, and then that it is over.
    [Fact]
    public async Task A_gift_past_its_rounds_window_leaves_the_pk_to_the_end_of_its_frame()
    {
        await using var h = new WatchHarness();
        // No heartbeat is answered: a frame with the answer, ending after 600 s, would end the PK before 甲's gift is received.
        h.Server.ReplyToHeartbeats = false;
        var (updates, pet) = await DesktopPetEvents.WatchAsync(h);
        await h.PushAndSyncAsync(updates, Pk("PK_BATTLE_START_NEW"));
        Assert.True(InPk(await pet.NextAsync("state")));
        // Closed while the clock jumps: a write to it still in flight would outlast its 5-second timeout and drop the page.
        pet.Dispose();
        await h.AdvanceAsync(updates, TimeSpan.FromSeconds(598));
        await h.PushAndSyncAsync(updates, BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", tid: "a1"));
        // A quiet timer is made unarmed: held, the PK's check at 600 s and that of 甲's round at 601 s wait to be posted.
        h.Time.HoldCallbacksFor = Timeout.InfiniteTimeSpan;
        h.Time.Advance(TimeSpan.FromMilliseconds(3500));
        using var reopened = await DesktopPetEvents.OpenAsync(h);
        Assert.True(InPk(await reopened.NextAsync("state")));
        await h.Server.PushRoomMessagesAsync(BlindGiftFixture.Ordinary(uid: 10001, nickname: "甲", tid: "a2"),
            """{"cmd":"DANMU_MSG","info":[[],"来了",[30003,"观众"]]}""");
        var ended = await h.PushAndCollectAsync(updates);

        Assert.Equal(10001, Assert.Single(ended.OfType<GiftRoundEnded>()).Uid);
        List<string> told = [];
        while (await reopened.NextAsync() is var (name, data) && !(name == DesktopPet.Danmaku && data.GetProperty("uid").GetInt64() == 0))
            if (name == DesktopPet.Danmaku) told.Add("danmaku");
            else if (name == "state") told.Add(InPk(data) ? "pk" : "no pk");
        Assert.Equal(["danmaku", "no pk"], told);
    }

    private static string Pk(string command) => $$"""{"cmd":"{{command}}"}""";

    private static bool InPk(JsonElement state) => state.GetProperty("pk").GetBoolean();
}
