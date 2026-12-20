using Microsoft.Extensions.Logging;

namespace Aether.Core.Tests.Support;

internal sealed class WatchHarness : IAsyncDisposable
{
    public string DataDirectory { get; } = Path.Combine(Path.GetTempPath(), "aether-tests-" + Guid.NewGuid());
    public FakeBilibiliHttp Http { get; } = new();
    public FakeDanmakuServer Server { get; } = new();
    // LoginAsync advances 2s, so watching after it signs with the captured wts=1702204169.
    public RecordingTimeProvider Time { get; } = new(DateTimeOffset.FromUnixTimeSeconds(1702204167));
    public RecordingLogger Logger { get; } = new();
    public CancellationTokenSource Stop { get; } = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
    /// <summary>A danmaku whose arrival shows every room message pushed before it has been handled.</summary>
    public const string SyncDanmaku = """{"cmd":"DANMU_MSG","info":[[],"同步",[0,"观众"]]}""";
    public AetherClient Client { get; }
    private readonly List<AetherClient> sharing = [];
    // The client each watch is on, whose regions a sync waits for.
    private readonly Dictionary<IAsyncEnumerator<WatchUpdate>, AetherClient> watched = [];
    /// <summary>Whether the room connection runs the 直播画面功能, as the GUI's does.</summary>
    public bool EnableStreamOverlay { get; set; }

    public WatchHarness(Func<Uri, CancellationToken, Task<System.Net.WebSockets.WebSocket>>? connectWebSocket = null, Random? random = null, bool enableStreamOverlay = false)
    {
        EnableStreamOverlay = enableStreamOverlay;
        Http.SetRoom();
        Http.ConfigureLogin();
        Http.Responses[FakeBilibiliHttp.NavUrl] =
            """{"code":0,"data":{"isLogin":true,"mid":9876543210,"wbi_img":{"img_url":"https://i0.hdslb.com/bfs/wbi/7cd084941338484aae1ad9425b84077c.png","sub_url":"https://i0.hdslb.com/bfs/wbi/4932caff0ff746eab6f01bf08b70ac45.png"}}}""";
        Http.Responses["https://api.live.bilibili.com/xlive/web-room/v1/index/getDanmuInfo"] =
            """{"code":0,"data":{"token":"room-token","host_list":[{"host":"danmaku.example","wss_port":443}]}}""";
        Client = new AetherClient(Http, connectWebSocket ?? Server.ConnectAsync, Time, Logger, DataDirectory, random);
    }

    /// <summary>Waits for a log entry containing <paramref name="text"/>, at <paramref name="level"/> when one is given.</summary>
    public Task WaitForLogAsync(LogLevel? level, string text) =>
        Eventually.TrueAsync(() => Logger.Entries.Any(e => (level is null || e.Level == level) && e.Message.Contains(text)));

    public Task WaitForLogAsync(string text) => WaitForLogAsync(null, text);

    /// <summary>Another shell's client on this data directory, with its own cookies and request log.</summary>
    public AetherClient ClientSharingData(
        Func<Uri, CancellationToken, Task<System.Net.WebSockets.WebSocket>> connectWebSocket, FakeBilibiliHttp? http = null)
    {
        AetherClient client = new(http ?? new FakeBilibiliHttp { Respond = Http.Respond }, connectWebSocket, Time, Logger, DataDirectory);
        sharing.Add(client);
        return client;
    }

    /// <summary>Watches room 6 on <paramref name="client"/> (this harness's own by default) until <see cref="Stop"/>.</summary>
    public IAsyncEnumerator<WatchUpdate> Watch(AetherClient? client = null, bool includeSendQueueUpdates = false, bool includeGiftRounds = false)
    {
        client ??= Client;
        var updates = WatchUpdates(client, includeSendQueueUpdates, includeGiftRounds).GetAsyncEnumerator(Stop.Token);
        watched.Add(updates, client);
        return updates;
    }

    // Tests of receiving and sending HTTP keep their existing stream; progress tests opt into the full stream.
    private async IAsyncEnumerable<WatchUpdate> WatchUpdates(AetherClient client, bool includeSendQueueUpdates, bool includeGiftRounds)
    {
        // Without the 直播画面功能 through the CLI's own overload, which leaves them off (ADR 0003).
        var watch = EnableStreamOverlay ? client.WatchAsync(6, enableStreamOverlay: true, Stop.Token) : client.WatchAsync(6, Stop.Token);
        await foreach (var update in watch)
            if ((includeSendQueueUpdates || update is not SendQueueUpdate)
                && (includeGiftRounds || update is not GiftRoundEnded)) yield return update;
    }

