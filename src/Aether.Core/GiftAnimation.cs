using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Aether.Core;

/// <summary>The 送礼动画 region's state (ADR 0017, 0019): the 一轮送礼 waiting to be lit, the 一场送礼动画 on the 送礼动画页 with its
/// reports and timeouts, and test plays. What the page is to be told goes to <paramref name="page"/>, which
/// <see cref="GiftAnimationPage"/> pushes outside the region; the page's reports come back as steps.</summary>
internal sealed class GiftAnimation(StepTimers timers, ILogger logger, ChannelWriter<SseEvent> page)
{
    private const string NoPage = "没有推流软件连着";
    private const int FirstBatch = 1;
    private static readonly TimeSpan QueueWait = TimeSpan.FromSeconds(30), ReportWait = TimeSpan.FromMinutes(2);
    private readonly List<Round> waiting = [];
    private Run? current;
    private Settings? settings;
    private WebServiceStatus service = new(false, 0, 0, 0, 0);

    /// <summary>One 一轮送礼 or test play: what the recent-playback list shows of it, and what its 30 seconds count from.</summary>
    internal sealed record Round(SourcePlayback Playback, GiftTier Tier, string Name, long EndedAt, CancellationToken RoomStopped);

    /// <summary>The 一场送礼动画 on the page: the 一批 it shows, and the 2 minutes it has to answer what it was last told.</summary>
    private sealed class Run(Round[] batch)
    {
        public string Id { get; } = Ids.New();
        public Round[] Batch { get; set; } = batch;
        public int Number { get; set; } = FirstBatch;
        // The last batch is lit, and the page was told nothing follows.
        public bool Lit { get; set; }
        public ITimer? Timer { get; set; }
    }

    public Subscribers<SourcePlayback> Subscribers { get; } = new();

    /// <summary>The next 一批 among the rounds still worth playing, in the order they ended: up to its 送礼档's batch limit of the
    /// rounds of the first one's 送礼档, or once <paramref name="lit"/>'s batch is lit, of its own. A 送礼档 of one name a batch,
    /// 星愿之树, plays each round whole, and a test play plays alone.</summary>
    internal static Round[] Pick(IReadOnlyList<Round> waiting, Round? lit)
    {
        if (lit is { Playback.IsTest: true } or { Tier.BatchLimit: 1 } || (lit ?? waiting.FirstOrDefault()) is not { } first) return [];
        if (first.Playback.IsTest) return [first];
        return [.. waiting.Where(round => round.Tier == first.Tier && !round.Playback.IsTest).Take(first.Tier.BatchLimit)];
    }

    public void Apply(Settings applied) => settings = applied;

    public void SetPage(WebServiceStatus status)
    {
        service = status;
        if (status.GiftAnimationConnections == 0 && current is { } playing) Abandon(playing, PlaybackState.NoReport, "推流软件已全部断开");
    }

    /// <summary>Plays the round's 场景 by the switch and thresholds of the settings applied last; a round short of every threshold
    /// plays none.</summary>
    public void Enqueue(GiftRoundEnded round, CancellationToken roomStopped)
    {
        if (settings is not { GiftAnimationEnabled.Value: true } applied) return;
        if (GiftTier.FromSpend(round.Spend, [.. applied.GiftAnimationThresholds.Select(field => field.Value)]) is not { } tier) return;
        Admit(new(new(Ids.New(), round.Uid, tier.Scene, false, PlaybackState.Queued, null, round.Nickname, PlaybackSource.Gift,
            $"这一轮投入 {Battery.Text(round.Spend)}"), tier, round.Nickname, round.EndedTimestamp, roomStopped));
    }

    /// <summary>Plays <paramref name="tier"/> once with <paramref name="nickname"/>, whatever the switch says.</summary>
    public void TestPlay(GiftTier tier, string nickname) =>
        Admit(new(new(Ids.New(), 0, tier.Scene, true, PlaybackState.Queued, null, null, PlaybackSource.Gift, nickname),
            tier, nickname, timers.Time.GetTimestamp(), CancellationToken.None));

    /// <summary>Stops the test play with this id while its name is being lit; a late click stops nothing else.</summary>
    public void StopTestPlay(string id)
    {
        if (current is { Lit: false, Batch: [{ Playback: { IsTest: true } test }] } playing && test.Id == id) Abandon(playing, PlaybackState.Stopped, null);
    }

