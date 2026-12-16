using System.Threading.Channels;
using Aether.Core.Entries;

namespace Aether.Core;

/// <summary>The web service region's facade (ADR 0017): shells start, stop, apply settings and test-play through its commands, and
/// read its snapshots or <see cref="GetUpdatesAsync"/>. <see cref="WebServer"/> runs the flows outside the region; the shell owns
/// the service lifetime.</summary>
public sealed class WebServiceFacade
{
    private readonly Region<WebService> region;
    private readonly WebServer server;

    internal WebServiceFacade(Regions regions, string dataDirectory, Neighbours neighbours)
    {
        var (lottery, giftBoard, giftAnimation) = neighbours;
        // shortcut: pending videos are unbounded; add a capacity if playback sources can flood the queue.
        var queue = Channel.CreateUnbounded<VideoQueue.Playback>(new UnboundedChannelOptions { SingleReader = true });
        // Her manifest is read here, as the client is built: no step reads a file (ADR 0017).
        var character = Character.Current;
        region = regions.Create(timers => new WebService(timers, regions.Logger, character, new(queue.Writer, lottery.SetExamplePage, giftAnimation)));
        Lottery = new(lottery);
        server = new(region, regions.Time, web => [new VideoPage(web, queue.Reader, dataDirectory), new GiftAnimationPage(web, giftAnimation), Lottery,
            new GiftBoardPage(giftBoard), new DesktopPetPage(web, lottery, giftBoard)]);
    }

    /// <summary>The regions whose pages the web service serves, and the 送礼动画 region it tells the settings and its page's
    /// connections.</summary>
    internal sealed record Neighbours(LotteryFacade Lottery, GiftBoardFacade GiftBoard, GiftAnimationFacade GiftAnimation);

    public LotteryPage Lottery { get; }

    public WebServiceStatus Status => server.Status;

    /// <inheritdoc cref="WebService.Settings"/>
    public Settings? Settings => server.Settings;

    /// <summary>Subscribe independently of WatchAsync. The first update is the current service status.</summary>
    public IAsyncEnumerable<WebServiceUpdate> GetUpdatesAsync(CancellationToken cancellationToken = default) =>
        region.SubscribeAsync(s => s.Subscribers, s => s.Status, cancellationToken);

    /// <inheritdoc cref="WebServer.ApplySettingsAsync"/>
    public Task ApplySettingsAsync(Settings settings) => server.ApplySettingsAsync(settings);

    /// <inheritdoc cref="WebServer.StartAsync"/>
    public Task StartAsync(int port) => server.StartAsync(port);

    /// <inheritdoc cref="WebServer.StopAsync"/>
    public Task StopAsync() => server.StopAsync();

    /// <summary>Plays a file in the videos folder on the video page, after what is already queued.</summary>
    public Task PlayVideoAsync(string fileName, string source) => region.Run(s => s.Video.Enqueue(fileName, source));

    public Task TestPlayWelcomeAsync(long uid) => region.Run(s => s.WelcomeAnimation.TestPlay(uid));

    public Task TestPlayEntryAsync(EntryTier tier, string nickname) => region.Run(s => s.EntryAnimation.TestPlay(tier, nickname));

    /// <summary>Stops the test play with this id while it plays; a late click stops nothing else.</summary>
    public Task StopTestPlayAsync(string id) => region.Run(s => s.StopTestPlay(id));

    /// <summary>Has the 桌宠页 play a 试演 of <paramref name="show"/>, an id of the 演出表, with its ending or daily action
    /// (<paramref name="variant"/>) and an example nickname. While the 桌宠 is off, the web service is not running or no streaming
    /// software has the page open, none plays, and <see cref="DesktopPetTestEnded"/> says why.</summary>
    public Task TestShowAsync(string show, string? variant, string nickname) => region.Run(s => s.DesktopPet.TestShow(show, variant, nickname));

    /// <summary>Has the 桌宠页 stop its 试演; a show of anything that happened plays on.</summary>
    public Task StopTestShowAsync() => region.Run(s => s.DesktopPet.StopTestShow());

    /// <summary>叫它来: the 捣蛋鬼 comes once her show is over, a 来访 like any. While it cannot, <see cref="GetSummonUpdatesAsync"/>
    /// says why.</summary>
    public Task SummonAsync() => region.Run(s => s.DesktopPet.SummonPrankster());

    /// <summary>Whether the streamer can 叫它来, with why not, and where the 捣蛋鬼 is: the current first, then again each time any
    /// of it may have changed.</summary>
    public IAsyncEnumerable<PranksterSummon> GetSummonUpdatesAsync(CancellationToken cancellationToken = default) =>
        region.SubscribeAsync(s => s.DesktopPet.SummonSubscribers, s => s.DesktopPet.SummonState, cancellationToken);

    /// <summary>Posted from the room connection, which never waits for the web service (ADR 0017).</summary>
    internal void PlayEntry(Entry entry, long receivedAt, CancellationToken roomStopped) =>
        region.Post(s => s.EntryAnimation.Enqueue(entry, receivedAt, roomStopped));

    /// <inheritdoc cref="PlayEntry"/>
    internal void SetDesktopPetRoom(bool connected) => region.Post(s => s.DesktopPet.SetRoom(connected));

    /// <inheritdoc cref="PlayEntry"/>
    internal void SetDesktopPetPk(bool inPk) => region.Post(s => s.DesktopPet.SetPk(inPk));

    /// <inheritdoc cref="PlayEntry"/>
    internal void TellDesktopPet(string name, object data) => region.Post(s => s.DesktopPet.Tell(name, data));

    /// <inheritdoc cref="PlayEntry"/>
    internal void TellDesktopPetDanmaku(Danmaku danmaku) => region.Post(s => s.DesktopPet.TellDanmaku(danmaku));

    /// <summary>Closes the listener and every connection in a last step, without waiting for the serving to wind down as
    /// <see cref="StopAsync"/> does, then stops the region.</summary>
    internal void Stop()
    {
        // A block, as s.Stop() returns the serving's task and Post refuses steps that return one.
        region.Post(s => { s.Stop(); });
        region.Stop();
    }
}
