using System.Text.Json;

namespace Aether.Core.Tests.Support;

internal sealed record GiftBatch(string Run, int Batch, int Tier, string[] Names, int? Volume, int? Fps, string? ThanksSingle, string? ThanksJoint,
    string? Blessing);

/// <summary>The 送礼动画页 as a streaming software plays it: each batch it is told in order, the runs it is told to stop or
/// end, and what it reports.</summary>
internal sealed class GiftPage(FakePage<JsonElement> page) : IDisposable
{
    public static async Task<GiftPage> ConnectAsync(WatchHarness h) =>
        new(await FakePage<JsonElement>.ConnectAsync(h, "gift-animation", (_, _, data, _) => Task.FromResult(data.Clone())));

    public async Task<GiftBatch> NextAsync() => Assert.IsType<GiftBatch>((await page.NextAsync()).Deserialize<GiftBatch>(WebServer.Json));
    public Task AssertNoBatchAsync() => page.AssertNoneAsync();
    public async Task<string?> NextStopAsync() => (await page.NextAsync("stop")).GetProperty("run").GetString();
    public async Task<string?> NextLastAsync() => (await page.NextAsync("last")).GetProperty("run").GetString();
    public Task AssertNoLastAsync() => page.AssertNoneAsync("last");
    public Task LitAsync(GiftBatch batch) => page.ReportAsync(new { @event = "lit", run = batch.Run, batch = batch.Batch });

    /// <summary>Lights <paramref name="first"/> and each batch told after it, <paramref name="count"/> in all, and plays the
    /// run out after the last.</summary>
    public async Task<List<GiftBatch>> PlayBatchesAsync(GiftBatch first, int count)
    {
        List<GiftBatch> batches = [first];
        while (batches.Count < count)
        {
            await LitAsync(batches[^1]);
            var next = await NextAsync();
            Assert.Equal((first.Run, batches.Count + 1), (next.Run, next.Batch));
            batches.Add(next);
        }
        await PlayOutAsync(batches[^1]);
        return batches;
    }

    /// <summary>Lights the batch, is told nothing follows, and ends the run.</summary>
    public async Task PlayOutAsync(GiftBatch batch)
    {
        await LitAsync(batch);
        Assert.Equal(batch.Run, await NextLastAsync());
        await page.ReportAsync(new { @event = "ended", run = batch.Run });
    }

    public Task ReportAsync(object report) => page.ReportAsync(report);
    public void Close() => page.Close();
    public void Dispose() => page.Dispose();
}
