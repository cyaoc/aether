using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using WelcomeRejection = Aether.Core.Welcome.Rejection;
using WelcomeResult = Aether.Core.Welcome.Result;

namespace Aether.Core;

/// <summary>One room connection's 发送队列: blind box queries, announcements and welcomes, paced to avoid B站's rate limits.
/// Reconnects keep it, pacing included; the end of the room connection clears it. Part of the room connection region's state
/// (ADR 0017): only its steps touch it, the sending loop's included, and its quiet windows post theirs with the timers of
/// <paramref name="frames"/>.</summary>
internal sealed class SendQueue(Frames frames, ILogger logger, TimeSpan interval, ChannelWriter<WatchUpdate> output)
{
    private static readonly TimeSpan SameTextWindow = TimeSpan.FromSeconds(5);
    // A timer accepts at most uint.MaxValue - 1 milliseconds, even for a valid longer setting.
    private static readonly TimeSpan MaxWait = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
    private static readonly TimeSpan WelcomeLifetime = TimeSpan.FromSeconds(30);
    // Process-wide, so a shell that keeps items across room connections never sees an id twice.
    private static long nextId;
    private readonly TimeProvider time = frames.Timers.Time;

    /// <summary>One queued send, addressed to a viewer.</summary>
    internal abstract record Item(long Id, long Uid, string Nickname);
    /// <summary>A 盲盒查询 reply, pointing to the keyword danmaku it answers.</summary>
    internal sealed record Query(long Id, Danmaku Trigger, BlindBoxPeriod Period) : Item(Id, Trigger.Uid, Trigger.Nickname);
    /// <summary>A 盲盒播报, whose text comes from the viewer's 一轮盲盒 as it stands when sent.</summary>
    internal sealed record Announcement(long Id, long Uid, string Nickname) : Item(Id, Uid, Nickname);
    /// <summary>A 进场欢迎, whose text was fixed when queued.</summary>
    internal sealed record Welcome(long Id, long Uid, string Nickname, long ReceivedAt, WelcomeResult Result)
        : Item(Id, Uid, Nickname);

    /// <summary>A send's turn: its text as it stands, and what the sending loop awaits outside the region while it is still held
    /// back, by the pacing rules or, for a 盲盒播报, by the frame being handled, which may bring more of its boxes. A turn that
    /// waits sends nothing; the turn after the wait can bring another text. An announcement's turn reports the first Reported
    /// boxes of its 一轮盲盒; a query's text is of the Tally it read.</summary>
    internal sealed record Turn(Item Item, int? Reported, string Text, Func<CancellationToken, Task>? Wait, BlindBoxTally? Tally);

    private sealed class Round(Announcement item)
    {
        public Announcement Item = item;
        // In the order received: an announcement reports those it found, and boxes received while it was sent come after them.
        public readonly List<Gift> Boxes = [];
        public QuietTimer Timer = null!;
        public bool Queued;
    }

    // ponytail: unbounded in memory; add a capacity policy if keyword floods become a problem.
    private readonly Channel<Item> pending = Channel.CreateUnbounded<Item>(
        new UnboundedChannelOptions { SingleReader = true });
    // Each viewer's waiting 盲盒查询 per period, which later asks for that period merge into.
    private readonly Dictionary<(long Uid, BlindBoxPeriod Period), Query> waitingQueries = [];
    private readonly Dictionary<long, Round> rounds = [];
    private long? lastSendEnded;
    private readonly Dictionary<string, long> sendEndedByText = [];
    private bool rateLimitRetryOwed;

    /// <summary>What the sending loop awaits outside the region until an item is queued. Only the wait goes out: the channel
    /// is safe across threads, and only steps take items off it.</summary>
    public Func<CancellationToken, ValueTask<bool>> WaitForItem => pending.Reader.WaitToReadAsync;

    /// <summary>Queues a 盲盒查询 reply to <paramref name="trigger"/>'s viewer, unless one for this period is already waiting (the asks merge
    /// into the first).</summary>
    public void Enqueue(Danmaku trigger, BlindBoxPeriod period)
    {
        if (waitingQueries.TryGetValue((trigger.Uid, period), out var waiting))
        {
            logger.LogDebug("[发送队列 {ItemId}，{Kind}] 观众 {Nickname}（{Uid}）再次触发，合并到这一项",
                waiting.Id, Describe(waiting).Name, trigger.Nickname, trigger.Uid);
            return;
        }
        var query = new Query(Interlocked.Increment(ref nextId), trigger, period);
        waitingQueries.Add((trigger.Uid, period), query);
        Queue(query);
    }

