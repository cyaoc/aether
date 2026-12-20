namespace Aether.Core;

/// <summary>A 送礼档 (GLOSSARY): which 场景 a 一轮送礼 plays, by the highest threshold its spend reaches, and how many names one
/// 一批 of it shows at most.</summary>
public readonly record struct GiftTier
{
    public int Value { get; }
    public string Scene { get; }
    public int BatchLimit { get; }
    private GiftTier(int value, string scene, int batchLimit) => (Value, Scene, BatchLimit) = (value, scene, batchLimit);
    public static IReadOnlyList<GiftTier> All { get; } = [new(30, "花开为你", 10), new(40, "蝶恋星月", 6), new(50, "星海鲸梦", 3), new(60, "星愿之树", 1)];
    public static GiftTier? FromSpend(long coins, IReadOnlyList<int> batteryThresholds) =>
        All.Where((_, index) => coins >= Battery.ToCoins(batteryThresholds[index])).Select(tier => (GiftTier?)tier).LastOrDefault();
    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
