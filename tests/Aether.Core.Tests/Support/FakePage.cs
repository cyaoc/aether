using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;

namespace Aether.Core.Tests.Support;

/// <summary>A page that plays what Core pushes, opened as a streaming software opens it: it reads <c>/{page}/events</c> in the
/// background, each kind of event in its own order and as <c>read</c> takes it in, and posts its JSON reports to
/// <c>/{page}/report</c>.</summary>
internal sealed class FakePage<T> : IDisposable
{
    private readonly ConcurrentDictionary<string, Channel<T>> received = new();
    private readonly CancellationTokenSource stop = new();
    private readonly HttpClient http;
    private readonly string name;
    private readonly HttpResponseMessage response;
    private readonly StreamReader reader;
    private Task reading = Task.CompletedTask;

    private FakePage(HttpClient http, string name, HttpResponseMessage response, StreamReader reader) =>
        (this.http, this.name, this.response, this.reader) = (http, name, response, reader);

    /// <param name="read">Takes in each event as it arrives, by its name ("" for a message without one), as a page does: the video
    /// page fetches its video then, while it is still served.</param>
    public static async Task<FakePage<T>> ConnectAsync(WatchHarness h, string name, Func<HttpClient, string, JsonElement, CancellationToken, Task<T>> read)
    {
        var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(h.Client.WebService.Status.Origin) };
        var response = await http.GetAsync($"/{name}/events", HttpCompletionOption.ResponseHeadersRead, h.Stop.Token);
        response.EnsureSuccessStatusCode();
        var reader = new StreamReader(await response.Content.ReadAsStreamAsync(h.Stop.Token));
        Assert.StartsWith("retry:", await reader.ReadLineAsync(h.Stop.Token));
        var page = new FakePage<T>(http, name, response, reader);
        page.reading = page.ReadAsync(read);
        return page;
    }

    private async Task ReadAsync(Func<HttpClient, string, JsonElement, CancellationToken, Task<T>> read)
    {
        try
        {
            var kind = "";
            while (await reader.ReadLineAsync(stop.Token) is { } line)
                if (line.StartsWith("event: ")) kind = line[7..];
                else if (line.StartsWith("data: "))
                {
                    using var payload = JsonDocument.Parse(line[6..]);
                    // A page is told neither who the viewer is nor whether it plays a test.
                    Assert.False(payload.RootElement.TryGetProperty("uid", out _));
                    Assert.False(payload.RootElement.TryGetProperty("isTest", out _));
                    Events(kind).Writer.TryWrite(await read(http, kind, payload.RootElement, stop.Token));
                    kind = "";
                }
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException) { }
        finally
        {
            foreach (var events in received.Values) events.Writer.TryComplete();
        }
    }

    private Channel<T> Events(string kind) => received.GetOrAdd(kind, _ => Channel.CreateUnbounded<T>());

    /// <summary>The next event named <paramref name="kind"/>, "" for the next message without a name.</summary>
    public Task<T> NextAsync(string kind = "") =>
        Events(kind).Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5));

    public async Task AssertNoneAsync(string kind = "")
    {
        try { Assert.False(await Events(kind).Reader.WaitToReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromMilliseconds(80))); }
        catch (TimeoutException) { }
    }

    /// <summary>What the page reports to Core, <c>POST /{page}/report</c>, which Core takes in whatever it is about.</summary>
    public async Task ReportAsync(object report)
    {
        using var result = await http.PostAsJsonAsync($"/{name}/report", report, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
    }

    /// <summary>The page goes, as when the streaming software closes it; Core finds out on its next write.</summary>
    public void Close()
    {
        stop.Cancel();
        response.Dispose();
    }

    public void Dispose() { Close(); http.Dispose(); reading.GetAwaiter().GetResult(); reader.Dispose(); stop.Dispose(); }
}
