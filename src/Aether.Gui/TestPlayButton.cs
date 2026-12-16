using Aether.Core;
using Avalonia.Controls;

namespace Aether.Gui;

/// <summary>A 试播 button: the 进场欢迎 › 动画 test bar's, or a 送礼档 row's. It stands for the test plays of <paramref name="source"/>
/// that <paramref name="mine"/> picks: while one plays it says 停止 and stops it; otherwise it starts one when a nickname is typed
/// and the page can play it, and is grey while anything else holds the page.</summary>
internal sealed class TestPlayButton(Button button, string source, Func<SourcePlayback, bool> mine)
{
    public void Refresh(WebServiceViewModel? service, string? nickname)
    {
        var playing = Playing(service);
        button.Content = playing is null ? "▷ 试播" : "停止";
        button.IsEnabled = playing is not null || !string.IsNullOrWhiteSpace(nickname) && service?.CanTestPlay(source) == true;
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
