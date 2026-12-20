using Microsoft.Extensions.Logging;

namespace Aether.Core;

/// <summary>One playback source's pending viewers, test play and result reporting, in the web service region.</summary>
public sealed class PlaybackSource
{
    private readonly WebService service;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;
    private readonly string name;
    private readonly bool onePerViewer;
    private readonly HashSet<long> pendingViewers = [];
    private string? playingTest;
    public const string Entry = "进场动画", Gift = "送礼动画", Welcome = "欢迎动画";
    public const string PreviousPending = "上一个还没播完";
    internal const string NoPage = "没有推流软件连着", NoReport = "等了 2 分钟";
    /// <summary>How long every animation waits for a page to answer what it was told.</summary>
    internal static readonly TimeSpan ReportWait = TimeSpan.FromMinutes(2);
    // How long every animation waits in its queue at most, from when it came.
    private static readonly TimeSpan QueueWait = TimeSpan.FromSeconds(30);

    internal PlaybackSource(WebService service, TimeProvider timeProvider, ILogger logger, string name, bool onePerViewer)
    {
        this.service = service;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.name = name;
        this.onePerViewer = onePerViewer;
    }

    internal void StopTestPlay(string id)
    {
        if (playingTest == id) service.Video.End(id, PlaybackState.Stopped);
    }

    internal void TestPlay(PlaybackContent.Animation content) => Enqueue(0, null, content, content.Nickname, timeProvider.GetTimestamp(), CancellationToken.None, true);

    internal void Enqueue(long uid, string? nickname, PlaybackContent content, string triggerReason, long receivedAt, CancellationToken roomStopped, bool isTest = false)
    {
        if (!isTest && onePerViewer && !pendingViewers.Add(uid))
        {
            Publish(new(Ids.New(), uid, content.Summary, false, PlaybackState.Skipped, PreviousPending, nickname, name, triggerReason));
            return;
        }
        service.Video.Enqueue(content, name, receivedAt, roomStopped,
            playback =>
            {
                if (!isTest && playback.State is not (PlaybackState.Queued or PlaybackState.Playing)) pendingViewers.Remove(uid);
                if (isTest && playback.State == PlaybackState.Playing) playingTest = playback.Id;
                else if (playingTest == playback.Id) playingTest = null;
                Publish(new(playback.Id, uid, content.Summary, isTest, playback.State, playback.Reason, nickname, name, triggerReason));
            });
    }

    private void Publish(SourcePlayback update)
    {
        Log(logger, update);
        service.Publish(update);
    }

    /// <summary>Why no animation queues for a page that <paramref name="connections"/> streaming software have open, the 送礼动画's
    /// included; null when it can.</summary>
    internal static string? WhyNotQueued(WebServiceStatus status, int connections) =>
        !status.Running ? status.Error ?? "网页服务未运行" : connections == 0 ? NoPage : null;

    /// <summary>Why a queued animation is skipped at its turn, the 送礼动画's included; null when it plays. The room's ending first:
    /// one from an ended room connection reports that, not its wait.</summary>
    internal static string? WhySkipped(CancellationToken roomStopped, TimeSpan waited, int connections) =>
        roomStopped.IsCancellationRequested ? "直播间连接结束" : waited > QueueWait ? "排队超过 30 秒" : connections == 0 ? NoPage : null;

    /// <summary>How every animation logs a viewer's playback as it changes, the 送礼动画's included.</summary>
    internal static void Log(ILogger logger, SourcePlayback update) =>
        logger.Log(update.State is PlaybackState.Failed or PlaybackState.NoReport ? LogLevel.Warning : LogLevel.Information,
            "[{Source} {PlaybackId}] 观众 {Uid}，{Content}，{TriggerReason}，试播={IsTest}：{Progress} {Reason}",
            update.Source, update.Id, update.Uid, update.ContentSummary, update.TriggerReason, update.IsTest, update.Progress, update.Reason);
}