    /// <summary>Reports a rejected 进场欢迎 or queues one whose text is fixed now; welcomes never merge.</summary>
    public void EnqueueWelcome(long uid, string nickname, long receivedAt, WelcomeResult result)
    {
        var item = new Welcome(Interlocked.Increment(ref nextId), uid, nickname, receivedAt, result);
        if (result.RejectionReason is { } reason) Report(item, SendQueueItemState.NotQueued, result.Text, reason: reason);
        else Queue(item);
    }

    // Report before exposing the item to the sender, so Queued always precedes Sending.
    private void Queue(Item item)
    {
        Report(item, SendQueueItemState.Queued, (item as Welcome)?.Result.Text);
        pending.Writer.TryWrite(item);
    }

    /// <summary>The kind shells get, and the names the log gives it and its send.</summary>
    private static (SendQueueItemKind Kind, string Name, string Action) Describe(Item item) => item switch
    {
        Query query => (SendQueueItemKind.BlindBoxQuery, query.Period.Name() + "盲盒查询", "回复"),
        Welcome => (SendQueueItemKind.Welcome, "进场欢迎", "欢迎"),
        _ => (SendQueueItemKind.BlindBoxAnnouncement, "盲盒播报", "播报")
    };

    /// <summary>Reports one step of the item's progress to shells and writes its log line, both carrying the item's id.</summary>
    /// <param name="text">The text queued, sent or tried; a Discarded update leaves it out, so shells keep what Sending showed.</param>
    private void Report(Item item, SendQueueItemState state, string? text = null, string? reason = null,
        double? retrySeconds = null, Exception? failure = null)
    {
        var (kind, name, action) = Describe(item);
        var welcome = (item as Welcome)?.Result;
        switch (state)
        {
            case SendQueueItemState.Queued when welcome is not null:
                logger.LogInformation("[发送队列 {ItemId}，{Kind}] 进队：观众 {Nickname}（{Uid}），命中{Condition}{Value}",
                    item.Id, name, item.Nickname, item.Uid, welcome.ConditionName, welcome.Value ?? "");
                break;
            case SendQueueItemState.Queued:
                logger.LogInformation("[发送队列 {ItemId}，{Kind}] 进队：观众 {Nickname}（{Uid}）", item.Id, name, item.Nickname, item.Uid);
                break;
            case SendQueueItemState.NotQueued when welcome?.RejectedBecause == WelcomeRejection.EmptyText:
                logger.LogWarning("[发送队列 {ItemId}，{Kind}] 没进队：观众 {Nickname}（{Uid}），命中{Condition}{Value}，但欢迎语拼出来是空的",
                    item.Id, name, item.Nickname, item.Uid, welcome.ConditionName, welcome.Value ?? "");
                break;
            case SendQueueItemState.NotQueued when welcome?.RejectedBecause == WelcomeRejection.TooLong:
                logger.LogWarning("[发送队列 {ItemId}，{Kind}] 没进队：观众 {Nickname}（{Uid}），命中{Condition}{Value}，但欢迎语固定部分计数为 {Length}，超过上限 {Limit}",
                    item.Id, name, item.Nickname, item.Uid, welcome.ConditionName, welcome.Value ?? "", welcome.Length, welcome.DanmakuLengthLimit);
                break;
            case SendQueueItemState.Sending:
                logger.LogDebug("[发送队列 {ItemId}，{Kind}] 开始发送：{Action}观众 {Nickname}（{Uid}）：{Message}",
                    item.Id, name, action, item.Nickname, item.Uid, text);
                break;
            case SendQueueItemState.Sent:
                logger.LogInformation("[发送队列 {ItemId}，{Kind}] 发送弹幕成功：{Action}观众 {Nickname}（{Uid}）：{Message}",
                    item.Id, name, action, item.Nickname, item.Uid, text);
                break;
            case SendQueueItemState.WaitingToRetry:
                logger.LogWarning("[发送队列 {ItemId}，{Kind}] {Error}，{Seconds} 秒后重试观众 {Nickname}（{Uid}）的{Action}",
                    item.Id, name, reason, retrySeconds, item.Nickname, item.Uid, action);
                break;
            case SendQueueItemState.Discarded when failure is not null:
                logger.LogWarning(failure, "[发送队列 {ItemId}，{Kind}] 发送弹幕失败，已丢弃：{Action}观众 {Nickname}（{Uid}）：{Message}；{Error}",
                    item.Id, name, action, item.Nickname, item.Uid, text, reason);
                break;
            case SendQueueItemState.Discarded:
                logger.LogInformation("[发送队列 {ItemId}，{Kind}] {Reason}，已丢弃：{Action}观众 {Nickname}（{Uid}）",
                    item.Id, name, reason, action, item.Nickname, item.Uid);
                break;
        }
        output.TryWrite(new SendQueueUpdate(item.Id, time.GetLocalNow(), kind, state, item.Uid, item.Nickname)
        {
            Text = state == SendQueueItemState.Discarded ? null : text,
            QueryPeriod = (item as Query)?.Period.Name(),
            WelcomeCondition = welcome?.Condition, WelcomeValue = welcome?.Value,
            Reason = reason, RetrySeconds = retrySeconds
        });
    }

