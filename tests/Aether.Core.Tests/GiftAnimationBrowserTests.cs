using System.Globalization;
using System.Text.Json;
using Aether.Core.Tests.Support;

namespace Aether.Core.Tests;

// One at a time: sound cues drop when software rendering falls behind real time.
[Collection("Animation in Chrome")]
public sealed class GiftAnimationBrowserTests
{
    private static readonly string[] Baseline = File.ReadAllLines(FixtureFile.InRepository("docs/design/gift-animation/frames.txt"));

    [Theory]
    [InlineData(1920, 1080, "月落星河")]
    [InlineData(1080, 1920, "长昵称中文Englishかな𰻞繁體測試🌙")]
    public async Task Each_scene_lights_the_whole_name_reports_and_leaves_the_page_silent_and_still(int width, int height, string nickname)
    {
        await using var h = new WatchHarness();
        // The 进场动画's volume is not the 送礼动画's.
        await h.ApplySettingsAsync(("gift_animation.volume", "40"), ("entry_animation.volume", "90"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAudibleAsync(h, width, height);
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, nickname);
            await browser.WaitAsync("playing && sound.state==='running' && Math.abs(master.gain.value-.4)<1e-6", 15);
            await browser.WaitAsync("!playing && !PIXI.Ticker.system.started && document.querySelector('canvas').style.visibility==='hidden'", 15);
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
            Assert.True((await browser.EvaluateAsync($$"""
                (()=>{
                  const g=paper.getContext('2d'), edge=x=>g.getImageData(x,0,1,paper.height).data.every((v,i)=>i%4!==3 || v===0);
                  return test.groups[0].names[0]==='{{nickname}}' && portrait==={{(height > width ? "true" : "false")}} && edge(0) && edge(paper.width-1);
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
            Assert.All(run.GetProperty("lines").EnumerateArray(), line => Assert.Contains(line.GetString(), Baseline));
            Assert.True(run.GetProperty("first").GetBoolean() && run.GetProperty("drawn").GetBoolean() && run.GetProperty("last").GetBoolean()
                && run.GetProperty("still").GetBoolean(), run.ToString());
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
        }
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // Each run as the design package arranges the same batches: 花开为你's 13 as its smart thanks, 蝶恋星月's 6 then 2 and
    // 星海鲸梦's 1 then 2 as in its relay, where the thanks are kept and then rewritten with the names.
    [Theory]
    [InlineData("wide", 1920, 1080)]
    [InlineData("tall", 1080, 1920)]
    public async Task A_scene_turns_to_each_batch_core_picks_as_the_design_package_does(string view, int width, int height)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js")) + Recorder,
            width, height);
        await browser.EvaluateAsync(PlayRun);
        // The rounds end while a test play keeps the page busy, so each run picks its first batch from all of them.
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "试播昵称");
        await results.WaitAsync(update => update is { IsTest: true, State: PlaybackState.Playing });
        End(h, 10000, "月落星河", "星野花海", "夏夜微光", "浅梦小鹿", "北岛晴岚", "初雪听雨", "青空白鲸", "暮色飞鸟", "南风晚风", "云上流萤", "月落花海", "星野微光", "夏夜小鹿");
        End(h, 50000, "初雪", "晚霞", "青禾", "听雨", "夏夜", "南风", "远山", "潮汐");
        await browser.EvaluateAsync("playRun(null)");
        AssertRun(await browser.EvaluateAsync("playRun((k,kind)=>kind==='lit'?(k?'lit-2':'lit'):kind)"), $"{view} clear smart-13 ",
            [(0, 3.14, 10), (5.24, 5.64, 3)], 9.5);
        AssertRun(await browser.EvaluateAsync("playRun((k,kind)=>kind==='exit'?'2-exit':'2.'+k+'-'+kind)"), $"{view} clear relay 2",
            [(0, 3.77, 6), (5.87, 6.27, 2)], 10.5);
        End(h, 200000, "云海");
        await results.WaitAsync(update => update is { Nickname: "云海", State: PlaybackState.Playing });
        End(h, 200000, "北岛", "浅梦");
        AssertRun(await browser.EvaluateAsync("playRun((k,kind)=>kind==='exit'?'3-exit':'3.'+k+'-'+kind)"), $"{view} clear relay 3",
            [(0, 5.2, 1), (7.3, 7.7, 2)], 12.5);
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
        Assert.Empty(browser.Errors);
    }

    // The longest wording allowed, 12 字 of 感谢文字 and 20 字 of 祝福, stays inside the text area with its flourishes; a run of one
    // then several rewrites the line for one with the line for several.
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1080, 1920)]
    public async Task Saved_wording_is_written_inside_the_text_area_and_the_line_for_several_follows_the_line_for_one(int width, int height)
    {
        const string single = "谢谢你送来的这份满满心意", joint = "谢谢大家送来的满满心意呀", blessing = "愿世间所有的美好，都向你奔赴，岁岁常欢愉";
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"), ("gift_animation.thanks_single", single),
            ("gift_animation.thanks_joint", joint), ("gift_animation.blessing_60", blessing));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js")) + Recorder
            + PlayRun + Writing, width, height);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[3], "月落星河");
        await browser.EvaluateAsync("playRun(null)");
        // The text area is 1320 of the paper's 1480 across, 924 in portrait; only the soft shadow the lines cast may spill past it.
        Assert.True((await browser.EvaluateAsync($$"""
            (()=>{
              const g=paper.getContext('2d'), margin={{(height > width ? 278 : 80)}};
              const faint=x=>g.getImageData(x,0,margin,paper.height).data.every((v,i)=>i%4!==3 || v<128);
              return faint(0) && faint(paper.width-margin) && written.join('').includes('{{single}}') && written.join('').includes('{{blessing}}');
            })()
            """)).GetBoolean());
        End(h, 200000, "云海");
        await results.WaitAsync(update => update is { Nickname: "云海", State: PlaybackState.Playing });
        End(h, 200000, "北岛", "浅梦");
        await browser.EvaluateAsync("written.length=0;playRun(null)");
        Assert.True((await browser.EvaluateAsync($"written.join('').indexOf('{joint}')>written.join('').indexOf('{single}')")).GetBoolean());
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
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
        await using var browser = await OpenAsync(h, File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js")) + Recorder);
        var runs = new Dictionary<int, JsonElement>();
        foreach (var fps in new[] { 30, 60 })
        {
            await h.ApplySettingsAsync(("gift_animation.fps", fps.ToString(CultureInfo.InvariantCulture)));
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
            // Each refresh's frame is counted where the player hands it to the GPU, which is left out to keep the run quick. Once the
            // name is lit the clock holds until Core's last closes the scene, as a streaming software's would not.
            runs[fps] = await browser.EvaluateAsync("""
                (async()=>{
                  reports.length=0;
                  while(!playing){advanceClock(16);await new Promise(r=>setTimeout(r,10));}
                  const render=app.render, drawn=[], start=performance.now();
                  app.render=()=>drawn.push(elapsed);
                  const refresh=async(hz,count)=>{
                    const from=drawn.length;
                    for(let i=0;i<count && playing;i++){
                      advanceClock(1000/hz);
                      while(reports.length && test.scenes[0].open)await new Promise(r=>setTimeout(r,10));
                    }
                    return drawn.slice(from);
                  };
                  const steady=(await refresh(60,60)).length, fast=(await refresh(144,144)).length, slow=await refresh(20,10);
                  const before=drawn.at(-1), long=await refresh(1000/400,1);
                  const due=(performance.now()-start)/1000-drawn.at(-1);
                  await refresh(60,600);
                  app.render=render;
                  return {steady,fast,slow:slow.length,steps:slow.slice(1).map((at,i)=>at-slow[i]),long:long.length===1?long[0]-before:-1,due,
                    end:(performance.now()-start)/1000,
                    lit:reports.find(report=>report.event==='lit')?.at,litAt:test.scenes[0].pages[0].shown,total:test.total,silent:!audible && !band};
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
            Assert.InRange(run.GetProperty("end").GetDouble(), run.GetProperty("total").GetDouble(), run.GetProperty("total").GetDouble() + 1.0 / fps);
            Assert.True(run.GetProperty("silent").GetBoolean());
        }
        Assert.Equal(runs[30].GetProperty("total").GetDouble(), runs[60].GetProperty("total").GetDouble());
        Assert.Equal(runs[30].GetProperty("litAt").GetDouble(), runs[60].GetProperty("litAt").GetDouble());
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // The same notes at either frame rate, the saved volume of 100 at full gain.
    [Fact]
    public async Task Both_frame_rates_play_the_same_notes_at_the_volume_saved()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "100"), ("entry_animation.volume", "10"));
        await using var browser = await OpenAudibleAsync(h);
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

    /// <summary>The 送礼动画页 opened and clicked. A streaming software lets the page play sound unasked, and the scene follows the
    /// sound's clock; a click lets headless Chrome play it too.</summary>
    private static async Task<ChromeBrowser> OpenAudibleAsync(WatchHarness h, int width = 1920, int height = 1080)
    {
        var browser = new ChromeBrowser();
        await browser.OpenAsync(h.DataDirectory, h.Client.WebService.Status.GiftAnimationAddress, width, height);
        await Eventually.TrueAsync(() => h.Client.WebService.Status.GiftAnimationConnections == 1);
        foreach (var type in new[] { "mousePressed", "mouseReleased" })
            await browser.CommandAsync("Input.dispatchMouseEvent", new { type, x = 10, y = 10, button = "left", clickCount = 1 });
        return browser;
    }

    // What the page reports, with the moment of the run it reports it at.
    private const string Recorder = """

        window.reports=[];
        const send=fetch.bind(window);
        window.fetch=(url,init)=>{ reports.push({...JSON.parse(init.body),at:elapsed}); return send(url,init); };
        """;

    // Every text the page writes on a canvas, in order.
    private const string Writing = """

        window.written=[];
        const fillText=CanvasRenderingContext2D.prototype.fillText;
        CanvasRenderingContext2D.prototype.fillText=function(text,...rest){ written.push(text); return fillText.call(this,text,...rest); };
        """;

    // Plays the next run on the probe's clock from its first frame: it stops on each batch's lit moment until Core answers, hashes
    // the frame at each moment name(batch, kind) labels (null for none), and returns the hashes, the batches as the page arranged
    // them, the run's length and the reports.
    private const string PlayRun = """
        window.playRun=async name=>{
          const sleep=()=>new Promise(r=>setTimeout(r,10));
          while(!playing){advanceClock(16);await sleep();}
          advanceClock(0);
          reports.length=0;
          const canvas=document.querySelector('canvas'), scene=test.scenes[0], lines=[], due=[];
          let head=0, known=0;
          const mark=(kind,k,at)=>{ const label=name?.(k,kind); if(label)due.push([label,at]); };
          const learn=()=>{ for(;known<scene.pages.length;known++){ const page=scene.pages[known]; if(known)mark('turn',known,page.start+.2); mark('lit',known,page.shown+.1); } };
          const to=until=>{
            due.sort((a,b)=>a[1]-b[1]);
            while(due.length && due[0][1]<until){ const [label,at]=due.shift(); advanceClock((at-head)*1000); head=at; lines.push([label,frameHash(canvas)]); }
            advanceClock((until-head)*1000); head=until;
          };
          learn();
          for(let k=0;scene.open;k++){
            to(scene.pages[k].shown+1/60);
            while(scene.pages.length===k+1 && scene.open)await sleep();
            learn();
          }
          mark('exit',0,scene.start+scene.extra+departAt[scene.tier]+.3);
          to(scene.end+1/30);
          return {lines,reports:[...reports],groups:test.groups.map(g=>[g.start,g.shown,g.names.length]),total:test.total,still:!playing && pendingFrames()===0};
        };
        """;

    /// <summary>Rounds of <paramref name="coins"/> end for viewers of these names, in this order, as the room connection hands them over.</summary>
    private static void End(WatchHarness h, long coins, params string[] names)
    {
        for (var i = 0; i < names.Length; i++)
            h.Client.GiftAnimation.Enqueue(new(6, 10001 + i, names[i], coins, h.Time.GetUtcNow(), h.Time.GetTimestamp()), CancellationToken.None);
    }

    /// <summary>The run's frame at each moment is the baseline's line starting with <paramref name="key"/> and the moment's label,
    /// its batches are lit at the design package's moments, each reported lit within a frame of them, and the run ended at its
    /// end, leaving the page still.</summary>
    private static void AssertRun(JsonElement run, string key, (double Start, double Shown, int Names)[] batches, double total)
    {
        Assert.Equal(Baseline.Where(saved => saved.StartsWith(key)).Select(saved => saved.Split(' ')).ToDictionary(saved => saved[3], saved => saved[5]),
            run.GetProperty("lines").EnumerateArray().ToDictionary(line => line[0].ToString(), line => line[1].ToString()));
        Assert.Equal(batches, run.GetProperty("groups").EnumerateArray().Select(group => (Math.Round(group[0].GetDouble(), 2), Math.Round(group[1].GetDouble(), 2), group[2].GetInt32())));
        Assert.Equal(total, run.GetProperty("total").GetDouble(), 6);
        var reports = run.GetProperty("reports").EnumerateArray().Select(report => (Event: report.GetProperty("event").GetString(), At: report.GetProperty("at").GetDouble())).ToArray();
        Assert.Equal([.. batches.Select(_ => "lit"), "ended"], reports.Select(report => report.Event));
        Assert.All(batches.Zip(reports), pair => Assert.InRange(pair.Second.At, pair.First.Shown, pair.First.Shown + 1 / 30.0));
        Assert.Equal(total, reports[^1].At, 6);
        Assert.True(run.GetProperty("still").GetBoolean());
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
