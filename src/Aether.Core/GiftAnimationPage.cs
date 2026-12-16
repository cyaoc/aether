using System.Net;

namespace Aether.Core;

/// <summary>The 送礼动画页, outside the 送礼动画 region: it pushes what the region hands out to every streaming software on the page,
/// in order, and brings each page's report back to the region.</summary>
internal sealed class GiftAnimationPage(WebServer server, GiftAnimationFacade giftAnimation) : WebPage("gift-animation")
{
    internal override async Task RunAsync(CancellationToken token)
    {
        try
        {
            await foreach (var message in giftAnimation.Pushes.ReadAllAsync(token)) await server.BroadcastAsync(this, message, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        // Whatever is left belongs to the run the stop ended with the connections; a later start must not push it.
        finally { while (giftAnimation.Pushes.TryRead(out _)) { } }
    }

    internal override async Task<bool> HandleAsync(HttpListenerRequest request, HttpListenerResponse response, CancellationToken token)
    {
        if (request.HttpMethod != "POST" || request.Url?.AbsolutePath != "/gift-animation/report") return false;
        if (await server.ReadReportAsync<PageReport>(request, response, token) is not { } report) return true;
        if (Step(report) is not { } step) response.StatusCode = 400;
        else
        {
            step();
            response.StatusCode = 204;
        }
        return true;
    }

    private sealed record PageReport(string? Event, string? Run, int? Batch, string? Reason);

    /// <summary>What a report tells the region, whichever run it is about; null for one that is not a report.</summary>
    private Action? Step(PageReport report) => report switch
    {
        { Event: "lit", Run: { } run, Batch: { } batch } => () => giftAnimation.Lit(run, batch),
        { Event: "ended", Run: { } run } => () => giftAnimation.Ended(run),
        { Event: "failed", Run: { } run, Reason: { Length: <= WebServer.ReasonLength } reason } => () => giftAnimation.Failed(run, reason),
        _ => null
    };
}
