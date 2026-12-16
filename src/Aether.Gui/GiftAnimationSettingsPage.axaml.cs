using Aether.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aether.Gui;

public partial class GiftAnimationSettingsPage : SettingsPage
{
    private readonly OrderedInputs thresholds;
    private readonly List<TestPlayButton> plays = [];
    private string? thresholdError;
    public GiftAnimationSettingsPage() : this(DataDirectory.Locate()) { }
    public GiftAnimationSettingsPage(string dataDirectory) : base(dataDirectory)
    {
        InitializeComponent();
        Title = "送礼动画";
        TimingHint = "保存后，下一次送礼生效";
        Bind(EnabledInput, EnabledReadOnly, null, settings => settings.GiftAnimationEnabled);
        var inputs = GiftTier.All.Select(AddSceneRow).ToList();
        thresholds = new(inputs, ThresholdError, Settings.NumberOrder.Rising, new("门槛要填正整数", "每一档的门槛要比上一档高", "门槛要一档比一档高，改好后才能保存"));
        Bind(VolumeInput, VolumeReadOnly, settings => settings.GiftAnimationVolume);
        Bind([Fps30Input, Fps60Input], FpsReadOnly, settings => settings.GiftAnimationFps);
        Bind(ThanksSingleInput, ThanksSingleReadOnly, ThanksSingleError, settings => settings.GiftAnimationThanksSingle);
        Bind(ThanksJointInput, ThanksJointReadOnly, ThanksJointError, settings => settings.GiftAnimationThanksJoint);
        Bind(BlessingInput, BlessingReadOnly, BlessingError, settings => settings.GiftAnimationBlessing);
        BlessingThumbnail.Child = Thumbnail(GiftTier.All[^1]);
        NicknameInput.TextChanged += (_, _) => RefreshPlays();
        Tabs.SelectionChanged += (_, _) => (SceneTab.IsVisible, TextTab.IsVisible) = (Tabs.SelectedIndex == 0, Tabs.SelectedIndex == 1);
        LoadSettings();
    }
    protected override bool AppliesToWebService => true;
    protected override bool ShowRowErrors()
    {
        thresholdError = thresholds.Check();
        DirtyBlocked = thresholdError is not null;
        return thresholdError is not null;
    }
    protected override string DirtyDescription => thresholdError ?? base.DirtyDescription;

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (viewModel is not null) viewModel.WebService.AnimationRowsChanged -= RefreshPlays;
        base.OnDataContextChanged(e);
        if (viewModel is not null) viewModel.WebService.AnimationRowsChanged += RefreshPlays;
        RefreshPlays();
    }

    /// <summary>Adds the row of the <paramref name="row"/>th 送礼档, known by its 场景's thumbnail and name, with its threshold and a
    /// 试播 of its own; returns the threshold's box.</summary>
    private NumericUpDown AddSceneRow(GiftTier tier, int row)
    {
        // The column is the 150 a threshold of 199980 needs.
        var input = new NumericUpDown { Minimum = 1, FormatString = "0.############################", Width = double.NaN, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(input, tier.Scene + "的门槛");
        var button = new Button();
        AutomationProperties.SetName(button, "试播" + tier.Scene);
        var play = new TestPlayButton(button, PlaybackSource.Gift, playing => playing.ContentSummary == tier.Scene);
        button.Click += (_, _) => play.Press(viewModel?.WebService, service => service.TestGiftAnimation(tier, NicknameInput.Text ?? ""));
        plays.Add(play);
        var readOnly = new TextBlock { Text = "这项不能逐行编辑，请在设置文件里改" };
        readOnly.Classes.Add("hint");
        ThresholdRows.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Control[] cells = [Thumbnail(tier), new TextBlock { Text = tier.Scene }, input, new TextBlock { Text = "电池" }, button, readOnly];
        foreach (var (cell, column) in cells.Select((cell, column) => (cell, column)))
        {
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            cell.VerticalAlignment = VerticalAlignment.Center;
            ThresholdRows.Children.Add(cell);
        }
        Bind(input, readOnly, null, settings => settings.GiftAnimationThresholds[row]);
        return input;
    }

    /// <summary>The 场景's picture from the design package's gui-thumbs, at half its size.</summary>
    private static Border Thumbnail(GiftTier tier)
    {
        using var picture = AssetLoader.Open(new Uri($"avares://Aether.Gui/Assets/gift-thumbs/{tier}.webp"));
        return new() { Width = 64, Height = 36, CornerRadius = new CornerRadius(6), ClipToBounds = true,
            Child = new Image { Source = new Bitmap(picture), Stretch = Stretch.UniformToFill } };
    }

    private void RefreshPlays()
    {
        foreach (var play in plays) play.Refresh(viewModel?.WebService, NicknameInput.Text);
    }
}
