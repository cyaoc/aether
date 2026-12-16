using System.Globalization;
using System.Text.Json;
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
        // The 进场动画's volume is not the 送礼动画's.
        await h.ApplySettingsAsync(("gift_animation.volume", "40"), ("entry_animation.volume", "90"));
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
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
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
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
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

    // On a clock faster than any screen, each frame rate the streamer saves reaches the next test play without the page
    // reconnecting: on a steady 60 Hz screen 30 FPS draws every other refresh and 60 FPS every one, a 144 Hz screen gets no more,
    // and a 20 Hz screen and a long frame jump to the moment due. Both light the name and end at the same moments, silently.
    [Fact]
    public async Task Each_frame_rate_caps_the_frames_drawn_and_jumps_to_the_moment_due_on_one_timeline()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js")) + """
            window.reports=[];
            window.fetch=(original=>(url,init)=>{
              const sent=original(url,init);
              reports.push({...JSON.parse(init.body),at:elapsed,sent});
              return sent;
            })(fetch);
            """);
        var runs = new Dictionary<int, JsonElement>();
        foreach (var fps in new[] { 30, 60 })
        {
            await h.ApplySettingsAsync(("gift_animation.fps", fps.ToString(CultureInfo.InvariantCulture)));
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
            // Each refresh's frame is counted where the player hands it to the GPU, which is left out to keep the run quick. A refresh
            // waits for what the page reported to reach Core, so the run's lit and ended, moments apart on this clock, arrive in order.
            runs[fps] = await browser.EvaluateAsync("""
                (async()=>{
                  reports.length=0;
                  while(!playing){advanceClock(16);await new Promise(r=>setTimeout(r,10));}
                  const render=app.render, drawn=[], start=performance.now();
                  app.render=()=>drawn.push(elapsed);
                  const refresh=async(hz,count)=>{
                    const from=drawn.length;
                    for(let i=0;i<count && playing;i++){advanceClock(1000/hz);await Promise.all(reports.map(report=>report.sent));}
                    return drawn.slice(from);
                  };
                  const steady=(await refresh(60,60)).length, fast=(await refresh(144,144)).length, slow=await refresh(20,10);
                  const before=drawn.at(-1), long=await refresh(1000/400,1);
                  const due=(performance.now()-start)/1000-drawn.at(-1);
                  await refresh(60,600);
                  app.render=render;
                  return {steady,fast,slow:slow.length,steps:slow.slice(1).map((at,i)=>at-slow[i]),long:long.length===1?long[0]-before:-1,due,
                    end:(performance.now()-start)/1000,
                    lit:reports.find(report=>report.event==='lit')?.at,litAt:giftPlayer.litAt(),silent:!audible && !band};
                })()
                """);
        }
        await Eventually.TrueAsync(() => results.Items.Count(update => update.State == PlaybackState.Completed) == 2);
        foreach (var (fps, run) in runs)
        {
            Assert.InRange(run.GetProperty("steady").GetInt32(), fps - 1, fps + 1);
            Assert.InRange(run.GetProperty("fast").GetInt32(), fps - 1, fps + 1);
            Assert.Equal(10, run.GetProperty("slow").GetInt32());
            Assert.All(run.GetProperty("steps").EnumerateArray(), step => Assert.Equal(.05, step.GetDouble(), .001));
            Assert.Equal(.4, run.GetProperty("long").GetDouble(), .001);
            Assert.Equal(0, run.GetProperty("due").GetDouble(), .001);
            Assert.InRange(run.GetProperty("lit").GetDouble(), run.GetProperty("litAt").GetDouble(), run.GetProperty("litAt").GetDouble() + 1.0 / fps);
            Assert.InRange(run.GetProperty("end").GetDouble(), 5, 5 + 1.0 / fps);
            Assert.True(run.GetProperty("silent").GetBoolean());
        }
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // The same notes at either frame rate, the saved volume of 100 at full gain.
    [Fact]
    public async Task Both_frame_rates_play_the_same_notes_at_the_volume_saved()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "100"), ("entry_animation.volume", "10"));
        await using var browser = new ChromeBrowser();
        await browser.OpenAsync(h.DataDirectory, h.Client.WebService.Status.GiftAnimationAddress);
        await Eventually.TrueAsync(() => h.Client.WebService.Status.GiftAnimationConnections == 1);
        foreach (var type in new[] { "mousePressed", "mouseReleased" })
            await browser.CommandAsync("Input.dispatchMouseEvent", new { type, x = 10, y = 10, button = "left", clickCount = 1 });
        await browser.EvaluateAsync("""
            (()=>{
              window.notes=[];
              const original=perform;
              perform=(...args)=>{notes.push(...args[2].map(note=>[note.at.toFixed(3),note.part,note.key].join(' ')));return original(...args);};
              return true;
            })()
            """);
        var played = new List<string?[]>();
        foreach (var fps in new[] { "30", "60" })
        {
            await h.ApplySettingsAsync(("gift_animation.fps", fps));
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
            await browser.WaitAsync("playing && sound.state==='running' && master.gain.value===1", 15);
            await browser.WaitAsync("!playing && sound.state==='suspended' && !band", 15);
            played.Add([.. (await browser.EvaluateAsync("notes.splice(0)")).EnumerateArray().Select(note => note.GetString())]);
        }
        Assert.NotEmpty(played[0]);
        Assert.Equal(played[0], played[1]);
        Assert.Empty(browser.Errors);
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
