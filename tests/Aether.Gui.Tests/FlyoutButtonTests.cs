using Aether.Core;
using Aether.Gui.Tests.Support;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Aether.Gui.Tests;

/// <summary>Popups are drawn in their own window, and a button's flyout survives a double click (#455).</summary>
public sealed class FlyoutButtonTests
{
    /// <summary>Every button that opens a flyout.</summary>
    public static TheoryData<string> FlyoutButtons => new("SaveButton", "LoadButton", "PickerButton", "AddConditionButton");

    // Longer than the double click a button lets pass.
    private static readonly TimeSpan LaterClick = TimeSpan.FromMilliseconds(600);

    [Theory]
    [MemberData(nameof(FlyoutButtons))]
    public Task Double_click_leaves_the_flyout_open_and_a_later_click_closes_it(string name) => InSmallestWindow(async (window, vm) =>
    {
        var button = Show(window, name);
        GuiHarness.PressAndRelease(button);
        GuiHarness.PressAndRelease(button);
        Assert.True(button.Flyout!.IsOpen);
        Assert.Equal("草稿", Assert.Single(vm.Lottery.Prizes).Name);
        await Task.Delay(LaterClick, TestContext.Current.CancellationToken);
        GuiHarness.PressAndRelease(button);
        Assert.False(button.Flyout.IsOpen);
    });