    /// <summary>The page lit the run's batch: its rounds have played, and the page is told the next batch of the scene, picked
    /// from the rounds ended by now, or that nothing follows.</summary>
    public void Lit(string run, int batch)
    {
        if (current is not { Lit: false } playing || playing.Id != run || batch != playing.Number) return;
        foreach (var round in playing.Batch) Publish(round, PlaybackState.Completed);
        Drop();
        if (Pick(waiting, playing.Batch[0]) is [_, ..] next) Turn(playing, next);
        else
        {
            playing.Lit = true;
            page.TryWrite(new("last", new { run, batch }));
            Wait(playing);
        }
    }

    public void Ended(string run)
    {
        if (current is { Lit: true } playing && playing.Id == run) Finish(playing);
    }

    public void Failed(string run, string reason)
    {
        if (current is { } playing && playing.Id == run) Abandon(playing, PlaybackState.Failed, reason);
    }

    private void Admit(Round round)
    {
        var reason = !service.Running ? service.Error ?? "网页服务未运行" : service.GiftAnimationConnections == 0 ? NoPage : null;
        if (reason is not null)
        {
            Publish(round, PlaybackState.Skipped, reason);
            return;
        }
        Publish(round, PlaybackState.Queued);
        waiting.Add(round);
        // A step of its own, after the rounds already handed over: those ending at the same moment open a run together.
        timers.Post(Next);
    }

    /// <summary>Once nothing plays, opens a run with the first batch of the rounds still worth playing.</summary>
    private void Next()
    {
        if (current is not null || settings is not { } applied) return;
        Drop();
        if (Pick(waiting, null) is [_, ..] batch) Start(batch, applied);
    }

    /// <summary>Takes the rounds no longer worth playing off the queue, telling why.</summary>
    private void Drop()
    {
        foreach (var round in waiting.ToArray())
            if (SkipReason(round) is { } reason)
            {
                waiting.Remove(round);
                Publish(round, PlaybackState.Skipped, reason);
            }
    }

    // The room's ending first: a round from an ended room connection reports that, not its wait.
    private string? SkipReason(Round round) =>
        round.RoomStopped.IsCancellationRequested ? "直播间连接结束"
        : timers.Time.GetElapsedTime(round.EndedAt) > QueueWait ? "排队超过 30 秒"
        : service.GiftAnimationConnections == 0 ? NoPage : null;

    private void Start(Round[] batch, Settings applied)
    {
        var run = current = new(batch);
        // The first batch carries what the page keeps for the whole run.
        Push(run, new { run = run.Id, batch = run.Number, tier = batch[0].Tier.Value, names = Names(batch),
            fps = applied.GiftAnimationFps.Value, volume = applied.GiftAnimationVolume.Value, thanksSingle = applied.GiftAnimationThanksSingle.Value,
            thanksJoint = applied.GiftAnimationThanksJoint.Value, blessing = applied.GiftAnimationBlessing.Value });
    }

    private void Turn(Run run, Round[] batch)
    {
        run.Batch = batch;
        run.Number++;
        Push(run, new { run = run.Id, batch = run.Number, tier = batch[0].Tier.Value, names = Names(batch) });
    }

    private static string[] Names(Round[] batch) => [.. batch.Select(round => round.Name)];

    /// <summary>Tells the page to light the run's batch, whose rounds leave the queue to play.</summary>
    private void Push(Run run, object message)
    {
        waiting.RemoveAll(run.Batch.Contains);
        page.TryWrite(new(null, message));
        foreach (var round in run.Batch) Publish(round, PlaybackState.Playing);
        Wait(run);
    }

    /// <summary>Gives the page 2 minutes to answer what it was last told.</summary>
    private void Wait(Run run)
    {
        var (number, lit) = (run.Number, run.Lit);
        run.Timer?.Dispose();
        run.Timer = timers.Start(ReportWait, () =>
        {
            if (current == run && run.Number == number && run.Lit == lit) Abandon(run, PlaybackState.NoReport, "等了 2 分钟");
        });
    }

    /// <summary>Ends the run before the page said it ended: the batch not yet lit gets <paramref name="state"/>, every page is told
    /// to stop, and the rounds still waiting open the next run.</summary>
    private void Abandon(Run run, PlaybackState state, string? reason)
    {
        if (!run.Lit)
            foreach (var round in run.Batch) Publish(round, state, reason);
        page.TryWrite(new("stop", new { run = run.Id }));
        Finish(run);
    }

    private void Finish(Run run)
    {
        run.Timer?.Dispose();
        current = null;
        Next();
    }

    private void Publish(Round round, PlaybackState state, string? reason = null)
    {
        var update = round.Playback with { State = state, Reason = reason };
        PlaybackSource.Log(logger, update);
        Subscribers.Publish(update);
    }
}