    /// <summary>Watches room 6 and returns once the room connection reports Connected.</summary>
    public async Task<IAsyncEnumerator<WatchUpdate>> WatchConnectedAsync(AetherClient? client = null, bool includeSendQueueUpdates = false, bool includeGiftRounds = false)
    {
        var updates = Watch(client, includeSendQueueUpdates, includeGiftRounds);
        Assert.True(await updates.MoveNextAsync());
        Assert.IsType<Connecting>(updates.Current);
        Assert.True(await updates.MoveNextAsync());
        Assert.IsType<Connected>(updates.Current);
        return updates;
    }

    /// <summary>Pushes room messages, then a danmaku, and returns once that danmaku arrives and its frame is all in: every earlier
    /// message has been handled, and reported nothing.</summary>
    public async Task PushAndSyncAsync(IAsyncEnumerator<WatchUpdate> updates, params string[] messages) =>
        Assert.Empty(await PushAndCollectAsync(updates, messages));

    /// <summary>Like <see cref="PushAndSyncAsync"/>, but returns the updates that arrived before the sync danmaku.</summary>
    public async Task<List<WatchUpdate>> PushAndCollectAsync(IAsyncEnumerator<WatchUpdate> updates, params string[] messages)
    {
        foreach (var message in messages) await Server.PushRoomMessageAsync(message);
        await Server.PushRoomMessageAsync(SyncDanmaku);
        var earlier = new List<WatchUpdate>();
        while (true)
        {
            var update = await NextAsync(updates);
            if (update is Danmaku { Content: "同步" })
            {
                // Reported before its frame's steps run, among them the frame's end, which may end rounds over by then.
                await watched[updates].IdleAsync();
                return earlier;
            }
            earlier.Add(update);
        }
    }

    /// <summary>Pushes <paramref name="frame"/> as one frame which the room connection, behind, stops in where it logs
    /// <paramref name="heldAt"/>, a message of it or a part of one, until <paramref name="whileHeld"/> is done. It goes on as
    /// well when that fails, or when the frame does not get there within 5 s: a room connection left stopped never lets the
    /// test's cleanup end.</summary>
    public async Task PushHeldAsync(string heldAt, Func<Task> whileHeld, params string[] frame)
    {
        var held = Logger.Hold = new(heldAt);
        try
        {
            await Server.PushRoomMessagesAsync(frame);
            await held.Reached.Task.WaitAsync(TimeSpan.FromSeconds(5), Stop.Token);
            await whileHeld();
        }
        finally { held.Release.SetResult(); }
    }

    /// <summary>Like <see cref="PushHeldAsync(string, Func{Task}, string[])"/>, the room connection stopped until the clock has
    /// moved on by <paramref name="late"/>.</summary>
    public Task PushHeldAsync(string heldAt, TimeSpan late, params string[] frame) => PushHeldAsync(heldAt, () =>
    {
        Time.Advance(late);
        return Task.CompletedTask;
    }, frame);

    /// <summary>Returns the next update within 5 s of <paramref name="whileReading"/>, which runs once the read has started.
    /// A read still pending on the way out stops the watch first, so disposing the enumerator never races it.</summary>
    public async Task<T> NextAsync<T>(IAsyncEnumerator<T> updates, Action<Task<bool>>? whileReading = null)
    {
        var next = updates.MoveNextAsync().AsTask();
        try
        {
            whileReading?.Invoke(next);
            Assert.True(await next.WaitAsync(TimeSpan.FromSeconds(5), Stop.Token));
        }
        finally
        {
            if (!next.IsCompleted)
            {
                await Stop.CancelAsync();
                await next;
            }
        }
        return updates.Current;
    }

    /// <summary>The next update of a playback in one of <paramref name="states"/>, past any other.</summary>
    public static async Task<SourcePlayback> NextPlaybackAsync(IAsyncEnumerator<WebServiceUpdate> updates, params PlaybackState[] states)
    {
        do { Assert.True(await updates.MoveNextAsync()); }
        while (updates.Current is not SourcePlayback playback || !states.Contains(playback.State));
        return (SourcePlayback)updates.Current;
    }

