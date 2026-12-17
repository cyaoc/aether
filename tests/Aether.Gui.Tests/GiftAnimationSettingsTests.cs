using System.Text.Json;
using Aether.Core;
using Aether.Gui.Tests.Support;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Aether.Gui.Tests;

public sealed class GiftAnimationSettingsTests
{
    [Fact]
    public Task Invalid_thresholds_disable_save_and_valid_settings_apply_without_reconnect() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        var vm = h.CreateViewModel();
        var page = new GiftAnimationSettingsPage(h.DataDirectory) { DataContext = vm };
        var window = new Window { Content = page, Width = 1200, Height = 720 };
        window.Show();
        try
        {
            var inputs = page.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
            var error = page.FindControl<TextBlock>("ThresholdError")!;
            inputs[1].Text = "50";
            GuiHarness.Flush();
            Assert.False(page.CanSave);
            Assert.Equal("每一档的门槛要比上一档高", error.Text);
            Assert.Equal("门槛要一档比一档高，改好后才能保存", page.DirtyText);
            Assert.Contains("invalid", inputs[1].Classes);
            inputs[1].Text = "";
            GuiHarness.Flush();
            Assert.Equal("门槛要填正整数", error.Text);
            Assert.Equal("门槛要填正整数，改好后才能保存", page.DirtyText);
            inputs[1].Text = "600";
            GuiHarness.Flush();
            Assert.True(page.CanSave);
            Assert.False(error.IsVisible);
            Assert.DoesNotContain("invalid", inputs[1].Classes);
            vm.ConnectionState = RoomConnectionState.Connected;
            GuiHarness.FindVisual<Button>(page, "PART_SaveButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await page.PendingSave;
            Assert.Equal(600, Settings.Load(h.DataDirectory).GiftAnimationThresholds[1].Value);
            Assert.False(page.ShowReconnectNotice);
            Assert.Equal("保存后，下一次送礼生效", page.TimingHint);
            vm.WebService.Apply(new WebServiceStatus(true, 17890, 0, 0, 0) { GiftAnimationConnections = 1 });
            Assert.All(Plays(page), play => Assert.True(play.IsEnabled));
            GuiHarness.FindVisual<TextBox>(page, "NicknameInput").Text = " ";
            GuiHarness.Flush();
            Assert.All(Plays(page), play => Assert.False(play.IsEnabled));
        }
        finally { await vm.ShutdownAsync(); window.Close(); GuiHarness.Flush(); }
        return true;
    }, TestContext.Current.CancellationToken);

    // Canvas GF6: a row for each 送礼档, known by its 场景's thumbnail and name and never by its number, with the threshold error
    // under all four; at the default window and the narrowest (the page's share of 1200 × 720 and of 1040 × 600) neither tab
    // scrolls. That 星愿之树's 199980 shows whole in its 150 needs real fonts: see VisualReviewTests.
    [Theory]
    [InlineData(976, 720)]
    [InlineData(816, 600)]
    public Task Each_scene_has_a_row_of_its_own_and_neither_tab_scrolls(int width, int height) => HeadlessApp.Session.Dispatch(() =>
    {
        using var h = new GuiHarness();
        Settings.Save(h.DataDirectory, new Dictionary<string, string> { ["gift_animation.tier_60_spend"] = "199980" });
        var page = new GiftAnimationSettingsPage(h.DataDirectory);
        var window = new Window { Content = page, Width = width, Height = height };
        window.Show();
        try
        {
            GuiHarness.Flush();
            var rows = GuiHarness.FindVisual<Grid>(page, "ThresholdRows");
            Assert.Equal(["花开为你", "蝶恋星月", "星海鲸梦", "星愿之树"], rows.Children.OfType<TextBlock>().Where(text => Grid.GetColumn(text) == 1).Select(text => text.Text));
            Assert.Equal(4, rows.Children.OfType<Border>().Count(thumbnail => thumbnail.Child is Image { Source: not null }));
            Assert.Equal(4, Plays(page).Length);
            Assert.DoesNotContain(page.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.Contains('档') == true);
            var widest = page.GetVisualDescendants().OfType<NumericUpDown>().Last();
            Assert.Equal(150, widest.Bounds.Width);
            page.GetVisualDescendants().OfType<NumericUpDown>().ElementAt(1).Text = "50";
            GuiHarness.Flush();
            var error = GuiHarness.FindVisual<TextBlock>(page, "ThresholdError");
            Assert.True(error.IsVisible);
            Assert.True(error.TranslatePoint(default, rows) is { Y: var top } && top >= rows.Bounds.Height);
            AssertBodyFits();
            GuiHarness.Tab(page, "文字和帧率");
            Assert.False(rows.IsEffectivelyVisible);
            Assert.True(GuiHarness.FindVisual<RadioButton>(page, "Fps60Input").IsEffectivelyVisible);
            AssertBodyFits();
            foreach (var input in WordInputs(page)) input.Text = "";
            GuiHarness.Flush();
            Assert.All(Words, name => Assert.True(GuiHarness.FindVisual<TextBlock>(page, name + "Error").IsVisible));
            AssertBodyFits();
        }
        finally { window.Close(); GuiHarness.Flush(); }
        return true;

        void AssertBodyFits() => GuiHarness.AssertFits(GuiHarness.FindVisual<Grid>(page, "PART_BodyLayout").Children.OfType<ScrollViewer>().Single());
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Volume_and_frame_rate_start_at_80_and_30_save_only_their_own_lines_and_read_back() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        var page = new GiftAnimationSettingsPage(h.DataDirectory);
        var window = new Window { Content = page, Width = 1040, Height = 600 };
        window.Show();
        try
        {
            GuiHarness.Flush();
            Assert.Equal((true, false, 80.0), (Fps(page, 30).IsChecked, Fps(page, 60).IsChecked, Volume(page).Value));
            Assert.Equal("送礼动画音量", AutomationProperties.GetName(Volume(page)));
            var before = File.ReadAllText(Settings.FilePath(h.DataDirectory));
            Fps(page, 60).IsChecked = true;
            GuiHarness.Flush();
            Assert.False(Fps(page, 30).IsChecked);
            await GuiHarness.SaveAsync(page);
            Assert.Equal(before.Replace("  fps: 30", "  fps: 60"), File.ReadAllText(Settings.FilePath(h.DataDirectory)));
            Volume(page).Value = 35;
            await GuiHarness.SaveAsync(page);
            var saved = Settings.Load(h.DataDirectory);
            Assert.Equal((35, 60, 80), (saved.GiftAnimationVolume.Value, saved.GiftAnimationFps.Value, saved.EntryAnimationVolume.Value));
            page = new GiftAnimationSettingsPage(h.DataDirectory);
            window.Content = page;
            GuiHarness.Flush();
            Assert.Equal((false, true, 35.0), (Fps(page, 30).IsChecked, Fps(page, 60).IsChecked, Volume(page).Value));
            Fps(page, 30).IsChecked = true;
            await GuiHarness.SaveAsync(page);
            Assert.Equal(30, Settings.Load(h.DataDirectory).GiftAnimationFps.Value);
        }
        finally { window.Close(); GuiHarness.Flush(); }
        return true;
    }, TestContext.Current.CancellationToken);

    // A file from before the 送礼动画 had a volume of its own, which no upgrade step changes: the save marks it the current format, or
    // the page's reload after it would have the step write the entry animation's volume over the one just saved.
    [Fact]
    public Task A_volume_saved_into_a_file_of_the_format_before_is_what_the_page_shows_once_it_has_read_the_file_again() =>
        HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        Directory.CreateDirectory(h.DataDirectory);
        File.WriteAllText(Settings.FilePath(h.DataDirectory), "format_version: 4\nentry_animation:\n  volume: 80\n");
        var page = new GiftAnimationSettingsPage(h.DataDirectory);
        var window = new Window { Content = page, Width = 1040, Height = 600 };
        window.Show();
        try
        {
            GuiHarness.Flush();
            Volume(page).Value = 17;
            await GuiHarness.SaveAsync(page);
            GuiHarness.Flush();
            Assert.Equal(17.0, Volume(page).Value);
            var saved = Settings.Load(h.DataDirectory);
            Assert.Equal((17, 80), (saved.GiftAnimationVolume.Value, saved.EntryAnimationVolume.Value));
        }
        finally { window.Close(); GuiHarness.Flush(); }
        return true;
    }, TestContext.Current.CancellationToken);

    // Canvas GF9–GF11: each box is red with what is wrong under it until fixed. That the boxes line up with the thresholds needs real
    // fonts: see VisualReviewTests.
    [Fact]
    public Task Thanks_and_blessing_start_at_the_design_wording_turn_red_when_empty_or_too_long_and_read_back_once_saved() =>
        HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        var page = new GiftAnimationSettingsPage(h.DataDirectory);
        var window = new Window { Content = page, Width = 1040, Height = 600 };
        window.Show();
        try
        {
            GuiHarness.Tab(page, "文字和帧率");
            var inputs = WordInputs(page);
            Assert.Equal(["谢谢你的礼物", "谢谢你们的礼物", "愿世间所有的美好，都向你奔赴"], inputs.Select(input => input.Text));
            // 11 字 and one emoji of seven chars.
            inputs[0].Text = "谢谢大家送来的满满心意👨‍👩‍👧‍👦";
            inputs[1].Text = "谢谢你们送来的这么多好礼物";
            inputs[2].Text = "";
            GuiHarness.Flush();
            Assert.Equal([null, "最多 12 个字", "必须是非空的一行文字。"], Words.Select(name => GuiHarness.FindVisual<TextBlock>(page, name + "Error"))
                .Select(error => error.IsVisible ? error.Text : null));
            Assert.Equal([false, true, true], inputs.Select(input => input.Classes.Contains("invalid")));
            Assert.False(page.CanSave);
            inputs[1].Text = "谢谢各位老板";
            inputs[2].Text = "新年快乐🎉";
            GuiHarness.Flush();
            Assert.DoesNotContain(inputs, input => input.Classes.Contains("invalid"));
            await GuiHarness.SaveAsync(page);
            page = new GiftAnimationSettingsPage(h.DataDirectory);
            window.Content = page;
            GuiHarness.Flush();
            Assert.Equal(["谢谢大家送来的满满心意👨‍👩‍👧‍👦", "谢谢各位老板", "新年快乐🎉"], WordInputs(page).Select(input => input.Text));
        }
        finally { window.Close(); GuiHarness.Flush(); }
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_volume_and_frame_rate_the_file_holds_in_a_way_lines_cannot_edit_are_shown_read_only() => HeadlessApp.Session.Dispatch(() =>
    {
        using var h = new GuiHarness();
        Directory.CreateDirectory(h.DataDirectory);
        // (of the current format: the upgrade to it writes the entry animation's volume over one a file from before has)
        File.WriteAllText(Settings.FilePath(h.DataDirectory), "format_version: 5\ngift_animation: {volume: 35, fps: 60}\n");
        var page = new GiftAnimationSettingsPage(h.DataDirectory);
        var window = new Window { Content = page, Width = 1040, Height = 600 };
        window.Show();
        try
        {
            GuiHarness.Flush();
            Assert.Equal((true, 35.0), (Fps(page, 60).IsChecked, Volume(page).Value));
            Assert.False(Fps(page, 30).IsEnabled || Fps(page, 60).IsEnabled || Volume(page).IsEnabled);
            Assert.True(GuiHarness.FindVisual<TextBlock>(page, "VolumeReadOnly").IsVisible);
            GuiHarness.Tab(page, "文字和帧率");
            Assert.True(GuiHarness.FindVisual<TextBlock>(page, "FpsReadOnly").IsEffectivelyVisible);
        }
        finally { window.Close(); GuiHarness.Flush(); }
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Each_row_test_plays_its_own_scene_and_the_next_test_play_takes_only_saved_values() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        await h.SaveCredentialAsync();
        Settings.Save(h.DataDirectory, new Dictionary<string, string> { ["web_service.port"] = GuiHarness.FreePort().ToString() });
        var vm = h.CreateViewModel();
        var window = new MainWindow(h.DataDirectory) { DataContext = vm };
        using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5) };
        window.Show();
        try
        {
            await GuiHarness.WaitForAsync(() => vm.WebService.WebServiceStatus.Running);
            window.Navigation.SelectedIndex = 3;
            GuiHarness.Flush();
            var page = window.GetVisualDescendants().OfType<GiftAnimationSettingsPage>().Single();
            var plays = Plays(page);
            using var video = await http.GetAsync(vm.WebService.Video.Address + "/events", HttpCompletionOption.ResponseHeadersRead);
            await GuiHarness.WaitForAsync(() => vm.WebService.HasVideoConnections);
            Assert.Equal("送礼动画页：还没有推流软件连着", GuiHarness.FindVisual<TextBlock>(page, "PageStatusText").Text);
            Assert.Contains("warning", GuiHarness.FindVisual<Border>(page, "PageStatusCard").Classes);
            Assert.All(plays, play => Assert.False(play.IsEnabled));
            using var events = await http.GetAsync(vm.WebService.GiftAnimation.Address + "/events", HttpCompletionOption.ResponseHeadersRead);
            using var reader = new StreamReader(await events.Content.ReadAsStreamAsync());
            await GuiHarness.WaitForAsync(() => vm.WebService.GiftAnimation.Connected);
            Assert.Equal("送礼动画页：已有 1 个推流软件连着", GuiHarness.FindVisual<TextBlock>(page, "PageStatusText").Text);
            foreach (var (tier, play) in GiftTier.All.Zip(plays))
            {
                Assert.All(plays, other => Assert.True(other.IsEnabled));
                var batch = await TestPlayAsync(play, reader);
                Assert.Equal((tier.Value, "柚子不酸"), (batch.GetProperty("tier").GetInt32(), batch.GetProperty("names")[0].GetString()));
                await GuiHarness.WaitForAsync(() => play.IsEnabled && (string?)play.Content == "停止");
                Assert.All(plays.Where(other => other != play), other => Assert.Equal((false, "▷ 试播"), (other.IsEnabled, (string?)other.Content)));
                await StopAsync(play, batch, reader);
                Assert.Equal($"{tier.Scene} · 柚子不酸", vm.WebService.RecentGiftAnimations[0].ContentDetail);
            }
            // Only what is saved reaches the 送礼动画页, and without reconnecting it.
            GuiHarness.FindVisual<Slider>(page, "VolumeInput").Value = 30;
            GuiHarness.FindVisual<RadioButton>(page, "Fps60Input").IsChecked = true;
            GuiHarness.FindVisual<TextBox>(page, "ThanksSingleInput").Text = "感谢老板";
            GuiHarness.Flush();
            var unsaved = await TestPlayAsync(plays[0], reader);
            Assert.Equal((80, 30, "谢谢你的礼物"), (unsaved.GetProperty("volume").GetInt32(), unsaved.GetProperty("fps").GetInt32(),
                unsaved.GetProperty("thanksSingle").GetString()));
            await StopAsync(plays[0], unsaved, reader);
            await GuiHarness.SaveAsync(page);
            var saved = await TestPlayAsync(plays[0], reader);
            Assert.Equal((30, 60, "感谢老板"), (saved.GetProperty("volume").GetInt32(), saved.GetProperty("fps").GetInt32(),
                saved.GetProperty("thanksSingle").GetString()));
            await StopAsync(plays[0], saved, reader);
            // A queued 送礼动画 holds up only its own test plays, and takes no place in the video page's queue.
            vm.WebService.Apply(new SourcePlayback("entry", 1, "40 档", false, PlaybackState.Queued, Nickname: "进场", Source: PlaybackSource.Entry, TriggerReason: "粉丝团 40 级"));
            GuiHarness.Flush();
            Assert.All(plays, play => Assert.True(play.IsEnabled));
            vm.WebService.Apply(new SourcePlayback("gift", 2, "蝶恋星月", false, PlaybackState.Queued, Nickname: "送礼", Source: PlaybackSource.Gift, TriggerReason: "这一轮投入 500 电池"));
            GuiHarness.Flush();
            Assert.All(plays, play => Assert.False(play.IsEnabled));
            Assert.Equal(("排队中", "蝶恋星月 · 这一轮投入 500 电池"), (vm.WebService.RecentGiftAnimations[0].Status, vm.WebService.RecentGiftAnimations[0].ContentDetail));
            Assert.Equal("排队中 · 第 1 个", Assert.Single(vm.WebService.RecentEntryAnimations).Status);
        }
        finally { await vm.ShutdownAsync(); window.Close(); GuiHarness.Flush(); }
        return true;

        async Task<JsonElement> TestPlayAsync(Button play, StreamReader reader)
        {
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            GuiHarness.Flush();
            return await ReadAsync(reader, "");
        }

        async Task StopAsync(Button play, JsonElement batch, StreamReader reader)
        {
            await GuiHarness.WaitForAsync(() => play.IsEnabled && (string?)play.Content == "停止");
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            GuiHarness.Flush();
            Assert.Equal(batch.GetProperty("run").GetString(), (await ReadAsync(reader, "stop")).GetProperty("run").GetString());
            await GuiHarness.WaitForAsync(() => vm.WebService.RecentGiftAnimations[0].Stopped && (string?)play.Content == "▷ 试播");
        }

        // The data of the next event named name ("" for a message without one), past any other.
        static async Task<JsonElement> ReadAsync(StreamReader reader, string name)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var kind = "";
            while (await reader.ReadLineAsync(deadline.Token) is { } line)
            {
                if (line.StartsWith("event: ")) kind = line[7..];
                else if (line.StartsWith("data: ") && kind == name) return JsonDocument.Parse(line[6..]).RootElement;
                else if (line.StartsWith("data: ")) kind = "";
            }
            throw new EndOfStreamException();
        }
    }, TestContext.Current.CancellationToken);

    /// <summary>The 试播 buttons of the four rows, from 花开为你 to 星愿之树.</summary>
    private static Button[] Plays(GiftAnimationSettingsPage page) =>
        [.. page.GetVisualDescendants().OfType<Button>().Where(button => AutomationProperties.GetName(button)?.StartsWith("试播") == true)];

    /// <summary>The names of the boxes for the 感谢文字 for one and for several, and for the 祝福.</summary>
    private static readonly string[] Words = ["ThanksSingle", "ThanksJoint", "Blessing"];

    internal static TextBox[] WordInputs(GiftAnimationSettingsPage page) => [.. Words.Select(name => GuiHarness.FindVisual<TextBox>(page, name + "Input"))];

    private static RadioButton Fps(GiftAnimationSettingsPage page, int fps) => GuiHarness.FindVisual<RadioButton>(page, $"Fps{fps}Input");

    private static Slider Volume(GiftAnimationSettingsPage page) => GuiHarness.FindVisual<Slider>(page, "VolumeInput");
}
