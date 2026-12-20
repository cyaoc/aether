using System.Globalization;
using System.Text.Json;
using Aether.Core.Tests.Support;

namespace Aether.Core.Tests;

// One at a time: sound cues drop when software rendering falls behind real time.
[Collection("Animation in Chrome")]
public sealed class GiftAnimationBrowserTests
{
    private static readonly string[] Baseline = File.ReadAllLines(FixtureFile.InRepository("docs/design/gift-animation/frames.txt"));
    private static readonly string Probe = File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/frames-probe.js"));

    [Theory]
    [InlineData(1920, 1080, "月落星河", "30")]
    [InlineData(1920, 1080, "长昵称中文Englishかな𰻞繁體測試🌙", "30")]
    [InlineData(1920, 1080, "月落星河", "60")]
    [InlineData(1080, 1920, "长昵称中文Englishかな𰻞繁體測試🌙", "30")]
    [InlineData(1080, 1920, "月落星河", "60")]
    public async Task Each_scene_lights_the_whole_name_reports_and_leaves_the_page_silent_and_still(int width, int height, string nickname, string fps)
    {
        await using var h = new WatchHarness();
        // The 进场动画's volume is not the 送礼动画's.
        await h.ApplySettingsAsync(("gift_animation.volume", "40"), ("entry_animation.volume", "90"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAudibleAsync(h, width: width, height: height);
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, nickname);
            await browser.WaitAsync("playing && sound.state==='running' && Math.abs(master.gain.value-.4)<1e-6", 15);
            await browser.WaitAsync("!playing && !PIXI.Ticker.system.started && document.querySelector('canvas').style.visibility==='hidden'", 15);
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
            Assert.True((await browser.EvaluateAsync($$"""
                (()=>{
                  const g=paper.getContext('2d'), edge=x=>g.getImageData(x,0,1,paper.height).data.every((v,i)=>i%4!==3 || v===0);
                  return timeline.groups.at(-1).names[0]==='{{nickname}}' && portrait==={{(height > width ? "true" : "false")}} && edge(0) && edge(paper.width-1);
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
        // Silent: no sound plays on the clock the probe moves.
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe, width, height);
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, "月落星河");
            await AssertSoloAsync(browser, view, tier);
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update.State == PlaybackState.Completed);
        }
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // Loaded and not played yet, the page asks for no frame, as after a run: Pixi's own ticker has stopped too.
    [Fact]
    public async Task A_page_that_has_loaded_and_not_played_yet_asks_for_no_frame()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync();
        await using var browser = await OpenAsync(h, Probe);
        // Loaded once the last thing the player loads is there.
        Assert.True((await browser.EvaluateAsync("advanceUntil(()=>trim!==undefined).then(()=>pendingFrames()===0 && !PIXI.Ticker.system.started)")).GetBoolean());
        Assert.Empty(browser.Errors);
    }

    // The page turns with its browser source, as the 抽奖页 does: made tall as a test play starts, it draws the design package's
    // portrait frames.
    [Fact]
    public async Task A_page_made_tall_while_it_plays_turns_to_portrait()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var browser = await OpenAsync(h, Probe);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await browser.EvaluateAsync("advanceUntil(()=>playing).then(()=>true)");
        await browser.CommandAsync("Emulation.setDeviceMetricsOverride", new { width = 1080, height = 1920, deviceScaleFactor = 1, mobile = false });
        await browser.WaitAsync("portrait");
        await AssertSoloAsync(browser, "tall", GiftTier.All[0]);
        Assert.Empty(browser.Errors);
    }

    // The page is made tall while none plays (#436): nothing is drawn for it, as nothing is while none plays, and the next run
    // lays the page out before it plays, in portrait.
    [Fact]
    public async Task A_page_made_tall_while_none_plays_draws_nothing_and_the_next_run_plays_in_portrait()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var browser = await OpenAsync(h, Probe);
        await browser.EvaluateAsync("""
            advanceUntil(()=>trim!==undefined).then(()=>{
              window.drawn=0;
              const render=app.render;
              app.render=(...args)=>{drawn++;return render.apply(app,args);};
              addEventListener('resize',()=>window.turned=true);
              return true;
            })
            """);
        await browser.CommandAsync("Emulation.setDeviceMetricsOverride", new { width = 1080, height = 1920, deviceScaleFactor = 1, mobile = false });
        await browser.WaitAsync("window.turned");
        Assert.True((await browser.EvaluateAsync("new Promise(r=>setTimeout(r,50)).then(()=>drawn===0 && pendingFrames()===0 && !PIXI.Ticker.system.started)")).GetBoolean());
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await AssertSoloAsync(browser, "tall", GiftTier.All[0]);
        Assert.Empty(browser.Errors);
    }

    // The page turns to portrait midway and the turn fails (#436), at the frame redrawn for it or already as the canvas is made
    // tall: the run ends there, failed, not played on and reported lit and ended. The next run lays the page out again, and plays
    // in portrait.
    [Theory]
    [InlineData("app", "render")]
    [InlineData("app.renderer", "resize")]
    public async Task A_run_fails_as_turning_the_page_does_and_the_next_plays_in_portrait(string owner, string step)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "失败的一场");
        await browser.EvaluateAsync($$"""
            advanceUntil(()=>playing).then(()=>{
              advanceClock(500);
              const owner={{owner}}, step=owner.{{step}};
              owner.{{step}}=()=>{owner.{{step}}=step;throw new Error('转屏失败');};
              return true;
            })
            """);
        await browser.CommandAsync("Emulation.setDeviceMetricsOverride", new { width = 1080, height = 1920, deviceScaleFactor = 1, mobile = false });
        await results.WaitAsync(update => update.State == PlaybackState.Failed);
        Assert.Equal("转屏失败", results.Items.Single(update => update.State == PlaybackState.Failed).Reason);
        Assert.True((await browser.EvaluateAsync("!playing && pendingFrames()===0 && document.querySelector('canvas').style.visibility==='hidden'")).GetBoolean());
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await AssertSoloAsync(browser, "tall", GiftTier.All[0]);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
        Assert.Empty(browser.Errors);
    }

    // Every scene, wide and tall, at either frame rate (#436): a test play stopped a second in clears the page and leaves it still,
    // reporting nothing, and the scene played again draws the design package's frames and reports its name lit and its end.
    [Theory]
    [InlineData("wide", 1920, 1080, "30")]
    [InlineData("wide", 1920, 1080, "60")]
    [InlineData("tall", 1080, 1920, "30")]
    [InlineData("tall", 1080, 1920, "60")]
    public async Task A_test_play_stopped_midway_clears_the_page_and_the_scene_plays_again(string view, int width, int height, string fps)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + Recorder, width, height);
        foreach (var tier in GiftTier.All)
        {
            await h.Client.GiftAnimation.TestPlayAsync(tier, "停下的一场");
            await browser.EvaluateAsync("advanceUntil(()=>playing).then(()=>{advanceClock(1000);return true;})");
            bool Stopping(SourcePlayback update) => update.ContentSummary == tier.Scene && update.TriggerReason == "停下的一场";
            await results.WaitAsync(update => Stopping(update) && update.State == PlaybackState.Playing);
            await h.Client.GiftAnimation.StopTestPlayAsync(results.Items.First(Stopping).Id);
            await browser.WaitAsync("!playing && document.querySelector('canvas').style.visibility==='hidden'");
            Assert.True((await browser.EvaluateAsync("advanceClock(20000);pendingFrames()===0 && !PIXI.Ticker.system.started && reports.length===0")).GetBoolean());
            await results.WaitAsync(update => Stopping(update) && update.State == PlaybackState.Stopped);
            await h.Client.GiftAnimation.TestPlayAsync(tier, "月落星河");
            await AssertSoloAsync(browser, view, tier);
            Assert.Equal("lit,ended", (await browser.EvaluateAsync("reports.splice(0).map(report=>report.event).join()")).GetString());
            await results.WaitAsync(update => update.ContentSummary == tier.Scene && update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
        }
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // A streaming software that blocks the page's sound still sees the scene play out and light the name, on the page's own clock.
    [Fact]
    public async Task A_scene_plays_and_reports_while_its_sound_is_blocked()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync();
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, "AudioContext.prototype.resume=()=>new Promise(()=>{});");
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await browser.WaitAsync("playing", 15);
        await browser.WaitAsync("!playing && document.querySelector('canvas').style.visibility==='hidden'", 15);
        await results.WaitAsync(update => update.State == PlaybackState.Completed);
        Assert.Equal("suspended", (await browser.EvaluateAsync("sound.state")).GetString());
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    /// <summary>The test play of <paramref name="tier"/> just told to the page, played on the probe's clock: it starts and ends
    /// transparent, draws frames.txt's frames of <paramref name="view"/> at the single viewer's moments and leaves the page still.
    /// Once its name is lit the clock waits for Core's answer, which a streaming software has within a frame or two.</summary>
    private static async Task AssertSoloAsync(ChromeBrowser browser, string view, GiftTier tier)
    {
        var run = await browser.EvaluateAsync($$"""
            (async()=>{
              await advanceUntil(()=>playing);
              const canvas=document.querySelector('canvas'), blank=()=>readFrame(canvas).every((v,i)=>i%4!==3 || v===0);
              advanceClock(0);
              const first=blank(), lines=[], drawn=[], scene=timeline.scenes.at(-1);
              let head=0;
              for(const [label,at] of soloMoments({{tier}}).sort((a,b)=>a[1]-b[1])){
                advanceClock((at-head)*1000);
                head=at;
                drawn.push(!blank());
                lines.push(['{{view}} clear solo-{{tier}}',label,at.toFixed(3),frameHash(canvas)].join(' '));
                while(elapsed>=scene.shown && scene.open)await new Promise(r=>setTimeout(r,10));
              }
              advanceClock((lengths[{{tier}}]-head)*1000+50);
              return {lines,first,drawn:drawn.every(Boolean),last:blank(),still:!playing && pendingFrames()===0};
            })()
            """);
        Assert.All(run.GetProperty("lines").EnumerateArray(), line => Assert.Contains(line.GetString(), Baseline));
        Assert.True(run.GetProperty("first").GetBoolean() && run.GetProperty("drawn").GetBoolean() && run.GetProperty("last").GetBoolean()
            && run.GetProperty("still").GetBoolean(), run.ToString());
    }

    // Each run as the design package arranges the same batches: 花开为你's 13 as its smart thanks, 蝶恋星月's 6 then 2 and
    // 星海鲸梦's 1 then 2 as in its relay, where the thanks are kept and then rewritten with the names.
    [Theory]
    [InlineData("wide", 1920, 1080, "30")]
    [InlineData("wide", 1920, 1080, "60")]
    [InlineData("tall", 1080, 1920, "30")]
    [InlineData("tall", 1080, 1920, "60")]
    public async Task A_scene_turns_to_each_batch_core_picks_as_the_design_package_does(string view, int width, int height, string fps)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + Recorder,
            width, height);
        await browser.EvaluateAsync(PlayRun);
        // 花开为你's rounds end at the same moment, so the run they open picks its first batch from all of them; 蝶恋星月's end once
        // that run has closed, and open a run of their own.
        End(h, 10000, Thirteen);
        AssertThirteen(await browser.EvaluateAsync("playRun(smartLabel)"), view);
        End(h, 50000, "初雪", "晚霞", "青禾", "听雨", "夏夜", "南风", "远山", "潮汐");
        AssertRun(await browser.EvaluateAsync("playRun(mixedLabel(2))"), $"{view} clear relay 2",
            [(0, 3.77, 6), (5.87, 6.27, 2)], 10.5);
        End(h, 200000, "云海");
        await results.WaitAsync(update => update is { Nickname: "云海", State: PlaybackState.Playing });
        End(h, 200000, "北岛", "浅梦");
        AssertRun(await browser.EvaluateAsync("playRun(mixedLabel(3))"), $"{view} clear relay 3",
            [(0, 5.2, 1), (7.3, 7.7, 2)], 12.5);
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
        Assert.Empty(browser.Errors);
    }

    // #436's 混送基准场景 and the design package's 轮换接换档, their gifts from mixed.js pushed into the room while the real page plays
    // (#451): Core ends each round after its 3 quiet seconds and picks each batch as the page lights the one before, and the
    // relay's 星海鲸梦 opens a run of its own 2.7 s after the run before has left, on its timeline. The page arranges the design
    // package's batches at its moments, 3 s earlier as it starts with the first run, draws frames.txt's frame at each of them, and
    // every round is lit once.
    [Theory]
    [InlineData("wide", 1920, 1080, "original", "30")]
    [InlineData("wide", 1920, 1080, "original", "60")]
    [InlineData("tall", 1080, 1920, "original", "30")]
    [InlineData("tall", 1080, 1920, "original", "60")]
    [InlineData("wide", 1920, 1080, "relay", "30")]
    [InlineData("wide", 1920, 1080, "relay", "60")]
    [InlineData("tall", 1080, 1920, "relay", "30")]
    [InlineData("tall", 1080, 1920, "relay", "60")]
    public async Task A_mixed_replay_plays_on_the_real_page_as_the_design_package_arranges_it(string view, int width, int height, string mode, string fps)
    {
        await using var h = new WatchHarness(enableStreamOverlay: true);
        await h.LoginAsync();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + Recorder, width, height);
        await browser.EvaluateAsync(Replaying);
        var design = await browser.EvaluateAsync($$"""
            (()=>{
              {{File.ReadAllText(FixtureFile.InRepository("docs/design/gift-animation/mixed.js"))}}
              const run=arrange(), {gifts}=mixedShow('{{mode}}',run);
              return {gifts,scenes:shape(run.timeline)};
            })()
            """);
        var gifts = Assert.IsType<ReplayGift[]>(design.GetProperty("gifts").Deserialize<ReplayGift[]>(WebServer.Json));
        await using var updates = await h.WatchConnectedAsync(includeGiftRounds: true);
        var replay = new Replay(h, updates, browser, gifts);
        await replay.OpenAsync();
        await replay.PlayAsync();
        var played = await browser.EvaluateAsync("({scenes:shape(timeline),lines:replay.lines})");
        Assert.Equal(Arranged(design.GetProperty("scenes"), 0), Arranged(played.GetProperty("scenes"), Replay.FirstRun));
        // check.mjs's moments: each scene's start, and the end.
        var scenes = played.GetProperty("scenes").EnumerateArray().ToArray();
        Assert.Equal(mode == "original" ? [3, 9.3, 17.8, 26.8, 33.1, 41.1] : [3, 11.8, 20.8, 34, 46.5],
            scenes.Select(scene => scene.GetProperty("start").GetDouble()).Append(scenes[^1].GetProperty("end").GetDouble()).Select(at => Math.Round(at + Replay.FirstRun, 2)));
        Assert.Equal(Saved($"{view} clear {mode} "), played.GetProperty("lines").EnumerateObject().ToDictionary(line => line.Name, line => line.Value.ToString()));
        var rounds = gifts.DistinctBy(gift => gift.Uid).Count();
        await results.WaitAsync(update => update is { IsTest: false, State: PlaybackState.Completed }, rounds);
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
        Assert.Empty(browser.Errors);
    }

    // A page still loading as another streaming software lights the run's batches keeps those it is told meanwhile, and the last,
    // in order. Once it starts it plays the run from its first batch, as the page told each batch in turn does above: the same
    // moments and frames, each batch reported lit as its names are.
    [Fact]
    public async Task A_page_still_loading_keeps_the_batches_told_meanwhile_and_plays_them_from_the_first()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        // On the probe's clock, the page loads only as the test moves it. delivered is what its event stream has handed it.
        await using var browser = await OpenAsync(h, Probe + Recorder + """

            window.delivered=[];
            const Source=EventSource;
            window.EventSource=class extends Source{
              constructor(...rest){
                super(...rest);
                this.addEventListener('message',event=>delivered.push(JSON.parse(event.data).batch));
                this.addEventListener('last',()=>delivered.push('last'));
              }
            };
            """);
        await browser.EvaluateAsync(PlayRun);
        using var other = await GiftPage.ConnectAsync(h);
        End(h, 10000, Thirteen);
        for (var batch = 1; batch <= 2; batch++) await other.LitAsync(await other.NextAsync());
        await other.NextLastAsync();
        // All of it reaches the page before the clock moves, while it still loads.
        await browser.WaitAsync("delivered.join()==='1,2,last'");
        Assert.False((await browser.EvaluateAsync("playing")).GetBoolean());
        Assert.Equal("false,10,3", (await browser.EvaluateAsync(
            "advanceUntil(()=>playing).then(()=>timeline.scenes.map(scene=>[scene.open,...scene.pages.map(page=>page.names.length)]).join())")).GetString());
        AssertThirteen(await browser.EvaluateAsync("playRun(smartLabel)"), "wide");
        await results.WaitAsync(update => update.State == PlaybackState.Completed, 13);
        Assert.Empty(browser.Errors);
    }

    // The longest wording allowed, 12 字 of 感谢文字 and 20 字 of 祝福, stays inside the text area with its flourishes; a run of one
    // then several rewrites the line for one with the line for several.
    [Theory]
    [InlineData(1920, 1080, "30")]
    [InlineData(1920, 1080, "60")]
    [InlineData(1080, 1920, "30")]
    [InlineData(1080, 1920, "60")]
    public async Task Saved_wording_is_written_inside_the_text_area_and_the_line_for_several_follows_the_line_for_one(int width, int height, string fps)
    {
        const string single = "谢谢你送来的这份满满心意", joint = "谢谢大家送来的满满心意呀", blessing = "愿世间所有的美好，都向你奔赴，岁岁常欢愉";
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"), ("gift_animation.thanks_single", single),
            ("gift_animation.thanks_joint", joint), ("gift_animation.blessing_60", blessing), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + Recorder
            + PlayRun + Writing, width, height);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[3], "月落星河");
        await browser.EvaluateAsync("playRun(null)");
        Assert.True((await browser.EvaluateAsync(
            $"{MarginsFaint(Margin(width, height))} && written.join('').includes('{single}') && written.join('').includes('{blessing}')")).GetBoolean());
        End(h, 200000, "云海");
        await results.WaitAsync(update => update is { Nickname: "云海", State: PlaybackState.Playing });
        End(h, 200000, "北岛", "浅梦");
        await browser.EvaluateAsync("written.length=0;playRun(null)");
        Assert.True((await browser.EvaluateAsync($"written.join('').indexOf('{joint}')>written.join('').indexOf('{single}')")).GetBoolean());
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
        Assert.Empty(browser.Errors);
    }

    // Several viewers' names keep each to its own cell however long they are, in a row of two and in rows of more, wide and
    // tall: none reaches the name beside it, and none leaves the text area, 1320 of the paper's 1480 across, 924 in portrait.
    [Theory]
    [InlineData(1920, 1080, 2, "30")]
    [InlineData(1920, 1080, 2, "60")]
    [InlineData(1920, 1080, 7, "30")]
    [InlineData(1920, 1080, 7, "60")]
    [InlineData(1080, 1920, 2, "30")]
    [InlineData(1080, 1920, 2, "60")]
    [InlineData(1080, 1920, 7, "30")]
    [InlineData(1080, 1920, 7, "60")]
    public async Task Long_names_of_several_viewers_keep_to_their_own_cells(int width, int height, int viewers, string fps)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"), ("gift_animation.fps", fps));
        await using var browser = await OpenAsync(h, Probe + Writing, width, height);
        var margin = Margin(width, height);
        End(h, 10000, [.. Enumerable.Range(1, viewers).Select(i => $"昵称很长的观众第{i}位")]);
        var lit = await browser.EvaluateAsync(
            $"advanceUntil(()=>playing).then(()=>({{names:timeline.groups[0].names.map(name=>placed[name]),faint:{MarginsFaint(margin)}}}))");
        var names = lit.GetProperty("names").EnumerateArray().Select(name => (Left: name.GetProperty("left").GetDouble(),
            Right: name.GetProperty("right").GetDouble(), Row: name.GetProperty("row").GetInt32())).ToArray();
        Assert.Equal(viewers, names.Length);
        Assert.All(names, name => Assert.InRange(name.Right - name.Left, 100, Paper - 2 * margin));
        Assert.All(names, name => Assert.True(name.Left >= margin && name.Right <= Paper - margin, $"{name} leaves the text area"));
        foreach (var row in names.GroupBy(name => name.Row).Select(row => row.OrderBy(name => name.Left).ToArray()))
            Assert.All(row.Zip(row.Skip(1)), pair => Assert.True(pair.First.Right < pair.Second.Left, $"{pair.First} reaches {pair.Second}"));
        Assert.True(lit.GetProperty("faint").GetBoolean());
        Assert.Empty(browser.Errors);
    }

    [Theory]
    [InlineData(false, 1920, 1080, "30")]
    [InlineData(false, 1920, 1080, "60")]
    [InlineData(false, 1080, 1920, "30")]
    [InlineData(false, 1080, 1920, "60")]
    [InlineData(true, 1920, 1080, "30")]
    [InlineData(true, 1920, 1080, "60")]
    [InlineData(true, 1080, 1920, "30")]
    [InlineData(true, 1080, 1920, "60")]
    public async Task A_failed_load_or_frame_fails_only_that_run(bool frameFailure, int width, int height, string fps)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, $$"""
            window.failWebGL={{(frameFailure ? "false" : "true")}};
            const getContext=HTMLCanvasElement.prototype.getContext;
            HTMLCanvasElement.prototype.getContext=function(type,...rest){return failWebGL && type.startsWith('webgl') ? null : getContext.call(this,type,...rest);};
            """, width, height);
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
        // It has played once the page says it ended.
        await browser.WaitAsync("playing", 15);
        await browser.WaitAsync("!playing", 15);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "下一场" });
    }

    // A 星愿之树 coming half a second after a 花开为你 played out goes on its timeline and keeps the beat, with its fireworks. One
    // that came at once and failed its first frame first (#436) is taken back off it: the 星愿之树 after starts where it would
    // have with nothing failing, and its score is the same.
    [Fact]
    public async Task A_run_whose_first_frame_fails_leaves_the_run_after_it_the_beat_of_the_one_played_before()
    {
        var played = new List<string>();
        foreach (var fails in new[] { false, true })
        {
            await using var h = new WatchHarness();
            await h.ApplySettingsAsync();
            await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
            await using var browser = await OpenAudibleAsync(h, Probe);
            await browser.EvaluateAsync(PlayOut);
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "花开");
            await browser.EvaluateAsync("playOut('花开')");
            await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "花开" });
            if (fails)
            {
                await browser.EvaluateAsync("(()=>{const render=app.render.bind(app);app.render=()=>{app.render=render;throw new Error('绘制失败');};return true;})()");
                await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[3], "失败的一场");
                await results.WaitAsync(update => update.State == PlaybackState.Failed);
            }
            await browser.EvaluateAsync("advanceClock(500);true");
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[3], "星愿");
            played.Add((await browser.EvaluateAsync("playOut('星愿')")).ToString());
            Assert.Empty(browser.Errors);
        }
        Assert.Contains("burst", played[0]);
        Assert.Equal(played[0], played[1]);
    }

    // playOut(name) plays the run just told to the page, for name, on the probe's clock, its sound on, to its end once Core's last
    // has closed its scene: where the scene starts on the timeline and the fireworks its score hands to be played. Once the page
    // has loaded, the clock holds until it has the run, which goes on the timeline as long after the last as the clock has moved.
    private const string PlayOut = """
        (()=>{
          const original=perform, booms=[];
          perform=(...args)=>{
            booms.push(...args[2].filter(note=>note.part==='burst' || note.part==='embers').map(note=>note.part+' '+note.at.toFixed(3)));
            return original(...args);
          };
          window.playOut=async name=>{
            await advanceUntil(()=>trim!==undefined);
            while(timeline?.groups.at(-1).names[0]!==name)await new Promise(r=>setTimeout(r,10));
            await advanceUntil(()=>playing && band);
            const scene=timeline.scenes.at(-1);
            advanceClock((scene.shown-elapsed)*1000+50);
            while(scene.open)await new Promise(r=>setTimeout(r,10));
            advanceClock((scene.end-elapsed)*1000+50);
            return {start:scene.start,fireworks:booms.splice(0)};
          };
          return true;
        })()
        """;

    // A load that fails with Pixi already up, unlike the one above, which stops at the page's own look for WebGL before it: the
    // instruments do not decode as the page loads, nor for the run that then loads again. That run fails for that reason and the
    // page asks for no frame; the next run loads what is missing, Pixi not among it, and draws the design package's frames.
    [Fact]
    public async Task A_run_fails_as_the_instruments_do_not_decode_and_the_next_loads_only_them_and_plays()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + """

            window.decodes=0;
            window.failDecode=true;
            const decode=BaseAudioContext.prototype.decodeAudioData;
            BaseAudioContext.prototype.decodeAudioData=function(...rest){
              decodes++;
              return failDecode ? Promise.reject(new Error('音色解码失败')) : decode.apply(this,rest);
            };
            """);
        await browser.EvaluateAsync("advanceUntil(()=>decodes===1).then(()=>true)");
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "失败的一场");
        await results.WaitAsync(update => update.State == PlaybackState.Failed);
        Assert.Equal("音色解码失败", results.Items.Single(update => update.State == PlaybackState.Failed).Reason);
        Assert.Equal("2,0,false", (await browser.EvaluateAsync("[decodes,pendingFrames(),PIXI.Ticker.system.started].join()")).GetString());
        await browser.EvaluateAsync("failDecode=false;true");
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await AssertSoloAsync(browser, "wide", GiftTier.All[0]);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
        Assert.Equal(3, (await browser.EvaluateAsync("decodes")).GetInt32());
        Assert.Empty(browser.Errors);
    }

    // A scene's build breaks off as the page loads, and again for each of the next two runs (#436): 蝶恋星月, at the cloud after
    // the first of its that draws the ink. The run after builds that scene and those after it, the one before it built once.
    [Fact]
    public Task A_scene_whose_build_breaks_off_leaves_nothing_behind_for_the_run_that_builds_it() => AssertBreaksLeaveNothingBehindAsync("""
        (()=>{
          const build=preload, made=cloud;
          let inks;
          preload=value=>{inks=inkShaders.length;build(value);};
          cloud=(...rest)=>{
            if(breaks && tier===40 && inkShaders.length>inks){breaks--;throw new Error('场景搭建失败');}
            return made(...rest);
          };
          return true;
        })()
        """, "场景搭建失败", "30,40,40,40,40,50,60");

    // The lettering breaks off as it mounts, once every scene is built, as the page loads and again for each of the next two runs
    // (#436). The run after builds no scene again.
    [Fact]
    public Task A_title_whose_mounting_breaks_off_leaves_nothing_behind_for_the_run_that_mounts_it() => AssertBreaksLeaveNothingBehindAsync("""
        (()=>{
          const add=app.stage.addChild;
          app.stage.addChild=function(child,...rest){
            if(breaks && child instanceof PIXI.Mesh){breaks--;throw new Error('艺术字挂载失败');}
            return add.call(this,child,...rest);
          };
          return true;
        })()
        """, "艺术字挂载失败", "30,40,50,60");

    /// <summary>A part of the load breaks off for <paramref name="reason"/> as the page loads, and again for each of the next two
    /// runs, as <paramref name="breaking"/> breaks it while window.breaks is above 0: each attempt fails the run that waited for
    /// it and leaves nothing of itself on the page. The run after loads what is still missing, the scenes built in all being
    /// <paramref name="builds"/>, and plays; the page then holds the layers, the shaders drawing the names' ink and the textures
    /// Pixi keeps that a page loaded with nothing breaking holds, and as many listeners on the paper the names are inked on,
    /// which the caption and every ink shader read, and on the empty texture each title's shader is made with.</summary>
    private static async Task AssertBreaksLeaveNothingBehindAsync(string breaking, string reason, string builds)
    {
        const string held = "[app.stage.children.length,inkShaders.length,PIXI.Cache._cache.size,caption.texture.source.listenerCount('change'),"
            + "PIXI.Texture.EMPTY.source.listenerCount('change')].join()";
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe);
        // Before the page's first frame, which it waits for to build its first scene.
        await browser.EvaluateAsync("""
            (()=>{
              const build=preload;
              window.builds=[];window.breaks=3;
              preload=value=>{builds.push(value);build(value);};
              return true;
            })()
            """);
        await browser.EvaluateAsync(breaking);
        await browser.EvaluateAsync("advanceUntil(()=>breaks===2).then(()=>true)");
        foreach (var left in new[] { 1, 0 })
        {
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "失败的一场");
            await browser.EvaluateAsync($"advanceUntil(()=>breaks==={left}).then(()=>true)");
            await results.WaitAsync(update => update.State == PlaybackState.Failed && update.Reason == reason, 2 - left);
        }
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await AssertSoloAsync(browser, "wide", GiftTier.All[0]);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
        var after = (await browser.EvaluateAsync(held)).GetString();
        Assert.Equal(builds, (await browser.EvaluateAsync("builds.join()")).GetString());
        Assert.Empty(browser.Errors);

        Assert.Equal(await HeldOnceReloadedAsync(browser, h, held), after);
    }

    /// <summary>What <paramref name="held"/> counts on the page opened again, nothing breaking as it loads.</summary>
    private static async Task<string?> HeldOnceReloadedAsync(ChromeBrowser browser, WatchHarness h, string held)
    {
        await browser.EvaluateAsync("window.stale=true");
        await browser.CommandAsync("Page.navigate", new { url = h.Client.WebService.Status.GiftAnimationAddress });
        await browser.WaitAsync("!window.stale && document.readyState==='complete'");
        await browser.EvaluateAsync("advanceUntil(()=>trim!==undefined).then(()=>true)");
        return (await browser.EvaluateAsync(held)).GetString();
    }

    // A part of the page does not come as it loads, nor for the run that then loads again (#436): the names' font, the
    // instruments' script, a scene's, or Pixi's, which the scripts after it need as they run. That run fails, as with any load
    // that failed, and writes no name in another font. The next run asks for what is missing again, which now comes, and draws
    // the design package's frames, the name in its font: no streamer has to refresh the browser source.
    [Theory]
    [InlineData("*name-font.woff2", "昵称字体没加载到")]
    [InlineData("*instruments.js", "页面脚本没加载到：/gift-animation/instruments.js")]
    [InlineData("*garden.js", "页面脚本没加载到：/gift-animation/garden.js")]
    [InlineData("*pixi.js", "页面脚本没加载到：/video/lib/pixi.js")]
    public async Task A_run_fails_as_a_part_of_the_page_does_not_come_and_the_next_asks_for_it_again_and_plays(string blocked, string reason)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe, blocked: blocked);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "失败的一场");
        await results.WaitAsync(update => update.State is PlaybackState.Failed or PlaybackState.Completed);
        var failed = results.Items.Single(update => update.State is PlaybackState.Failed or PlaybackState.Completed);
        Assert.Equal((PlaybackState.Failed, reason), (failed.State, failed.Reason));
        await browser.BlockAsync();
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        // The player's script is among what was still to come.
        await browser.WaitAsync("typeof giftPlayer==='object'");
        await AssertSoloAsync(browser, "wide", GiftTier.All[0]);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
    }

    // The browser takes the canvas's WebGL context away mid-run: nothing is drawn from then on, so the run has failed, not
    // played, and the page stops. With the context back, the next run draws the frames of the design package, wide and tall, at
    // either frame rate.
    [Theory]
    [InlineData("wide", 1920, 1080, "30")]
    [InlineData("wide", 1920, 1080, "60")]
    [InlineData("tall", 1080, 1920, "30")]
    [InlineData("tall", 1080, 1920, "60")]
    public async Task A_run_fails_as_the_webgl_context_is_lost_and_the_next_plays_once_it_is_back(string view, int width, int height, string fps)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.fps", fps));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe, width, height);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "丢了画面");
        await browser.EvaluateAsync("advanceUntil(()=>playing).then(()=>{advanceClock(1000);return true;})");
        await browser.LoseContextAsync();
        // A page that played on would light the name and end the run, as if it had been seen.
        Assert.True((await browser.EvaluateAsync("""
            (async()=>{
              const scene=timeline.scenes.at(-1);
              advanceClock((scene.shown-elapsed)*1000+50);
              while(playing && scene.open)await new Promise(r=>setTimeout(r,10));
              advanceClock((scene.end-elapsed)*1000+50);
              return !playing && pendingFrames()===0 && document.querySelector('canvas').style.visibility==='hidden';
            })()
            """)).GetBoolean());
        await results.WaitAsync(update => update.State is PlaybackState.Failed or PlaybackState.Completed);
        var ended = results.Items.Single(update => update.State is PlaybackState.Failed or PlaybackState.Completed);
        Assert.Equal((PlaybackState.Failed, ChromeBrowser.ContextLost), (ended.State, ended.Reason));
        await browser.RestoreContextAsync();
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        await AssertSoloAsync(browser, view, GiftTier.All[0]);
        await results.WaitAsync(update => update is { State: PlaybackState.Completed, TriggerReason: "月落星河" });
        Assert.Empty(browser.Errors);
    }

    // On a clock faster than any screen, each frame rate the streamer saves reaches the next test play without the page
    // reconnecting: on a steady 60 Hz screen 30 FPS draws every other refresh and 60 FPS every one, a 144 Hz screen gets no more,
    // nor does a 91, 103, 123 or 271 Hz one over 20 s (#436), and a 20 Hz screen and a long frame jump to the moment due. Both
    // light the name and end at the same moments, silently.
    [Fact]
    public async Task Each_frame_rate_caps_the_frames_drawn_and_jumps_to_the_moment_due_on_one_timeline()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAsync(h, Probe + Recorder);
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
                  await advanceUntil(()=>playing);
                  // The second test play goes on with the first one's timeline: its moments count from its own scene.
                  const render=app.render, drawn=[], scene=timeline.scenes.at(-1);
                  app.render=()=>drawn.push(elapsed-scene.start);
                  const refresh=async(hz,count)=>{
                    const from=drawn.length;
                    for(let i=0;i<count && playing;i++){
                      advanceClock(1000/hz);
                      while(reports.length && scene.open)await new Promise(r=>setTimeout(r,10));
                    }
                    return drawn.slice(from);
                  };
                  // 20 s each of refresh rates that are no multiple of the frame rate, nor nearly one, the scene's clock stopped
                  // meanwhile; 271 Hz is about nine times 30 FPS, and draws every ninth refresh.
                  giftPlayer.setSpeed(0);
                  const odd=[];
                  for(const hz of [91,103,123].concat(fps===60?[271]:[]))odd.push((await refresh(hz,20*hz)).length);
                  giftPlayer.setSpeed(1);
                  const start=performance.now();
                  const steady=(await refresh(60,60)).length, fast=(await refresh(144,144)).length, slow=await refresh(20,10);
                  const before=drawn.at(-1), long=await refresh(1000/400,1);
                  const due=(performance.now()-start)/1000-drawn.at(-1);
                  await refresh(60,600);
                  app.render=render;
                  return {odd,steady,fast,slow:slow.length,steps:slow.slice(1).map((at,i)=>at-slow[i]),long:long.length===1?long[0]-before:-1,due,
                    end:(performance.now()-start)/1000,
                    lit:reports.find(report=>report.event==='lit')?.at-scene.start,litAt:scene.shown-scene.start,total:scene.end-scene.start,
                    silent:!audible && !band};
                })()
                """);
            // The next test play is asked for once this one is over for Core too, which plays none while another plays.
            await results.WaitAsync(update => update.State == PlaybackState.Completed, runs.Count);
        }
        foreach (var (fps, run) in runs)
        {
            // (not far under either: a frame waits for the next refresh now and then)
            Assert.All(run.GetProperty("odd").EnumerateArray(), frames => Assert.InRange(frames.GetInt32(), 20 * fps * 99 / 100, 20 * fps + 1));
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
        Assert.Equal(runs[30].GetProperty("total").GetDouble(), runs[60].GetProperty("total").GetDouble(), 6);
        Assert.Equal(runs[30].GetProperty("litAt").GetDouble(), runs[60].GetProperty("litAt").GetDouble(), 6);
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport);
        Assert.Empty(browser.Errors);
    }

    // A frame so late that it crosses the lit name and the scene's end at once, as a streaming software starved of frames draws
    // it: the page lights the name and holds it there, still lit, until Core answers. Then it turns to the batch that waited,
    // which a late frame lights and holds the same way, or plays its exit; the time it held is dropped, and its music joins the
    // scene's clock again there.
    [Theory]
    [InlineData(false, "lit,ended")]
    [InlineData(true, "lit,lit,ended")]
    public async Task A_frame_late_past_the_scenes_end_holds_the_lit_name_until_core_answers(bool another, string reported)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.enabled", "true"));
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAudibleAsync(h, Probe + Recorder);
        End(h, 10000, "先送");
        await browser.EvaluateAsync(LateFrames);
        if (another) End(h, 10000, "后送");
        await h.Client.IdleAsync();
        foreach (var lit in reported.Split(',')[..^1].Select((_, i) => string.Join(',', Enumerable.Repeat("lit", i + 1))))
        {
            var held = await browser.EvaluateAsync("lateFrame()");
            Assert.Equal((lit, true), (held.GetProperty("events").GetString(), held.GetProperty("playing").GetBoolean()));
            var next = await browser.EvaluateAsync("answered()");
            Assert.Equal(1 / 30.0, next.GetProperty("moved").GetDouble(), 6);
            Assert.Equal(next.GetProperty("at").GetDouble(), Assert.Single(next.GetProperty("joined").EnumerateArray()).GetDouble(), 6);
        }
        var end = await browser.EvaluateAsync("""
            (()=>{
              advanceClock((timeline.total-elapsed+.1)*1000);
              return {events:reports.map(report=>report.event).join(),ended:reports.at(-1).at,total:timeline.total,still:!playing && pendingFrames()===0};
            })()
            """);
        Assert.Equal((reported, true), (end.GetProperty("events").GetString(), end.GetProperty("still").GetBoolean()));
        Assert.Equal(end.GetProperty("total").GetDouble(), end.GetProperty("ended").GetDouble(), 6);
        await results.WaitAsync(update => update.State == PlaybackState.Completed, another ? 2 : 1);
        Assert.DoesNotContain(results.Items, update => update.State is PlaybackState.Failed or PlaybackState.NoReport or PlaybackState.Skipped);
        Assert.Empty(browser.Errors);
    }

    // Core's answer to the batch lit comes 5 s late and no frame is drawn meanwhile, as a streaming software that does not refresh
    // the page draws none (#436), from right after the names are lit or from where they hold the clock: the page goes on from
    // where the names are still lit. Whether the answer is the next batch or that nothing follows, the next frame is one frame on
    // with the same names lit, not those 5 s on at the next batch's names or the run's end, and the music, which played on
    // meanwhile, joins the scene's clock again there.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task An_answer_late_with_no_frame_drawn_meanwhile_goes_on_from_where_the_names_are_still_lit(bool another, bool early)
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.enabled", "true"));
        await using var browser = await OpenAudibleAsync(h, Probe + Recorder);
        End(h, 10000, "先送");
        if (another) End(h, 10000, "后送");
        await browser.EvaluateAsync(LateFrames);
        var next = await browser.EvaluateAsync($$"""
            (async()=>{
              const held=playable(timeline);
              frameTo({{(early ? "timeline.scenes.at(-1).shown" : "held")}}+.05);
              idleClock(5000);
              return {...await answered(),held,events:reports.map(report=>report.event).join()};
            })()
            """);
        Assert.Equal(another ? "batch" : "last", next.GetProperty("answer").GetString());
        Assert.Equal(next.GetProperty("held").GetDouble() + 1 / 30.0, next.GetProperty("at").GetDouble(), 6);
        Assert.Equal(next.GetProperty("at").GetDouble(), Assert.Single(next.GetProperty("joined").EnumerateArray()).GetDouble(), 6);
        Assert.Equal("lit", next.GetProperty("events").GetString());
        Assert.Empty(browser.Errors);
    }

