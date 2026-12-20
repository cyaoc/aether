using System.Threading.Channels;

namespace Aether.Core;

/// <summary>The 送礼动画 region's facade (ADR 0017, 0019): the GUI test-plays and follows each round's result through it, the room
/// connection hands it each 一轮送礼, the web service tells it the settings and how many streaming software have the 送礼动画页 open,
/// and <see cref="GiftAnimationPage"/> pushes what the region hands out and brings back the page's reports.</summary>
public sealed class GiftAnimationFacade
{
    private readonly Region<GiftAnimation> region;
    private readonly Channel<GiftAnimationPush> pushes = Channel.CreateUnbounded<GiftAnimationPush>(new UnboundedChannelOptions { SingleReader = true });

    internal GiftAnimationFacade(Regions regions) =>
        region = regions.Create(timers => new GiftAnimation(timers, regions.Logger, pushes.Writer));

    /// <summary>Each round's result as it changes, from now on.</summary>
    public IAsyncEnumerable<SourcePlayback> GetUpdatesAsync(CancellationToken token = default) => region.SubscribeAsync(s => s.Subscribers, token);

    /// <inheritdoc cref="GiftAnimation.TestPlay"/>
    public Task TestPlayAsync(GiftTier tier, string nickname) => region.Run(s => s.TestPlay(tier, nickname));

    /// <inheritdoc cref="GiftAnimation.StopTestPlay"/>
    public Task StopTestPlayAsync(string id) => region.Run(s => s.StopTestPlay(id));

    /// <summary>What the 送礼动画页 is to be told, in order.</summary>
    internal ChannelReader<GiftAnimationPush> Pushes => pushes.Reader;

    /// <summary>Posted from the room connection, which never waits for this region (ADR 0017): the rounds it ended in one step,
    /// as one step here.</summary>
    internal void Enqueue(IReadOnlyList<GiftRoundEnded> rounds, CancellationToken roomStopped) => region.Post(s => s.Enqueue(rounds, roomStopped));

    /// <summary>Posted by the web service from the step that applies the settings.</summary>
    internal void Apply(Settings settings) => region.Post(s => s.Apply(settings));

    /// <summary>Posted by the web service from each step that changes its status, the 送礼动画页's connections among it, with
    /// their generation by then (<see cref="WebService.GiftAnimationGeneration"/>).</summary>
    internal void SetPage(WebServiceStatus status, int generation) => region.Post(s => s.SetPage(status, generation));

    /// <summary>Posted by the web service once the streaming software sent <paramref name="run"/>'s first batch have all gone.</summary>
    internal void PagesGone(string run) => region.Post(s => s.PagesGone(run));

    internal void Lit(string run, int batch) => region.Post(s => s.Lit(run, batch));

    internal void Ended(string run) => region.Post(s => s.Ended(run));

    internal void Failed(string run, string reason) => region.Post(s => s.Failed(run, reason));

    internal void Stop() => region.Stop();
}
