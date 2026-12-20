using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;

namespace Aether.Core.Tests.Support;

/// <summary>Optional real-browser acceptance, using Chrome's bundled DevTools protocol without a test dependency.</summary>
internal sealed class ChromeBrowser : IAsyncDisposable
{
    private readonly ClientWebSocket socket = new();
    private Process? process;
    private string? session;
    private int nextId;
    public List<string> Requests { get; } = [];
    public List<string> Errors { get; } = [];
    /// <summary>The data of every server-sent event the page has received. It grows while a command is running.</summary>
    public List<string> EventSourceMessages { get; } = [];

    /// <summary>Starts the web service on a free port and opens its video page.</summary>
    public static async Task<ChromeBrowser> OpenVideoPageAsync(WatchHarness harness, IReadOnlyDictionary<string, string>? settings = null)
    {
        Settings.Save(harness.DataDirectory, new Dictionary<string, string>(settings ?? new Dictionary<string, string>()) { ["web_service.port"] = WelcomeAnimationTests.FreePort().ToString() });
        await harness.Client.WebService.ApplySettingsAsync(Settings.Load(harness.DataDirectory));
        var browser = new ChromeBrowser();
        await browser.OpenAsync(harness.DataDirectory, harness.Client.WebService.Status.VideoAddress);
        return browser;
    }

    /// <summary>On the video page: viewer 10001's video test-played, muted and on a loop, which lifts the headless browser's
    /// autoplay gate and keeps the short fixture playing, once it plays; one that is skipped, or any other playback's turn
    /// before it, fails here.</summary>
    public async Task<SourcePlayback> PlayVideoAsync(WatchHarness h, IAsyncEnumerator<WebServiceUpdate> updates)
    {
        await EvaluateAsync("document.querySelector('video').muted=true;document.querySelector('video').loop=true;true");
        await h.Client.WebService.TestPlayWelcomeAsync(10001);
        var video = await WatchHarness.NextPlaybackAsync(updates, PlaybackState.Playing, PlaybackState.Skipped);
        Assert.Equal((PlaybackState.Playing, true, PlaybackSource.Welcome), (video.State, video.IsTest, video.Source));
        await WaitAsync("document.querySelector('video').style.visibility==='visible' && !document.querySelector('video').paused");
        return video;
    }

    /// <summary>From now on the page gets nothing it asks for at an address like one of these, and everything else.</summary>
    public Task BlockAsync(params string[] addresses) => CommandAsync("Network.setBlockedURLs", new { urls = addresses });

    /// <summary>Loads the animation runtime into window.animationModule and runs <paramref name="afterFrame"/>, with scene,
    /// t and context in scope, after every frame of one animation.</summary>
    public async Task WatchFramesAsync(string animation, string afterFrame, string onCreate = "")
    {
        await EvaluateAsync("(async()=>{window.animationModule=await import('/video/animations/runtime.mjs');await animationModule.preload();return true;})()");
        await EvaluateAsync($$"""
            (async()=>{
              const {registry}=await import('/video/animations/registry.mjs');
              const entry=registry['{{animation}}'],create=entry.create;
              entry.create=context=>{
                const scene=create(context),frame=scene.frame.bind(scene);
                scene.frame=t=>{frame(t);{{afterFrame}}};
                {{onCreate}}
                return scene;
              };
              return true;
            })()
            """);
    }

    /// <summary>A mouse click: a streaming software lets a page play sound unasked, and headless Chrome only once it is touched.</summary>
    public async Task ClickAsync()
    {
        foreach (var type in new[] { "mousePressed", "mouseReleased" })
            await CommandAsync("Input.dispatchMouseEvent", new { type, x = 10, y = 10, button = "left", clickCount = 1 });
    }

    /// <summary>What a page reports for the animation playing as its canvas loses the WebGL context (video/lib/context-loss.js).</summary>
    public const string ContextLost = "推流软件丢失了 WebGL 上下文，动画没有播完";

    /// <summary>Takes the WebGL context of the page's canvas away, as a browser may at any time; the page has been told.</summary>
    public Task LoseContextAsync() =>
        ContextAsync("(window.contextLoss=canvas.getContext('webgl2').getExtension('WEBGL_lose_context')).loseContext()", "webglcontextlost");

    /// <summary>Gives the page's canvas the WebGL context back that <see cref="LoseContextAsync"/> took; the page has been told.</summary>
    public Task RestoreContextAsync() => ContextAsync("contextLoss.restoreContext()", "webglcontextrestored");

    private Task<JsonElement> ContextAsync(string change, string told) => EvaluateAsync($$"""
        (async()=>{
          const canvas=document.querySelector('canvas'), heard=new Promise(resolve=>canvas.addEventListener('{{told}}',resolve,{once:true}));
          {{change}};
          await heard;
          return true;
        })()
        """);

