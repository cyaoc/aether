using System.Text.RegularExpressions;
using Aether.Core.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Aether.Core.Tests;

public sealed class SettingsTests : IAsyncDisposable
{
    private readonly WatchHarness harness = new();
    private string SettingsPath => Path.Combine(harness.DataDirectory, "aether.yml");

    [Theory]
    [InlineData("关闭", 0)]
    [InlineData("舰长", 1)]
    [InlineData("提督", 2)]
    [InlineData("总督", 3)]
    public void Upgrade_converts_each_guard_tier(string old, int expected)
    {
        Write($"welcome:\n  guard: '{old}' # 我的门槛\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(expected, settings.WelcomeGuard.Value);
        Assert.Equal(0, settings.UpgradedFromVersion);
        Assert.Contains("# 我的门槛", File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("true", 0, 100)]
    [InlineData("false", 30, 80)]
    public void Upgrade_keeps_animation_behavior_or_new_defaults(string enabled, int level, int volume)
    {
        Write($"welcome_animation:\n  enabled: {enabled} # 开关\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(level, settings.EntryAnimationFanClubLevel.Value);
        Assert.Equal(volume, settings.EntryAnimationVolume.Value);
        Assert.Equal(enabled == "true", File.ReadAllText(SettingsPath).Contains("fan_club_level: 0\n  volume: 100"));
    }

    [Theory]
    [InlineData("utf-8", "\n")]
    [InlineData("utf-8", "\r\n")]
    [InlineData("utf-16", "\r\n")]
    public void Upgrade_preserves_encoding_tags_indentation_and_document_markers(string encodingName, string newline)
    {
        var encoding = System.Text.Encoding.GetEncoding(encodingName);
        var original = "---\n  !!str 'welcome':\n    !!str guard: 提督 # 保留\n  welcome_animation:\n    enabled: true\n...\n".ReplaceLineEndings(newline);
        Write(original);
        File.WriteAllText(SettingsPath, original, encoding);
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(2, settings.WelcomeGuard.Value);
        var expected = original.Replace("  !!str 'welcome':", "  # 设置文件格式版本，由程序维护" + newline + "  format_version: 5" + newline + newline + "  !!str welcome_danmaku:")
            .Replace("guard: 提督", "guard: 2").Replace("welcome_animation:", "entry_animation:")
            .Replace("enabled: true" + newline, "enabled: true" + newline + "    fan_club_level: 0" + newline + "    volume: 100" + newline)
            .Replace("..." + newline, "  gift_animation:" + newline + "    volume: 100" + newline + "..." + newline);
        Assert.Equal(encoding.GetPreamble().Concat(encoding.GetBytes(expected)), File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Upgrade_keeps_added_animation_lines_when_a_template_comment_follows_them()
    {
        Write("welcome_animation:\n  enabled: true\n# 欢迎动画的视频，放在 data/videos/ 里，每行一位观众：UID: 文件名\nwelcome_animation_videos:\n  1: a.mp4\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(0, settings.EntryAnimationFanClubLevel.Value);
        Assert.Equal(100, settings.EntryAnimationVolume.Value);
        Assert.Contains("  volume: 100\n# 动画名单：一行一位，值是 30、40、50、60，0 表示不播，或视频文件名\nentry_animation_viewers:",
            File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_is_written_before_an_invalid_value_is_reported_so_its_line_matches_the_file()
    {
        Write("send:\n  interval_seconds: 0\nwelcome:\n  guard: 舰长\n");
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        var lines = File.ReadAllLines(SettingsPath);
        Assert.Equal("  interval_seconds: 0", lines[error.LineNumber - 1]);
        Assert.Contains("welcome_danmaku:", lines);
    }

    [Fact]
    public void Upgrade_only_replaces_exact_template_comments_and_keeps_unknown_content()
    {
        const string old = "# 大航海身份达到哪一档就欢迎：关闭、舰长、提督、总督；提督表示提督和总督";
        Write($"# 我的说明\nwelcome:\n  {old}\n  guard: 提督\n  {old}（自改）\n  custom: yes\nother: |\n  {old}\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Contains("welcome_danmaku.custom", settings.UnknownKeys);
        var text = File.ReadAllText(SettingsPath);
        Assert.Contains("# 大航海身份门槛：0 关闭，1 舰长及以上，2 提督及以上，3 总督", text);
        Assert.Contains(old + "（自改）", text);
        Assert.Contains("other: |\n  " + old, text);
        Assert.Contains("# 我的说明", text);
    }

    [Theory]
    [InlineData("6")]
    [InlineData("-1")]
    [InlineData("word")]
    [InlineData("1.5")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Invalid_or_future_format_version_prevents_all_writes(string version)
    {
        Write($"format_version: {version}\nwelcome:\n  guard: 提督\n");
        var before = File.ReadAllBytes(SettingsPath);
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal("format_version", error.SettingName);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.level"] = "Debug" }));
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Theory]
    [InlineData("{welcome: {guard: 提督}}")]
    [InlineData("welcome_animation: {enabled: true}")]
    [InlineData("welcome: [")]
    [InlineData("other: &g 提督\nwelcome:\n  guard: *g")]
    [InlineData("other: &g\n  guard: 提督\nwelcome: *g")]
    [InlineData("other: &a\n  enabled: true\nwelcome_animation: *a")]
    public void Failed_upgrade_does_not_append_groups_and_retries_after_repair(string text)
    {
        Write(text);
        var before = File.ReadAllBytes(SettingsPath);
        Assert.NotNull(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        Write("welcome:\n  guard: 提督\n");
        Assert.Equal(2, Settings.Load(harness.DataDirectory).WelcomeGuard.Value);
        Assert.Contains("format_version: 5", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_rejects_lossy_encoding_without_appending_groups()
    {
        Write("welcome:\n  enabled: true\n# ");
        // GBK bytes for Chinese text cannot round-trip through the default UTF-8 reader.
        var before = File.ReadAllBytes(SettingsPath).Concat(new byte[] { 0xc4, 0xe3, 0xba, 0xc3 }).ToArray();
        File.WriteAllBytes(SettingsPath, before);
        Assert.Contains("UTF-8", Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error).Message);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact, System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void Upgrade_write_failure_preserves_file_and_retries()
    {
        if (OperatingSystem.IsWindows()) Assert.Skip("Unix file modes only.");
        Write("welcome:\n  enabled: true\n");
        var before = File.ReadAllBytes(SettingsPath);
        var mode = File.GetUnixFileMode(harness.DataDirectory);
        File.SetUnixFileMode(harness.DataDirectory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            Assert.NotNull(Settings.Load(harness.DataDirectory).Error);
            Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        }
        finally { File.SetUnixFileMode(harness.DataDirectory, mode); }
        Assert.True(Settings.Load(harness.DataDirectory).WelcomeEnabled.Value);
        Assert.Contains("format_version: 5", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_does_not_merge_old_groups_into_existing_new_groups()
    {
        Write("welcome:\n  enabled: true\nwelcome_danmaku:\n  enabled: false\nwelcome_animation:\n  enabled: true\nentry_animation:\n  enabled: false\nwelcome_animation_videos:\n  42: old.mp4\nentry_animation_viewers:\n  42: new.mp4\n...\n");
        var before = File.ReadAllBytes(SettingsPath);
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.False(settings.WelcomeEnabled.Value);
        Assert.False(settings.EntryAnimationEnabled.Value);
        Assert.Equal("new.mp4", settings.WelcomeAnimationVideos[42].Value);
        Assert.Contains("welcome.enabled", settings.UnknownKeys);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    // The fixture is the frozen v0.2.3 Template with non-default values; keep it unchanged.
    [Fact]
    public void Upgrade_preserves_the_v023_settings_and_is_idempotent()
    {
        Write(Fixture("settings-v0.2.3.yml"));
        var settings = Settings.Load(harness.DataDirectory, harness.Logger);
        Assert.Null(settings.Error);
        Assert.Empty(settings.UnknownKeys);
        Assert.Equal(0, settings.UpgradedFromVersion);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("升级"));
        Assert.True(settings.WelcomeEnabled.Value);
        Assert.Equal(new[] { "欢迎{昵称}", "{@}欢迎回家" }, settings.WelcomeTexts.Value);
        Assert.Equal(new long[] { 12345, 67890 }, settings.WelcomeUids.Value);
        Assert.Equal(12, settings.WelcomeFanClubLevel.Value);
        Assert.Equal(2, settings.WelcomeGuard.Value);
        Assert.Equal(25, settings.WelcomeWealthLevel.Value);
        Assert.True(settings.EntryAnimationEnabled.Value);
        Assert.Equal(0, settings.EntryAnimationFanClubLevel.Value);
        Assert.Equal(100, settings.EntryAnimationVolume.Value);
        Assert.Equal("小明进场.mp4", settings.WelcomeAnimationVideos[12345].Value);
        Assert.Equal(17, settings.LogRetentionDays.Value);
        Assert.Equal(LogLevel.Debug, settings.LogLevel.Value);
        Assert.True(settings.BlindBoxEnabled.Value);
        Assert.False(settings.BlindBoxAnnounce.Value);
        Assert.Equal("今天", settings.BlindBoxDailyKeyword.Value);
        Assert.Equal("本月", settings.BlindBoxMonthlyKeyword.Value);
        Assert.Equal("今年盲盒", settings.BlindBoxYearlyKeyword.Value);
        Assert.Equal(3, settings.SendIntervalSeconds.Value);
        Assert.Equal(17891, settings.WebServicePort.Value);
        // The 送礼动画 keeps the volume it shared, and its group is made for it at the end; the fixture already ends with a blank line,
        // so that group gets no second one.
        Assert.Equal(100, settings.GiftAnimationVolume.Value);
        Assert.Contains("  12345: 小明进场.mp4\n\ngift_animation:\n  volume: 100\n\n# 桌宠", File.ReadAllText(SettingsPath).ReplaceLineEndings("\n"));
        // The version goes where Template has it, above the log group's own comment.
        Assert.StartsWith("# 设置文件格式版本，由程序维护\nformat_version: 5\n\n# 日志设置，修改后重启程序生效\nlog:",
            File.ReadAllText(SettingsPath).ReplaceLineEndings("\n"));
        var bytes = File.ReadAllBytes(SettingsPath);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(bytes, File.ReadAllBytes(SettingsPath));
    }

    // The fixture is the frozen v0.6.1 Template, the last of format 1; keep it unchanged. Format 2 gave such a file a helper
    // keyword no 盲盒查询 keyword was, and format 3 takes it away again: through both steps it is as it was, until format 5 gives
    // the 送礼动画 a volume of its own.
    [Theory]
    [InlineData("本月盲盒", "今年盲盒")]
    [InlineData("捣乱", "今年盲盒")]
    [InlineData("捣乱", "帮它")]
    public void Upgrade_leaves_a_format_1_file_with_a_blind_box_query_of_捣蛋_as_it_was_until_format_5(string monthly, string yearly)
    {
        var old = Fixture("settings-v0.6.1.yml").Replace("daily_keyword: 今日盲盒", "daily_keyword: 捣蛋").Replace("monthly_keyword: 本月盲盒", "monthly_keyword: " + monthly)
            .Replace("yearly_keyword: 今年盲盒", "yearly_keyword: " + yearly);

        Assert.Equal("捣蛋", AssertUpgrade(old, 1, WithGiftVolume(old)).BlindBoxDailyKeyword.Value);
    }

    [Theory]
    // (no step changes it; the groups Load appends mark it the current format)
    [InlineData("desktop_pet:\n", null, "format_version: 5\nblind_box:\n  daily_keyword: 捣蛋\ndesktop_pet:\n")]
    // (the group's line had no end, and keeps the one the helper keyword's line was written after)
    [InlineData("desktop_pet:", 1, "format_version: 5\nblind_box:\n  daily_keyword: 捣蛋\ndesktop_pet:\n")]
    public void Upgrade_leaves_an_empty_desktop_pet_group_empty(string group, int? from, string upgraded)
    {
        Write("format_version: 1\nblind_box:\n  daily_keyword: 捣蛋\n" + group);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal(from, settings.UpgradedFromVersion);
        Assert.StartsWith(upgraded, File.ReadAllText(SettingsPath));
        Assert.DoesNotContain("prankster_keyword", File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("!!str blind_box:\n  daily_keyword: 捣蛋\ndesktop_pet:\n  enabled: false\n",
        "format_version: 5\n!!str blind_box:\n  daily_keyword: 捣蛋\ndesktop_pet:\n  enabled: false\n")]
    [InlineData("blind_box:\n  daily_keyword: 捣蛋\n!!str desktop_pet:\n  !!str prankster_keyword: 帮它\n  enabled: false\n",
        "format_version: 5\nblind_box:\n  daily_keyword: 捣蛋\n!!str desktop_pet:\n  enabled: false\n")]
    public void Upgrade_finds_tagged_keys_as_Settings_reads_them(string groups, string upgraded)
    {
        Write("format_version: 1\n" + groups);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.StartsWith(upgraded, File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_leaves_a_format_1_file_without_that_clash_as_it_was_until_format_5()
    {
        var old = Fixture("settings-v0.6.1.yml");
        AssertUpgrade(old, 1, WithGiftVolume(old));
    }

    [Fact]
    public void Upgrade_from_v023_through_every_step_keeps_a_blind_box_query_of_捣蛋_and_marks_the_file_current()
    {
        Write(Fixture("settings-v0.2.3.yml").Replace("daily_keyword: 今天", "daily_keyword: 捣蛋"));

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal((0, "捣蛋"), (settings.UpgradedFromVersion, settings.BlindBoxDailyKeyword.Value));
        var text = File.ReadAllText(SettingsPath).ReplaceLineEndings("\n");
        Assert.StartsWith("# 设置文件格式版本，由程序维护\nformat_version: 5\n\n# 日志设置", text);
        // (the group format 2 wrote the helper keyword in stays, empty)
        Assert.Contains("  12345: 小明进场.mp4\n\ndesktop_pet:\n", text);
        Assert.DoesNotContain("prankster_keyword", text);
        var bytes = File.ReadAllBytes(SettingsPath);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(bytes, File.ReadAllBytes(SettingsPath));
    }

    // The fixture is the frozen v0.6.2 Template, the last of format 2; keep it unchanged.
    [Theory]
    [InlineData("捣蛋")]
    [InlineData("帮它 # 我自己起的")]
    public void Upgrade_takes_the_helper_keywords_line_and_the_Templates_comment_on_it_out_of_a_format_2_file_and_keeps_every_other_byte(string keyword) =>
        AssertUpgradeTakesOut(Fixture("settings-v0.6.2.yml").Replace("prankster_keyword: 捣蛋", "prankster_keyword: " + keyword), HelperComment, "  prankster_keyword: " + keyword);

    [Fact]
    public void Upgrade_keeps_a_comment_on_the_helper_keyword_that_the_user_changed() =>
        AssertUpgradeTakesOut(Fixture("settings-v0.6.2.yml").Replace(HelperComment, HelperComment + "，我改过"), "  prankster_keyword: 捣蛋");

    private const string HelperComment = "  # 帮它的关键字，观众发了就站到捣蛋鬼那边；非空文字，不能和下一场报名抽奖、盲盒查询的关键字一样";

    /// <summary>Loading format 2's <paramref name="old"/> leaves it without <paramref name="lines"/>, which it has one after
    /// another, and with every other byte.</summary>
    private void AssertUpgradeTakesOut(string old, params string[] lines)
    {
        // (in the fixture's own line breaks, which a Windows checkout makes \r\n, and the upgrade keeps)
        var newline = old.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var settings = AssertUpgrade(old, 2, WithGiftVolume(old.Replace(string.Concat(lines.Select(line => line + newline)), "")));
        Assert.Equal((30, 30), (settings.DesktopPetPranksterMinutes.Value, settings.DesktopPetLuckyPercent.Value));
    }

    [Fact]
    public void Upgrade_has_a_changed_recruit_line_say_2_where_it_said_the_helper_keyword()
    {
        Write("format_version: 2\ndesktop_pet:\n  # 我的注释\n  lines.1.pranksterRecruit: [\"发「{关键字}」！\", \"跟我混\", '发{关键字}{关键字}']  # 招人\n"
            + "  lines.2.pranksterRecruit: [\"{关键字}\"]\n  lines.1.lotteryEntryOpen: [\"发「{关键字}」报名\"]\n");

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal(2, settings.UpgradedFromVersion);
        Assert.Equal(["发「2」！", "跟我混", "发22"], settings.DesktopPetChangedLines["pranksterRecruit"].Value);
        Assert.StartsWith("format_version: 5\ndesktop_pet:\n  # 我的注释\n  lines.1.pranksterRecruit: [\"发「2」！\", \"跟我混\", '发22']  # 招人\n"
            + "  lines.2.pranksterRecruit: [\"2\"]\n  lines.1.lotteryEntryOpen: [\"发「{关键字}」报名\"]\n", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_has_a_recruit_line_say_2_where_the_helper_keyword_is_written_escaped()
    {
        Write("format_version: 2\ndesktop_pet:\n  lines.1.pranksterRecruit: [\"发\\u007b关键字}\", '发{关键字}', \"\\x7b关键字\\u007d和{关键字}\"]  # 招人\n");

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal(["发2", "发2", "2和2"], settings.DesktopPetChangedLines["pranksterRecruit"].Value);
        // (a line that spells the placeholder out keeps its own quotes; one that escapes it is written again as Settings writes a line)
        Assert.StartsWith("format_version: 5\ndesktop_pet:\n  lines.1.pranksterRecruit: [\"发2\", '发2', \"2和2\"]  # 招人\n", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_has_a_recruit_line_over_several_lines_say_2_where_it_said_the_helper_keyword_and_leaves_one_that_never_did()
    {
        Write("format_version: 2\ndesktop_pet:\n  lines.1.pranksterRecruit:\n    - 跟我混\n  lines.2.pranksterRecruit:\n    - 发{关键字}\n    - 跟我混\n");

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.StartsWith("format_version: 5\ndesktop_pet:\n  lines.1.pranksterRecruit:\n    - 跟我混\n  lines.2.pranksterRecruit:\n    - 发2\n    - 跟我混\n",
            File.ReadAllText(SettingsPath));
    }

    // (format 2 without the helper keyword and with no changed 招人 line; format 3 without lucky_percent, read as 30)
    [Theory]
    [InlineData("settings-v0.6.2.yml", 2, "  prankster_keyword:")]
    [InlineData("settings-v0.6.3.yml", 3, V3LuckyComment)]
    public void Upgrade_leaves_a_file_with_nothing_its_steps_change_as_it_was_until_format_5(string fixture, int from, string cutFrom)
    {
        var old = Fixture(fixture);
        old = old[..old.IndexOf(cutFrom, StringComparison.Ordinal)] + old[old.IndexOf("  # 平静时隔几秒", StringComparison.Ordinal)..];

        Assert.Equal(30, AssertUpgrade(old, from, WithGiftVolume(old)).DesktopPetLuckyPercent.Value);
    }

    [Theory]
    [InlineData("10", "30", 30)]
    [InlineData("'10'", "30", 30)]
    [InlineData("20", "20", 20)]
    [InlineData("0", "0", 0)]
    public void Upgrade_turns_a_format_3_lucky_percent_read_as_10_into_30_keeps_any_other_and_says_twenty_seconds(string value, string written, int lucky)
    {
        var old = Fixture("settings-v0.6.3.yml").Replace("  lucky_percent: 10", "  lucky_percent: " + value);
        var expected = old.Replace(V3LuckyComment, V4LuckyComment).Replace("  lucky_percent: " + value, "  lucky_percent: " + written);
        Assert.Equal(lucky, AssertUpgrade(old, 3, WithGiftVolume(expected)).DesktopPetLuckyPercent.Value);
    }

    [Fact]
    public void Upgrade_keeps_a_comment_on_lucky_percent_that_the_user_changed()
    {
        var old = Fixture("settings-v0.6.3.yml").Replace(V3LuckyComment, V3LuckyComment + "，我改过");
        Assert.Equal(30, AssertUpgrade(old, 3, WithGiftVolume(old.Replace("  lucky_percent: 10", "  lucky_percent: 30"))).DesktopPetLuckyPercent.Value);
    }

    [Fact]
    public void Upgrade_keeps_the_comment_after_a_lucky_percent_of_10()
    {
        var old = Fixture("settings-v0.6.3.yml").Replace("  lucky_percent: 10", "  lucky_percent: 10  # 我的");
        var expected = old.Replace(V3LuckyComment, V4LuckyComment).Replace("lucky_percent: 10  # 我的", "lucky_percent: 30  # 我的");
        Assert.Equal(30, AssertUpgrade(old, 3, WithGiftVolume(expected)).DesktopPetLuckyPercent.Value);
    }

    // (only the value and the comment right above its line change, so a flow group is no matter; an aliased key has its
    // anchor's place, and the comment on it is the one above the alias)
    [Theory]
    [InlineData("desktop_pet: { lucky_percent: 10 }\n", "desktop_pet: { lucky_percent: 30 }\n", 30)]
    [InlineData("key_name: &key lucky_percent\ndesktop_pet:\n" + V3LuckyComment + "\n  *key : 10\n",
        "key_name: &key lucky_percent\ndesktop_pet:\n" + V4LuckyComment + "\n  *key : 30\n", 30)]
    [InlineData("key_name: &key lucky_percent\ndesktop_pet:\n" + V3LuckyComment + "\n  *key : 20\n",
        "key_name: &key lucky_percent\ndesktop_pet:\n" + V4LuckyComment + "\n  *key : 20\n", 20)]
    // (an explicit key, the comment between its ? and the alias)
    [InlineData("key_name: &key lucky_percent\ndesktop_pet:\n  ?\n" + V3LuckyComment + "\n    *key\n  : 20\n",
        "key_name: &key lucky_percent\ndesktop_pet:\n  ?\n" + V4LuckyComment + "\n    *key\n  : 20\n", 20)]
    [InlineData("key_name: &key lucky_percent\ndesktop_pet: {\n  ?\n" + V3LuckyComment + "\n    *key\n  : 20 }\n",
        "key_name: &key lucky_percent\ndesktop_pet: {\n  ?\n" + V4LuckyComment + "\n    *key\n  : 20 }\n", 20)]
    // (a tag a line above the key's name, the comment between them)
    [InlineData("desktop_pet:\n  ? !!str\n" + V3LuckyComment + "\n    &key lucky_percent\n  : 10\n",
        "desktop_pet:\n  ? !!str\n" + V4LuckyComment + "\n    &key lucky_percent\n  : 30\n", 30)]
    [InlineData("desktop_pet:\n  ? !!str\n" + V3LuckyComment + "\n    lucky_percent\n  : 10\n",
        "desktop_pet:\n  ? !!str\n" + V4LuckyComment + "\n    lucky_percent\n  : 30\n", 30)]
    public void Upgrade_edits_lucky_percent_where_its_line_is_written(string old, string upgraded, int lucky)
    {
        Write("format_version: 3\n" + old);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 3, lucky), (settings.Error, settings.UpgradedFromVersion, settings.DesktopPetLuckyPercent.Value));
        Assert.StartsWith("format_version: 5\n" + upgraded, File.ReadAllText(SettingsPath));
    }

    // The fixture is the frozen v0.6.9 Template, the last of format 4; keep it unchanged.
    [Theory]
    [InlineData("80", 80)]
    [InlineData("35  # 我调过", 35)]
    public void Upgrade_gives_the_gift_animation_the_volume_the_entry_animation_had_and_says_that_one_no_longer_covers_it(string entry, int volume)
    {
        var old = Fixture("settings-v0.6.9.yml").Replace("  volume: 80", "  volume: " + entry);

        var settings = AssertUpgrade(old, 4, WithGiftVolume(old, volume));

        Assert.Equal((volume, volume, 30), (settings.EntryAnimationVolume.Value, settings.GiftAnimationVolume.Value, settings.GiftAnimationFps.Value));
    }

    [Fact]
    public void Upgrade_gives_the_gift_animation_a_volume_of_80_when_the_file_has_no_entry_animation_group()
    {
        var old = Fixture("settings-v0.6.9.yml");
        Write(old[..old.IndexOf("# 进场欢迎：动画", StringComparison.Ordinal)] + old[old.IndexOf("# 动画名单", StringComparison.Ordinal)..]);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 4, 80), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        Assert.Contains("gift_animation:\n  volume: 80\n  enabled: false\n", File.ReadAllText(SettingsPath).ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("gift_animation:\n", "gift_animation:\n  volume: 35\n")]
    [InlineData("gift_animation:\n  enabled: true\n", "gift_animation:\n  volume: 35\n  enabled: true\n")]
    // (no group: one is made for it at the end, before the Template's missing groups are appended)
    [InlineData("", "gift_animation:\n  volume: 35\n\n")]
    // (a key written as an alias stands in the group's place, its anchor in another group's)
    [InlineData("extra:\n  key: &k gift_animation\n  note: 1\n*k :\n  enabled: true\n", "extra:\n  key: &k gift_animation\n  note: 1\n*k :\n  volume: 35\n  enabled: true\n")]
    // (the group's tag, beside its key or on a line of its own below it, stays above what the group holds)
    [InlineData("gift_animation: !!map\n  enabled: true\n", "gift_animation: !!map\n  volume: 35\n  enabled: true\n")]
    [InlineData("gift_animation:\n  !!map\n  enabled: true\n", "gift_animation:\n  !!map\n  volume: 35\n  enabled: true\n")]
    [InlineData("gift_animation:\n  !!map  # 分组\n  # 开关\n  enabled: true\n", "gift_animation:\n  !!map  # 分组\n  volume: 35\n  # 开关\n  enabled: true\n")]
    public void Upgrade_writes_the_gift_animation_volume_first_in_an_empty_group_a_block_one_or_a_new_one(string group, string upgraded)
    {
        Write("format_version: 4\nentry_animation:\n  volume: 35\n" + group);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 4, 35), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        Assert.StartsWith("format_version: 5\nentry_animation:\n  volume: 35\n" + upgraded, File.ReadAllText(SettingsPath));
    }

    // (format 4 read no gift_animation.volume: one a file has all the same was no one's choice, and so is one left empty, which
    // has no scalar to replace and is written after its colon)
    [Theory]
    [InlineData(0, "volume: 97\n", "volume: 0\n")]
    [InlineData(35, "volume: 97  # 我的\n", "volume: 35  # 我的\n")]
    [InlineData(35, "volume:\n", "volume: 35\n")]
    [InlineData(35, "volume:  # 保留\n  fps: 60\n", "volume: 35  # 保留\n  fps: 60\n")]
    [InlineData(35, "volume:", "volume: 35")]
    public void Upgrade_writes_the_entry_animation_volume_over_a_gift_animation_volume_the_file_already_has(int entry, string gift, string upgraded)
    {
        Write($"format_version: 4\nentry_animation:\n  volume: {entry}\ngift_animation:\n  enabled: true\n  {gift}");

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 4, entry), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        Assert.StartsWith($"format_version: 5\nentry_animation:\n  volume: {entry}\ngift_animation:\n  enabled: true\n  {upgraded}", File.ReadAllText(SettingsPath));
    }

    // (an explicit key, its colon a line below it: no line can be written first in such a group, yet a volume it has is replaced
    // where it stands, as in any other)
    [Fact]
    public void Upgrade_writes_the_entry_animation_volume_over_the_one_a_group_keyed_explicitly_has()
    {
        const string yaml = "format_version: 4\nentry_animation:\n  volume: 35\n? gift_animation\n:\n  enabled: true\n  volume: 97\n";
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 4, 35), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        Assert.StartsWith(yaml.Replace("format_version: 4", "format_version: 5").Replace("volume: 97", "volume: 35"), File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Upgrade_leaves_a_gift_animation_volume_that_is_the_entry_animations_already()
    {
        const string yaml = "format_version: 4\nentry_animation:\n  volume: 35\ngift_animation:\n  volume: 35\n";
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, null, 35), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        // (the groups Load appends mark it the current format)
        Assert.StartsWith(yaml.Replace("format_version: 4", "format_version: 5"), File.ReadAllText(SettingsPath));
    }

    // (the Template's group appended for it has the same 80, and marks the file the current format)
    [Fact]
    public void Upgrade_leaves_a_missing_gift_animation_group_to_the_Template_when_the_entry_animation_volume_is_80()
    {
        Write("format_version: 4\nentry_animation:\n  enabled: true\n");

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, null, 80), (settings.Error, settings.UpgradedFromVersion, settings.GiftAnimationVolume.Value));
        Assert.StartsWith("format_version: 5\nentry_animation:\n  enabled: true\n\n", File.ReadAllText(SettingsPath));
        Assert.Contains("  # 音量，0 到 100，0 表示静音；只管送礼动画\n  volume: 80\n", File.ReadAllText(SettingsPath));
    }

    // ADR 0011 keeps what the program does not know (#436): shared through an anchor, the entry animation's group stands under
    // another key as well, here one of no setting, and the comment on its volume is not the Template's to write over.
    [Theory]
    [InlineData("extra: &shared\n" + V4VolumeComment + "\n  volume: 35\nentry_animation: *shared\n")]
    [InlineData("entry_animation: &shared\n" + V4VolumeComment + "\n  volume: 35\nextra: *shared\n")]
    public void Upgrade_leaves_the_comment_on_the_volume_of_an_entry_animation_group_an_anchor_shares(string groups)
    {
        Write("format_version: 4\n" + groups);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 4, 35, 35), (settings.Error, settings.UpgradedFromVersion, settings.EntryAnimationVolume.Value, settings.GiftAnimationVolume.Value));
        Assert.StartsWith("format_version: 5\n" + groups + "gift_animation:\n  volume: 35\n", File.ReadAllText(SettingsPath));
    }

    // A file no step changes keeps its format, and its steps run at every load: what the program writes into it since marks it
    // the current format, or the next load would take a value saved there for one of the format before.
    [Theory]
    // (no gift_animation group: Load appends the Template's, with the 80 the entry animation has)
    [InlineData("format_version: 4\nentry_animation:\n  volume: 80\n", "gift_animation.volume", "17", 80, 17, 30)]
    [InlineData("format_version: 4\nentry_animation:\n  volume: 80\n", "entry_animation.volume", "17", 17, 80, 30)]
    // (both volumes the same already, and every group there: only the save writes)
    [InlineData("format_version: 4\nentry_animation:\n  volume: 35\ngift_animation:\n  volume: 35\n", "gift_animation.volume", "17", 35, 17, 30)]
    [InlineData("format_version: 4\nentry_animation:\n  volume: 35\ngift_animation:\n  volume: 35\n", "entry_animation.volume", "17", 17, 35, 30)]
    // (format 3's default, typed into a file that had another, and into one with no format_version at all)
    [InlineData("format_version: 3\ndesktop_pet:\n  lucky_percent: 20\n", "desktop_pet.lucky_percent", "10", 80, 80, 10)]
    [InlineData("desktop_pet:\n  lucky_percent: 20\n", "desktop_pet.lucky_percent", "10", 80, 80, 10)]
    public void A_value_saved_into_a_file_of_an_older_format_no_step_changed_is_what_the_next_load_reads(string yaml, string name, string value,
        int entry, int gift, int lucky)
    {
        Write(yaml);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { [name] = value }, Settings.Load(harness.DataDirectory));
        var saved = File.ReadAllText(SettingsPath);
        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, null, entry, gift, lucky), (settings.Error, settings.UpgradedFromVersion, settings.EntryAnimationVolume.Value,
            settings.GiftAnimationVolume.Value, settings.DesktopPetLuckyPercent.Value));
        Assert.Contains("format_version: 5\n", saved);
        Assert.Equal(saved, File.ReadAllText(SettingsPath));
    }

    // (an anchored format_version, which no line edit replaces: the program writes nothing to a file it cannot mark)
    [Fact]
    public void A_file_of_an_older_format_whose_format_version_cannot_be_marked_reads_with_defaults_and_refuses_a_save()
    {
        const string yaml = "format_version: &version 4\nentry_animation:\n  volume: 80\ngift_animation:\n  volume: 80\n";
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory, harness.Logger);
        var error = Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["gift_animation.volume"] = "17" }, settings));

        Assert.Equal((null, true, "升级"), (settings.Error, settings.BlindBoxEnabled.Value, error.SettingName));
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("未能补写"));
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    private const string V4VolumeComment = "  # 音量，0 到 100，0 表示静音；进场动画、欢迎动画和送礼动画共用";
    private const string V5VolumeComment = "  # 音量，0 到 100，0 表示静音；进场动画和欢迎动画共用";

    /// <summary>A file from the Template of format 4 or before, <paramref name="old"/>, as format 5 has it: the comment on the entry
    /// animation's volume says it covers the 进场动画 and 欢迎动画, and the 送礼动画 has <paramref name="volume"/> of its own.</summary>
    private static string WithGiftVolume(string old, int volume = 80)
    {
        // (in the fixture's own line breaks, which a Windows checkout makes \r\n, and the upgrade keeps)
        var newline = old.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return old.Replace(V4VolumeComment, V5VolumeComment).Replace("gift_animation:" + newline, $"gift_animation:{newline}  volume: {volume}{newline}");
    }

    private const string V3LuckyComment = "  # 拔河时每个纸团是幸运纸团的几率，0 到 100（%），0 表示不出幸运纸团；砸中谁，对面 10 秒内送的入伙礼物算双倍";
    private const string V4LuckyComment = "  # 拔河时每个纸团是幸运纸团的几率，0 到 100（%），0 表示不出幸运纸团；砸中谁，对面 20 秒内送的入伙礼物算双倍";

    /// <summary>Loading <paramref name="old"/>, of format <paramref name="from"/>, writes <paramref name="expected"/> as the
    /// current format; loading it again changes nothing. Returns what the first load read.</summary>
    private Settings AssertUpgrade(string old, int from, string expected)
    {
        Write(old);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, from), (settings.Error, settings.UpgradedFromVersion));
        Assert.Equal(expected.Replace($"format_version: {from}", "format_version: 5"), File.ReadAllText(SettingsPath));
        var bytes = File.ReadAllBytes(SettingsPath);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(bytes, File.ReadAllBytes(SettingsPath));
        return settings;
    }

    [Theory]
    // (a helper keyword it cannot take out as one line)
    [InlineData("format_version: 2\ndesktop_pet: { prankster_keyword: 帮它, enabled: false }\n", 2)]
    [InlineData("format_version: 2\ndesktop_pet:\n  prankster_keyword: >\n    帮它\n", 3)]
    // (what an anchor shares, or a flow file it cannot mark)
    [InlineData("format_version: 3\nother: &shared { lucky_percent: 10 }\ndesktop_pet: *shared\n", 2)]
    [InlineData("format_version: 2\nother: &shared\n  prankster_keyword: 帮它\ndesktop_pet: *shared\n", 2)]
    [InlineData("format_version: 2\nother: &lines ['发{关键字}']\ndesktop_pet:\n  lines.1.pranksterRecruit: *lines\n", 2)]
    [InlineData("{ desktop_pet: { lucky_percent: 10 } }\n", 1)]
    // (an explicit key, its colon a line below it: a line written between them would join the key)
    [InlineData("format_version: 4\nentry_animation:\n  volume: 35\n? gift_animation\n:\n  enabled: true\n", 4)]
    // (a volume the file already has, in a group an anchor shares)
    [InlineData("format_version: 4\nentry_animation:\n  volume: 35\nother: &shared { volume: 97 }\ngift_animation: *shared\n", 4)]
    // (a volume left empty but for its tag, which a volume written after the colon would come before)
    [InlineData("format_version: 4\nentry_animation:\n  volume: 35\ngift_animation:\n  volume: !!str\n", 5)]
    // (an anchored format_version, which no line edit marks, in a file a step must change: unlike one no step changes, which
    // reads with its defaults)
    [InlineData("format_version: &v 4\nentry_animation:\n  volume: 35\ngift_animation:\n  enabled: true\n", 1)]
    public void Upgrade_refuses_what_it_cannot_safely_edit_line_by_line_and_leaves_the_file(string yaml, long line)
    {
        Write(yaml);

        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);

        Assert.Equal(("升级", line), (error.SettingName, error.LineNumber));
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("format_version: 3\nother: &shared { lucky_percent: 20 }\ndesktop_pet: *shared\n")]
    [InlineData("format_version: 3\ndesktop_pet:\n  &key lucky_percent: 20\n")]
    [InlineData("format_version: 3\nkey_name: &key lucky_percent\ndesktop_pet:\n  *key : 20\n")]
    [InlineData("format_version: 3\nother:\n" + V3LuckyComment + "\n  &key lucky_percent: 5\ndesktop_pet:\n  *key : 20\n")]
    // (the first alias is of the name anchored before it again, so it is another key)
    [InlineData("format_version: 3\nfirst: &key other\ndesktop_pet:\n" + V3LuckyComment + "\n  *key : 1\n  second: &key lucky_percent\n  *key : 20\n")]
    public void Upgrade_leaves_a_shared_desktop_pet_group_or_key_it_need_not_change(string yaml)
    {
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 20), (settings.Error, settings.DesktopPetLuckyPercent.Value));
        // (the missing groups appended after it, as ADR 0004 has it, mark it the current format)
        Assert.StartsWith(yaml.Replace("format_version: 3", "format_version: 5"), File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Web_service_port_is_appended_and_legacy_animation_port_only_warns()
    {
        Write("entry_animation:\n  enabled: false\n  port: invalid\n");
        var settings = Settings.Load(harness.DataDirectory, harness.Logger);
        Assert.Null(settings.Error);
        Assert.Contains("entry_animation.port", settings.UnknownKeys);
        Assert.Null(Settings.Validate("web_service.port", "17890"));
        Assert.Contains("web_service:\n", File.ReadAllText(SettingsPath));
        Assert.Contains("port: 17890", File.ReadAllText(SettingsPath));
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("entry_animation.port"));
    }

    [Fact]
    public void Welcome_animation_defaults_and_empty_video_group_are_appended_once()
    {
        Write("# 保留\nwelcome_danmaku:\n  enabled: true\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.False(settings.EntryAnimationEnabled.Value);
        Assert.Equal(17890, settings.WebServicePort.Value);
        Assert.Empty(settings.WelcomeAnimationVideos);
        Assert.Null(Settings.Validate("entry_animation.enabled", "false"));
        Assert.Null(Settings.Validate("web_service.port", "17890"));
        var text = File.ReadAllText(SettingsPath);
        Assert.StartsWith(Marked + "# 保留\nwelcome_danmaku:\n  enabled: true\n", text);
        Assert.Contains("entry_animation:\n", text);
        Assert.Contains("port: 17890", text);
        Assert.Contains("entry_animation_viewers:\n", text);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(text, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("0", "x.mp4")]
    [InlineData("+123", "x.mp4")]
    [InlineData("-1", "x.mp4")]
    [InlineData("x", "x.mp4")]
    [InlineData("9223372036854775808", "x.mp4")]
    [InlineData("1", "../x.mp4")]
    [InlineData("1", "'..\\x.mp4'")]
    [InlineData("1", "..")]
    [InlineData("1", "x.gif")]
    [InlineData("1", "'C:x.mp4'")]
    [InlineData("1", "[]")]
    [InlineData("1", "|\n    x.mp4")]
    public void Invalid_animation_mapping_reports_its_line_and_leaves_the_file_untouched(string uid, string value)
    {
        var yaml = $"# 视频\nentry_animation_viewers:\n  {uid}: {value}\n";
        Write(yaml);
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(3, error.LineNumber);
        Assert.Equal("entry_animation_viewers." + uid, error.SettingName);
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("abc")]
    public void Invalid_animation_port_reports_its_line(string port)
    {
        Write($"web_service:\n  port: {port}\n");
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(2, error.LineNumber);
        Assert.NotNull(Settings.Validate("web_service.port", port));
    }

    [Fact]
    public void Missing_animation_files_warn_without_invalidating_or_removing_the_mapping()
    {
        Write("gift_animation:\n  volume: 80\nentry_animation_viewers:\n  42: 找不到.mp4\n");
        var loaded = Settings.Load(harness.DataDirectory, harness.Logger);
        Assert.Null(loaded.Error);
        Assert.Equal("找不到.mp4", loaded.WelcomeAnimationVideos[42].Value);
        Assert.Empty(loaded.UnknownKeys);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning
            && entry.Message.Contains("42") && entry.Message.Contains("找不到.mp4"));
    }

    [Fact]
    public void Numeric_aliases_of_the_same_uid_are_rejected()
    {
        Write("entry_animation_viewers:\n  01: a.mp4\n  1: b.mp4\n");
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(3, error.LineNumber);
        Assert.Contains("重复", error.Message);
    }

    [Fact]
    public void Flow_mapping_is_readable_but_cannot_be_line_edited()
    {
        const string yaml = "entry_animation_viewers: {42: a.mp4}\n...\n";
        Write(yaml);
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.False(settings.CanEditEntryAnimationViewers);
        Assert.Equal("a.mp4", settings.WelcomeAnimationVideos[42].Value);
        Assert.Throws<SettingsException>(() => Settings.SaveAnimationViewers(harness.DataDirectory,
            new Dictionary<string, string>(), new Dictionary<long, string>(), settings));
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["entry_animation_viewers.43"] = "b.mp4" }));
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Deleting_a_uid_key_with_an_anchor_must_not_break_aliases_elsewhere()
    {
        const string yaml = "gift_animation:\n  volume: 80\nentry_animation_viewers:\n  &who 42: a.mp4\nother:\n  uid: *who\n...\n";
        Write(yaml);
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.False(settings.WelcomeAnimationVideos[42].CanEdit);
        Assert.Throws<SettingsException>(() => Settings.SaveAnimationViewers(harness.DataDirectory,
            new Dictionary<string, string>(), new Dictionary<long, string>(), settings));
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("00042")]
    [InlineData("\" 42\"")]
    [InlineData("'42 '")]
    public void Animation_mapping_add_replace_delete_preserves_other_lines_and_encoding(string uid)
    {
        var yaml = $"# 我的文件\r\ngift_animation:\r\n  volume: 80\r\nentry_animation_viewers:\r\n  # 观众\r\n  {uid}: 原片.mp4 # 保留\r\nlog:\r\n  level: Debug\r\n...\r\n";
        Directory.CreateDirectory(harness.DataDirectory);
        File.WriteAllText(SettingsPath, yaml, System.Text.Encoding.Unicode);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["entry_animation_viewers.42"] = "新片.webm" });
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["entry_animation_viewers.43"] = "# 进场.mp4" });
        var replaced = Marked.ReplaceLineEndings("\r\n") + yaml.Replace("原片.mp4", "新片.webm").Replace("log:", "  43: '# 进场.mp4'\r\nlog:");
        Assert.Equal(replaced, File.ReadAllText(SettingsPath));
        Assert.Equal("新片.webm", Settings.Load(harness.DataDirectory).WelcomeAnimationVideos[42].Value);
        Settings.SaveAnimationViewers(harness.DataDirectory, new Dictionary<string, string>(),
            new Dictionary<long, string> { [43] = "# 进场.mp4" }, Settings.Load(harness.DataDirectory));
        Settings.SaveAnimationViewers(harness.DataDirectory, new Dictionary<string, string>(),
            new Dictionary<long, string>(), Settings.Load(harness.DataDirectory));
        var deleted = Marked.ReplaceLineEndings("\r\n") + yaml.Replace($"  {uid}: 原片.mp4 # 保留\r\n", "");
        Assert.Equal(deleted, File.ReadAllText(SettingsPath));
        Assert.Empty(Settings.Load(harness.DataDirectory).WelcomeAnimationVideos);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["entry_animation_viewers.44"] = "最后.mp4" });
        Assert.Equal(deleted.Replace("log:", "  44: 最后.mp4\r\nlog:"), File.ReadAllText(SettingsPath));
        Assert.True(File.ReadAllBytes(SettingsPath).AsSpan().StartsWith(System.Text.Encoding.Unicode.GetPreamble()));
    }

    [Fact]
    public void Welcome_animation_form_save_updates_switch_port_and_mapping_together_or_not_at_all()
    {
        Write("entry_animation:\n  enabled: false # 开关\nweb_service:\n  port: 17890\ngift_animation:\n  volume: 80\nentry_animation_viewers:\n  42: old.mp4\n  43: shared.webm\n");
        var snapshot = Settings.Load(harness.DataDirectory);
        var before = File.ReadAllText(SettingsPath);
        var changes = new Dictionary<string, string> { ["entry_animation.enabled"] = "true", ["web_service.port"] = "17891" };
        Assert.Throws<SettingsException>(() => Settings.SaveAnimationViewers(harness.DataDirectory, changes,
            new Dictionary<long, string> { [44] = "../bad.mp4" }, snapshot));
        Assert.Equal(before, File.ReadAllText(SettingsPath));
        Settings.SaveAnimationViewers(harness.DataDirectory, changes,
            new Dictionary<long, string> { [43] = "shared.webm", [44] = "new.mp4" }, snapshot);
        var saved = Settings.Load(harness.DataDirectory);
        Assert.True(saved.EntryAnimationEnabled.Value);
        Assert.Equal(17891, saved.WebServicePort.Value);
        Assert.Equal(new long[] { 43, 44 }, saved.WelcomeAnimationVideos.Keys.Order());
        Assert.Equal("new.mp4", saved.WelcomeAnimationVideos[44].Value);
        Assert.Contains("enabled: true # 开关", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void An_existing_five_second_interval_is_preserved()
    {
        const string yaml = "auto_update:\nweb_service:\nentry_animation:\ngift_animation:\n  volume: 80\ndesktop_pet:\nentry_animation_viewers:\nwelcome_danmaku:\nlog:\nblind_box:\nsend:\n  interval_seconds: 5 # 保留原值\n";
        Write(yaml);
        Assert.Equal(5, Settings.Load(harness.DataDirectory).SendIntervalSeconds.Value);
        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Announcement_setting_defaults_on_and_saves_only_its_line_or_appends_to_existing_group()
    {
        Assert.True(Settings.Load(harness.DataDirectory).BlindBoxAnnounce.Value);
        Assert.Contains("announce: true", File.ReadAllText(SettingsPath));
        Write("auto_update:\nweb_service:\nentry_animation:\ngift_animation:\n  volume: 80\ndesktop_pet:\nentry_animation_viewers:\nwelcome_danmaku:\nlog:\nsend:\n# 保留\nblind_box:\n  enabled: true\n  daily_keyword: 今日盲盒 # 关键字\n");
        var before = File.ReadAllText(SettingsPath);
        Assert.True(Settings.Load(harness.DataDirectory).BlindBoxAnnounce.Value);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["blind_box.announce"] = "false" });
        Assert.Equal(Marked + before + "  announce: false\n", File.ReadAllText(SettingsPath));
        Assert.False(Settings.Load(harness.DataDirectory).BlindBoxAnnounce.Value);
        Write(before + "  announce: false # 开关\n");
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["blind_box.announce"] = "true" });
        Assert.Equal(Marked + before + "  announce: true # 开关\n", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Template_defaults_match_the_defaults_used_when_a_setting_is_missing()
    {
        // Each default is written twice, in Template and in its definition; this keeps the two from drifting apart.
        var fromTemplate = Settings.Load(harness.DataDirectory);
        Assert.Null(fromTemplate.Error);
        Assert.Empty(fromTemplate.UnknownKeys);
        Assert.Null(fromTemplate.UpgradedFromVersion);
        Assert.Contains("format_version: 5", File.ReadAllText(SettingsPath));
        // A definition without its line in Template would read its own default on both sides below.
        string? templateGroup = null;
        var templateNames = new List<string>();
        foreach (var line in File.ReadAllText(SettingsPath).ReplaceLineEndings("\n").Split('\n'))
            if (Regex.Match(line, @"^(\w+):$") is { Success: true } header) templateGroup = header.Groups[1].Value;
            else if (Regex.Match(line, @"^  (\w+):") is { Success: true } key) templateNames.Add(templateGroup + "." + key.Groups[1].Value);
        Assert.Equal(Settings.AllDefinitions.Where(definition => definition is not (Settings.ViewerGroupDefinition or Settings.LineDefinition)).Select(definition => definition.Name).Order(), templateNames.Order());
        // Keep every group present so Load cannot fill it from Template and hide a mismatched definition default.
        Write(string.Concat(Settings.AllDefinitions.Select(definition => definition.Group).Distinct().Select(group => group + ":\n")));
        var missing = Settings.Load(harness.DataDirectory);
        Assert.Null(missing.Error);
        // Paired with each name, so a failure says which setting drifted.
        Assert.Equal(Values(fromTemplate), Values(missing));

        static IEnumerable<(string, string)> Values(Settings settings) =>
            Settings.AllDefinitions.Where(definition => definition is not (Settings.ViewerGroupDefinition or Settings.LineDefinition))
                .Select(definition => (definition.Name, definition.ValueText(settings, definition.Name)));
    }

    [Fact]
    public void Blind_box_tally_and_send_queue_settings_have_defaults_and_save_missing_keys_without_rewriting_other_lines()
    {
        Settings.Load(harness.DataDirectory);
        var template = File.ReadAllText(SettingsPath);
        Assert.Contains("daily_keyword: 今日盲盒", template);
        Assert.Contains("monthly_keyword: 本月盲盒", template);
        Assert.Contains("yearly_keyword: 今年盲盒", template);
        Assert.Contains("interval_seconds: 1", template);
        // Group comments say when settings apply; each item describes its accepted values.
        var lines = template.ReplaceLineEndings("\n").Split('\n');
        Assert.Equal("# 盲盒统计，下次观看直播间时生效", lines[Array.FindIndex(lines, line => line == "blind_box:") - 1]);
        Assert.Equal("  # 今日查询关键字，非空文字", lines[Array.FindIndex(lines, line => line.Contains("daily_keyword: 今日盲盒")) - 1]);
        Assert.Equal("  # 本月查询关键字，非空文字；和今日关键字相同时只回复今日", lines[Array.FindIndex(lines, line => line.Contains("monthly_keyword: 本月盲盒")) - 1]);
        Assert.Equal("  # 今年查询关键字，非空文字；和今日或本月关键字相同时只回复今日或本月", lines[Array.FindIndex(lines, line => line.Contains("yearly_keyword: 今年盲盒")) - 1]);
        Assert.Contains("下次观看直播间时生效", lines[Array.FindIndex(lines, line => line == "send:") - 1]);
        Assert.Null(Settings.Validate("blind_box.daily_keyword", "查盲盒"));
        Assert.Null(Settings.Validate("blind_box.monthly_keyword", "查月盲盒"));
        Assert.Null(Settings.Validate("blind_box.yearly_keyword", "查年盲盒"));
        Assert.Null(Settings.Validate("send.interval_seconds", "7"));
        Write("# 保留\nblind_box:\n  enabled: true\n");
        Settings.Save(harness.DataDirectory, new Dictionary<string, string>
        {
            ["blind_box.daily_keyword"] = "查盲盒", ["blind_box.monthly_keyword"] = "查月盲盒", ["blind_box.yearly_keyword"] = "查年盲盒",
            ["send.interval_seconds"] = "7",
        });
        Assert.Equal(Marked + "# 保留\nblind_box:\n  enabled: true\n  daily_keyword: 查盲盒\n  monthly_keyword: 查月盲盒\n  yearly_keyword: 查年盲盒\nsend:\n  interval_seconds: 7\n", File.ReadAllText(SettingsPath));
        Assert.Empty(Settings.Load(harness.DataDirectory).UnknownKeys);
        Assert.Equal("查盲盒", Settings.Load(harness.DataDirectory).BlindBoxDailyKeyword.Value);
        Assert.Equal("查月盲盒", Settings.Load(harness.DataDirectory).BlindBoxMonthlyKeyword.Value);
        Assert.Equal("查年盲盒", Settings.Load(harness.DataDirectory).BlindBoxYearlyKeyword.Value);
        Assert.Equal(7, Settings.Load(harness.DataDirectory).SendIntervalSeconds.Value);
    }

    [Theory]
    [InlineData("blind_box", "daily_keyword", "''")]
    [InlineData("blind_box", "daily_keyword", "'   '")]
    [InlineData("blind_box", "daily_keyword", "")]
    [InlineData("blind_box", "daily_keyword", "[]")]
    [InlineData("blind_box", "daily_keyword", "\"两行\\n文字\"")]
    [InlineData("blind_box", "monthly_keyword", "''")]
    [InlineData("blind_box", "monthly_keyword", "'   '")]
    [InlineData("blind_box", "monthly_keyword", "")]
    [InlineData("blind_box", "monthly_keyword", "[]")]
    [InlineData("blind_box", "monthly_keyword", "\"两行\\n文字\"")]
    [InlineData("blind_box", "yearly_keyword", "''")]
    [InlineData("blind_box", "yearly_keyword", "'   '")]
    [InlineData("blind_box", "yearly_keyword", "")]
    [InlineData("blind_box", "yearly_keyword", "[]")]
    [InlineData("blind_box", "yearly_keyword", "\"两行\\n文字\"")]
    [InlineData("blind_box", "announce", "yes")]
    [InlineData("blind_box", "announce", "True")]
    [InlineData("blind_box", "announce", "0")]
    [InlineData("blind_box", "announce", "null")]
    [InlineData("blind_box", "announce", "[]")]
    [InlineData("blind_box", "announce", "")]
    [InlineData("send", "interval_seconds", "0")]
    [InlineData("send", "interval_seconds", "-1")]
    [InlineData("send", "interval_seconds", "1.5")]
    [InlineData("send", "interval_seconds", "abc")]
    [InlineData("send", "interval_seconds", "2147483648")]
    public async Task Invalid_blind_box_tally_and_send_queue_settings_refuse_watching_with_the_setting_location(string group, string key, string value)
    {
        Write($"{group}:\n  {key}: {value}\n");
        await using var updates = harness.Watch();
        var error = await Assert.ThrowsAsync<SettingsException>(() => updates.MoveNextAsync().AsTask());
        Assert.Equal(group + "." + key, error.SettingName);
        Assert.Equal(2, error.LineNumber);
        Assert.Equal(SettingsPath, error.FilePath);
        Assert.Empty(harness.Http.Requests);
    }

    [Theory]
    [InlineData("blind_box.daily_keyword", "")]
    [InlineData("blind_box.daily_keyword", " \t ")]
    [InlineData("blind_box.daily_keyword", "两行\n文字")]
    [InlineData("blind_box.monthly_keyword", "")]
    [InlineData("blind_box.monthly_keyword", " \t ")]
    [InlineData("blind_box.monthly_keyword", "两行\n文字")]
    [InlineData("blind_box.yearly_keyword", "")]
    [InlineData("blind_box.yearly_keyword", " \t ")]
    [InlineData("blind_box.yearly_keyword", "两行\n文字")]
    [InlineData("blind_box.announce", "False")]
    [InlineData("send.interval_seconds", "0")]
    [InlineData("send.interval_seconds", "1.5")]
    public void Blind_box_tally_and_send_queue_settings_validate_and_reject_saving_invalid_input(string name, string value)
    {
        Settings.Load(harness.DataDirectory);
        var before = File.ReadAllBytes(SettingsPath);
        Assert.NotNull(Settings.Validate(name, value));
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { [name] = value }));
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Missing_gift_animation_thanks_and_blessing_keep_the_design_wording_and_an_emoji_counts_as_one_character()
    {
        Write("gift_animation:\n  volume: 80\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Equal(("谢谢你的礼物", "谢谢你们的礼物", "愿世间所有的美好，都向你奔赴"),
            (settings.GiftAnimationThanksSingle.Value, settings.GiftAnimationThanksJoint.Value, settings.GiftAnimationBlessing.Value));
        // 11 字 and a family of four, one emoji of seven chars.
        const string twelve = "谢谢大家送来的满满心意👨‍👩‍👧‍👦";
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["gift_animation.thanks_single"] = twelve });
        Assert.Equal(twelve, Settings.Load(harness.DataDirectory).GiftAnimationThanksSingle.Value);
        Assert.Equal("最多 12 个字", Settings.Validate("gift_animation.thanks_joint", twelve + "了"));
        Assert.Null(Settings.Validate("gift_animation.blessing_60", new string('愿', 20)));
        Assert.Equal("最多 20 个字", Settings.Validate("gift_animation.blessing_60", new string('愿', 21)));
    }

    [Fact]
    public void Missing_blind_box_tally_and_send_queue_settings_use_defaults_and_keywords_round_trip_as_Yaml_text()
    {
        Write("log:\n  level: Debug\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Equal("今日盲盒", settings.BlindBoxDailyKeyword.Value);
        Assert.Equal("本月盲盒", settings.BlindBoxMonthlyKeyword.Value);
        Assert.Equal("今年盲盒", settings.BlindBoxYearlyKeyword.Value);
        Assert.Equal(1, settings.SendIntervalSeconds.Value);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string>
        {
            ["blind_box.daily_keyword"] = "#盲盒: 查询", ["blind_box.monthly_keyword"] = "#本月: 查询"
        });
        Assert.Equal("#盲盒: 查询", Settings.Load(harness.DataDirectory).BlindBoxDailyKeyword.Value);
        Assert.Equal("#本月: 查询", Settings.Load(harness.DataDirectory).BlindBoxMonthlyKeyword.Value);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
    }

    [Fact]
    public void Blind_box_template_and_boolean_save_use_single_line_values()
    {
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        var template = File.ReadAllText(SettingsPath);
        Assert.Contains("下次观看直播间时生效", template);
        Assert.Contains("blind_box:\n  # true 或 false，false 时既不记录，也不回复和播报\n  enabled: true", template.ReplaceLineEndings("\n"));
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["blind_box.enabled"] = "false" });
        Assert.Equal(BlindBoxOff(template), File.ReadAllText(SettingsPath));
        Assert.Empty(Settings.Load(harness.DataDirectory).UnknownKeys);
        Assert.False(Settings.Load(harness.DataDirectory).BlindBoxEnabled.Value);
    }

    // blind_box.enabled is the template's first switch that is on; auto_update.enabled further down is on too.
    private static string BlindBoxOff(string text) => new Regex("enabled: true").Replace(text, "enabled: false", 1);

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("|-\n    false", false)]
    public void Blind_box_boolean_loads_and_marks_multiline_as_read_only(string scalar, bool expected)
    {
        Write($"blind_box:\n  enabled: {scalar}\n");
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(expected, settings.BlindBoxEnabled.Value);
        Assert.Equal(!scalar.Contains('\n'), settings.BlindBoxEnabled.CanEdit);
    }

    [Theory]
    [InlineData("True")]
    [InlineData("FALSE")]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("on")]
    [InlineData("off")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("[]")]
    public void Blind_box_boolean_rejects_everything_except_true_and_false(string scalar)
    {
        Write($"blind_box:\n  enabled: {scalar}\n");
        var before = File.ReadAllText(SettingsPath);
        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal("blind_box.enabled", error.SettingName);
        Assert.Equal(2, error.LineNumber);
        Assert.NotNull(Settings.Validate("blind_box.enabled", scalar));
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["blind_box.enabled"] = scalar }));
        Assert.Equal(before, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("utf-8", "\n", 1)]
    [InlineData("utf-8", "\n", 2)]
    [InlineData("utf-16", "\r\n", 1)]
    [InlineData("utf-16", "\r\n", 2)]
    [InlineData("utf-16BE", "\r\n", 0)]
    public void Load_appends_commented_missing_groups_without_changing_existing_bytes(string encodingName, string newline, int finalNewlines)
    {
        Directory.CreateDirectory(harness.DataDirectory);
        var encoding = System.Text.Encoding.GetEncoding(encodingName);
        var yaml = "# 保留 🌙\nlog:\n  level: Debug # 级别".ReplaceLineEndings(newline) + string.Concat(Enumerable.Repeat(newline, finalNewlines));
        File.WriteAllText(SettingsPath, yaml, encoding);
        var before = File.ReadAllBytes(SettingsPath);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.True(settings.BlindBoxEnabled.Value);
        Assert.Equal(LogLevel.Debug, settings.LogLevel.Value);
        var after = File.ReadAllBytes(SettingsPath);
        // (below the format the appended groups are of, which the file did not say)
        before = [.. encoding.GetPreamble(), .. encoding.GetBytes(Marked.ReplaceLineEndings(newline)), .. before[encoding.GetPreamble().Length..]];
        Assert.Equal(before, after[..before.Length]);
        var appended = encoding.GetString(after[before.Length..]).ReplaceLineEndings("\n");
        // Exactly one blank line, as between the template's groups, counting one the file already ends with.
        Assert.StartsWith(new string('\n', Math.Max(0, 2 - finalNewlines)) + "# ", appended);
        Assert.Contains("# 盲盒统计，下次观看直播间时生效\nblind_box:\n  # true 或 false，false 时既不记录，也不回复和播报\n  enabled: true\n  # 今日查询关键字，非空文字\n  daily_keyword: 今日盲盒\n", appended);
        Assert.Contains("# 发送队列，下次观看直播间时生效\nsend:\n  # 两次发送之间的秒数，必须为正整数\n  interval_seconds: 1\n", appended);
        Assert.DoesNotContain("retention_days", appended);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(after, File.ReadAllBytes(SettingsPath));

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["blind_box.enabled"] = "false" });
        Assert.Equal(encoding.GetPreamble().Concat(encoding.GetBytes(
            BlindBoxOff(encoding.GetString(after[encoding.GetPreamble().Length..])))),
            File.ReadAllBytes(SettingsPath));
    }

    [Theory]
    [InlineData("", Marked)]
    [InlineData("# 只有注释\n", Marked + "# 只有注释\n")]
    [InlineData("  log:\n    level: Debug\n", "  " + MarkedComment + "\n  format_version: 5\n\n  log:\n    level: Debug\n")]
    [InlineData("!!map\n  log:\n    level: Debug\n", "!!map\n  " + MarkedComment + "\n  format_version: 5\n\n  log:\n    level: Debug\n")]
    [InlineData("?\n  log\n: {level: Debug}\n", Marked + "?\n  log\n: {level: Debug}\n")]
    [InlineData("log:\u2028  level: Debug\u2028", MarkedComment + "\u2028format_version: 5\u2028\u2028log:\u2028  level: Debug\u2028")]
    public void Load_appends_groups_to_empty_or_indented_documents(string yaml, string marked)
    {
        Write(yaml);
        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        var after = File.ReadAllText(SettingsPath);
        Assert.StartsWith(marked, after);
        Assert.Contains("blind_box:", after);
        Assert.Contains("send:", after);
        Assert.True(settings.BlindBoxEnabled.CanEdit);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["blind_box.enabled"] = "false" });
        Assert.Equal(BlindBoxOff(after), File.ReadAllText(SettingsPath));
    }

    [Fact, System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void Settings_still_load_when_missing_groups_cannot_be_appended()
    {
        if (OperatingSystem.IsWindows()) Assert.Skip("Unix file modes only.");
        Write("log:\n  level: Debug\n");
        var before = File.ReadAllBytes(SettingsPath);
        var directoryMode = File.GetUnixFileMode(harness.DataDirectory);
        // A read-only data directory: the appended groups are a convenience, so watching and file logging carry on.
        File.SetUnixFileMode(harness.DataDirectory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var settings = Settings.Load(harness.DataDirectory, harness.Logger);
            Assert.Null(settings.Error);
            Assert.Equal(LogLevel.Debug, settings.LogLevel.Value);
            Assert.True(settings.BlindBoxEnabled.Value);
        }
        finally { File.SetUnixFileMode(harness.DataDirectory, directoryMode); }
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("未能补写"));
    }

    [Theory]
    [InlineData("{log: {level: Debug}}\n")]
    [InlineData("log:\n  level: Debug\n...\n# 末尾\n")]
    public void Load_leaves_documents_that_cannot_accept_appended_groups_untouched(string yaml)
    {
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);
        Assert.Null(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Save_changes_only_the_requested_scalar_bytes()
    {
        const string yaml = "# 我的注释 🌙\r\nlog:\r\n  retention_days: '7'  # 一周\r\n  level: Debug\r\n\r\nfuture: {option: true}\r\n";
        Write(yaml);
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.retention_days"] = "14" });

        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(Marked.ReplaceLineEndings("\r\n")
            + "# 我的注释 🌙\r\nlog:\r\n  retention_days: 14  # 一周\r\n  level: Debug\r\n\r\nfuture: {option: true}\r\n"), File.ReadAllBytes(SettingsPath));
        Assert.Equal(14, Settings.Load(harness.DataDirectory).LogRetentionDays.Value);
        Assert.Equal([SettingsPath], Directory.GetFiles(harness.DataDirectory));
    }

    [Theory]
    [InlineData("log:\n  level: Debug\n\nfuture: true\n", Marked + "log:\n  level: Debug\n  retention_days: 14\n\nfuture: true\n")]
    [InlineData("log:\n  level: Debug # 级别\n\n# 其他分组\nfuture: true\n",
        Marked + "log:\n  level: Debug # 级别\n  retention_days: 14\n\n# 其他分组\nfuture: true\n")]
    [InlineData("log:\n  level: Debug\n# 末尾\n", Marked + "log:\n  level: Debug\n  retention_days: 14\n# 末尾\n")]
    [InlineData("future: true\n...\n...\n", Marked + "future: true\nlog:\n  retention_days: 14\n...\n...\n")]
    [InlineData("log:\n    level: Debug", Marked + "log:\n    level: Debug\n    retention_days: 14\n")]
    [InlineData("log: # 日志\n  # 我的注释\nfuture: true\n", Marked + "log: # 日志\n  # 我的注释\n  retention_days: 14\nfuture: true\n")]
    [InlineData("# 开头\nfuture: true", Marked + "# 开头\nfuture: true\nlog:\n  retention_days: 14\n")]
    [InlineData("", Marked + "log:\n  retention_days: 14\n")]
    [InlineData("log:\r\n  level: Debug\r\n", MarkedComment + "\r\nformat_version: 5\r\n\r\nlog:\r\n  level: Debug\r\n  retention_days: 14\r\n")]
    [InlineData("---\nfuture: true\n...\n# 末尾\n", "---\n" + Marked + "future: true\nlog:\n  retention_days: 14\n...\n# 末尾\n")]
    [InlineData("  log:\n  future: true\n", "  " + MarkedComment + "\n  format_version: 5\n\n  log:\n    retention_days: 14\n  future: true\n")]
    [InlineData("  future: true\n", "  " + MarkedComment + "\n  format_version: 5\n\n  future: true\n  log:\n    retention_days: 14\n")]
    [InlineData("log: !!map\n  level: Debug\n", Marked + "log: !!map\n  level: Debug\n  retention_days: 14\n")]
    [InlineData("!!map\n  future: true\n", "!!map\n  " + MarkedComment + "\n  format_version: 5\n\n  future: true\n  log:\n    retention_days: 14\n")]
    [InlineData("log:\n  ? future\n  : true\n", Marked + "log:\n  ? future\n  : true\n  retention_days: 14\n")]
    [InlineData("? future\n: true\n", Marked + "? future\n: true\nlog:\n  retention_days: 14\n")]
    [InlineData("log:\n  ?\n    future\n  : true\n", Marked + "log:\n  ?\n    future\n  : true\n  retention_days: 14\n")]
    [InlineData("?\n  future\n: true\n", Marked + "?\n  future\n: true\nlog:\n  retention_days: 14\n")]
    [InlineData("log:\n  level: Debug\n?\n  future\n: true\n", Marked + "log:\n  level: Debug\n  retention_days: 14\n?\n  future\n: true\n")]
    // (before the next group, whose key is empty: no name tells where it is written)
    [InlineData("log:\n  level: >-\n    Debug\n?\n: true\n", Marked + "log:\n  level: >-\n    Debug\n  retention_days: 14\n?\n: true\n")]
    [InlineData("log:\u0085  level: Debug\u0085future: true\u0085", MarkedComment + "\u0085format_version: 5\u0085\u0085log:\u0085  level: Debug\u0085  retention_days: 14\u0085future: true\u0085")]
    [InlineData("log:\u2028  level: Debug\u2028future: true\u2028", MarkedComment + "\u2028format_version: 5\u2028\u2028log:\u2028  level: Debug\u2028  retention_days: 14\u2028future: true\u2028")]
    [InlineData("log:\u2029  level: Debug\u2029future: true\u2029", MarkedComment + "\u2029format_version: 5\u2029\u2029log:\u2029  level: Debug\u2029  retention_days: 14\u2029future: true\u2029")]
    public void Save_inserts_missing_settings_at_group_end_or_missing_groups_at_document_end(string yaml, string expected)
    {
        Write(yaml);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.retention_days"] = "14" });

        Assert.Equal(expected, File.ReadAllText(SettingsPath));
        var loaded = Settings.Load(harness.DataDirectory);
        Assert.Null(loaded.Error);
        Assert.Equal(14, loaded.LogRetentionDays.Value);
    }

    [Theory]
    [InlineData("log:\n  retention_days: 7\n", "log.retention_days", "0")]
    [InlineData("log:\n  retention_days: 7\n", "log.retention_days", "1.5")]
    [InlineData("log:\n  retention_days: 7\n", "log.retention_days", "2147483648")]
    [InlineData("log:\n  level: Debug\n", "log.level", "None")]
    [InlineData("log:\n  level: Debug\n", "log.level", "Debug\nfuture: yes")]
    [InlineData("log:\n  level: @bad\n", "log.level", "Warning")]
    [InlineData("log:\n  retention_days: 0\n", "log.level", "Warning")]
    [InlineData("log:\n  level: |-\n    Debug\n", "log.level", "Warning")]
    [InlineData("log: {level: Debug}\n", "log.level", "Warning")]
    [InlineData("log:\n  level: &level Debug\n", "log.level", "Warning")]
    [InlineData("log:\n  level: Debug\n", "future.option", "yes")]
    public void Save_rejects_invalid_input_invalid_files_and_read_only_settings_without_writing(string yaml, string name, string value)
    {
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);

        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { [name] = value }));

        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        Assert.Equal([SettingsPath], Directory.GetFiles(harness.DataDirectory));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void Save_preserves_encoding_bom_and_untouched_values(string encodingName)
    {
        Directory.CreateDirectory(harness.DataDirectory);
        var encoding = System.Text.Encoding.GetEncoding(encodingName);
        File.WriteAllText(SettingsPath, "# 🌙\r\nlog:\r\n  level: 'Debug' # 注释\r\n  retention_days: 7\r\n", encoding);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.retention_days"] = "14" });

        Assert.Equal(encoding.GetPreamble().Concat(encoding.GetBytes(Marked.ReplaceLineEndings("\r\n")
            + "# 🌙\r\nlog:\r\n  level: 'Debug' # 注释\r\n  retention_days: 14\r\n")), File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Save_can_insert_both_missing_settings_and_leave_a_multiline_sibling_unchanged()
    {
        Write("# 设置\n");
        Settings.Save(harness.DataDirectory, new Dictionary<string, string>
        {
            ["log.retention_days"] = "7", ["log.level"] = "Warning"
        });
        Assert.Equal(Marked + "# 设置\nlog:\n  retention_days: 7\n  level: Warning\n", File.ReadAllText(SettingsPath));

        Write("log:\n  retention_days: |-\n    7\n  level: Debug\n");
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.level"] = "Warning" });
        Assert.Equal(Marked + "log:\n  retention_days: |-\n    7\n  level: Warning\n", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Save_finds_a_tagged_key_by_name_instead_of_adding_a_second_line()
    {
        Write("log:\n  !!str retention_days: 7\n");
        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.retention_days"] = "14" });
        Assert.Equal(Marked + "log:\n  !!str retention_days: 14\n", File.ReadAllText(SettingsPath));
    }

    private const string Anchors = "format_version: 5\nwelcome_danmaku:\n  texts: [&g gift_animation, &w web_service, &e enabled]\nentry_animation:\n  volume: 35\n";

    // A key written as an alias has its node where its anchor is, in another group (#436): what is saved into a group keyed by
    // one is still written where the group stands, whichever key the place is told by.
    [Theory]
    // (a value it has, replaced where it stands)
    [InlineData("*g :\n  volume: 35\n", "gift_animation.volume", "17", "*g :\n  volume: 17\n")]
    // (a setting it lacks, after its last one-line setting)
    [InlineData("*g :\n  volume: 35\n", "gift_animation.fps", "60", "*g :\n  volume: 35\n  fps: 60\n")]
    // (that last setting keyed by an alias too)
    [InlineData("*g :\n  volume: 35\n  *e : true\n", "gift_animation.fps", "60", "*g :\n  volume: 35\n  *e : true\n  fps: 60\n")]
    // (its last setting over several lines, or no setting at all: before the next group)
    [InlineData("*g :\n  enabled: >-\n    true\nlog:\n  level: Debug\n", "gift_animation.fps", "60", "*g :\n  enabled: >-\n    true\n  fps: 60\nlog:\n  level: Debug\n")]
    [InlineData("*g :\nlog:\n  level: Debug\n", "gift_animation.fps", "60", "*g :\n  fps: 60\nlog:\n  level: Debug\n")]
    // (the next group keyed by an alias as well)
    [InlineData("*g :\n  enabled: >-\n    true\n*w :\n  port: 17890\n", "gift_animation.fps", "60", "*g :\n  enabled: >-\n    true\n  fps: 60\n*w :\n  port: 17890\n")]
    public void Save_writes_into_a_group_keyed_by_an_alias_where_the_group_stands(string groups, string name, string value, string saved)
    {
        Write(Anchors + groups);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { [name] = value });

        Assert.Equal(Anchors + saved, File.ReadAllText(SettingsPath));
        var loaded = Settings.Load(harness.DataDirectory);
        Assert.Equal((null, int.Parse(value)), (loaded.Error, name.EndsWith("fps") ? loaded.GiftAnimationFps.Value : loaded.GiftAnimationVolume.Value));
    }

    // (a group keyed by an alias that no line edit can reach: the refusal points at the alias, not at its anchor in another group)
    [Fact]
    public void Save_refuses_a_group_keyed_by_an_alias_it_cannot_edit_at_the_line_of_the_alias()
    {
        Write(Anchors + "*g : &own\n  volume: 35\n");

        var error = Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["gift_animation.fps"] = "60" }));

        Assert.Equal(("gift_animation.fps", 6L), (error.SettingName, error.LineNumber));
        Assert.Equal(Anchors + "*g : &own\n  volume: 35\n", File.ReadAllText(SettingsPath));
    }

    // The upgrade to format 5 writes the 送礼动画's volume under the alias its group is keyed by, and so does the save that follows
    // it (#436): the frame rate saved is the one read again, and the group its anchor stands in gets nothing.
    [Fact]
    public void A_setting_saved_after_the_upgrade_into_a_group_keyed_by_an_alias_is_read_again()
    {
        const string head = "welcome_danmaku:\n  texts: [&g gift_animation]\nentry_animation:\n  volume: 35\n*g :\n";
        Write("format_version: 4\n" + head + "  enabled: >-\n    true\n");

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["gift_animation.fps"] = "60" }, Settings.Load(harness.DataDirectory));
        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 60, 35, true), (settings.Error, settings.GiftAnimationFps.Value, settings.GiftAnimationVolume.Value, settings.GiftAnimationEnabled.Value));
        Assert.Empty(settings.UnknownKeys);
        Assert.StartsWith("format_version: 5\n" + head + "  volume: 35\n  enabled: >-\n    true\n", File.ReadAllText(SettingsPath));
    }

    // The same with the group's first setting keyed by an alias too (#436): the group's indentation is told where that alias is
    // written, not where its anchor stands, in another group.
    [Fact]
    public void A_setting_saved_after_the_upgrade_into_a_group_whose_first_setting_is_keyed_by_an_alias_is_read_again()
    {
        const string head = "welcome_danmaku:\n  texts: [&g gift_animation, &v volume]\nentry_animation:\n  volume: 35\n*g :\n";
        const string upgraded = "format_version: 5\n" + head + "  *v : 35\n  enabled: true\n";
        Write("format_version: 4\n" + head + "  *v : 97\n  enabled: true\n");
        var snapshot = Settings.Load(harness.DataDirectory);
        // (and the groups the file lacked, appended as it was read)
        var read = File.ReadAllText(SettingsPath);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["gift_animation.fps"] = "60" }, snapshot);
        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal((null, 60, 35), (settings.Error, settings.GiftAnimationFps.Value, settings.GiftAnimationVolume.Value));
        Assert.StartsWith(upgraded, read);
        Assert.Equal(upgraded + "  fps: 60\n" + read[upgraded.Length..], File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("log:\n  !!str level: Debug\n  level: Warning\n", "log.level")]
    [InlineData("log:\n  level: Warning\n  !!str level: Debug\n", "log.level")]
    [InlineData("log:\n  !!str retention_days: 7\n  retention_days: 14\n", "log.retention_days")]
    public void Duplicate_setting_names_are_rejected_even_when_the_yaml_tags_differ(string yaml, string name)
    {
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);

        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal(name, error.SettingName);
        Assert.Equal(3, error.LineNumber);
        Assert.Contains("重复", error.Message);
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.level"] = "Error" }));
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Theory]
    [InlineData("!!str log:\n  level: Debug\nlog:\n  retention_days: 7\n")]
    [InlineData("log:\n  level: Debug\n!!str log:\n  retention_days: 7\n")]
    [InlineData("log: # 默认值\n# 注释\n!!str log:\n  level: Debug\n")]
    public void Duplicate_known_groups_are_rejected_even_with_different_or_missing_settings(string yaml)
    {
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);

        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);
        Assert.Equal("log", error.SettingName);
        Assert.Equal(3, error.LineNumber);
        Assert.Contains("重复", error.Message);
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.level"] = "Error" }));
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Non_utf8_file_still_loads_but_is_read_only_and_save_does_not_change_its_bytes()
    {
        Write("log:\n  level: Debug\n# ");
        var bytes = File.ReadAllBytes(SettingsPath).Concat(new byte[] { 0xff }).ToArray();
        File.WriteAllBytes(SettingsPath, bytes);

        var settings = Settings.Load(harness.DataDirectory);
        Assert.Null(settings.Error);
        Assert.Equal(LogLevel.Debug, settings.LogLevel.Value);
        Assert.False(settings.LogLevel.CanEdit);
        Assert.False(settings.LogRetentionDays.CanEdit);
        Assert.Equal(bytes, File.ReadAllBytes(SettingsPath));
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.level"] = "Warning" }));
        Assert.Equal(bytes, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Missing_file_creates_commented_template_with_active_defaults()
    {
        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal(30, settings.LogRetentionDays.Value);
        Assert.Equal(LogLevel.Information, settings.LogLevel.Value);
        Assert.True(settings.LogRetentionDays.CanEdit);
        Assert.True(settings.LogLevel.CanEdit);
        Assert.Empty(settings.UnknownKeys);
        var template = File.ReadAllText(SettingsPath);
        Assert.Contains("# 日志", template);
        Assert.Contains("\n  retention_days: 30", template);
        Assert.Contains("\n  level: Information", template);
        Assert.Equal(settings.LogRetentionDays, Settings.Load(harness.DataDirectory).LogRetentionDays);
        Assert.Equal(template, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("Trace", LogLevel.Trace)]
    [InlineData("Debug", LogLevel.Debug)]
    [InlineData("Information", LogLevel.Information)]
    [InlineData("Warning", LogLevel.Warning)]
    [InlineData("Error", LogLevel.Error)]
    [InlineData("Critical", LogLevel.Critical)]
    public void Reads_known_values_without_rewriting_the_file(string level, LogLevel expected)
    {
        var yaml = $"auto_update:\nweb_service:\nentry_animation:\ngift_animation:\n  volume: 80\ndesktop_pet:\nentry_animation_viewers:\n# 我的注释\nlog:\n  retention_days: 7 # 一周\n  level: {level}\nblind_box:\nsend:\nwelcome_danmaku:\n";
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Null(settings.Error);
        Assert.Equal(7, settings.LogRetentionDays.Value);
        Assert.Equal(expected, settings.LogLevel.Value);
        Assert.True(settings.LogRetentionDays.CanEdit);
        Assert.True(settings.LogLevel.CanEdit);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Theory]
    [InlineData("log:\n  retention_days: 0", "log.retention_days", 2)]
    [InlineData("log:\n  retention_days: -1", "log.retention_days", 2)]
    [InlineData("log:\n  retention_days: 1.5", "log.retention_days", 2)]
    [InlineData("log:\n  level: Verbose", "log.level", 2)]
    [InlineData("log:\n  level: None", "log.level", 2)]
    [InlineData("log:\n  level: 2", "log.level", 2)]
    [InlineData("log:\n  level:", "log.level", 2)]
    [InlineData("log: false", "log", 1)]
    // (of the current format: the upgrade to it writes the entry animation's volume over one a file from before has)
    [InlineData("format_version: 5\ngift_animation:\n  volume: 101", "gift_animation.volume", 3)]
    [InlineData("gift_animation:\n  volume: 80\n  fps: 45", "gift_animation.fps", 3)]
    [InlineData("gift_animation:\n  volume: 80\n  fps: 30 FPS", "gift_animation.fps", 3)]
    [InlineData("gift_animation:\n  volume: 80\n  thanks_single: \"\"", "gift_animation.thanks_single", 3)]
    [InlineData("gift_animation:\n  volume: 80\n  thanks_joint: 谢谢你们送来的这么多好礼物", "gift_animation.thanks_joint", 3)]
    [InlineData("gift_animation:\n  volume: 80\n  blessing_60: 愿世间所有的美好，都向你奔赴，岁岁平安喜乐", "gift_animation.blessing_60", 3)]
    public void Invalid_values_report_file_line_and_setting(string yaml, string name, long line)
    {
        Write(yaml);
        var before = File.ReadAllBytes(SettingsPath);

        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);

        Assert.Equal(SettingsPath, error.FilePath);
        Assert.Equal(line, error.LineNumber);
        Assert.Equal(name, error.SettingName);
        Assert.Contains(SettingsPath, error.Message);
        Assert.Contains($"第 {line} 行", error.Message);
        Assert.Contains(name, error.Message);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Malformed_yaml_reports_the_parser_line()
    {
        Write("log:\n  level: @bad\n");
        var before = File.ReadAllBytes(SettingsPath);

        var error = Assert.IsType<SettingsException>(Settings.Load(harness.DataDirectory).Error);

        Assert.Equal(SettingsPath, error.FilePath);
        Assert.Equal(2, error.LineNumber);
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public void Unknown_keys_are_listed_and_warned_without_discarding_valid_settings()
    {
        Write("log:\n  retention_days: 7\n  leve: Debug\nfuture:\n  option: true\n");

        var settings = Settings.Load(harness.DataDirectory, harness.Logger);

        Assert.Null(settings.Error);
        Assert.Equal(7, settings.LogRetentionDays.Value);
        Assert.Equal(LogLevel.Information, settings.LogLevel.Value);
        Assert.Equal(["log.leve", "future.option"], settings.UnknownKeys);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("log.leve", warning.Message);
        Assert.Contains("future.option", warning.Message);
    }

    [Fact]
    public void Old_blind_box_keyword_is_warned_as_unknown_and_new_keywords_keep_their_defaults()
    {
        Write("blind_box:\n  keyword: 旧查询\n");
        var settings = Settings.Load(harness.DataDirectory, harness.Logger);
        Assert.Null(settings.Error);
        Assert.Equal("今日盲盒", settings.BlindBoxDailyKeyword.Value);
        Assert.Equal("本月盲盒", settings.BlindBoxMonthlyKeyword.Value);
        Assert.Equal(["blind_box.keyword"], settings.UnknownKeys);
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("blind_box.keyword"));
    }

    [Theory]
    [InlineData("future: true\nlog: false")]
    [InlineData("log: false\nfuture: true")]
    public void Invalid_log_group_preserves_unknown_key_diagnostics(string yaml)
    {
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory, harness.Logger);

        Assert.Equal("log", Assert.IsType<SettingsException>(settings.Error).SettingName);
        Assert.Equal(["future"], settings.UnknownKeys);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("future", warning.Message);
    }

    [Theory]
    [InlineData("", 30, true, false)]
    [InlineData("log:\n  level: Debug", 30, true, false)]
    [InlineData("log:\n  # retention_days: 7\n  # level: Debug\n", 30, true, false)]
    [InlineData("log:\n  retention_days: |-\n    7", 7, false, false)]
    [InlineData("log:\n  retention_days: >-\n    7", 7, false, false)]
    [InlineData("log:\n  retention_days:\n    7", 7, false, false)]
    [InlineData("log:\n  retention_days: {days: 7}", 30, false, true)]
    [InlineData("log:\n  retention_days:\n    days: 7", 30, false, true)]
    [InlineData("log: {retention_days: 7, level: Debug}", 7, false, false)]
    [InlineData("log: {}", 30, false, false)]
    [InlineData("{future: true}", 30, false, false)]
    [InlineData("log:\n  retention_days: &days 7", 7, false, false)]
    [InlineData("log: &logging\n  retention_days: 7", 7, false, false)]
    [InlineData("log: &logging\n", 30, false, false)]
    public void Missing_settings_keep_defaults_and_non_line_editable_values_are_marked(
        string yaml, int days, bool canEdit, bool hasError)
    {
        Write(yaml);

        var settings = Settings.Load(harness.DataDirectory);

        Assert.Equal(days, settings.LogRetentionDays.Value);
        Assert.Equal(canEdit, settings.LogRetentionDays.CanEdit);
        Assert.Equal(hasError, settings.Error is not null);
    }

    [Fact]
    public async Task Concurrent_first_loads_all_read_a_complete_template()
    {
        var loaded = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(
            () => Settings.Load(harness.DataDirectory), harness.Stop.Token)));

        Assert.All(loaded, settings =>
        {
            Assert.Null(settings.Error);
            Assert.Equal(30, settings.LogRetentionDays.Value);
            Assert.Equal(LogLevel.Information, settings.LogLevel.Value);
        });
        Assert.Equal([SettingsPath], Directory.GetFiles(harness.DataDirectory));
    }

    [Fact]
    public async Task Watch_rejects_invalid_settings_before_network_or_retry_and_rereads_on_the_next_connection()
    {
        Write("log:\n  retention_days: 0\n");
        await using (var updates = harness.Client.WatchAsync(6, harness.Stop.Token).GetAsyncEnumerator(harness.Stop.Token))
        {
            var error = await Assert.ThrowsAsync<SettingsException>(async () => await updates.MoveNextAsync());
            Assert.Equal(SettingsPath, error.FilePath);
            Assert.Equal(2, error.LineNumber);
            Assert.Empty(harness.Http.Requests);
        }

        Write("log:\n  retention_days: 7\n  extra: true\n");
        await using var next = harness.Client.WatchAsync(6, harness.Stop.Token).GetAsyncEnumerator(harness.Stop.Token);
        Assert.True(await next.MoveNextAsync());
        Assert.IsType<WatchQrCode>(next.Current);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("log.extra"));
    }

    [Fact]
    public async Task Reconnect_does_not_reread_settings_but_a_new_room_connection_does()
    {
        var attempts = 0;
        using var client = harness.ClientSharingData((uri, token) => ++attempts == 1
            ? throw new System.Net.WebSockets.WebSocketException("disconnect") : harness.Server.ConnectAsync(uri, token));
        await harness.LoginAsync();
        await using (var updates = client.WatchAsync(6, harness.Stop.Token).GetAsyncEnumerator(harness.Stop.Token))
        {
            Assert.True(await updates.MoveNextAsync());
            Assert.IsType<Connecting>(updates.Current);
            Write("log:\n  level: bad\n");
            Assert.True(await updates.MoveNextAsync());
            Assert.IsType<Reconnecting>(updates.Current);
            await harness.AdvanceRetryAsync(updates, 1);
            Assert.IsType<Connected>(updates.Current);
        }
        await using var next = client.WatchAsync(6, harness.Stop.Token).GetAsyncEnumerator(harness.Stop.Token);
        await Assert.ThrowsAsync<SettingsException>(async () => await next.MoveNextAsync());
    }

    [Theory]
    [InlineData("log:\n  retention_days: '7'\n  level: Debug\n", "7", "Debug")]
    [InlineData("log:\n  retention_days: 007 # 一周\n", " 7 ", "Information")]
    [InlineData("log:\n  level: \"Debug\"\n", "30", "Debug")]
    public void Save_leaves_values_equal_to_the_current_ones_untouched(string yaml, string days, string level)
    {
        Write(yaml);

        Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.retention_days"] = days, ["log.level"] = level });

        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Save_keeps_an_external_edit_to_a_value_unchanged_since_the_snapshot()
    {
        Write("log:\n  level: Information\n");
        var snapshot = Settings.Load(harness.DataDirectory);
        Write("# 外部修改\nlog:\n  level: Warning\n");

        Settings.Save(harness.DataDirectory,
            new Dictionary<string, string> { ["log.retention_days"] = "7", ["log.level"] = "Information" }, snapshot);

        Assert.Equal(Marked + "# 外部修改\nlog:\n  level: Warning\n  retention_days: 7\n", File.ReadAllText(SettingsPath));
    }

    // Isolated definitions exercise text and list editing independently of the shipped settings' validation.
    private static readonly Settings.Definition<string> Greeting = Settings.Definition.Text("welcome_danmaku.greeting", "");

    [Theory]
    [InlineData("{观众} 欢迎", "'{观众} 欢迎'")]
    [InlineData("欢迎 # 新朋友", "'欢迎 # 新朋友'")]
    [InlineData(" 前后空格 ", "' 前后空格 '")]
    [InlineData("it's", "it's")]
    [InlineData("", "''")]
    [InlineData("你好", "你好")]
    public void Text_settings_are_quoted_only_when_yaml_needs_it_and_read_back_as_typed(string text, string written)
    {
        Write("# 欢迎\nwelcome_danmaku:\n  greeting: 旧的  # 行尾\nlog:\n  level: Debug\n");

        Settings.Save(harness.DataDirectory, [Greeting], new Dictionary<string, string> { ["welcome_danmaku.greeting"] = text });

        Assert.Equal($"{Marked}# 欢迎\nwelcome_danmaku:\n  greeting: {written}  # 行尾\nlog:\n  level: Debug\n", File.ReadAllText(SettingsPath));
        var loaded = Settings.Load(harness.DataDirectory, [Greeting]);
        Assert.Null(loaded.Error);
        Assert.Equal(new Setting<string>("welcome_danmaku.greeting", text), loaded.Get(Greeting));
    }

    private static readonly Settings.Definition<IReadOnlyList<string>> Viewers = Settings.Definition.TextList("welcome_danmaku.viewers", []);

    [Fact]
    public void One_line_lists_are_rewritten_in_place_while_block_lists_stay_read_only()
    {
        Write("welcome_danmaku:\n  viewers: [甲, '乙']  # 名单\n");
        var loaded = Settings.Load(harness.DataDirectory, [Viewers]);
        Assert.Equal(["甲", "乙"], loaded.Get(Viewers).Value);
        Assert.True(loaded.Get(Viewers).CanEdit);

        Settings.Save(harness.DataDirectory, [Viewers], new Dictionary<string, string> { ["welcome_danmaku.viewers"] = "[甲, '{丙}', 'a, b']" });

        Assert.Equal(Marked + "welcome_danmaku:\n  viewers: [\"甲\", \"{丙}\", \"a, b\"]  # 名单\n", File.ReadAllText(SettingsPath));
        Assert.Equal(["甲", "{丙}", "a, b"], Settings.Load(harness.DataDirectory, [Viewers]).Get(Viewers).Value);

        Write("welcome_danmaku:\n  viewers:\n    - 甲\n");
        loaded = Settings.Load(harness.DataDirectory, [Viewers]);
        Assert.Null(loaded.Error);
        Assert.Equal(["甲"], loaded.Get(Viewers).Value);
        Assert.False(loaded.Get(Viewers).CanEdit);
        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory, [Viewers],
            new Dictionary<string, string> { ["welcome_danmaku.viewers"] = "[乙]" }));
        Assert.Equal("welcome_danmaku:\n  viewers:\n    - 甲\n", File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("welcome_danmaku.viewers", "甲")]
    [InlineData("welcome_danmaku.viewers", "[[甲]]")]
    [InlineData("welcome_danmaku.viewers", "[甲")]
    [InlineData("welcome_danmaku.greeting", "两\n行")]
    [InlineData("welcome_danmaku.viewers", "[[a],\n  b: 7\n    c]")]
    public void Invalid_text_or_list_input_is_rejected_without_writing(string name, string value)
    {
        const string yaml = "welcome_danmaku:\n  greeting: 你好\n  viewers: [甲]\n";
        Write(yaml);

        Assert.Throws<SettingsException>(() => Settings.Save(harness.DataDirectory, [Greeting, Viewers],
            new Dictionary<string, string> { [name] = value }));

        Assert.Equal(yaml, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("welcome_danmaku:\n  greeting: 你好\n", "welcome_danmaku.viewers", "[甲, 乙]", "welcome_danmaku:\n  greeting: 你好\n  viewers: [\"甲\", \"乙\"]\n")]
    [InlineData("welcome_danmaku:\n  viewers: [甲]  # 名单\nlog: {}\n", "welcome_danmaku.greeting", "你好",
        "welcome_danmaku:\n  viewers: [甲]  # 名单\n  greeting: 你好\nlog: {}\n")]
    public void Missing_text_or_list_settings_are_added_after_the_groups_last_line(string yaml, string name, string value, string expected)
    {
        Write(yaml);

        Settings.Save(harness.DataDirectory, [Greeting, Viewers], new Dictionary<string, string> { [name] = value });

        Assert.Equal(Marked + expected, File.ReadAllText(SettingsPath));
    }

    [Theory]
    [InlineData("log:\n  level: Debug\n  extra: [[a],\n    b]\n", "log:\n  level: Debug\n  extra: [[a],\n    b]\n  retention_days: 7\n")]
    [InlineData("log:\n  level: Debug\n  extra: {a: 1,\n    b: 2}\n", "log:\n  level: Debug\n  extra: {a: 1,\n    b: 2}\n  retention_days: 7\n")]
    [InlineData("log:\n  level: Debug\n  extra: [a, ']']\n", "log:\n  level: Debug\n  extra: [a, ']']\n  retention_days: 7\n")]
    public void A_missing_setting_goes_after_a_flow_collection_that_ends_the_group(string yaml, string expected)
    {
        Write(yaml);

        Settings.Save(harness.DataDirectory, new Dictionary<string, string> { ["log.retention_days"] = "7" });

        Assert.Equal(Marked + expected, File.ReadAllText(SettingsPath));
        Assert.Equal(7, Settings.Load(harness.DataDirectory).LogRetentionDays.Value);
    }

    [Fact]
    public void Yaml_that_the_parser_rejects_outside_its_syntax_errors_is_still_a_settings_error()
    {
        Write("log:\n  level: Debug\n  extra: [[a],\n  retention_days: 7\n    b]\n");

        var loaded = Settings.Load(harness.DataDirectory);

        Assert.Equal("YAML", loaded.Error?.SettingName);
    }

    [Fact]
    public void A_flow_list_spread_over_lines_is_read_only()
    {
        Write("welcome_danmaku:\n  viewers: [甲,\n    乙]\n");

        var loaded = Settings.Load(harness.DataDirectory, [Viewers]);

        Assert.Equal(["甲", "乙"], loaded.Get(Viewers).Value);
        Assert.False(loaded.Get(Viewers).CanEdit);
    }

    /// <summary>What the program writes above a file with no format_version as it writes anything else to it: the file is of the
    /// current format from then on. In the file's own line breaks and indent, and below what a document starts with.</summary>
    internal const string Marked = MarkedComment + "\nformat_version: 5\n\n";
    private const string MarkedComment = "# 设置文件格式版本，由程序维护";

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private void Write(string yaml)
    {
        Directory.CreateDirectory(harness.DataDirectory);
        File.WriteAllText(SettingsPath, yaml);
    }

    public ValueTask DisposeAsync() => harness.DisposeAsync();
}
