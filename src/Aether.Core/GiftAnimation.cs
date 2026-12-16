using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Aether.Core;

/// <summary>The 送礼动画 region's state (ADR 0017, 0019): the 一轮送礼 waiting to be lit, the 一场送礼动画 on the 送礼动画页 with its
/// reports and timeouts, and test plays. What the page is to be told goes to <paramref name="page"/>, which
/// <see cref="GiftAnimationPage"/> pushes outside the region; the page's reports come back as steps.</summary>
internal sealed class GiftAnimation(StepTimers timers, ILogger logger, ChannelWriter<SseEvent> page)
{
    private const int FirstBatch = 1;
    // Only a priority (#436): a round waits out its 30 seconds if that is all it gets.
    private static readonly TimeSpan LongWait = TimeSpan.FromSeconds(15);
    private readonly List<Round> waiting = [];
    private Run? current;
    private GiftAnimationSettings? settings;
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

    /// <summary>The next 一批 among the rounds still worth playing, in the order they ended, test plays left out: up to its batch
    /// limit of the rounds of the highest 送礼档 waiting, or of the earliest round's once that one has waited 15 s behind a higher
    /// one, whether a run opens or a batch is lit.</summary>
    internal static Round[] Pick(IReadOnlyList<Round> waiting, TimeProvider time)
    {
        Round[] rounds = [.. waiting.Where(round => !round.Playback.IsTest)];
        if (rounds is not [var earliest, ..]) return [];
        var highest = rounds.Select(round => round.Tier).MaxBy(tier => tier.Value);
        var tier = time.GetElapsedTime(earliest.EndedAt) >= LongWait && earliest.Tier.Value < highest.Value ? earliest.Tier : highest;
        return [.. rounds.Where(round => round.Tier == tier).Take(tier.BatchLimit)];
    }

    public void Apply(Settings applied) => settings = GiftAnimationSettings.Of(applied);

    public void SetPage(WebServiceStatus status)
    {
        service = status;
        if (status.GiftAnimationConnections == 0 && current is { } playing) Abandon(playing, PlaybackState.NoReport, "推流软件已全部断开");
    }

    /// <summary>Plays each round's 场景 by the switch and thresholds of the settings applied last; a round short of every threshold
    /// plays none. The rounds that ended at the same moment come together, so the run they open picks from all of them.</summary>
    public void Enqueue(IReadOnlyList<GiftRoundEnded> rounds, CancellationToken roomStopped)
    {
        if (settings is not { Enabled: true } applied) return;
        foreach (var round in rounds)
            if (GiftTier.FromSpend(round.Spend, applied.Thresholds) is { } tier)
                Admit(new(new(Ids.New(), round.Uid, tier.Scene, false, PlaybackState.Queued, null, round.Nickname, PlaybackSource.Gift,
                    $"这一轮投入 {Battery.Text(round.Spend)}"), tier, round.Nickname, round.EndedTimestamp, roomStopped));
        Next();
    }

    /// <summary>Plays <paramref name="tier"/> once with <paramref name="nickname"/>, whatever the switch says.</summary>
    public void TestPlay(GiftTier tier, string nickname)
    {
        Admit(new(new(Ids.New(), 0, tier.Scene, true, PlaybackState.Queued, null, null, PlaybackSource.Gift, nickname),
            tier, nickname, timers.Time.GetTimestamp(), CancellationToken.None));
        Next();
    }

    /// <summary>Stops the test play with this id until the page says it ended; a late click stops nothing else.</summary>
    public void StopTestPlay(string id)
    {
        if (current is { Batch: [{ Playback: { IsTest: true } test }] } playing && test.Id == id) Abandon(playing, PlaybackState.Stopped, null);
    }

    /// <summary>The page lit the run's batch: the page is told the next batch, of any 送礼档, picked from the rounds ended by now,
    /// and the lit batch has played; or the page is told that nothing follows, and the lit batch plays on through the run's exit
    /// until the page says it ended.</summary>
    public void Lit(string run, int batch)
    {
        if (current is not { Lit: false } playing || playing.Id != run || batch != playing.Number) return;
        Drop();
        // Nothing follows a test play.
        if (playing.Batch is not [{ Playback.IsTest: true }] && Pick(waiting, timers.Time) is [_, ..] next)
        {
            Settle(playing, PlaybackState.Completed);
            Turn(playing, next);
        }
        else
        {
            playing.Lit = true;
            page.TryWrite(new("last", new { run, batch }));
            Wait(playing);
        }
    }