    public async Task OpenAsync(string directory, string url, int width = 1920, int height = 1080)
    {
        var executable = Environment.GetEnvironmentVariable("AETHER_TEST_CHROME");
        if (string.IsNullOrEmpty(executable)) Assert.Skip("Set AETHER_TEST_CHROME for real browser acceptance.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var arg in new[] { "--headless", "--disable-threaded-animation", "--no-first-run", "--no-default-browser-check", "--remote-debugging-port=0",
            "--user-data-dir=" + Path.Combine(directory, "chrome"), "about:blank" }) start.ArgumentList.Add(arg);
        var endpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        process = new Process { StartInfo = start };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data?.StartsWith("DevTools listening on ") == true) endpoint.TrySetResult(e.Data[22..]);
        };
        process.Start(); process.BeginErrorReadLine(); process.BeginOutputReadLine();
        socket.Options.Proxy = null;
        await socket.ConnectAsync(new(await endpoint.Task.WaitAsync(TimeSpan.FromSeconds(15))), TestContext.Current.CancellationToken);
        var target = await CommandAsync("Target.createTarget", new { url = "about:blank" });
        var attached = await CommandAsync("Target.attachToTarget", new { targetId = target.GetProperty("targetId").GetString(), flatten = true });
        session = attached.GetProperty("sessionId").GetString();
        await CommandAsync("Page.enable");
        await CommandAsync("Runtime.enable");
        await CommandAsync("Network.enable");
        await CommandAsync("Emulation.setDeviceMetricsOverride", new { width, height, deviceScaleFactor = 1, mobile = false });
        await CommandAsync("Emulation.setDefaultBackgroundColorOverride", new { color = new { r = 0, g = 0, b = 0, a = 0 } });
        await CommandAsync("Page.navigate", new { url });
        await WaitAsync("document.readyState === 'complete' && document.fonts.status === 'loaded'");
    }

    public async Task<JsonElement> CommandAsync(string method, object? parameters = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var id = ++nextId;
        var command = new Dictionary<string, object?> { ["id"] = id, ["method"] = method, ["params"] = parameters ?? new { } };
        if (session is not null) command["sessionId"] = session;
        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(command).AsMemory(), WebSocketMessageType.Text, true, timeout.Token);
        var buffer = new byte[65536];
        while (true)
        {
            using var message = new MemoryStream();
            ValueWebSocketReceiveResult part;
            do
            {
                part = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
                if (part.MessageType == WebSocketMessageType.Close) throw new IOException("Chrome disconnected.");
                message.Write(buffer, 0, part.Count);
            } while (!part.EndOfMessage);
            using var json = JsonDocument.Parse(message.ToArray());
            var root = json.RootElement;
            if (root.TryGetProperty("id", out var responseId) && responseId.GetInt32() == id)
            {
                Assert.False(root.TryGetProperty("error", out _), root.ToString());
                return root.GetProperty("result").Clone();
            }
            if (root.TryGetProperty("method", out var name))
            {
                if (name.GetString() == "Network.requestWillBeSent") Requests.Add(root.GetProperty("params").GetProperty("request").GetProperty("url").GetString()!);
                if (name.GetString() == "Runtime.exceptionThrown") Errors.Add(root.ToString());
                if (name.GetString() == "Network.eventSourceMessageReceived") EventSourceMessages.Add(root.GetProperty("params").GetProperty("data").GetString()!);
            }
        }
    }

    public async Task<JsonElement> EvaluateAsync(string expression)
    {
        var result = await CommandAsync("Runtime.evaluate", new { expression, returnByValue = true, awaitPromise = true });
        Assert.False(result.TryGetProperty("exceptionDetails", out _), result.ToString());
        return result.GetProperty("result").GetProperty("value");
    }

    public async Task WaitAsync(string expression, int seconds = 10)
    {
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(seconds))
        {
            if ((await EvaluateAsync("Boolean(" + expression + ")")).GetBoolean()) return;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        Assert.Fail("Browser did not reach: " + expression);
    }

    public async Task ScreenshotAsync(string name)
    {
        if (Environment.GetEnvironmentVariable("AETHER_TEST_SCREENSHOTS") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        var theme = (await EvaluateAsync("document.getElementById('scene').dataset.theme")).GetString();
        var result = await CommandAsync("Page.captureScreenshot", new { format = "png" });
        await File.WriteAllBytesAsync(Path.Combine(directory, $"{theme}-{name}.png"), Convert.FromBase64String(result.GetProperty("data").GetString()!), TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        socket.Dispose();
        if (process is null) return;
        if (!process.HasExited) process.Kill(entireProcessTree: true);
        // Wait for the process, not EOF on redirected pipes that Chrome helpers may keep open.
        Assert.True(await Task.Run(() => process.WaitForExit(5000)), "Chrome did not exit.");
        process.Dispose();
    }
}