    // A batch waits for Core's answer where its names are still lit (#436): a single viewer's where they would leave if nothing
    // follows, several viewers' where the next batch would begin to scatter them, not where it would turn in. A frame late past
    // the scene's end draws the names held there, the frame a run on time draws as it gets there with the answer still to come;
    // and once answered, every moment of their exit, or of their scattering and of the next batch turning in and lit, is the
    // frame it is when the answer comes at once.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_batch_held_for_a_late_answer_is_drawn_as_with_an_answer_in_time(bool another)
    {
        var drawn = new List<string?[]>();
        foreach (var late in new[] { false, true })
        {
            await using var h = new WatchHarness();
            await h.ApplySettingsAsync(("gift_animation.volume", "0"), ("gift_animation.enabled", "true"));
            await using var browser = await OpenAsync(h, Probe);
            if (another)
            {
                End(h, 10000, "先送", "同送");
                End(h, 10000, "后送");
            }
            else End(h, 10000, "先送");
            var run = await browser.EvaluateAsync($$"""
                (async()=>{
                  await advanceUntil(()=>playing);
                  const scene=timeline.scenes.at(-1), canvas=document.querySelector('canvas'), held=playable(timeline);
                  // (a moment the clock is already past cannot be drawn any more)
                  const frame=at=>elapsed>at?'past':(advanceClock((at-elapsed)*1000),frameHash(canvas));
                  // One frame to the names lit, or late past the scene's end as it stands; then, in the same task, before Core's
                  // answer can come, the frame where they are held, which the late frame has drawn already.
                  advanceClock(({{(late ? "scene.end" : "scene.shown")}}+.05-elapsed)*1000);
                  const waiting=frame(held);
                  while(scene.open && scene.pages.length===1)await new Promise(r=>setTimeout(r,10));
                  const next=scene.pages[1];
                  const after=next?[next.start-.45,next.start-.3,next.start-.15,next.start+.2,next.shown+.5]:[held+.3,held+.6];
                  return {answer:next?'batch':scene.open?'none':'last',frames:[waiting,...after.map(frame)]};
                })()
                """);
            Assert.Equal(another ? "batch" : "last", run.GetProperty("answer").GetString());
            drawn.Add([.. run.GetProperty("frames").EnumerateArray().Select(frame => frame.GetString())]);
            Assert.Empty(browser.Errors);
        }
        Assert.Equal(drawn[0].Length, drawn[0].Distinct().Count());
        Assert.Equal(drawn[0], drawn[1]);
    }

