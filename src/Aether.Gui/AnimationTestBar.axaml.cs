using Aether.Core;
using Avalonia.Controls;
using Avalonia.Interactivity;
namespace Aether.Gui;
public partial class AnimationTestBar : UserControl
{
    private string source = "";
    /// <summary>Whose test plays the bar starts: the 送礼动画 picks a 送礼档, the others a 进场档.</summary>
    public string Source
    {
        get => source;
        set
        {
            source = value;
            TierInput.ItemsSource = value == PlaybackSource.Gift ? GiftTier.All : EntryTier.All;
            TierInput.SelectedIndex = TierInput.ItemCount - 1;
        }
    }
    private MainWindowViewModel? viewModel;
    public AnimationTestBar()
    {
        InitializeComponent();
        TierInput.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((tier, _) => new TextBlock { Text = $"{tier} 档" });
        Source = PlaybackSource.Entry;
        NicknameInput.TextChanged += (_, _) => Refresh();
    }
    protected override void OnDataContextChanged(EventArgs e)
    {
        if (viewModel is not null) viewModel.WebService.AnimationRowsChanged -= Refresh;
        base.OnDataContextChanged(e);
        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null) viewModel.WebService.AnimationRowsChanged += Refresh;
        Refresh();
    }
    private void Refresh()
    {
        var playing = viewModel?.WebService.PlayingForSource(Source);
        PlayButton.Content = playing is { IsTest: true } ? "停止" : "▷ 试播";
        PlayButton.IsEnabled = playing is { IsTest: true } || !string.IsNullOrWhiteSpace(NicknameInput.Text)
            && viewModel?.WebService.CanTestPlay(Source) == true;
    }
    private void Play(object? sender, RoutedEventArgs e)
    {
        if (viewModel?.WebService.PlayingForSource(Source) is { IsTest: true } playing) viewModel.WebService.StopAnimation(playing);
        else if (TierInput.SelectedItem is GiftTier gift) viewModel?.WebService.TestGiftAnimation(gift, NicknameInput.Text ?? "");
        else if (TierInput.SelectedItem is EntryTier entry) viewModel?.WebService.TestEntryAnimation(entry, NicknameInput.Text ?? "");
    }
}
