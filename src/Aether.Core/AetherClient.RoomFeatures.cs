using Microsoft.Extensions.Logging;

namespace Aether.Core;

public sealed partial class AetherClient
{
    /// <summary>The lottery rides along in its own region, which takes each event without the room waiting for it.</summary>
    private sealed class LotteryFeature(LotteryFacade lottery, long roomId) : IRoomFeature
    {
        public void Handle(RoomEvent e)
        {
            switch (e)
            {
                case TransportConnected:
                    lottery.Connect(roomId);
                    break;
                case DanmakuProtocol.DanmakuReceived received:
                    lottery.Receive(roomId, received.Danmaku);
                    break;
                case TransportDisconnected:
                    lottery.Disconnect(roomId);
                    break;
                case RoomConnectionEnded:
                    lottery.EndRoom(roomId);
                    break;
            }
        }
    }

    /// <summary>A room connection region's state (ADR 0017): the frame being handled, the features and the 发送队列 they share,
    /// touched only in its steps. An event is one step, which every feature handles in turn.</summary>
    private sealed class RoomConnectionState(Frames frames, SendQueue sendQueue, IReadOnlyList<IRoomFeature> features)
    {
        public Frames Frames => frames;

        public SendQueue SendQueue => sendQueue;

        public void Handle(RoomEvent e)
        {
            foreach (var feature in features) feature.Handle(e);
        }
    }

    /// <summary>Where a 一轮送礼 reports: the watch takes its end, and the 送礼动画 the rounds ending in one step
    /// <paramref name="Together"/>; the 桌宠 the gifts of each message and its end, and each 大航海; and
    /// <paramref name="BlindBoxes"/> the result of its 盲盒 as it ends, none while a 盲盒播报 reports them.</summary>
    private sealed record GiftRoundReports(Action<GiftRoundEnded> Ended, Action<IReadOnlyList<GiftRoundEnded>> Together,
        Action<string, object> TellDesktopPet, Action<BlindBoxResult>? BlindBoxes);

    private sealed class GiftRoundFeature(Frames frames, ILogger logger, long roomId, GiftRoundReports reports) : IRoomFeature
    {
        private readonly TimeProvider time = frames.Timers.Time;
        private sealed class Round(long uid)
        {
            public long Uid = uid;
            public string Nickname = "";
            public long Spend;
            // The 桌宠's part, in the order received: its 大航海 play on their own.
            public readonly List<Gift> Gifts = [];
            public QuietTimer Timer = null!;
        }
        // In the order they began.
        private readonly OrderedDictionary<long, Round> rounds = [];
        // A push B站 repeats counts once, as the 收礼记录 writes it once, so a round's boxes are the ones its 盲盒播报 reports, and a
        // 大航海 goes into the 桌宠's chest once.
        // shortcut: the tids are kept for the whole room connection; forget old ones if a connection lasting days holds too many.
        private readonly HashSet<string> tids = [];

        public void Handle(RoomEvent e)
        {
            if (e is RoomConnectionEnded)
            {
                foreach (var round in rounds.Values) round.Timer.Dispose();
                rounds.Clear();
                tids.Clear();
            }
            if (e is not DanmakuProtocol.GiftsReceived received) return;
            var fresh = received.Gifts.Where(gift => gift.Tid is not { } tid || tids.Add(tid)).ToArray();
            foreach (var guard in fresh.Where(gift => gift.GuardLevel > 0))
                reports.TellDesktopPet(DesktopPet.Guard, new { guard.Uid, guard.Nickname, guard.GuardLevel, guard.Spend });
            foreach (var viewer in fresh.GroupBy(gift => gift.Uid))
            {
                if (viewer.Key == 0)
                {
                    logger.LogInformation("uid 为 0 的观众送礼，未计入一轮送礼");
                    continue;
                }
                var round = RoundOf(viewer.Key, received.ReceivedTimestamp);
                round.Nickname = viewer.Last().Nickname;
                round.Spend = checked(round.Spend + viewer.Sum(gift => gift.Spend));
                var gifts = viewer.Where(gift => gift.GuardLevel == 0).ToArray();
                round.Gifts.AddRange(gifts);
                if (gifts.Length > 0)
                    reports.TellDesktopPet(DesktopPet.Gift,
                        new GiftRoundProgress(round.Uid, round.Nickname, gifts[^1].FaceUrl, [.. gifts.Select(GiftItem.Of)], false));
                round.Timer.Reset(received.ReceivedTimestamp);
            }
        }