    public void Ended(string run)
    {
        if (current is not { Lit: true } playing || playing.Id != run) return;
        Settle(playing, PlaybackState.Completed);
        Finish(playing);
    }

    public void Failed(string run, string reason)
    {
        if (current is { } playing && playing.Id == run) Abandon(playing, PlaybackState.Failed, reason);
    }

    private void Admit(Round round)
    {
        if (PlaybackSource.WhyNotQueued(service, service.GiftAnimationConnections) is { } reason)
        {
            Publish(round, PlaybackState.Skipped, reason);
            return;
        }
        Publish(round, PlaybackState.Queued);
        waiting.Add(round);
    }

    /// <summary>Once nothing plays, opens a run with the first batch of the rounds still worth playing.</summary>
    private void Next()
    {
        if (current is not null || settings is not { } applied) return;
        Drop();
        // A test play plays alone.
        Round[] batch = waiting is [{ Playback.IsTest: true } test, ..] ? [test] : Pick(waiting, timers.Time);
        if (batch is [_, ..]) Start(batch, applied);
    }

    /// <summary>Takes the rounds no longer worth playing off the queue, telling why.</summary>
    private void Drop()
    {
        foreach (var round in waiting.ToArray())
            if (PlaybackSource.WhySkipped(round.RoomStopped, timers.Time.GetElapsedTime(round.EndedAt), service.GiftAnimationConnections) is { } reason)
            {
                waiting.Remove(round);
                Publish(round, PlaybackState.Skipped, reason);
            }
    }

    private void Start(Round[] batch, GiftAnimationSettings applied)
    {
        var run = current = new(batch);
        // The first batch carries what the page keeps for the whole run.
        Push(run, new { run = run.Id, batch = run.Number, tier = batch[0].Tier.Value, names = Names(batch), fps = applied.Fps, volume = applied.Volume,
            thanksSingle = applied.ThanksSingle, thanksJoint = applied.ThanksJoint, blessing = applied.Blessing });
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
        run.Timer = timers.Start(PlaybackSource.ReportWait, () =>
        {
            if (current == run && run.Number == number && run.Lit == lit) Abandon(run, PlaybackState.NoReport, PlaybackSource.NoReport);
        });
    }

    /// <summary>Ends the run before the page said it ended: the batch on the page gets <paramref name="state"/>, every page is
    /// told to stop, and the rounds still waiting open the next run.</summary>
    private void Abandon(Run run, PlaybackState state, string? reason)
    {
        Settle(run, state, reason);
        page.TryWrite(new("stop", new { run = run.Id }));
        Finish(run);
    }

    /// <summary>The batch on the page gets <paramref name="state"/>, unless it is lit: a lit batch has played, whatever cuts its
    /// exit short.</summary>
    private void Settle(Run run, PlaybackState state, string? reason = null)
    {
        foreach (var round in run.Batch) Publish(round, run.Lit ? PlaybackState.Completed : state, run.Lit ? null : reason);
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

/// <summary>The 送礼动画 settings the region plays by: the switch and thresholds a round ends under, and what a run's first batch
/// carries for the page to keep.</summary>
internal sealed record GiftAnimationSettings(bool Enabled, IReadOnlyList<int> Thresholds, int Fps, int Volume, string ThanksSingle, string ThanksJoint,
    string Blessing)
{
    public static GiftAnimationSettings Of(Settings settings) => new(settings.GiftAnimationEnabled.Value,
        [.. settings.GiftAnimationThresholds.Select(threshold => threshold.Value)], settings.GiftAnimationFps.Value, settings.GiftAnimationVolume.Value,
        settings.GiftAnimationThanksSingle.Value, settings.GiftAnimationThanksJoint.Value, settings.GiftAnimationBlessing.Value);

    /// <summary>A record compares its list by reference, so the thresholds are compared on their own.</summary>
    public bool Same(GiftAnimationSettings other) => Thresholds.SequenceEqual(other.Thresholds) && this with { Thresholds = other.Thresholds } == other;
}
