using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Aether.Gui;

/// <summary>A button that opens a flyout: the second click of a double click leaves it open, a later one closes it (#455).</summary>
internal static class FlyoutButton
{
    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds(500);

    /// <param name="group">The buttons a click still reaches while the flyout is open; the button alone when left out.</param>
    public static void KeepOpenOnDoubleClick(Button button, InputElement? group = null)
    {
        var flyout = (PopupFlyoutBase)button.Flyout!;
        var opened = 0L;
        flyout.OverlayInputPassThroughElement = group ?? button;
        flyout.Opened += (_, _) => opened = Stopwatch.GetTimestamp();
        button.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (flyout.IsOpen && Stopwatch.GetElapsedTime(opened) < DoubleClick) e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }
}
