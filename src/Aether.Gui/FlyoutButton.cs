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
        var pressed = default(Rect);
        var swallowed = false;
        var (below, gap) = (flyout.Placement, flyout.VerticalOffset);
        var above = below == PlacementMode.BottomEdgeAlignedRight ? PlacementMode.TopEdgeAlignedRight : PlacementMode.TopEdgeAlignedLeft;
        flyout.OverlayInputPassThroughElement = group ?? button;
        // Avalonia's own fitting slides a tall popup over the button, where the second click would land in it, and neither shrinks
        // one drawn in the window nor turns the gap when it flips.
        flyout.PlacementConstraintAdjustment = PopupPositionerConstraintAdjustment.FlipX | PopupPositionerConstraintAdjustment.SlideX;
        flyout.Opened += (_, _) =>
        {
            opened = Stopwatch.GetTimestamp();
            var window = TopLevel.GetTopLevel(button)!;
            Fit(window);
            // A click on the flyout does not pass through the window, though it is drawn there.
            Control[] clicked = [window, flyout.Popup.Child!];
            foreach (var target in clicked)
            {
                target.AddHandler(InputElement.PointerPressedEvent, Swallow, RoutingStrategies.Tunnel);
                target.AddHandler(InputElement.PointerReleasedEvent, SwallowRelease, RoutingStrategies.Tunnel);
            }
            window.SizeChanged += Close;
            flyout.Closed += Detach;
            void Detach(object? sender, EventArgs e)
            {
                flyout.Closed -= Detach;
                // Opened by a key next time, the flyout has no press of its own to compare with.
                pressed = default;
                foreach (var target in clicked)
                {
                    target.RemoveHandler(InputElement.PointerPressedEvent, Swallow);
                    target.RemoveHandler(InputElement.PointerReleasedEvent, SwallowRelease);
                }
                window.SizeChanged -= Close;
            }
            // A flyout with nothing to focus leaves the focus elsewhere in the window; Esc on the button closes it.
            Dispatcher.UIThread.Post(() =>
            {
                if (flyout.IsOpen && !flyout.Popup.Child!.IsKeyboardFocusWithin) button.Focus();
            }, DispatcherPriority.Loaded);
        };
        button.AddHandler(InputElement.PointerPressedEvent, (_, _) => pressed = Place((Visual)TopLevel.GetTopLevel(button)!), RoutingStrategies.Tunnel);
        // A press that opened nothing, by the right button or let go elsewhere, is not the first click of a double click.
        button.AddHandler(InputElement.PointerReleasedEvent, (_, _) =>
        {
            if (!flyout.IsOpen) pressed = default;
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        Rect Place(Visual window) => new(button.TranslatePoint(default, window) ?? default, button.Bounds.Size);

        // Once open, not before: the first time, the card has no styles or items to measure until it is in the window.
        void Fit(TopLevel window)
        {
            var place = Place(window);
            var card = flyout.Popup.Child!;
            card.MaxHeight = double.PositiveInfinity;
            card.Measure(Size.Infinity);
            var height = Math.Max(fullHeight, card.DesiredSize.Height - card.Margin.Top - card.Margin.Bottom);
            var roomAbove = place.Top - gap - WindowGap;
            var roomBelow = window.ClientSize.Height - place.Bottom - gap - WindowGap;
            var flip = height > roomBelow && roomAbove > roomBelow;
            (flyout.Popup.Placement, flyout.Popup.VerticalOffset) = flip ? (above, -gap) : (below, gap);
            card.MaxHeight = Math.Max(0, flip ? roomAbove : roomBelow);
        }

        // The first click can move the button, by an error shown above it, so the second may land on the flyout where the button was.
        // A menu item needs only the release to be picked, so that goes too.
        void Swallow(object? sender, PointerPressedEventArgs e)
        {
            var window = (Visual)TopLevel.GetTopLevel(button)!;
            var point = e.GetPosition(window);
            swallowed = Stopwatch.GetElapsedTime(opened) < DoubleClick && (pressed.Contains(point) || Place(window).Contains(point));
            e.Handled |= swallowed;
        }

        void SwallowRelease(object? sender, PointerReleasedEventArgs e)
        {
            e.Handled |= swallowed;
            swallowed = false;
        }

        // The side and height were chosen for the window as it was.
        void Close(object? sender, SizeChangedEventArgs e) => flyout.Hide();
    }
}
