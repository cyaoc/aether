using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Aether.Core.Tests.Support;

namespace Aether.Core.Tests;

/// <summary>The 桌宠页 in a real browser: what happens in the room and the saved settings reach it as SSE events, and its engine
/// plays them. The page's clock is an animation, so these tests stop it and move it by hand.</summary>
public sealed class DesktopPetBrowserTests
{
    private const string Clock = "document.getAnimations()[0]";
    private const string TwoFrames = "new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true))))";
    // The box of what the page draws, as [left, top, right, bottom], or null when it is transparent.
    private const string OpaqueBox = """
        (() => {
          const canvas = document.querySelector('canvas'), { width, height } = canvas, data = canvas.getContext('2d').getImageData(0, 0, width, height).data;
          let box = null;
          for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) if (data[(y * width + x) * 4 + 3] > 128)
            box = box ? [Math.min(box[0], x), Math.min(box[1], y), Math.max(box[2], x), Math.max(box[3], y)] : [x, y, x, y];
          return box;
        })()
        """;
    // playDaily(kind, mishap, ms, each, from): plays the 日常小动作 kind from its start, its pictures loaded first, a frame every
    // 1/60 s for ms on one made-up clock, the page's and performance.now's (her in-betweens go by it), calling each with the
    // moment, ms into it, after drawing each frame, the first of them `from` ms into it (none before, as on a page that drew none).
    private const string PlayDaily = """
        const playDaily = async (kind, mishap, ms, each, from = 0) => {
          let clock = performance.now() + from;
          performance.now = () => clock;
          pet.start(kind, { mishap }); await Promise.all(Object.values(pet.loads));
          const { start } = pet.cur;
          for (let t = from; t < ms; t += 1000 / 60) { pet.master.currentTime = start + t; clock += 1000 / 60; pet.frame(); each(t); }
        };
        """;
    // fanPictures(): the pictures the 捧场大哥 are drawn from, their sheets' and their in-betweens', once they are loaded.
    private const string FanPictures = """
        const fanPictures = () => new Set([...Object.values(pet.fanArt).flatMap(b => Object.keys(b.sheets)).map(k => pet.cells[k][0].im),
          ...Object.values(pet.fanTweens).flatMap(tweens => Object.values(tweens).flat().map(c => c.im))]);
        """;
    private static readonly string[] DailySheets = ["pose-3-daily-1", "pose-9-ski", "pose-10-gym", "pose-11-hike", "pose-12-cycle", "pose-19-gacha", "pose-20-gacha2", "pose-22-gacha3", "sprite-pose-4", "pose-23-daily", "pose-24-hotpot", "pose-25-hotpot2", "pose-26-sofa",
        "pose-27-cos-ninja", "pose-28-cos-ninja2", "pose-29-cos-fire", "pose-30-cos-fire2", "pose-31-cos-ice", "pose-32-cos-ice2", "pose-33-cos-miao", "pose-34-cos-miao2",
        "pose-35-cos-esports", "pose-36-cos-esports2", "pose-37-cos-warlord", "pose-38-cos-warlord2", "pose-39-cos-fighter", "pose-40-cos-fighter2", "sprite-pose-6", "pose-41-live"];
    // Her in-betweens from standing into each 日常小动作's first pose: they come with that daily's sheets, not with the page.
    private static readonly string[] DailyInBetweens = ["humIn", "gymIn", "hikeIn", "bikeIn", "skiIn", "gPointIn", "hHungryIn", "hKneel", "mPhoneIn", "njIn", "fnIn", "icIn", "miIn", "esIn", "wlIn", "ftIn", "lvHeartIn"];

    [Fact]
    public async Task The_page_is_transparent_while_the_desktop_pet_is_off_and_scales_with_the_browser_source_at_three_to_four()
    {
        await using var page = await StartAsync(on: false);
        await page.OpenAsync(480, 640);
        Assert.Equal(JsonValueKind.Null, (await page.Browser.EvaluateAsync(OpaqueBox)).ValueKind);

        await page.ApplyAsync(("desktop_pet.enabled", "true"));
        var box = await BoxAsync();
        // Twice as big, and as big again in a wider source: there she stands in its middle.
        foreach (var (width, height, scale, left) in new[] { (960, 1280, 2.0, 0.0), (800, 640, 1.0, 160.0) })
        {
            await page.Browser.CommandAsync("Emulation.setDeviceMetricsOverride", new { width, height, deviceScaleFactor = 1, mobile = false });
            await page.Browser.EvaluateAsync(TwoFrames);
            Assert.All((await BoxAsync()).Select((edge, i) => (edge, expected: box[i] * scale + (i % 2 == 0 ? left : 0))),
                pair => Assert.InRange(pair.edge, pair.expected - 3, pair.expected + 3));
        }
        Assert.Empty(page.Browser.Errors);

        async Task<double[]> BoxAsync() => [.. (await page.Browser.EvaluateAsync(OpaqueBox)).EnumerateArray().Select(edge => edge.GetDouble())];
    }