        /// <summary>The round a gift received at <paramref name="receivedAt"/> joins: one already quiet by then ends first, as its
        /// check would have ended it had it run in time, after the rounds due before it, and the gift begins a new one.</summary>
        private Round RoundOf(long uid, long receivedAt)
        {
            if (rounds.TryGetValue(uid, out var round))
            {
                if (!round.Timer.IsOverBy(receivedAt)) return round;
                // Only rounds: amid a frame, the PK's and the 一轮盲盒's quiet wait for their own checks (#436).
                frames.EndBy(round.Timer, receivedAt, rounds.Values.Select(each => each.Timer));
            }
            round = new(uid);
            rounds.Add(uid, round);
            round.Timer = new QuietTimer(frames, () => EndWith(round));
            return round;
        }

        /// <summary>Ends <paramref name="due"/>, whose quiet is over, and the rounds due at that same moment, each in turn in the
        /// order they began, and hands them to the 送礼动画 together: viewers whose rounds end at the same moment open a run
        /// together (#436), which rounds handed over one by one would not, the first opening it before the next arrives. Told by
        /// when each last received, not by which are quiet by now: a room connection behind on its steps runs this late, and a
        /// round quiet by then may have a gift received in time waiting its turn behind this step. They ended at one moment, the
        /// clock read once for them all: the 30 seconds each may wait to be lit count from it, however long ending them takes.
        /// And they are with the 送礼动画 before anyone is told of an end: it takes them by the switch and thresholds as they
        /// ended, not by those a shell saves on hearing of the first.</summary>
        private void EndWith(Round due)
        {
            var (at, timestamp) = (time.GetUtcNow(), time.GetTimestamp());
            (Round Round, GiftRoundEnded Ended)[] together = [.. rounds.Values.Where(round => round.Timer.LastReceived == due.Timer.LastReceived)
                .Select(round => (round, new GiftRoundEnded(roomId, round.Uid, round.Nickname, round.Spend, at, timestamp)))];
            reports.Together([.. together.Select(each => each.Ended)]);
            foreach (var (round, ended) in together) End(round, ended);
        }

        private void End(Round round, GiftRoundEnded ended)
        {
            rounds.Remove(round.Uid);
            round.Timer.Dispose();
            reports.Ended(ended);
            if (round.Gifts.Count == 0) return;
            reports.TellDesktopPet(DesktopPet.Gift, new GiftRoundProgress(round.Uid, round.Nickname, "", [], true));
            var boxes = round.Gifts.Where(gift => gift.Blind is not null).ToArray();
            if (boxes.Length > 0) reports.BlindBoxes?.Invoke(BlindBoxResult.Of(round.Uid, round.Nickname, boxes));
        }
    }

    /// <summary>The 礼物榜 rides along like the lottery: it reads the database in its own region, so danmaku keep coming. A
    /// reconnect is still the same room connection and leaves the board as it is.</summary>
    private sealed class GiftBoardFeature(GiftBoardFacade board, long roomId) : IRoomFeature
    {
        public void Handle(RoomEvent e)
        {
            switch (e)
            {
                case TransportConnected:
                    board.Connect(roomId);
                    break;
                case RoomConnectionEnded:
                    board.EndRoom(roomId);
                    break;
            }
        }
    }

    private sealed class BlindBoxQueryFeature(Settings settings, SendQueue sendQueue, ILogger logger) : IRoomFeature
    {
        public void Handle(RoomEvent e)
        {
            if (e is not DanmakuProtocol.DanmakuReceived { Danmaku: var danmaku }) return;
            // By the rule that keeps a 站队's 1 and 2 apart from these (Settings.ValidateBlindBoxKeyword).
            BlindBoxPeriod? period = Settings.SameKeyword(danmaku.Content, settings.BlindBoxDailyKeyword.Value) ? BlindBoxPeriod.Daily
                : Settings.SameKeyword(danmaku.Content, settings.BlindBoxMonthlyKeyword.Value) ? BlindBoxPeriod.Monthly
                : Settings.SameKeyword(danmaku.Content, settings.BlindBoxYearlyKeyword.Value) ? BlindBoxPeriod.Yearly : null;
            if (period is { } matched)
            {
                if (danmaku.Uid == 0)
                    logger.LogDebug("uid 为 0 的观众发出盲盒关键字，未回复");
                else sendQueue.Enqueue(danmaku, matched);
            }
        }
    }

    /// <summary>Writes the room's paid gifts to the 收礼记录; a 盲盒 newly recorded for the 盲盒统计 joins its viewer's 一轮盲盒
    /// when announcing is on.</summary>
    private sealed class GiftRecordFeature(GiftRecording recording, SendQueue sendQueue, bool announce) : IRoomFeature
    {
        public void Handle(RoomEvent e)
        {
            // ponytail: a synchronous SQLite write in a step the receive loop waits for (busy waits up to Microsoft.Data.Sqlite's
            // 30 s command timeout, well inside the 60 s idle deadline); hand it to a background writer if a room ever stalls on it.
            if (e is DanmakuProtocol.GiftsReceived { Gifts: var gifts, ReceivedTimestamp: var receivedAt, PeriodOf: var periodOf })
                recording.Record(periodOf, write => sendQueue.Record(gifts, receivedAt, gift => write(gift) && announce));
        }
    }