    /// <summary>Records a whole gift message; <paramref name="save"/> returns whether a gift was newly recorded as a 盲盒 to
    /// announce, which then joins its viewer's 一轮盲盒.</summary>
    public void Record(IEnumerable<Gift> gifts, long receivedAt, Func<Gift, bool> save)
    {
        // One step, so neither a deadline nor a send's turn splits this message.
        foreach (var gift in gifts)
            if (save(gift)) Add(gift, receivedAt);
    }

    private void Add(Gift box, long receivedAt)
    {
        if (!rounds.TryGetValue(box.Uid, out var round))
        {
            round = new(new(Interlocked.Increment(ref nextId), box.Uid, box.Nickname));
            rounds.Add(box.Uid, round);
            round.Timer = new QuietTimer(frames, () =>
            {
                if (!round.Queued)
                {
                    round.Queued = true;
                    Queue(round.Item);
                }
            });
        }
        round.Item = round.Item with { Nickname = box.Nickname };
        round.Boxes.Add(box);
        round.Timer.Reset(receivedAt);
    }

    /// <summary>Counts and clears pending queries, welcomes and rounds, including rounds still waiting for silence.</summary>
    public int Clear()
    {
        var dropped = waitingQueries.Count + rounds.Count;
        while (pending.Reader.TryRead(out var item))
            if (item is Welcome) dropped++;
        waitingQueries.Clear();
        foreach (var round in rounds.Values) round.Timer.Dispose();
        rounds.Clear();
        return dropped;
    }

    /// <summary>The next send's turn, null when there is none or an expired welcome was dropped instead; a turn that need not
    /// wait is reported as Sending. <paramref name="tally"/> reads a query's 盲盒统计, and its failure ends the room connection.
    /// </summary>
    public Turn? TakeTurn(Func<Query, BlindBoxTally?> tally)
    {
        // Peek, and take the item off only once its send has ended: a reconnect keeps an interrupted one, the end of
        // the room connection counts it as dropped, and a first rate limit keeps it at the head for its one retry.
        if (!pending.Reader.TryPeek(out var item) || DiscardExpiredWelcome(item)) return null;
        int? reported = null;
        if (item is Announcement)
        {
            var round = rounds[item.Uid];
            (item, reported) = (round.Item, round.Boxes.Count);
        }
        var tallied = item is Query asked ? tally(asked) : null;
        var text = item switch
        {
            Query query => BlindBoxTally.Reply(tallied, query.Period),
            Welcome welcome => welcome.Result.Text,
            _ => BlindBoxTally.Announcement(BlindBoxTally.Of(rounds[item.Uid].Boxes))
        };
        var wait = TurnWait(item, text);
        if (wait is null) Report(item, SendQueueItemState.Sending, text);
        return new(item, reported, text, wait, tallied);
    }

    /// <summary>Counts a send that has ended: even a failed or interrupted request may have reached B站, so both pacing rules
    /// count it.</summary>
    public void CountSend(string text)
    {
        var ended = time.GetTimestamp();
        lastSendEnded = ended;
        foreach (var (previousText, previousEnd) in sendEndedByText.ToArray())
            if (time.GetElapsedTime(previousEnd, ended) >= SameTextWindow) sendEndedByText.Remove(previousText);
        sendEndedByText[text] = ended;
    }

