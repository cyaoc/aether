using Aether.Core;
using Avalonia.Controls;
using Avalonia.Interactivity;
namespace Aether.Gui;
public partial class AnimationTestBar : UserControl
{
    private readonly TestPlayButton play;
    private MainWindowViewModel? viewModel;
    public AnimationTestBar()
    {
        InitializeComponent();
        play = new(PlayButton, PlaybackSource.Entry, _ => true);
        TierInput.ItemsSource = EntryTier.All;
        TierInput.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<EntryTier>((tier, _) => new TextBlock { Text = $"{tier} 档" });
        TierInput.SelectedIndex = EntryTier.All.Count - 1;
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
    private void Refresh() => play.Refresh(viewModel?.WebService, NicknameInput.Text);
    private void Play(object? sender, RoutedEventArgs e) => play.Press(viewModel?.WebService, service =>
    {
        if (TierInput.SelectedItem is EntryTier tier) service.TestEntryAnimation(tier, NicknameInput.Text ?? "");
    });
}
