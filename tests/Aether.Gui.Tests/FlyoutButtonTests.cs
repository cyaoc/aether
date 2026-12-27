using Aether.Core;
using Aether.Gui.Tests.Support;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aether.Gui.Tests;

/// <summary>Popups are drawn in their own window, and a button's flyout survives a double click (#455).</summary>
public sealed class FlyoutButtonTests
{
    // Longer than the double click a button lets pass.
    private static readonly TimeSpan LaterClick = TimeSpan.FromMilliseconds(600);

    [Theory]
    [InlineData("SaveButton")]
    [InlineData("LoadButton")]
    [InlineData("PickerButton")]
    [InlineData("AddConditionButton")]
    public Task Double_click_leaves_the_flyout_open_and_a_later_click_closes_it(string name) => InMainWindow(async (window, _) =>
    {
        var button = Show(window, name);
        Click(window, button);
        Click(window, button);
        Assert.True(button.Flyout!.IsOpen);
        await Task.Delay(LaterClick, TestContext.Current.CancellationToken);
        Click(window, button);
        Assert.False(button.Flyout.IsOpen);
    });

    [Fact]
    public Task Prize_set_buttons_switch_to_each_other_in_one_click() => InMainWindow((window, _) =>
    {
        var save = Show(window, "SaveButton");
        var load = Show(window, "LoadButton");
        Click(window, load);
        Click(window, save);
        Assert.False(load.Flyout!.IsOpen);
        Assert.True(save.Flyout!.IsOpen);
        Click(window, load);
        Assert.True(load.Flyout.IsOpen);
        Assert.False(save.Flyout.IsOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Click_outside_only_closes_the_flyout_and_escape_closes_it_at_once() => InMainWindow((window, _) =>
    {
        var save = Show(window, "SaveButton");
        var add = Show(window, "AddButton");
        var clicks = 0;
        add.Click += (_, _) => clicks++;
        Click(window, save);
        Click(window, add);
        Assert.False(save.Flyout!.IsOpen);
        Assert.Equal(0, clicks);
        Click(window, save);
        Assert.True(save.Flyout.IsOpen);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        GuiHarness.Flush();
        Assert.False(save.Flyout.IsOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Every_popup_fits_in_the_smallest_window() => InMainWindow((window, vm) =>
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
        foreach (var name in new[] { "SaveButton", "LoadButton", "PickerButton", "AddConditionButton" })
        {
            var button = Show(window, name);
            button.Flyout!.ShowAt(button);
            GuiHarness.Flush();
            AssertInside(window, ((PopupFlyoutBase)button.Flyout).Popup, name);
            button.Flyout.Hide();
        }
        return Task.CompletedTask;
    }, connected: false);

    private static void AssertInside(Window window, Popup popup, string name)
    {
        // The card without the margin its shadow is drawn in.
        var card = popup.Child!;
        Assert.Same(window, TopLevel.GetTopLevel(card));
        var corner = card.TranslatePoint(default, window)!.Value;
        var bounds = new Rect(corner, card.Bounds.Size);
        Assert.True(bounds is { Width: > 0, Height: > 0 } && new Rect(window.ClientSize).Contains(bounds), $"{name}: {bounds} in {window.ClientSize}");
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

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        GuiHarness.Flush();
    }

    private static void Connect(MainWindowViewModel vm)
    {
        vm.Apply(new Connected(7734200, 24680));
        vm.Lottery.Apply(new LotteryUpdate(new(7734200, true, null)));
        GuiHarness.Flush();
    }

    private static Task InMainWindow(Func<MainWindow, MainWindowViewModel, Task> test, bool connected = true) => HeadlessApp.Session.Dispatch(async () =>
    {
        using var h = new GuiHarness();
        await h.SaveCredentialAsync();
        h.NavResponse = _ => Task.FromResult(GuiHarness.AccountResponse());
        h.OnlineRankResponse = (_, token) => GuiHarness.NoResponse(token);
        h.SaveSettings();
        h.SaveRecentRooms("7734200", "24680");
        var vm = h.CreateViewModel();
        var window = new MainWindow(h.DataDirectory) { DataContext = vm, Width = 1040, Height = 600 };
        window.Show();
        try
        {
            await GuiHarness.AccountReadAsync(vm);
            await h.IdleAsync();
            if (connected) Connect(vm);
            await test(window, vm);
        }
        finally { window.Close(); await vm.ShutdownAsync(); }
        return true;
    }, TestContext.Current.CancellationToken);
}