    [Theory]
    [InlineData(2)]
    [InlineData(12)]
    [InlineData(25)]
    public Task Double_click_in_place_leaves_the_flyout_open_when_the_first_click_moves_the_button(double y) => InSmallestWindow((window, _) =>
    {
        var button = Show(window, "AddConditionButton");
        var menu = (MenuFlyout)button.Flyout!;
        menu.ShowAt(button);
        GuiHarness.Flush();
        // 指定观众: its empty UID keeps the focus, and leaving it shows an error that pushes the button down.
        GuiHarness.MenuItems(menu).First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();
        GuiHarness.Flush();
        button.BringIntoView();
        GuiHarness.Flush();
        var top = button.TranslatePoint(default, window)!.Value.Y;
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, y), window)!.Value;
        GuiHarness.PressAndRelease(window, point);
        Assert.True(menu.IsOpen);
        Assert.True(button.TranslatePoint(default, window)!.Value.Y > top, "the button did not move");
        GuiHarness.PressAndRelease(window, point);
        Assert.True(menu.IsOpen);
        return Task.CompletedTask;
    });

    [Theory]
    [MemberData(nameof(FlyoutButtons))]
    public Task Resizing_the_window_closes_the_flyout(string name) => InSmallestWindow((window, _) =>
    {
        (window.Width, window.Height) = (1200, 720);
        var button = Show(window, name);
        GuiHarness.PressAndRelease(button);
        Assert.True(button.Flyout!.IsOpen);
        (window.Width, window.Height) = (1040, 600);
        GuiHarness.Flush();
        Assert.False(button.Flyout.IsOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Prize_set_buttons_switch_to_each_other_in_one_click() => InSmallestWindow((window, _) =>
    {
        var save = Show(window, "SaveButton");
        var load = Show(window, "LoadButton");
        GuiHarness.PressAndRelease(load);
        GuiHarness.PressAndRelease(save);
        Assert.False(load.Flyout!.IsOpen);
        Assert.True(save.Flyout!.IsOpen);
        GuiHarness.PressAndRelease(load);
        Assert.True(load.Flyout.IsOpen);
        Assert.False(save.Flyout.IsOpen);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(MouseButton.Left)]
    [InlineData(MouseButton.Right)]
    public Task Opening_by_key_does_not_drop_a_click_where_the_button_was_last_pressed(MouseButton mouse) => InSmallestWindow((window, _) =>
    {
        var save = Show(window, "SaveButton");
        var load = Show(window, "LoadButton");
        var pressed = save.TranslatePoint(new Point(save.Bounds.Width / 2, 2), window)!.Value;
        window.MouseDown(pressed, mouse);
        GuiHarness.Flush();
        window.MouseUp(pressed, mouse);
        GuiHarness.Flush();
        Assert.Equal(mouse == MouseButton.Left, save.Flyout!.IsOpen);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        // Wide enough to bring 载入方案 where 存为方案 was.
        window.Width = 1154;
        GuiHarness.Flush();
        Assert.True(new Rect(load.TranslatePoint(default, window)!.Value, load.Bounds.Size).Contains(pressed));
        save.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        GuiHarness.Flush();
        Assert.True(save.Flyout.IsOpen);
        GuiHarness.PressAndRelease(window, pressed);
        Assert.False(save.Flyout.IsOpen);
        Assert.True(load.Flyout!.IsOpen);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("[1]")]
    [InlineData("[1, 2]")]
    [InlineData("[1, 2, 3]")]
    public Task Flyout_opens_at_its_full_height_the_first_time(string uids) => InSmallestWindow((window, _) =>
    {
        var button = Show(window, "AddConditionButton");
        var heights = new double[2];
        for (var i = 0; i < heights.Length; i++)
        {
            button.Flyout!.ShowAt(button);
            GuiHarness.Flush();
            heights[i] = AssertInside(window, ((PopupFlyoutBase)button.Flyout).Popup, uids).Height;
            button.Flyout.Hide();
            GuiHarness.Flush();
        }
        Assert.Equal(heights[1], heights[0]);
        Assert.True(heights[0] > 200, $"{heights[0]}");
        return Task.CompletedTask;
    }, uids: uids);

    [Theory]
    [MemberData(nameof(FlyoutButtons))]
    public Task Escape_closes_the_flyout_at_once(string name) => InSmallestWindow((window, _) =>
    {
        var button = Show(window, name);
        GuiHarness.PressAndRelease(button);
        Assert.True(button.Flyout!.IsOpen);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        GuiHarness.Flush();
        Assert.False(button.Flyout.IsOpen);
        return Task.CompletedTask;
    }, prizeSets: 0);

    [Fact]
    public Task Click_outside_only_closes_the_flyout() => InSmallestWindow((window, _) =>
    {
        var save = Show(window, "SaveButton");
        var add = Show(window, "AddButton");
        var clicks = 0;
        add.Click += (_, _) => clicks++;
        GuiHarness.PressAndRelease(save);
        GuiHarness.PressAndRelease(add);
        Assert.False(save.Flyout!.IsOpen);
        Assert.Equal(0, clicks);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Every_popup_fits_in_the_smallest_window() => InSmallestWindow(async (window, vm) =>
    {
        var seen = new HashSet<string>();
        for (var page = 0; page < window.Navigation.ItemCount; page++)
        {
            window.Navigation.SelectedIndex = page;
            GuiHarness.Flush();
            var lists = window.GetVisualDescendants().OfType<ListBox>().Where(list => list.Classes.Contains("viewTabs") && list.IsEffectivelyVisible).ToArray();
            foreach (var tab in Enumerable.Range(0, Math.Max(1, lists.FirstOrDefault()?.ItemCount ?? 1)))
            {
                if (lists.Length > 0) lists[0].SelectedIndex = tab;
                GuiHarness.Flush();
                foreach (var input in window.GetVisualDescendants().OfType<ComboBox>()
                    .Where(input => input.IsEffectivelyVisible && input.ItemCount > 0).ToArray())
                {
                    input.BringIntoView();
                    GuiHarness.Flush();
                    input.IsDropDownOpen = true;
                    GuiHarness.Flush();
                    AssertInside(window, input.GetVisualDescendants().OfType<Popup>().Single(popup => popup.Name == "PART_Popup"), input.Name ?? "row");
                    seen.Add(input.Name ?? "row");
                    input.IsDropDownOpen = false;
                    GuiHarness.Flush();
                }
            }
            if (lists.Length > 0) lists[0].SelectedIndex = 0;
        }
        Assert.Contains("RoomInput", seen);
        Assert.Contains("LogLevelInput", seen);
        Assert.Contains("TestShowInput", seen);
        // The online rank opens only while connected, and the recent rooms only while not.
        Connect(vm);
        foreach (string name in FlyoutButtons)
        {
            var button = Show(window, name);
            button.Flyout!.ShowAt(button);
            var rank = button.FindAncestorOfType<OnlineRankPicker>()?.FindControl<ListBox>("RankList");
            if (rank is not null) await GuiHarness.WaitForAsync(() => rank.ItemCount == 100);
            GuiHarness.Flush();
            var card = AssertInside(window, ((PopupFlyoutBase)button.Flyout).Popup, name);
            if (rank is not null) Assert.False(rank.GetVisualAncestors().OfType<ScrollViewer>()
                .Any(viewer => viewer.Extent.Height > viewer.Viewport.Height), "the online rank scrolls outside its list");
            Assert.False(card.Intersects(new Rect(button.TranslatePoint(default, window)!.Value, button.Bounds.Size)), name);
            button.Flyout.Hide();
        }
    }, connected: false);

    private static Rect AssertInside(Window window, Popup popup, string name)
    {
        // The card without the margin its shadow is drawn in.
        var card = popup.Child!;
        Assert.Same(window, TopLevel.GetTopLevel(card));
        var corner = card.TranslatePoint(default, window)!.Value;
        var bounds = new Rect(corner, card.Bounds.Size);
        Assert.True(bounds is { Width: > 0, Height: > 0 } && new Rect(window.ClientSize).Contains(bounds), $"{name}: {bounds} in {window.ClientSize}");
        return bounds;
    }

    private static Button Show(MainWindow window, string name)
    {
        window.Navigation.SelectedIndex = name == "AddConditionButton" ? 2 : 6;
        GuiHarness.Flush();
        var button = window.GetVisualDescendants().OfType<Button>().First(button => button.Name == name && button.IsEffectivelyVisible);
        button.BringIntoView();
        GuiHarness.Flush();
        Assert.True(button.IsEffectivelyEnabled, name);
        return button;
    }

    private static void Connect(MainWindowViewModel vm)
    {
        vm.Apply(new Connected(7734200, 24680));
        vm.Lottery.Apply(new LotteryUpdate(new(7734200, true, null)));
        GuiHarness.Flush();
    }

    /// <summary>The main window at its smallest, with more 奖品方案 and online viewers than fit under their buttons.</summary>
    private static Task InSmallestWindow(Func<MainWindow, MainWindowViewModel, Task> test, bool connected = true, int prizeSets = 20,
        string uids = "") =>
        GuiHarness.OnMainWindow(async (h, vm, window) =>
        {
            await GuiHarness.AccountReadAsync(vm);
            vm.Lottery.Prizes[0].Name = "限定抱枕";
            for (var i = 0; i < prizeSets; i++) Assert.True(await vm.Lottery.SavePrizeSetAsync(LotteryMode.Pool, $"方案 {i}"));
            vm.Lottery.Prizes[0].Name = "草稿";
            await h.IdleAsync();
            if (connected) Connect(vm);
            await test(window, vm);
        }, 1040, 600, h =>
        {
            if (uids != "") h.SaveSettings(("welcome_danmaku.uids", uids));
            h.SaveRecentRooms("7734200", "24680");
            h.OnlineRankResponse = OnlineRankList.Answer(430, OnlineRankList.Top100());
        });
}
