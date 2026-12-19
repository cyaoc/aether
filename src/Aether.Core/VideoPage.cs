using System.Net;
using System.Threading.Channels;

namespace Aether.Core;

/// <summary>The video page, outside the web service region: it plays <see cref="VideoQueue"/> one item at a time, serves the file
/// playing and takes each page's report, handing the server's region a step whenever it touches the queue.</summary>
internal sealed class VideoPage(WebServer server, ChannelReader<VideoQueue.Playback> queue, string dataDirectory) : WebPage("video")
{
    private const string FileRoutePrefix = "/video/files/";

    private string VideoPath(string fileName) => Settings.VideoFile(dataDirectory, fileName);

    internal override async Task RunAsync(CancellationToken token)
    {
        try
        {
            await foreach (var item in queue.ReadAllAsync(token)) await PlayAsync(item, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            while (queue.TryRead(out var item)) Report(item, PlaybackState.Skipped, "视频页已停止");
        }
    }

    private async Task PlayAsync(VideoQueue.Playback item, CancellationToken token)
    {
        var exists = item.Content is not PlaybackContent.Video file || File.Exists(VideoPath(file.FileName));
        var report = new TaskCompletionSource<(PlaybackState State, string? Reason)>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!await server.Region.Run(s => s.Video.Play(item, exists, report))) return;
        // Once pushed, the room ending does not cut the video short: pages outlive room connections (ADR 0006).
        try
        {
            var volume = server.Settings!.EntryAnimationVolume.Value;
            object payload = item.Content is PlaybackContent.Animation animation
                ? new { id = item.Id, animation = animation.Identifier, nickname = animation.Nickname, volume }
                : new { id = item.Id, volume };
            var sent = await server.BroadcastAsync(this, new(null, payload), token);
            if (sent == 0) { Report(item, PlaybackState.Skipped, PlaybackSource.NoPage); return; }
            Report(item, PlaybackState.Playing);
            try
            {
                var (state, reason) = await report.Task.WaitAsync(PlaybackSource.ReportWait, server.Time, token);
                if (state == PlaybackState.Stopped)
                    await server.BroadcastAsync(this, new("stop", new { id = item.Id }), token);
                Report(item, state, reason);
            }
            catch (TimeoutException) { Report(item, PlaybackState.NoReport, PlaybackSource.NoReport); }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { Report(item, PlaybackState.Skipped, "视频页已停止"); }
        finally { server.Region.Post(s => s.Video.Played()); }
    }

    private void Report(VideoQueue.Playback item, PlaybackState state, string? reason = null) =>
        server.Region.Post(s => s.Video.Report(item, state, reason));

    internal override async Task<bool> HandleAsync(HttpListenerRequest request, HttpListenerResponse response, CancellationToken token)
    {
        var path = request.Url!.AbsolutePath;
        if (request.HttpMethod == "GET" && path.StartsWith(FileRoutePrefix, StringComparison.Ordinal))
        {
            var id = path[FileRoutePrefix.Length..];
            if (await server.Region.Run(s => s.Video.PlayingFile(id)) is not { } fileName) return false;
            try
            {
                await using var file = new FileStream(VideoPath(fileName), FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                response.ContentType = Path.GetExtension(fileName).Equals(".webm", StringComparison.OrdinalIgnoreCase) ? "video/webm" : "video/mp4";
                response.ContentLength64 = file.Length;
                await file.CopyToAsync(response.OutputStream, token);
            }
            catch (FileNotFoundException) { response.StatusCode = 404; }
            catch (DirectoryNotFoundException) { response.StatusCode = 404; }
        }
        else if (request.HttpMethod == "POST" && path == "/video/report") await ReceiveReportAsync(request, response, token);
        else return false;
        return true;
    }

    private sealed record PageReport(string? Id, bool? Success, string? Reason);

    private async Task ReceiveReportAsync(HttpListenerRequest request, HttpListenerResponse response, CancellationToken token)
    {
        if (await server.ReadReportAsync<PageReport>(request, response, token) is not { } result) return;
        if (result is not { Id: { } id, Success: { } success } || result.Reason?.Length > WebServer.ReasonLength) { response.StatusCode = 400; return; }
        var (state, reason) = success ? (PlaybackState.Completed, null) : (PlaybackState.Failed, result.Reason ?? "视频页播放失败");
        server.Region.Post(s => s.Video.End(id, state, reason));
        response.StatusCode = 204;
    }
}
