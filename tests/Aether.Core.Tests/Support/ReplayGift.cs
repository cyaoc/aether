namespace Aether.Core.Tests.Support;

/// <summary>A gift of the 送礼动画 design package's replays (mixed.js): when it is sent, in seconds into the replay, by whom, how
/// many and their 电池 in all.</summary>
internal sealed record ReplayGift(double At, long Uid, string Name, int Qty, long Spend)
{
    /// <summary>The room's message of the gift.</summary>
    public string Message() => BlindGiftFixture.Ordinary(uid: Uid, nickname: Name, price: Spend * 100 / Qty, num: Qty, tid: $"t{Uid}-{At}");
}
