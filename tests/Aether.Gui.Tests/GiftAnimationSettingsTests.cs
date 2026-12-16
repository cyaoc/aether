using System.Text.Json;
using Aether.Core;
using Aether.Gui.Tests.Support;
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
            Assert.True(GuiHarness.FindVisual<Button>(page, "PlayButton").IsEnabled);
        }
        finally { await vm.ShutdownAsync(); window.Close(); GuiHarness.Flush(); }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Test_plays_follow_the_gift_animation_page_ignore_the_switch_and_stop_midway() => HeadlessApp.Session.Dispatch(async () =>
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
            var play = GuiHarness.FindVisual<Button>(page, "PlayButton");
            using var video = await http.GetAsync(vm.WebService.Video.Address + "/events", HttpCompletionOption.ResponseHeadersRead);
            await GuiHarness.WaitForAsync(() => vm.WebService.HasVideoConnections);
            Assert.Equal("送礼动画页：还没有推流软件连着", GuiHarness.FindVisual<TextBlock>(page, "PageStatusText").Text);
            Assert.Contains("warning", GuiHarness.FindVisual<Border>(page, "PageStatusCard").Classes);
            Assert.False(play.IsEnabled);
            using var events = await http.GetAsync(vm.WebService.GiftAnimation.Address + "/events", HttpCompletionOption.ResponseHeadersRead);
            using var reader = new StreamReader(await events.Content.ReadAsStreamAsync());
            await GuiHarness.WaitForAsync(() => vm.WebService.GiftAnimation.Connected);
            Assert.Equal("送礼动画页：已有 1 个推流软件连着", GuiHarness.FindVisual<TextBlock>(page, "PageStatusText").Text);
            var tiers = GuiHarness.FindVisual<ComboBox>(page, "TierInput");
            foreach (var tier in GiftTier.All)
            {
                tiers.SelectedItem = tier;
                Assert.True(play.IsEnabled);
                GuiHarness.Click(page, "PlayButton");
                var batch = await ReadAsync(reader, "");
                Assert.Equal((tier.Value, "柚子不酸"), (batch.GetProperty("tier").GetInt32(), batch.GetProperty("names")[0].GetString()));
                await GuiHarness.WaitForAsync(() => play.IsEnabled && (string?)play.Content == "停止");
                GuiHarness.Click(page, "PlayButton");
                Assert.Equal(batch.GetProperty("run").GetString(), (await ReadAsync(reader, "stop")).GetProperty("run").GetString());
                await GuiHarness.WaitForAsync(() => vm.WebService.RecentGiftAnimations[0].Stopped && (string?)play.Content == "▷ 试播");
                Assert.Equal($"{tier.Scene} · 柚子不酸", vm.WebService.RecentGiftAnimations[0].ContentDetail);
            }
            // A queued 送礼动画 holds up only its own test plays, and takes no place in the video page's queue.
            vm.WebService.Apply(new SourcePlayback("entry", 1, "40 档", false, PlaybackState.Queued, Nickname: "进场", Source: PlaybackSource.Entry, TriggerReason: "粉丝团 40 级"));
            GuiHarness.Flush();
            Assert.True(play.IsEnabled);
            vm.WebService.Apply(new SourcePlayback("gift", 2, "蝶恋星月", false, PlaybackState.Queued, Nickname: "送礼", Source: PlaybackSource.Gift, TriggerReason: "这一轮投入 500 电池"));
            GuiHarness.Flush();
            Assert.False(play.IsEnabled);
            Assert.Equal(("排队中", "蝶恋星月 · 这一轮投入 500 电池"), (vm.WebService.RecentGiftAnimations[0].Status, vm.WebService.RecentGiftAnimations[0].ContentDetail));
            Assert.Equal("排队中 · 第 1 个", Assert.Single(vm.WebService.RecentEntryAnimations).Status);
        }
        finally { await vm.ShutdownAsync(); window.Close(); GuiHarness.Flush(); }
        return true;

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
}
