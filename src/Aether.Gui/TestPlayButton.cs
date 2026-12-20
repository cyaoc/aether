using Aether.Core;
using Avalonia.Automation;
using Avalonia.Controls;

namespace Aether.Gui;

/// <summary>A 试播 button: the 进场欢迎 › 动画 test bar's, or a 送礼档 row's. It stands for the test plays of <paramref name="source"/>
/// that <paramref name="mine"/> picks: while one plays it says 停止 and stops it; otherwise it starts one when a nickname is typed
/// and the page can play it, and is grey while anything else holds the page. One of several on a page is <paramref name="named"/>
/// after what it plays, for a screen reader to tell them apart.</summary>
internal sealed class TestPlayButton(Button button, string source, Func<SourcePlayback, bool> mine, string? named = null)
{
    public void Refresh(WebServiceViewModel? service, string? nickname)
    {
        var playing = Playing(service);
        button.Content = playing is null ? "▷ 试播" : "停止";
        // What it is called says what pressing it does now, as what it shows does.
        if (named is not null) AutomationProperties.SetName(button, (playing is null ? "试播" : "停止") + named);
        button.IsEnabled = playing is not null || !string.IsNullOrWhiteSpace(nickname) && service?.CanTestPlay(source) == true;
    }

    /// <summary>Moves <paramref name="refresh"/> of a page's 试播 from the animation rows of <paramref name="before"/> to those of
    /// <paramref name="after"/>, as the page's data context changes, and runs it.</summary>
    public static void Follow(WebServiceViewModel? before, WebServiceViewModel? after, Action refresh)
    {
        if (before is not null) before.AnimationRowsChanged -= refresh;
        if (after is not null) after.AnimationRowsChanged += refresh;
        refresh();
    }

    /// <summary>Stops the test play the button shows, or has <paramref name="start"/> start one.</summary>
    public void Press(WebServiceViewModel? service, Action<WebServiceViewModel> start)
    {
        if (service is null) return;
        if (Playing(service) is { } playing) service.StopAnimation(playing);
        else start(service);
    }

    private SourcePlayback? Playing(WebServiceViewModel? service) =>
        service?.PlayingForSource(source) is { IsTest: true } playing && mine(playing) ? playing : null;
}