    /// <summary>Ends the turn of a send that was not interrupted: a first rate limit keeps it at the head for its one retry;
    /// otherwise it was sent or is given up, and returns what the 桌宠 is told of it: an announcement the 一轮盲盒 it reported
    /// (BlindBoxResult), a query its 账单卡 (BlindBoxQueryResult).</summary>
    public object? EndTurn(Turn turn, Exception? failure)
    {
        // ponytail: one retry, no backoff; back off if B站's limits turn out to outlast both pacing rules.
        if (failure is DanmakuRateLimitedException && !rateLimitRetryOwed)
        {
            rateLimitRetryOwed = true;
            var retrySeconds = Math.Max(interval.TotalSeconds, SameTextWindow.TotalSeconds);
            Report(turn.Item, SendQueueItemState.WaitingToRetry, reason: failure.Message, retrySeconds: retrySeconds);
            return null;
        }
        rateLimitRetryOwed = false;
        var announced = failure is null
            ? Finish(turn.Item, turn.Reported, SendQueueItemState.Sent, turn.Text)
            : Finish(turn.Item, turn.Reported, SendQueueItemState.Discarded, turn.Text, failure.Message, failure);
        if (announced is not null) return announced;
        return turn.Item is Query query ? BlindBoxQueryResult.Of(query, turn.Tally) : null;
    }

    private bool DiscardExpiredWelcome(Item item)
    {
        if (item is not Welcome welcome || time.GetElapsedTime(welcome.ReceivedAt) < WelcomeLifetime) return false;
        rateLimitRetryOwed = false;
        var reason = FormattableString.Invariant($"欢迎已过期，进场已满 {WelcomeLifetime.TotalSeconds} 秒");
        Finish(item, null, SendQueueItemState.Discarded, reason: reason);
        return true;
    }

    private Func<CancellationToken, Task>? TurnWait(Item item, string text)
    {
        if (item is Announcement && frames.Handling)
        {
            logger.LogDebug("[发送队列 {ItemId}，{Kind}] 数据包还没处理完，处理完再播报观众 {Nickname}（{Uid}）",
                item.Id, Describe(item).Name, item.Nickname, item.Uid);
            return frames.WaitForEnd();
        }
        var remaining = lastSendEnded is { } last ? interval - time.GetElapsedTime(last) : TimeSpan.Zero;
        if (sendEndedByText.TryGetValue(text, out var previousEnd))
        {
            var sameTextRemaining = SameTextWindow - time.GetElapsedTime(previousEnd);
            if (sameTextRemaining > remaining) remaining = sameTextRemaining;
        }
        var wait = TimeSpan.FromTicks(Math.Clamp(remaining.Ticks, 0, MaxWait.Ticks));
        // Only the clock goes out with the wait, not the queue (ADR 0017).
        var clock = time;
        return wait == TimeSpan.Zero ? null : cancel => Task.Delay(wait, clock, cancel);
    }

    private BlindBoxResult? Finish(Item item, int? reported, SendQueueItemState outcome, string? text = null, string? reason = null,
        Exception? failure = null)
    {
        pending.Reader.TryRead(out _);
        // In the same step, so the outcome precedes the next round's Queued and a later ask gets an item of its own.
        Report(item, outcome, text, reason, failure: failure);
        if (reported is { } count)
        {
            // Sent or given up, what this attempt reported is over either way; nothing carries into the next round.
            var round = rounds[item.Uid];
            var done = round.Boxes[..count];
            round.Boxes.RemoveRange(0, count);
            if (round.Boxes.Count == 0)
            {
                round.Timer.Dispose();
                rounds.Remove(item.Uid);
            }
            else
            {
                // Gifts received while the request was in flight start the next round.
                round.Item = round.Item with { Id = Interlocked.Increment(ref nextId) };
                round.Queued = false;
                // Their quiet may have come in flight and queued nothing: it is waited out again from the last of them.
                round.Timer.Reset(round.Timer.LastReceived);
            }
            return BlindBoxResult.Of(item.Uid, item.Nickname, done);
        }
        if (item is Query query) waitingQueries.Remove((query.Uid, query.Period));
        return null;
    }
}