    [Fact]
    public async Task Called_the_捣蛋鬼_sets_off_on_the_page_which_reports_it_by_the_id_its_events_were_asked_for_with()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        await page.H.Client.WebService.SummonAsync();

        await foreach (var summon in page.H.Client.WebService.GetSummonUpdatesAsync(timeout.Token))
            if (summon.Visit == PranksterVisit.OnStage) break;
        Assert.Equal("peek", (await page.Browser.EvaluateAsync("window.pet.gm.visit?.phase")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_summon_the_page_calls_off_as_the_desktop_pet_is_turned_off_is_reported_in_the_run_it_was_called_in()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var service = page.H.Client.WebService;
        // the 试演 she plays keeps the 捣蛋鬼 called waiting; her reports are held back, as ones slow to reach Core
        await service.TestShowAsync("captain", null, "星河");
        await page.Browser.EvaluateAsync("""
            window.held = [];
            const send = window.fetch.bind(window);
            window.fetch = (url, o) => String(url).startsWith('/desktop-pet/report') ? (window.held.push(String(url)), Promise.resolve()) : send(url, o);
            """);
        await service.SummonAsync();
        await Eventually.TrueAsync(async () => (await page.Browser.EvaluateAsync("window.pet.gm.due")).ValueKind == JsonValueKind.String);

        await page.ApplyAsync(("desktop_pet.enabled", "false"));

        var held = (await page.Browser.EvaluateAsync("JSON.stringify(window.held)")).GetString()!;
        Assert.Matches(@"^\[""/desktop-pet/report\?visit=end&page=\w+&run=0""\]$", held);
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task The_page_reports_one_after_another_so_Core_never_takes_a_来访s_start_after_its_end()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        // its first report is slow to reach Core
        await page.Browser.EvaluateAsync("""
            window.sent = [];
            const send = window.fetch.bind(window);
            window.fetch = (url, o) => {
              if (!String(url).startsWith('/desktop-pet/report')) return send(url, o);
              window.sent.push(String(url).split('?')[1].split('&')[0]);
              return window.sent.length > 1 ? send(url, o) : new Promise(done => { window.release = () => done(send(url, o)); });
            };
            window.pet.visited('start'); window.pet.visited('end'); true;
            """);
        await page.Browser.EvaluateAsync(TwoFrames);
        Assert.Equal("""["visit=start"]""", (await page.Browser.EvaluateAsync("JSON.stringify(window.sent)")).GetString());

        await page.Browser.EvaluateAsync("window.release(), true");
        await Eventually.TrueAsync(async () => (await page.Browser.EvaluateAsync("window.sent.length")).GetInt32() == 2);
        Assert.Equal("""["visit=start","visit=end"]""", (await page.Browser.EvaluateAsync("JSON.stringify(window.sent)")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_report_that_does_not_get_to_Core_is_sent_again_before_the_next()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        // its first try at the first report fails, as with Core restarting; what Core answers is kept
        await page.Browser.EvaluateAsync("""
            window.tries = [];
            window.answers = [];
            const send = window.fetch.bind(window);
            window.fetch = (url, o) => {
              if (!String(url).startsWith('/desktop-pet/report')) return send(url, o);
              window.tries.push(String(url).split('?')[1].split('&')[0]);
              if (window.tries.length === 1) return Promise.reject(new TypeError('Failed to fetch'));
              return send(url, o).then(reply => (window.answers.push(reply.status), reply));
            };
            window.pet.visited('start'); window.pet.visited('end'); true;
            """);

        await Eventually.TrueAsync(async () => (await page.Browser.EvaluateAsync("window.answers.length")).GetInt32() == 2);
        Assert.Equal("""[["visit=start","visit=start","visit=end"],[204,204]]""",
            (await page.Browser.EvaluateAsync("JSON.stringify([window.tries, window.answers])")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task The_捣蛋鬼_on_the_page_is_told_to_Core_again_once_the_pages_events_reconnect()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var service = page.H.Client.WebService;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await using var summons = service.GetSummonUpdatesAsync(timeout.Token).GetAsyncEnumerator(timeout.Token);
        await service.SummonAsync();
        await UntilAsync(PranksterVisit.OnStage);
        // (its pictures loaded first: one the restart cut off would not load)
        await page.Browser.EvaluateAsync("Promise.all(Object.values(window.pet.loads)).then(() => true)");

        // the web service restarts on its port: Core finds the page gone, and the page's events reconnect
        var port = new Uri(service.Status.Origin).Port;
        await service.StopAsync();
        await UntilAsync(PranksterVisit.Away);
        await service.StartAsync(port);

        await UntilAsync(PranksterVisit.OnStage);
        Assert.Equal("peek", (await page.Browser.EvaluateAsync("window.pet.gm.visit?.phase")).GetString());
        Assert.Empty(page.Browser.Errors);

        async Task UntilAsync(PranksterVisit visit)
        {
            do Assert.True(await summons.MoveNextAsync());
            while (summons.Current.Visit != visit);
        }
    }

    [Fact]
    public async Task The_one_called_still_on_its_way_is_told_to_Core_again_once_the_pages_events_reconnect()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var service = page.H.Client.WebService;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await using var summons = service.GetSummonUpdatesAsync(timeout.Token).GetAsyncEnumerator(timeout.Token);
        // the 试演 she plays keeps the 捣蛋鬼 called waiting
        await service.TestShowAsync("captain", null, "星河");
        await service.SummonAsync();
        await UntilAsync(PranksterVisit.OnTheWay);
        await Eventually.TrueAsync(async () => (await page.Browser.EvaluateAsync("String(window.pet.gm.due)")).GetString() == "called");
        // (its pictures loaded first, the game's too, which it loads once one is due: one the restart cut off would not load)
        await page.Browser.EvaluateAsync("Promise.all([window.pet.loadGame(), ...Object.values(window.pet.loads)]).then(() => true)");

        var port = new Uri(service.Status.Origin).Port;
        await service.StopAsync();
        await UntilAsync(PranksterVisit.Away);
        await service.StartAsync(port);

        await UntilAsync(PranksterVisit.OnTheWay);
        Assert.Equal(JsonValueKind.Null, (await page.Browser.EvaluateAsync("window.pet.gm.visit")).ValueKind);
        Assert.Empty(page.Browser.Errors);

        async Task UntilAsync(PranksterVisit visit)
        {
            do Assert.True(await summons.MoveNextAsync());
            while (summons.Current.Visit != visit);
        }
    }

    [Fact]
    public async Task The_捣蛋鬼_whose_pictures_failed_to_load_comes_once_they_load_again()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var service = page.H.Client.WebService;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        // its pictures cannot be had, as while the web service restarts
        await page.Browser.CommandAsync("Network.setBlockedURLs", new { urls = new[] { "*prankster*" } });
        await service.SummonAsync();
        Assert.Equal("failed", (await page.Browser.EvaluateAsync("""
            new Promise(done => { const wait = () => window.pet.loads.game ? window.pet.loads.game.then(() => done('loaded'), () => done('failed')) : requestAnimationFrame(wait); wait(); })
            """)).GetString());

        await page.Browser.CommandAsync("Network.setBlockedURLs", new { urls = Array.Empty<string>() });

        await foreach (var summon in service.GetSummonUpdatesAsync(timeout.Token))
            if (summon.Visit == PranksterVisit.OnStage) break;
        Assert.Equal("peek", (await page.Browser.EvaluateAsync("window.pet.gm.visit?.phase")).GetString());
    }

    [Fact]
    public async Task The_desktop_pet_turned_off_and_on_while_the_pages_events_were_down_leaves_nothing_of_the_run_before()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var service = page.H.Client.WebService;
        // the 试演 she plays keeps the 捣蛋鬼 called waiting; her reports are kept as she sends them
        await service.TestShowAsync("captain", null, "星河");
        await service.SummonAsync();
        await Eventually.TrueAsync(async () => (await page.Browser.EvaluateAsync("String(window.pet.gm.due)")).GetString() == "called");
        await page.Browser.EvaluateAsync("Promise.all([window.pet.loadGame(), ...Object.values(window.pet.loads)]).then(() => true)");
        // and the room has been quiet for 45 minutes
        await page.Browser.EvaluateAsync("""
            window.pet.lastGift = window.pet.lastAny = window.pet.now() - 45 * 60000;
            window.sent = [];
            const send = window.fetch.bind(window);
            window.fetch = (url, o) => (String(url).startsWith('/desktop-pet/report') && window.sent.push(String(url)), send(url, o));
            true;
            """);

        var port = new Uri(service.Status.Origin).Port;
        await service.StopAsync();
        await page.H.ApplySettingsAsync(("desktop_pet.enabled", "false"));
        await page.H.ApplySettingsAsync(("desktop_pet.enabled", "true"));
        var received = page.Browser.EventSourceMessages.Count;
        await service.StartAsync(port);
        await Eventually.TrueAsync(async () =>
        {
            await page.Browser.EvaluateAsync("true");
            return page.Browser.EventSourceMessages.Skip(received).Any(data => data.Contains("\"run\":1", StringComparison.Ordinal));
        });
        await page.Browser.EvaluateAsync(TwoFrames);

        Assert.Equal("""[false,null,null,[],"calm"]""",
            (await page.Browser.EvaluateAsync("JSON.stringify([window.pet.gm.due, window.pet.gm.visit, window.pet.cur, window.sent.filter(url => !url.includes('run=0')), window.pet.mood(window.pet.now(), false)])")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_daily_actions_pictures_load_when_it_first_plays_not_with_the_page()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        Assert.Contains(page.Browser.Requests, url => url.EndsWith("/characters/current/desktop-pet/pose-1-common.webp", StringComparison.Ordinal));
        Assert.DoesNotContain(page.Browser.Requests, url => DailySheets.Any(sheet => url.EndsWith(sheet + ".webp", StringComparison.Ordinal)));
        Assert.DoesNotContain(page.Browser.Requests, url => DailyInBetweens.Any(frames => url.EndsWith("/frames/" + frames + ".webp", StringComparison.Ordinal)));
        Assert.DoesNotContain(page.Browser.Requests, url => url.Contains("/desktop-pet/fans/", StringComparison.Ordinal));

        await page.H.Client.WebService.TestShowAsync("gym", null, "星河");

        await page.Browser.WaitAsync("window.pet.cur?.name === 'gym'");
        await AssertLoadsAsync(page, "frames/gymIn", ["pose-10-gym"], ["pose-9-ski", "frames/skiIn"]);
    }

    [Fact]
    public async Task A_cos_loads_the_pictures_of_the_costume_it_plays_and_no_other_costumes()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        // every other costume's sheets (the page's SEGMENTS) and the in-betweens that come with them, by their files
        var others = (await page.Browser.EvaluateAsync("""
            (async () => {
              const { COS } = await import('/desktop-pet/engine.mjs'), { sheets, frames, transitions } = pet.art, mine = pet.segments('cosplay', { costume: 'fighter' });
              const theirs = Object.keys(COS).flatMap(costume => pet.segments('cosplay', { costume })).filter(k => !mine.includes(k));
              return [...theirs.map(k => sheets[k]), ...Object.keys(transitions).filter(pair => theirs.includes(pet.tweenSheet(pair))).map(pair => frames[transitions[pair]])]
                .map(file => file.replace(/^desktop-pet\/|\.webp$/g, ''));
            })()
            """)).EnumerateArray().Select(file => file.ToString()).ToArray();

        await page.Browser.EvaluateAsync("pet.start('cosplay', { costume: 'fighter' }), true");

        await AssertLoadsAsync(page, "frames/ftIn", ["pose-39-cos-fighter", "pose-40-cos-fighter2", "sprite-pose-6"], others);
    }

    [Fact]
    public async Task A_直播_loads_her_sheet_41_and_the_捧场大哥_as_it_starts()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        var fans = (await page.Browser.EvaluateAsync("""
            fetch('/desktop-pet/fans/fans.json').then(r => r.json()).then(fans => Object.values(fans).flatMap(b => Object.values(b.sheets)).map(file => file.replace(/\.webp$/, '')))
            """)).EnumerateArray().Select(file => file.ToString()).ToArray();

        await page.Browser.EvaluateAsync("pet.start('liveStream', {}), true");

        // her in-between into her heart comes with her sheet; each fan's in-betweens after its sheet, all sheets asked at once
        await AssertLoadsAsync(page, "frames/lvHeartIn", ["pose-41-live"], DailySheets.Where(sheet => sheet != "pose-41-live").ToArray());
        await AssertLoadsAsync(page, "frames/fnMonkeyCheer", fans, []);
    }

    /// <summary>Waits for the page to ask for <paramref name="last"/> as the show just started loads its pictures, then checks
    /// it asked for <paramref name="loaded"/> too and for none of <paramref name="others"/>, without errors.</summary>
    private static async Task AssertLoadsAsync(PageSession page, string last, string[] loaded, string[] others)
    {
        bool Asked(string file) => page.Browser.Requests.Any(url => url.EndsWith("/" + file + ".webp", StringComparison.Ordinal));
        await Eventually.TrueAsync(async () =>
        {
            await page.Browser.EvaluateAsync("true");
            return Asked(last);
        });
        Assert.All(loaded, file => Assert.True(Asked(file), file));
        Assert.All(others, file => Assert.False(Asked(file), file));
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_first_frame_in_a_pose_whose_pictures_still_load_draws_her_idle()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);

        // As the page opened while a lottery waits for its draw: she hopes, and the lottery's sheet has not loaded yet.
        var pose = await page.Browser.EvaluateAsync("""
            (() => {
              const sheet = pet.art.poses.hope[0], loaded = pet.cells[sheet], st = pet.stateAt(pet.now());
              delete pet.cells[sheet]; delete pet.hv; st.pose = 'hope';
              try { pet.draw(document.querySelector('canvas').getContext('2d'), st, pet.now()); return pet.hv.pose; }
              finally { if (loaded) pet.cells[sheet] = loaded; }
            })()
            """);

        Assert.Equal("idle", pose.GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public Task A_first_PK_sign_show_while_her_signs_pictures_still_load_has_her_stand_as_she_was() =>
        // (her sign's sheet loads as the show starts, not with the page)
        AssertOnAFreshPageAsync("""
            (() => {
              const loaded = !!pet.cells[pet.art.poses.signUp[0]];
              pet.start('pkLastSeconds', {}); pet.frame();
              return JSON.stringify([loaded, pet.hv.pose, pet.signShown]);
            })()
            """, """[false,"idle",false]""");

    [Theory]
    [InlineData("gacha", "sp4", "gacha")]
    [InlineData("hotpot", "hotpot24", "table")]
    [InlineData("mobileGame", "sofa26", "sofa")]
    [InlineData("liveStream", "live41", "ring")]
    public Task A_first_扭蛋_火锅_手游_or_直播_while_its_pictures_still_load_has_her_stand_as_she_was(string show, string sheet, string prop) =>
        // (its sheets, the 扭蛋's with her sprite's carrying the battery and the 直播's with the 捧场大哥, load as it starts, not with
        // the page; no prop comes)
        AssertOnAFreshPageAsync($$"""
            (() => {
              const loaded = !!pet.cells.{{sheet}};
              pet.start('{{show}}', {}); pet.master.currentTime += 2000; const st = pet.stateAt(pet.now()); pet.frame();
              return JSON.stringify([loaded, st.pose, st.sprite, !!st.{{prop}}]);
            })()
            """, """[false,"idle","sIdle",false]""");

    [Fact]
    public Task Her_drawings_at_the_table_and_on_the_sofa_stand_where_the_standing_drawing_of_their_first_cell_does() =>
        // (drawn with the prop at her place, not on their own middle and foot: cut off at the tabletop she has none; hBlow and
        // mOuch from the row below, which has a ground line of its own)
        AssertOnAFreshPageAsync("""
            (async () => {
              await Promise.all(pet.art.fixed.map(sheet => pet.loadSheet(sheet)));
              const off = pose => { const [sheet, n] = pet.art.poses[pose], c = pet.cells[sheet][n], first = pet.cells[sheet][0];
                return [c.cx - c.ox - first.cx, c.ground - c.oy - first.y - first.h].map(Math.round); };
              return JSON.stringify(['hSit', 'hYum', 'mPlay', 'hBlow', 'mOuch'].map(off));
            })()
            """, "[[0,0],[0,0],[0,0],[0,0],[0,0]]");

    [Theory]
    // eating she has no way up (noWayThrough): the gift's pose comes in at once where she knelt, and the table goes the frame after
    [InlineData(6000, "true:false:true,false:false:false")]
    // holding her bowl she gets up through her in-betweens where she knelt, the bowl going by magic, the table there till she is up
    [InlineData(3400, "true:true:true,true:false:true,false:false:false")]
    public Task A_gift_cutting_her_火锅_short_has_her_get_up_where_she_knelt_and_takes_the_table_the_frame_after_she_is_up(int cut, string seen) =>
        // Each frame after the gift: whether the table is drawn, whether her drawing is one at it, and with the table there
        // whether she is still HOTPOT.back up, where she knelt behind it (getting up she does not sink into it); the same in a
        // row once.
        AssertOnAFreshPageAsync($$"""
            (async () => {
              {{PlayDaily}}
              const { FOOT, HOTPOT } = await import('/desktop-pet/engine.mjs'), g = pet.canvas.getContext('2d'), drawImage = g.drawImage.bind(g), seen = [];
              let table = false, cut = false;
              g.drawImage = (im, ...rest) => { table ||= im === pet.props.table; drawImage(im, ...rest); };
              await playDaily('hotpot', false, {{cut}} + 1000, t => {
                if (cut) seen.push([table, !!pet.drawn.c.prop, table && Math.round(FOOT.y - pet.drawn.y) === HOTPOT.back].join(':'));
                table = false;
                if (!cut && t >= {{cut}}) { pet.start('gift', { nickname: '星河' }); cut = true; }
              });
              return seen.filter((frame, i) => frame !== seen[i - 1]).join();
            })()
            """, seen);

    [Theory]
    [InlineData("captain")]
    // a 试演 of the 直播 in the middle of one: the next one's ring light and 捧场大哥 only come after 1.3 s and 2 s
    [InlineData("liveStream")]
    // and that one cut by a 舰长 0.1 s on, the first one's still flying off
    [InlineData("liveStream,captain")]
    public Task Another_show_cutting_a_直播_short_sends_the_捧场大哥_and_the_ring_light_off_the_page_in_450_ms(string cutters) =>
        // When the ring light and the 捧场大哥 were drawn last, in ms after the first of the shows (one every 0.1 s) came: they
        // fly and shrink away for 450 ms (LIVE_GO) from when it came, then nothing of the 直播 is left.
        AssertOnAFreshPageAsync($$"""
            (async () => {
              {{PlayDaily}}
              {{FanPictures}}
              const g = pet.canvas.getContext('2d'), drawImage = g.drawImage.bind(g), last = { ring: null, fans: null };
              const cutters = '{{cutters}}'.split(',');
              let cut = null, fans = null, next = 0;
              g.drawImage = (im, ...rest) => {
                if (cut != null && im === pet.props.ringlight) last.ring = performance.now() - cut;
                if (cut != null && fans.has(im)) last.fans = performance.now() - cut;
                drawImage(im, ...rest);
              };
              await playDaily('liveStream', false, 9600, t => {
                if (next < cutters.length && t >= 9000 + 100 * next) {
                  fans ??= fanPictures();
                  pet.start(cutters[next++], { nickname: '星河' }); cut ??= performance.now();
                }
              });
              return JSON.stringify([last.ring, last.fans].map(ms => ms > 400 && ms < 450));
            })()
            """, "[true,true]");

    [Theory]
    // a 舰长 coming 10 ms after the last frame: the 450 ms (LIVE_GO) go from when it came
    [InlineData(false, 9000, 9010, 10000)]
    // over by its own time (14.4 s; gone wrong, 17.3 s): all of it has gone by then, and it does not leave again
    [InlineData(false, 9000, null, 15000)]
    [InlineData(true, 15000, null, 18000)]
    // a 舰长 coming between the two frames once the 捧场大哥 and the light have gone (14.35 s), or once the 直播 is over (14.9 s;
    // gone wrong, 17.8 s): it lets go of what was there when it came, nothing
    [InlineData(false, 9000, 14350, 14360)]
    [InlineData(false, 9000, 14900, 14910)]
    [InlineData(true, 15000, 17800, 17810)]
    public Task A_直播_drawn_again_late_after_it_was_cut_short_or_over_has_nothing_of_it_left_on_that_frame(bool mishap, int last, int? cut, int next) =>
        // Its last frame drawn `last` ms in and the next only at `next` (a busy machine, a page in the background), a 舰长 coming
        // at `cut` if any: on that frame neither the ring light nor any 捧场大哥 is drawn.
        AssertOnAFreshPageAsync($$"""
            (async () => {
              {{PlayDaily}}
              {{FanPictures}}
              await playDaily('liveStream', {{(mishap ? "true" : "false")}}, {{last}}, () => {});
              const g = pet.canvas.getContext('2d'), drawImage = g.drawImage.bind(g), fans = fanPictures(), drawn = { ring: 0, fans: 0 };
              g.drawImage = (im, ...rest) => { drawn.ring += im === pet.props.ringlight; drawn.fans += fans.has(im); drawImage(im, ...rest); };
              // both clocks to ms into the 直播, from its last frame
              const { start } = pet.cur, rt = performance.now(), shown = pet.master.currentTime - start;
              const to = ms => { performance.now = () => rt + ms - shown; pet.master.currentTime = start + ms; };
              if ({{cut ?? -1}} >= 0) { to({{cut ?? -1}}); pet.guard({ guardLevel: 3, nickname: '星河', spend: 198 }); }
              to({{next}}); pet.frame();
              return JSON.stringify(drawn);
            })()
            """, """{"ring":0,"fans":0}""");

    [Theory]
    [InlineData(14400 + 600, 0)]
    // started in the middle of the last one, as a 试演 is
    [InlineData(12000, 0)]
    // and first drawn when all nine are in, the last one's still flying off
    [InlineData(12000, 9100)]
    public Task A_second_直播_brings_its_捧场大哥_in_as_they_come_and_turns_them_as_they_turn(int lastMs, int from) =>
        // The last 直播 left each 捧场大哥 cheering; in the next, drawn from `from`, none of its own shows an in-between till it
        // first changes its pose there (early), and each change of theirs that has in-betweens (either way round, facing the same
        // way, not hidden) shows them (turns of them, missed): all nine have come in by 9 s, in an order of that 直播's own.
        AssertOnAFreshPageAsync($$"""
            (async () => {
              {{PlayDaily}}
              const g = pet.canvas.getContext('2d'), drawImage = g.drawImage.bind(g), draw = pet.draw.bind(pet), drawFan = pet.drawFan.bind(pet);
              let tweens = new Set(), cameAs = {}, was = {}, st = null, inBetween = false, early = false, turns = 0, missed = 0;
              pet.draw = (g, s, now) => { st = s; draw(g, s, now); };
              pet.drawFan = (g, p, ...rest) => {
                const own = !!st.fans?.includes(p), last = own && was[p.key], tw = pet.fanTweens[p.key];
                if (own) { was[p.key] = p; if ((cameAs[p.key] ??= p.pose) !== p.pose) cameAs[p.key] = false; }
                const turning = last && last.pose !== p.pose && !!last.flip === !!p.flip && p.a > 0 && !!(tw[`${last.pose}>${p.pose}`] || tw[`${p.pose}>${last.pose}`]);
                inBetween = false; drawFan(g, p, ...rest);
                early ||= own && cameAs[p.key] === p.pose && inBetween;
                if (turning) { turns++; missed += !inBetween; }
              };
              g.drawImage = (im, ...rest) => { inBetween ||= tweens.has(im); drawImage(im, ...rest); };
              await playDaily('liveStream', false, {{lastMs}}, () => {});
              tweens = new Set(Object.values(pet.fanTweens).flatMap(byPose => Object.values(byPose).flat().map(c => c.im)));
              cameAs = {}; was = {}; early = false; turns = missed = 0;
              await playDaily('liveStream', false, 9000 + {{from}}, () => {}, {{from}});
              return JSON.stringify({ early, turns: turns > 0, missed });
            })()
            """, """{"early":false,"turns":true,"missed":0}""");

    [Theory]
    [InlineData("pkOpponent", "intelHeld", "intelBack")]
    [InlineData("pkLastSeconds", "signHeld", "signBack")]
    // behind her sign: her way back to standing goes through in-betweens with the sign in them
    [InlineData("pkCondition", "signHeld", "signBack")]
    [InlineData("liveStream", "liveHeld", "liveBack")]
    public async Task The_desktop_pet_turned_off_while_she_holds_a_card_or_her_sign_does_not_bring_it_back_turned_on(string show, string held, string back)
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        await page.H.Client.WebService.TestShowAsync(show, null, "星河");
        await page.Browser.WaitAsync($"window.pet.cur?.name === '{show}'");
        Assert.True((await page.Browser.EvaluateAsync($$"""
            (async () => {
              for (let i = 0; i < 40 && !pet.{{held}}; i++) { await Promise.all(Object.values(pet.loads)); {{Clock}}.currentTime += 250; await {{TwoFrames}}; }
              return !!pet.{{held}};
            })()
            """)).GetBoolean());

        await page.ApplyAsync(("desktop_pet.enabled", "false"));
        await page.ApplyAsync(("desktop_pet.enabled", "true"));
        await page.Browser.EvaluateAsync(TwoFrames);

        Assert.Equal("[null,null]", (await page.Browser.EvaluateAsync($"JSON.stringify([pet.{held} ?? null, pet.{back} ?? null])")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task Her_PK_sign_fits_the_widest_double_bonus_conditions_at_full_size()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);

        // each condition's first row in her sign's fonts, and the width inside its border (the board checks it as it loads)
        var measured = await page.Browser.EvaluateAsync("""
            (async () => {
              const { SIGN } = await import('/desktop-pet/sign.mjs'), { SANS } = await import('/gift-board/paint.mjs'), g = document.createElement('canvas').getContext('2d');
              const wide = row => row.reduce((width, [text, weight, px]) => (g.font = `${weight} ${px}px ${SANS}`, width + g.measureText(text).width), 0);
              return [SIGN.W - 2 * SIGN.PAD, ...['差9999票翻倍', '差1.2万票翻倍', '差1人翻倍', '差99999票翻倍', '差12.3万票翻倍'].map(text => wide(SIGN.words('pkCondition', { text })[0]))];
            })()
            """);

        var (inside, widths) = (measured[0].GetDouble(), measured.EnumerateArray().Skip(1).Select(width => width.GetDouble()).ToList());
        Assert.Equal(5, widths.Count);
        Assert.All(widths, width => Assert.InRange(width, 1, inside));
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_frame_that_throws_loses_only_itself()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);

        var frames = await page.Browser.EvaluateAsync($$"""
            (async () => {
              const frame = pet.frame;
              let frames = 0;
              pet.frame = function () { if (++frames === 1) throw new Error('one frame failed'); return frame.call(this); };
              await {{TwoFrames}}; await {{TwoFrames}};
              pet.frame = frame;
              return frames;
            })()
            """);

        Assert.True(frames.GetInt32() > 1);
        Assert.Contains(page.Browser.Errors, error => error.Contains("one frame failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Saved_thresholds_lines_mood_minutes_and_daily_actions_play_without_reloading_the_page()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        await page.ApplyAsync(("desktop_pet.mid_gift_spend", "10"));
        await page.H.PushAndSyncAsync(page.Updates, BlindGiftFixture.Ordinary(price: 2000, tid: "t1"));
        await page.Browser.WaitAsync("window.pet.cur?.name === 'midGift'");

        Settings.SaveDesktopPet(page.H.DataDirectory, new Dictionary<string, string> { ["desktop_pet.bored_minutes"] = "1" },
            new Dictionary<string, IReadOnlyList<string>> { ["entry"] = ["{昵称}，谢谢你～"] }, Settings.Load(page.H.DataDirectory));
        await page.ApplyAsync();
        await page.Browser.EvaluateAsync($"{Clock}.currentTime += 4000; {TwoFrames}");
        await page.H.PushAndSyncAsync(page.Updates, EntryV2Fixture.Message(uid: 20002, nickname: "进场观众"));
        await page.Browser.WaitAsync("window.pet.cur?.name === 'entry'");
        Assert.Equal("{昵称}，谢谢你～", (await page.Browser.EvaluateAsync("window.pet.cur.line")).GetString());
        await page.Browser.EvaluateAsync($"{Clock}.currentTime += 61000; {TwoFrames}");
        Assert.Equal("bored", (await page.Browser.EvaluateAsync("window.pet.mood(window.pet.now())")).GetString());

        var allButSki = ShowTable.Current.Shows.Where(show => show.Group == ShowGroup.Daily && show.Id != "ski").Select(show => show.Id);
        await page.ApplyAsync(("desktop_pet.bored_minutes", "0"), ("desktop_pet.shows_off", $"[{string.Join(", ", allButSki)}]"), ("desktop_pet.mishap_percent", "0"));
        Assert.Equal("""["ski",false]""", (await page.Browser.EvaluateAsync("JSON.stringify([window.pet.cur?.name, window.pet.cur?.opts.mishap])")).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    [Fact]
    public async Task A_test_show_played_out_is_reported_for_the_GUI_to_offer_another()
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var updates = page.H.Client.WebService.GetUpdatesAsync(timeout.Token).GetAsyncEnumerator(timeout.Token);
        Assert.True(await updates.MoveNextAsync());

        await page.H.Client.WebService.TestShowAsync("entry", null, "星河");
        await page.Browser.WaitAsync("window.pet.cur?.name === 'entry'");
        await page.Browser.EvaluateAsync($"{Clock}.currentTime += 1600; {TwoFrames}");

        while (await updates.MoveNextAsync() && updates.Current is not DesktopPetTestEnded) { }
        Assert.IsType<DesktopPetTestEnded>(updates.Current);
        Assert.Empty(page.Browser.Errors);
    }

    /// <summary>The design package's board and the page, side by side through scripts/desktop-pet/compare.mjs (about a minute):
    /// every show, 心情 and round and the 宝箱小游戏's routes from one seed, frame by frame on one clock, the same pixels.</summary>
    [Fact]
    public async Task The_page_draws_every_show_pixel_for_pixel_as_the_design_board_does()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AETHER_TEST_CHROME")))
            Assert.Skip("Set AETHER_TEST_CHROME for real 桌宠页 browser acceptance.");
        var port = WelcomeAnimationTests.FreePort().ToString(CultureInfo.InvariantCulture);
        var differences = Path.Combine(Path.GetTempPath(), "desktop-pet-compare-" + Guid.NewGuid());
        using var server = Node(RepositoryFile("docs/design/desktop-pet/tools/server.mjs"), port);
        try
        {
            Assert.StartsWith($"http://localhost:{port}/", await server.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            using var compare = Node(RepositoryFile("scripts/desktop-pet/compare.mjs"), "--port", port, "--out", differences);
            var output = await compare.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await compare.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(compare.ExitCode == 0, $"{output}pictures of the moments that differ: {differences}");
        }
        finally { server.Kill(); }
    }

    /// <summary>Runs <paramref name="script"/> on a page just opened, where only what it loads with has loaded yet, and checks
    /// it returns <paramref name="expected"/> without errors.</summary>
    private static async Task AssertOnAFreshPageAsync(string script, string expected)
    {
        await using var page = await StartAsync();
        await page.OpenAsync(480, 640);
        Assert.Equal(expected, (await page.Browser.EvaluateAsync(script)).GetString());
        Assert.Empty(page.Browser.Errors);
    }

    private static Process Node(params string[] arguments)
    {
        var start = new ProcessStartInfo("node") { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return Process.Start(start)!;
    }

    private static string RepositoryFile(string path, [CallerFilePath] string source = "") => Path.GetFullPath(Path.Combine("../..", path), Path.GetDirectoryName(source)!);

    /// <summary>A connected room with the 桌宠 <paramref name="on"/>, and a Chrome that is not open yet.</summary>
    private static async Task<PageSession> StartAsync(bool on = true)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AETHER_TEST_CHROME")))
            Assert.Skip("Set AETHER_TEST_CHROME for real 桌宠页 browser acceptance.");
        var h = new WatchHarness();
        try
        {
            await h.LoginAsync();
            await h.ApplySettingsAsync(("desktop_pet.enabled", on ? "true" : "false"));
            h.EnableStreamOverlay = true;
            return new PageSession(h, await h.WatchConnectedAsync(includeGiftRounds: true));
        }
        catch
        {
            await h.DisposeAsync();
            throw;
        }
    }

    /// <summary>A connected room and the 桌宠页 open in Chrome once <see cref="OpenAsync"/> has run, its engine as window.pet and
    /// its clock stopped.</summary>
    private sealed class PageSession(WatchHarness h, IAsyncEnumerator<WatchUpdate> updates) : IAsyncDisposable
    {
        public WatchHarness H { get; } = h;
        public IAsyncEnumerator<WatchUpdate> Updates { get; } = updates;
        public ChromeBrowser Browser { get; } = new();

        public async Task OpenAsync(int width, int height)
        {
            await Browser.OpenAsync(H.DataDirectory, H.Client.WebService.Status.DesktopPetAddress, width, height);
            await Browser.EvaluateAsync($"(async () => {{ window.pet = (await import('/desktop-pet/page.mjs')).pet; {Clock}.pause(); return {TwoFrames}; }})()");
            await WaitForStateAsync(0);
        }

        /// <summary>Saves <paramref name="changes"/> and waits for the state the page is told of them, and for it to draw.</summary>
        public async Task ApplyAsync(params (string Name, string Value)[] changes)
        {
            var received = Browser.EventSourceMessages.Count;
            await H.ApplySettingsAsync(changes);
            await WaitForStateAsync(received);
            await Browser.EvaluateAsync(TwoFrames);
        }

        /// <summary>Waits until the page has received a state after its first <paramref name="received"/> events; the danmaku
        /// the harness syncs with are told too.</summary>
        private Task WaitForStateAsync(int received) => Eventually.TrueAsync(async () =>
        {
            await Browser.EvaluateAsync("true");
            return Browser.EventSourceMessages.Skip(received).Any(data => data.Contains("\"enabled\"", StringComparison.Ordinal));
        });

        public async ValueTask DisposeAsync()
        {
            await using (H)
            await using (Updates)
                await Browser.DisposeAsync();
        }
    }
}
