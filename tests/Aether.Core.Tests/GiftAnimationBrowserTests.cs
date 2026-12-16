using Aether.Core.Tests.Support;

namespace Aether.Core.Tests;

// One at a time: sound cues drop when software rendering falls behind real time.
[Collection("Animation in Chrome")]
public sealed class GiftAnimationBrowserTests
{
    [Theory]
    [InlineData(1920, 1080, "月落星河")]
    [InlineData(1080, 1920, "长昵称中文Englishかな𰻞繁體測試🌙")]
    public async Task Each_scene_lights_the_whole_name_reports_and_leaves_the_page_silent_and_still(int width, int height, string nickname)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("entry_animation.volume", "40"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = new ChromeBrowser();
        await browser.OpenAsync(h.DataDirectory, h.Client.WebService.Status.GiftAnimationAddress, width, height);
        await Eventually.TrueAsync(() => h.Client.WebService.Status.GiftAnimationConnections == 1);
        // A streaming software lets the page play sound unasked, and the scene follows the sound's clock; a click lets headless
        // Chrome play it too.
        foreach (var type in new[] { "mousePressed", "mouseReleased" })
            await browser.CommandAsync("Input.dispatchMouseEvent", new { type, x = 10, y = 10, button = "left", clickCount = 1 });
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, nickname);
            await browser.WaitAsync("playing && sound.state==='running' && Math.abs(master.gain.value-.4)<1e-6", 15);
            await browser.WaitAsync("!playing && !PIXI.Ticker.system.started && document.querySelector('canvas').style.visibility==='hidden'", 15);
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
            Assert.True((await browser.EvaluateAsync($$"""
                (()=>{
                  const g=paper.getContext('2d'), edge=x=>g.getImageData(x,0,1,paper.height).data.every((v,i)=>i%4!==3 || v===0);
                  return soloName==='{{nickname}}' && portrait==={{(height > width ? "true" : "false")}} && edge(0) && edge(paper.width-1);
                })()
                """)).GetBoolean());
            await browser.WaitAsync("sound.state==='suspended' && !band");
        }
        // Each ended run let the next test play start at once, so none waited out its 2 minutes.
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    [Theory]
    [InlineData("wide", 1920, 1080)]
    [InlineData("tall", 1080, 1920)]
    public async Task Each_scene_draws_the_frames_of_the_design_package_and_starts_and_ends_transparent(string view, int width, int height)
    {
        var baseline = File.ReadAllLines(FixtureFile.InRepository("docs/design/gift-animation/frames.txt"));
        await using var h = new WatchHarness();
        // Silent, the page runs on the clock the probe moves rather than on the audio clock.
        await h.ApplySettingsAsync(("entry_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js")), width, height);
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, "月落星河");
            var run = await browser.EvaluateAsync($$"""
                (async()=>{
                  while(!playing){advanceClock(16);await new Promise(r=>setTimeout(r,10));}
                  const canvas=document.querySelector('canvas'), blank=()=>readFrame(canvas).every((v,i)=>i%4!==3 || v===0);
                  advanceClock(0);
                  const first=blank(), lines=[], drawn=[];
                  let head=0;
                  for(const [label,at] of soloMoments({{tier}}).sort((a,b)=>a[1]-b[1])){
                    advanceClock((at-head)*1000);
                    head=at;
                    drawn.push(!blank());
                    lines.push(['{{view}} clear solo-{{tier}}',label,at.toFixed(3),frameHash(canvas)].join(' '));
                  }
                  advanceClock((lengths[{{tier}}]-head)*1000+50);
                  return {lines,first,drawn:drawn.every(Boolean),last:blank(),still:!playing && pendingFrames()===0};
                })()
                """);
            Assert.All(run.GetProperty("lines").EnumerateArray(), line => Assert.Contains(line.GetString(), baseline));
            Assert.True(run.GetProperty("first").GetBoolean() && run.GetProperty("drawn").GetBoolean() && run.GetProperty("last").GetBoolean()
                && run.GetProperty("still").GetBoolean(), run.ToString());
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
        }
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_load_or_frame_fails_only_that_run(bool frameFailure)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("entry_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, $$"""
            window.failWebGL={{(frameFailure ? "false" : "true")}};
            const getContext=HTMLCanvasElement.prototype.getContext;
            HTMLCanvasElement.prototype.getContext=function(type,...rest){return failWebGL && type.startsWith('webgl') ? null : getContext.call(this,type,...rest);};
            """);
        if (frameFailure)
        {
            // Loaded once the last thing the player loads is there; the first frame is painted as the run starts, the next fails.
            await browser.WaitAsync("trim!==undefined", 15);
            await browser.EvaluateAsync("""
                (()=>{
                  const render=app.render.bind(app);
                  let drawn=0;
                  app.render=()=>{ if(++drawn===2){ app.render=render; throw new Error('绘制失败'); } render(); };
                  return true;
                })()
                """);
        }
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "失败的一场");
        await results.WaitAsync(update => update.State == PlaybackState.Failed);
        Assert.Equal(frameFailure ? "绘制失败" : "推流软件不支持 WebGL", results.Items.Single(update => update.State == PlaybackState.Failed).Reason);
        await browser.EvaluateAsync("failWebGL=false;true");
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "下一场");
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "下一场" });
    }

    /// <summary>The 送礼动画页 opened with <paramref name="script"/> run before its own scripts.</summary>
    private static async Task<ChromeBrowser> OpenAsync(WatchHarness h, string script, int width = 1920, int height = 1080)
    {
        var browser = new ChromeBrowser();
        await browser.OpenAsync(h.DataDirectory, "about:blank", width, height);
        await browser.CommandAsync("Page.addScriptToEvaluateOnNewDocument", new { source = script });
        await browser.CommandAsync("Page.navigate", new { url = h.Client.WebService.Status.GiftAnimationAddress });
        await browser.WaitAsync("document.readyState==='complete'");
        await Eventually.TrueAsync(() => h.Client.WebService.Status.GiftAnimationConnections == 1);
        return browser;
    }
}
