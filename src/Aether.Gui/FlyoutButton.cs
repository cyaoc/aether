using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Aether.Gui;

/// <summary>A button that opens a flyout: the second click of a double click leaves it open, a later one closes it, and the
/// flyout stays inside the window without covering the button (#455).</summary>
internal static class FlyoutButton
{
    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds(500);
    private const double WindowGap = 8;

    /// <param name="group">The buttons a click still reaches while the flyout is open; the button alone when left out.</param>
    /// <param name="fullHeight">The height of a flyout that opens before it has all its content.</param>
    public static void Attach(Button button, InputElement? group = null, double fullHeight = 0)
    {
        var flyout = (PopupFlyoutBase)button.Flyout!;
        var opened = 0L;
        var (below, gap) = (flyout.Placement, flyout.VerticalOffset);
        var above = below == PlacementMode.BottomEdgeAlignedRight ? PlacementMode.TopEdgeAlignedRight : PlacementMode.TopEdgeAlignedLeft;
        flyout.OverlayInputPassThroughElement = group ?? button;
        // Avalonia's own fitting slides a tall popup over the button, where the second click would land in it, and neither shrinks
        // one drawn in the window nor turns the gap when it flips.
        flyout.PlacementConstraintAdjustment = PopupPositionerConstraintAdjustment.FlipX | PopupPositionerConstraintAdjustment.SlideX;
        flyout.Opening += (_, _) =>
        {
            if (TopLevel.GetTopLevel(button) is not { } window || button.TranslatePoint(default, window) is not { } top) return;
            var card = flyout.Popup.Child!;
            card.MaxHeight = double.PositiveInfinity;
            card.Measure(Size.Infinity);
            var height = Math.Max(fullHeight, card.DesiredSize.Height - card.Margin.Top - card.Margin.Bottom);
            var roomAbove = top.Y - gap - WindowGap;
            var roomBelow = window.ClientSize.Height - top.Y - button.Bounds.Height - gap - WindowGap;
            var flip = height > roomBelow && roomAbove > roomBelow;
            (flyout.Placement, flyout.VerticalOffset) = flip ? (above, -gap) : (below, gap);
            card.MaxHeight = Math.Max(0, flip ? roomAbove : roomBelow);
        };
        flyout.Opened += (_, _) =>
        {
            opened = Stopwatch.GetTimestamp();
            // A flyout with nothing to focus leaves the focus elsewhere in the window; Esc on the button closes it.
            Dispatcher.UIThread.Post(() =>
            {
                if (flyout.IsOpen && !flyout.Popup.Child!.IsKeyboardFocusWithin) button.Focus();
            }, DispatcherPriority.Loaded);
        };
        button.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (flyout.IsOpen && Stopwatch.GetElapsedTime(opened) < DoubleClick) e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }
}