    /// <summary>How often the web service writes a heartbeat to each page open, each write given 5 seconds on this clock.</summary>
    public static readonly TimeSpan Beat = TimeSpan.FromSeconds(15);

    /// <summary>Moves the clock on by <paramref name="duration"/> in steps of at most 20 seconds, each synced with the room, so the
    /// room connection's heartbeats keep it up. A heartbeat of the web service's that comes due in a step is written before the
    /// next, which the heartbeat after it waiting shows: no write to a page open is in flight past its 5 seconds as the clock
    /// moves on. Not for a page that was closed, whose write may hang (<see cref="DesktopPetEvents.BeatUntilAsync"/>).</summary>
    public async Task AdvanceAsync(IAsyncEnumerator<WatchUpdate> updates, TimeSpan duration)
    {
        while (duration > TimeSpan.Zero)
        {
            var step = duration > TimeSpan.FromSeconds(20) ? TimeSpan.FromSeconds(20) : duration;
            var (beats, due) = (Time.TimerCount(Beat), Client.WebService.Status.Running && Time.DueWithin(Beat, step));
            Time.Advance(step);
            if (due) await Time.WaitForTimerAsync(Beat, beats + 1);
            await PushAndSyncAsync(updates);
            duration -= step;
        }
    }

    /// <summary>Saves <paramref name="changes"/> to the settings file and applies it the way a shell does after a save. The web
    /// service runs on a free port, which stays the same through later calls so that open pages stay connected.</summary>
    public async Task ApplySettingsAsync(params (string Name, string Value)[] changes)
    {
        var port = Client.WebService.Status is { Running: true } running ? running.Port : WelcomeAnimationTests.FreePort();
        Settings.Save(DataDirectory, new Dictionary<string, string>(changes.Select(change => KeyValuePair.Create(change.Name, change.Value)))
            { ["web_service.port"] = port.ToString() });
        await Client.WebService.ApplySettingsAsync(Settings.Load(DataDirectory));
    }

    public async Task LoginAsync()
    {
        await using var updates = Client.LoginAsync(Stop.Token).GetAsyncEnumerator(Stop.Token);
        Assert.True(await updates.MoveNextAsync());
        Assert.IsType<LoginQrCode>(updates.Current);
        Assert.True(await AdvancePollAsync(updates));
        Assert.IsType<LoggedIn>(updates.Current);
        Assert.False(await updates.MoveNextAsync());
        Http.Requests.Clear();
    }

    public async Task<bool> AdvancePollAsync<T>(IAsyncEnumerator<T> updates)
    {
        var next = updates.MoveNextAsync().AsTask();
        Time.Advance(TimeSpan.FromSeconds(2));
        return await next.WaitAsync(TimeSpan.FromSeconds(5), Stop.Token);
    }

    /// <summary>Proves the next update waits exactly <paramref name="seconds"/> of reconnect backoff.</summary>
    public Task AdvanceRetryAsync<T>(IAsyncEnumerator<T> updates, int seconds) => NextAsync(updates, next =>
    {
        Time.Advance(TimeSpan.FromSeconds(seconds) - TimeSpan.FromMilliseconds(1));
        Assert.False(next.IsCompleted);
        Time.Advance(TimeSpan.FromMilliseconds(1));
    });

    public (Dictionary<string, string> Cookies, string RefreshToken, DateTimeOffset SavedAt) SavedCredential() =>
        TestDatabase.SavedCredential(DataDirectory);

    public DateTimeOffset? CheckedAt() => TestDatabase.CheckedAt(DataDirectory);

    public async ValueTask DisposeAsync()
    {
        await Stop.CancelAsync();
        // Core's steps read and write data/, deleted below, also those of a client the test has disposed.
        foreach (var client in sharing.Prepend(Client)) await client.IdleAsync();
        // Disposing the client only closes the listener; the shell waits for the serving, which reads data/ too, to wind down.
        // Some tests stop the service, or dispose the client, themselves.
        if (Client.WebService.Status.Running) await Client.WebService.StopAsync();
        Client.Dispose();
        await Server.DisposeAsync();
        Stop.Dispose();
        if (Directory.Exists(DataDirectory)) Directory.Delete(DataDirectory, recursive: true);
    }
}