    // A browser stamps a frame as it begins, and Core's answer may be handled after that and before the frame is drawn (#436):
    // the scene's clock, which the answer has brought up to its own moment, does not go back to the frame's and count the time
    // between the two twice.
    [Fact]
    public async Task A_frame_begun_before_an_answer_was_handled_counts_no_time_twice()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync(("gift_animation.volume", "0"));
        await using var browser = await OpenAsync(h, Probe);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        var run = await browser.EvaluateAsync("""
            (async()=>{
              await advanceUntil(()=>playing);
              const scene=timeline.scenes.at(-1);
              advanceClock((scene.shown-elapsed)*1000+50);
              const from=elapsed, since=performance.now();
              // The answer is handled 50 ms on, 8 ms into the frame drawn after it.
              idleClock(50);
              while(scene.open)await new Promise(r=>setTimeout(r,10));
              advanceClock(0,8);
              advanceClock(1000/30);
              return {moved:elapsed-from,clock:(performance.now()-since)/1000};
            })()
            """);
        Assert.Equal(run.GetProperty("clock").GetDouble(), run.GetProperty("moved").GetDouble(), 6);
        Assert.Empty(browser.Errors);
    }

    // No frame is drawn for 6.5 s, longer than the scene lasts, and the sound comes back before a frame does (#436): the music
    // joins the scene's clock no further than where the lit name holds it, and the run plays on to its end; it has not failed
    // for a note due before the sound's own clock began.
    [Fact]
    public async Task A_run_goes_on_as_the_sound_comes_back_before_any_frame_after_a_pause_longer_than_the_scene()
    {
        await using var h = new WatchHarness();
        await h.ApplySettingsAsync();
        await using var results = new Observations<SourcePlayback>(h, h.Client.GiftAnimation.GetUpdatesAsync);
        await using var browser = await OpenAudibleAsync(h, Probe);
        await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
        Assert.True((await browser.EvaluateAsync("""
            (async()=>{
              await advanceUntil(()=>playing && sound.state==='running');
              const scene=timeline.scenes.at(-1);
              idleClock(6500);
              await sound.suspend();
              await sound.resume();
              await new Promise(r=>setTimeout(r,100));
              advanceClock(0);
              while(playing && scene.open)await new Promise(r=>setTimeout(r,10));
              advanceClock((timeline.total-elapsed)*1000+50);
              return !playing;
            })()
            """)).GetBoolean());
        await results.WaitAsync(update => update.State is PlaybackState.Completed or PlaybackState.Failed);
        Assert.DoesNotContain(results.Items, update => update.State == PlaybackState.Failed);
        Assert.Empty(browser.Errors);
    }

    // The same notes at either frame rate, the saved volume of 100 at full gain; each on a page of its own, as a run coming soon
    // after another goes on with its beat.
    [Fact]
    public async Task Both_frame_rates_play_the_same_notes_at_the_volume_saved()
    {
        var played = new List<string?[]>();
        foreach (var fps in new[] { "30", "60" })
        {
            await using var h = new WatchHarness();
            await h.ApplySettingsAsync(("gift_animation.volume", "100"), ("entry_animation.volume", "10"), ("gift_animation.fps", fps));
            await using var browser = await OpenAudibleAsync(h);
            await browser.EvaluateAsync("""
                (()=>{
                  window.notes=[];
                  const original=perform;
                  perform=(...args)=>{notes.push(...args[2].map(note=>[note.at.toFixed(3),note.part,note.key].join(' ')));return original(...args);};
                  return true;
                })()
                """);
            await h.Client.GiftAnimation.TestPlayAsync(GiftTier.All[0], "月落星河");
            await browser.WaitAsync("playing && sound.state==='running' && master.gain.value===1", 15);
            await browser.WaitAsync("!playing && sound.state==='suspended' && !band", 15);
            played.Add([.. (await browser.EvaluateAsync("notes.splice(0)")).EnumerateArray().Select(note => note.GetString())]);
            Assert.Empty(browser.Errors);
        }
        Assert.NotEmpty(played[0]);
        Assert.Equal(played[0], played[1]);
    }

    // The names and wording keep to the text area, 1320 of the paper's 1480 across, 924 in portrait.
    private const int Paper = 1480;

    private static int Margin(int width, int height) => height > width ? 278 : 80;

    /// <summary>Page script: whether nothing but the soft shadow the lines cast spills into the paper's margins.</summary>
    private static string MarginsFaint(int margin) =>
        $"(()=>{{const g=paper.getContext('2d'), faint=x=>g.getImageData(x,0,{margin},paper.height).data.every((v,i)=>i%4!==3 || v<128);return faint(0) && faint(paper.width-{margin});}})()";

    /// <summary>The 送礼动画页 opened and clicked. A streaming software lets the page play sound unasked; a click lets headless
    /// Chrome play it too.</summary>
    private static async Task<ChromeBrowser> OpenAudibleAsync(WatchHarness h, string script = "", int width = 1920, int height = 1080)
    {
        var browser = await OpenAsync(h, script, width, height);
        await browser.ClickAsync();
        return browser;
    }

    // What the page reports, with the moment of the run it reports it at.
    private const string Recorder = """

        window.reports=[];
        const send=fetch.bind(window);
        window.fetch=(url,init)=>{ reports.push({...JSON.parse(init.body),at:elapsed}); return send(url,init); };
        """;

    // The run just told to the page, playing with its sound on the probe's clock, 3 s in, before its name is lit. frameTo(at) is
    // one frame from where the run is to that moment, and lateFrame() one to past the end of its scene as it stands: what the page
    // has reported by then, and whether it still plays. answered() waits for Core's answer
    // to the batch lit by that frame, which may have come already, and draws the next frame: how far the clock moved, the moment
    // it is at, where the music joined it since, and whether the answer was another batch or that nothing follows (last).
    private const string LateFrames = """
        (async()=>{
          await advanceUntil(()=>playing && sound.state==='running');
          window.joined=[];
          const original=concert;
          concert=(ctx,groups,options)=>{joined.push(options.offset);return original(ctx,groups,options);};
          advanceClock((3-elapsed)*1000);
          window.frameTo=at=>{
            window.told=timeline.scenes.at(-1).pages.length;
            advanceClock((at-elapsed)*1000);
          };
          window.lateFrame=()=>{
            frameTo(timeline.scenes.at(-1).end+.1);
            return {events:reports.map(report=>report.event).join(),playing};
          };
          window.answered=async()=>{
            const scene=timeline.scenes.at(-1), before=joined.length;
            while(scene.open && scene.pages.length===told)await new Promise(r=>setTimeout(r,10));
            const from=elapsed;
            advanceClock(1000/30);
            return {moved:elapsed-from,at:elapsed,joined:joined.slice(before),answer:scene.open?'batch':'last'};
          };
          return true;
        })()
        """;

    // Every text the page writes on a canvas, in order, and where each stands as it was last written: its left and right edges
    // and its row, in the canvas's pixels.
    private const string Writing = """

        window.written=[];
        window.placed={};
        const fillText=CanvasRenderingContext2D.prototype.fillText;
        CanvasRenderingContext2D.prototype.fillText=function(text,...rest){
          const at=this.getTransform(), box=this.measureText(text);
          written.push(text);
          placed[text]={left:at.e-box.actualBoundingBoxLeft*at.a,right:at.e+box.actualBoundingBoxRight*at.a,row:Math.round(at.f)};
          return fillText.call(this,text,...rest);
        };
        """;

    // Plays the next run on the probe's clock from its first frame: it stops on each batch's lit moment until Core answers, no
    // time at all for a run the page was told whole, hashes the frame at each of the scene's moments under the probe's
    // label(kind, batch) (null for none), and returns the hashes, the batches as the page arranged them, the run's length and the
    // reports, their moments counted from the run's scene, as a run soon after another goes on with its timeline.
    private const string PlayRun = """
        window.playRun=async label=>{
          await advanceUntil(()=>playing);
          advanceClock(0);
          reports.length=0;
          const canvas=document.querySelector('canvas'), scene=timeline.scenes.at(-1), lines=[];
          let head=scene.start;
          const to=until=>{
            const due=(label?sceneMoments(scene,label):[]).filter(([name,at])=>at<until && !lines.some(line=>line[0]===name));
            for(const [name,at] of due.sort((a,b)=>a[1]-b[1])){ advanceClock((at-head)*1000); head=at; lines.push([name,frameHash(canvas)]); }
            advanceClock((until-head)*1000); head=until;
          };
          for(let k=0;k<scene.pages.length;k++){
            to(scene.pages[k].shown+1/60);
            while(scene.pages.length===k+1 && scene.open)await new Promise(r=>setTimeout(r,10));
          }
          to(scene.end+1/30);
          return {lines,reports:reports.map(report=>({...report,at:report.at-scene.start})),groups:scene.pages.map(g=>[g.start-scene.start,g.shown-scene.start,g.names.length]),
            total:scene.end-scene.start,still:!playing && pendingFrames()===0};
        };
        """;

    // A replay's page in steps Core's clock keeps pace with: next() is the next moment it has to be at, none while nothing plays:
    // the lit moment of the batch handed over last, a moment of frames.txt's not drawn yet, or the end of the run once nothing
    // follows. to(at) draws the frame there, hashes it under its label, and once it lights a batch waits for Core's answer.
    // shape(timeline) is what a timeline arranged, without its links.
    private const string Replaying = """
        window.replay={
          lines:{},
          next(){
            if(!playing)return null;
            const lit=reports.filter(report=>report.event==='lit').length;
            return Math.min(...mixedMoments().filter(([label])=>!(label in replay.lines)).map(([,at])=>at),
              lit<timeline.groups.length?timeline.groups.at(-1).shown+.001:Infinity,timeline.scenes.at(-1).open?Infinity:timeline.total+.001);
          },
          async to(at){
            const lit=reports.filter(report=>report.event==='lit').length;
            advanceClock((at-elapsed)*1000);
            for(const [label,moment] of mixedMoments())if(moment===at)replay.lines[label]??=frameHash(document.querySelector('canvas'));
            if(reports.filter(report=>report.event==='lit').length>lit)
              while(timeline.groups.length===lit+1 && timeline.scenes.at(-1).open)await new Promise(r=>setTimeout(r,10));
            return true;
          },
        };
        window.shape=timeline=>timeline.scenes.map(({tier,start,end,pages})=>({tier,start,end,pages:pages.map(({start,shown,names})=>({start,shown,names}))}));
        true
        """;

    /// <summary>A replay's gifts pushed into the room on Core's clock while its page plays on the probe's clock, both counted from
    /// the replay's start, the page's runs 3 s behind as the first opens at 3 s. Each step brings Core to the next gift, or to the
    /// next moment the page has to be at and the page after it; while nothing plays, both move on to the next gift or to the end of
    /// a round, its 3 quiet seconds after its last gift, which opens a run.</summary>
    private sealed class Replay(WatchHarness h, IAsyncEnumerator<WatchUpdate> updates, ChromeBrowser browser, ReplayGift[] gifts)
    {
        public const double FirstRun = 3;
        private readonly DateTimeOffset start = h.Time.GetUtcNow();
        private readonly double[] ends = [.. gifts.GroupBy(gift => gift.Uid).Select(round => round.Max(gift => gift.At) + 3).Order()];
        private int pushed;
        private double clock, page;

        /// <summary>The first 3 s, to where the rounds ending then open the first run together, on a page that has loaded.</summary>
        public async Task OpenAsync()
        {
            // The page loads on the probe's clock too: it has once the last thing the player loads is there.
            await browser.EvaluateAsync("advanceUntil(()=>trim!==undefined).then(()=>true)");
            while (gifts[pushed].At < FirstRun) await PushAsync();
            await CoreAsync(FirstRun, null);
            await browser.WaitAsync("playing && timeline.groups[0].names.length>1");
            await browser.EvaluateAsync("reports.length=0");
            page = FirstRun;
        }

        public async Task PlayAsync()
        {
            while (true)
            {
                var next = await browser.EvaluateAsync("replay.next()");
                if (next.ValueKind == JsonValueKind.Number) await StepAsync(next.GetDouble());
                else if (!await RestAsync()) return;
            }
        }

        /// <summary>The page plays: Core moves on to the next gift, or to the page's next moment and the page after it.</summary>
        private async Task StepAsync(double moment)
        {
            var at = moment + FirstRun;
            if (pushed < gifts.Length && gifts[pushed].At <= at)
            {
                await PushAsync();
                return;
            }
            await CoreAsync(at, null);
            await browser.EvaluateAsync($"replay.to({moment.ToString("R", CultureInfo.InvariantCulture)})");
            page = at;
        }

        /// <summary>Nothing plays: both clocks move on, the page's first, to the next gift or to the end of a round, which opens a run;
        /// false once neither is left.</summary>
        private async Task<bool> RestAsync()
        {
            var gift = pushed < gifts.Length ? gifts[pushed].At : double.PositiveInfinity;
            var end = ends.FirstOrDefault(at => at > clock, double.PositiveInfinity);
            var next = Math.Min(gift, end);
            if (double.IsPositiveInfinity(next)) return false;
            await browser.EvaluateAsync($"advanceClock({((next - page) * 1000).ToString("R", CultureInfo.InvariantCulture)});true");
            page = next;
            if (gift <= end) await PushAsync();
            else
            {
                await CoreAsync(end, null);
                await browser.WaitAsync("playing");
            }
            return true;
        }

        private Task PushAsync()
        {
            var gift = gifts[pushed++];
            return CoreAsync(gift.At, gift.Message());
        }

        private async Task CoreAsync(double at, string? message)
        {
            h.Time.Advance(start + TimeSpan.FromMilliseconds(Math.Round(at * 1000)) - h.Time.GetUtcNow());
            await h.PushAndCollectAsync(updates, message is null ? [] : [message]);
            clock = at;
        }
    }

    /// <summary>Each scene a timeline arranged, <paramref name="shift"/> s later: its 送礼档, start and end, and each batch's
    /// start, lit moment and names.</summary>
    private static string[] Arranged(JsonElement scenes, double shift)
    {
        string At(JsonElement each, string moment) => (each.GetProperty(moment).GetDouble() + shift).ToString("F2", CultureInfo.InvariantCulture);
        return [.. scenes.EnumerateArray().Select(scene => string.Join(' ', [scene.GetProperty("tier").ToString(), At(scene, "start"), At(scene, "end"),
            .. scene.GetProperty("pages").EnumerateArray().Select(page => string.Join(',', [At(page, "start"), At(page, "shown"),
                .. page.GetProperty("names").EnumerateArray().Select(name => name.GetString())]))]))];
    }

    /// <summary>Rounds of <paramref name="coins"/> end for viewers of these names at the same moment, in this order, as the room
    /// connection hands them over together.</summary>
    private static void End(WatchHarness h, long coins, params string[] names) => h.Client.GiftAnimation.Enqueue(
        [.. names.Select((name, i) => new GiftRoundEnded(6, 10001 + i, name, coins, h.Time.GetUtcNow(), h.Time.GetTimestamp()))], CancellationToken.None);

    /// <summary>The run's frame at each moment is the baseline's line starting with <paramref name="key"/> and the moment's label,
    /// its batches are lit at the design package's moments, each reported lit within a frame of them, and the run ended at its
    /// end, leaving the page still.</summary>
    private static void AssertRun(JsonElement run, string key, (double Start, double Shown, int Names)[] batches, double total)
    {
        Assert.Equal(Saved(key), run.GetProperty("lines").EnumerateArray().ToDictionary(line => line[0].ToString(), line => line[1].ToString()));
        Assert.Equal(batches, run.GetProperty("groups").EnumerateArray().Select(group => (Math.Round(group[0].GetDouble(), 2), Math.Round(group[1].GetDouble(), 2), group[2].GetInt32())));
        Assert.Equal(total, run.GetProperty("total").GetDouble(), 6);
        var reports = run.GetProperty("reports").EnumerateArray().Select(report => (Event: report.GetProperty("event").GetString(), At: report.GetProperty("at").GetDouble())).ToArray();
        Assert.Equal([.. batches.Select(_ => "lit"), "ended"], reports.Select(report => report.Event));
        Assert.All(batches.Zip(reports), pair => Assert.InRange(pair.Second.At, pair.First.Shown, pair.First.Shown + 1 / 30.0));
        Assert.Equal(total, reports[^1].At, 6);
        Assert.True(run.GetProperty("still").GetBoolean());
    }

    // The viewers of the design package's 智能感谢 of 13, whose frames frames.txt keeps.
    private static readonly string[] Thirteen = ["月落星河", "星野花海", "夏夜微光", "浅梦小鹿", "北岛晴岚", "初雪听雨", "青空白鲸", "暮色飞鸟", "南风晚风", "云上流萤",
        "月落花海", "星野微光", "夏夜小鹿"];

    /// <summary>The run is 花开为你 for <see cref="Thirteen"/> as the design package plays it: ten names lit at 3.14 s, the other
    /// three at 5.64 s, and its end at 9.5 s.</summary>
    private static void AssertThirteen(JsonElement run, string view) =>
        AssertRun(run, $"{view} clear smart-13 ", [(0, 3.14, 10), (5.24, 5.64, 3)], 9.5);

    /// <summary>frames.txt's frames of the lines starting with <paramref name="key"/>, by their labels.</summary>
    private static Dictionary<string, string> Saved(string key) =>
        Baseline.Where(saved => saved.StartsWith(key)).Select(saved => saved.Split(' ')).ToDictionary(saved => saved[3], saved => saved[5]);

    /// <summary>The 送礼动画页 opened with <paramref name="script"/> run before its own scripts, what it asks for at an address
    /// like <paramref name="blocked"/> not coming.</summary>
    private static async Task<ChromeBrowser> OpenAsync(WatchHarness h, string script, int width = 1920, int height = 1080, string? blocked = null)
    {
        var browser = new ChromeBrowser();
        await browser.OpenAsync(h.DataDirectory, "about:blank", width, height);
        await browser.CommandAsync("Page.addScriptToEvaluateOnNewDocument", new { source = script });
        if (blocked is not null) await browser.BlockAsync(blocked);
        await browser.CommandAsync("Page.navigate", new { url = h.Client.WebService.Status.GiftAnimationAddress });
        await browser.WaitAsync("document.readyState==='complete'");
        await Eventually.TrueAsync(() => h.Client.WebService.Status.GiftAnimationConnections == 1);
        return browser;
    }
}