    private sealed class EntryAnimationFeature(WebServiceFacade service, CancellationToken roomStopped) : IRoomFeature
    {
        public void Handle(RoomEvent e)
        {
            if (e is DanmakuProtocol.EntryReceived { Entry: var entry, ReceivedTimestamp: var timestamp })
                service.PlayEntry(entry, timestamp, roomStopped);
        }
    }

    /// <summary>Tells the 桌宠 what happens in the room; whether it plays is up to the web service region.</summary>
    private sealed class DesktopPetFeature(WebServiceFacade service) : IRoomFeature
    {
        private long account;

        public void Handle(RoomEvent e)
        {
            switch (e)
            {
                case TransportConnected connected:
                    account = connected.AccountUid;
                    service.SetDesktopPetRoom(true);
                    break;
                case RoomConnectionEnded:
                    service.SetDesktopPetRoom(false);
                    break;
                case DanmakuProtocol.EntryReceived { Entry: var entry }:
                    // she waves only at a viewer wearing this room's 粉丝团 (FanClubLevel is null for anyone else's)
                    service.TellDesktopPet(DesktopPet.Entry, new { entry.Uid, entry.Nickname, Wave = entry.FanClubLevel is not null });
                    break;
                // The account's own, such as the bot's thanks, is no viewer: it neither wakes her nor takes a side. What a viewer
                // wrote never reaches the stream.
                case DanmakuProtocol.DanmakuReceived { Danmaku: var danmaku } when danmaku.Uid != account:
                    service.TellDesktopPetDanmaku(danmaku);
                    break;
            }
        }
    }

    /// <summary>Tells the 桌宠 whether the streamer is in a PK, as the last PK message said, and what happens in one
    /// (DesktopPetPk). Ten minutes without any end it too, so a missed end does not hold one on all night, and so does a message
    /// of another PK (pk_id); and a reconnect cannot tell whether one went on meanwhile, so it is off.</summary>
    private sealed class PkFeature : IRoomFeature
    {
        private static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(10);
        private readonly StepTimers timers;
        private readonly WebServiceFacade service;
        private readonly long roomId;
        private readonly Func<DanmakuProtocol.PkMatched, Task<OpponentCard>> lookUp;
        private readonly QuietTimer silence;
        private DesktopPetPk? pk;

        /// <param name="lookUp">Asks B站 about the other streamer for the 对手情报卡.</param>
        public PkFeature(Frames frames, WebServiceFacade service, long roomId, Func<DanmakuProtocol.PkMatched, Task<OpponentCard>> lookUp)
        {
            (timers, this.service, this.roomId, this.lookUp) = (frames.Timers, service, roomId, lookUp);
            silence = new(frames, MaxSilence, End);
        }

        public void Handle(RoomEvent e)
        {
            switch (e)
            {
                case DanmakuProtocol.PkReceived { InPk: true } received:
                    if (pk is { Id: { } id } && received.PkId is { } next && next != id) End();
                    pk ??= new(received.PkId, roomId, timers, service.TellDesktopPet, lookUp);
                    service.SetDesktopPetPk(true);
                    pk.Take(received);
                    silence.Reset(received.ReceivedTimestamp);
                    break;
                case DanmakuProtocol.PkReceived received:
                    pk?.Take(received);
                    End();
                    silence.Reset(received.ReceivedTimestamp);
                    break;
                case TransportDisconnected:
                    End();
                    break;
                case RoomConnectionEnded:
                    silence.Dispose();
                    break;
            }
        }

        private void End()
        {
            pk?.End();
            pk = null;
            service.SetDesktopPetPk(false);
        }
    }

    private sealed class WelcomeFeature(Settings settings, SendQueue sendQueue) : IRoomFeature
    {
        private readonly Welcome welcome = new(settings);
        private int danmakuLengthLimit;

        public void Handle(RoomEvent e)
        {
            switch (e)
            {
                case TransportConnected connected:
                    danmakuLengthLimit = connected.DanmakuLengthLimit;
                    break;
                case DanmakuProtocol.EntryReceived { Entry: var entry, ReceivedTimestamp: var timestamp }:
                    if (welcome.Evaluate(entry, danmakuLengthLimit) is { } result)
                        sendQueue.EnqueueWelcome(entry.Uid, entry.Nickname, timestamp, result);
                    break;
            }
        }
    }
}
