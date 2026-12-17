using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
using Tokens = YamlDotNet.Core.Tokens;

namespace Aether.Core;

internal static class SettingsUpgrade
{
    internal const int CurrentVersion = 5;

    // The 0.2.x spellings, frozen here rather than read from Settings.WelcomeGuards, which may change.
    private static readonly string[] V0Guards = ["关闭", "舰长", "提督", "总督"];

    // Format 1's 盲盒查询 keywords, and the 帮它的关键字 such a file may be given, the first that is none of them: one of the three
    // is 「捣蛋」, so the other two take two at most. Frozen as V0Guards is.
    private static readonly string[] V1BlindBoxQueries = ["daily_keyword", "monthly_keyword", "yearly_keyword"], V1HelperKeywords = ["捣乱", "帮它", "帮捣蛋"];

    // The v0.6.2 Template's comment on the 帮它的关键字, the last of format 2, and the placeholder a 招人 line took for it.
    // Frozen as V0Guards is.
    private const string V2HelperComment = "# 帮它的关键字，观众发了就站到捣蛋鬼那边；非空文字，不能和下一场报名抽奖、盲盒查询的关键字一样";
    private const string V2Placeholder = "{关键字}";

    // The v0.6.3 Template's comment on lucky_percent and its default, the last of format 3, and what format 4 writes over
    // them. Frozen as V0Guards is.
    private const string V3LuckyComment = "# 拔河时每个纸团是幸运纸团的几率，0 到 100（%），0 表示不出幸运纸团；砸中谁，对面 10 秒内送的入伙礼物算双倍";
    private const string V4LuckyComment = "# 拔河时每个纸团是幸运纸团的几率，0 到 100（%），0 表示不出幸运纸团；砸中谁，对面 20 秒内送的入伙礼物算双倍";
    private const int V3LuckyPercent = 10;
    private const string V4LuckyPercent = "30";

    // The v0.6.9 Template's comment on entry_animation.volume and its default, the last of format 4, and what format 5 writes over
    // the comment. Frozen as V0Guards is.
    private const string V4VolumeComment = "# 音量，0 到 100，0 表示静音；进场动画、欢迎动画和送礼动画共用";
    private const string V5VolumeComment = "# 音量，0 到 100，0 表示静音；进场动画和欢迎动画共用";
    private const int V4Volume = 80;

    internal static string Apply(string source, int version, string path)
    {
        var original = source;
        while (version < CurrentVersion)
        {
            source = version switch
            {
                0 => UpgradeV0(source, path),
                1 => UpgradeV1(source, path),
                2 => UpgradeV2(source, path),
                3 => UpgradeV3(source, path),
                4 => UpgradeV4(source, path),
                _ => throw new InvalidOperationException("缺少设置文件升级步骤。"),
            };
            version++;
        }
        // A file no step changed keeps its version and every byte.
        return source == original ? source : WithVersion(source, path);
    }

    /// <summary>What the program writes to a file it read as format <paramref name="version"/>, its steps run: marked the current
    /// format. A file no step changed keeps its older format, and its steps run at every read; they would take what was written
    /// to it since, in the current format, for that older one's.</summary>
    internal static string AsCurrent(string source, int version, string path) => version < CurrentVersion ? WithVersion(source, path) : source;

    private static string UpgradeV0(string source, string path)
    {
        var root = RootOf(source);
        var renames = new[] { ("welcome", "welcome_danmaku"), ("welcome_animation", "entry_animation"),
            ("welcome_animation_videos", "entry_animation_viewers") };
        var groups = renames.Where(rename => !root.Children.Keys.OfType<YamlScalarNode>().Any(key => key.Value == rename.Item2))
            .SelectMany(rename => root.Children.Where(pair => pair.Key is YamlScalarNode key && key.Value == rename.Item1)
                .Select(pair => (Old: rename.Item1, New: rename.Item2, pair.Key, pair.Value))).ToArray();
        if (groups.Length == 0) return source;
        var tokens = Settings.Scan(source);
        var edits = new List<(int Start, int Length, string Value)>();
        var newline = Settings.NewlineOf(source);
        if (root.Style != MappingStyle.Block || !root.Anchor.IsEmpty) throw CannotEdit(path, root);
        foreach (var group in groups)
        {
            ReplaceScalar(group.Key, group.New);
            if (group.Value is not YamlMappingNode mapping) continue;
            if (!mapping.Anchor.IsEmpty) throw CannotEdit(path, mapping);
            if (group.Old == "welcome")
                foreach (var pair in mapping.Children.Where(pair => pair.Key is YamlScalarNode { Value: "guard" }))
                    if (pair.Value is YamlScalarNode { Value: { } guard }
                        && Array.IndexOf(V0Guards, guard) is var tier && tier >= 0)
                        ReplaceScalar(pair.Value, tier.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (group.Old != "welcome_animation") continue;
            foreach (var (key, value) in mapping.Children)
            {
                // Only the spelling Settings reads as on; True or TRUE never worked in 0.2.x either.
                if (key is not YamlScalarNode { Value: "enabled" } || value is not YamlScalarNode { Value: "true" }) continue;
                if (mapping.Style != MappingStyle.Block || key.Start.Line != Settings.EndOf(tokens, value).Line)
                    throw CannotEdit(path, mapping);
                var at = LineEnd(source, (int)Settings.EndOf(tokens, value).Index);
                var indent = IndentOf(tokens.OfType<Tokens.BlockMappingStart>()
                    .First(token => token.Start.Index >= mapping.Start.Index && token.Start.Index <= key.Start.Index));
                var added = "";
                if (!mapping.Children.Keys.OfType<YamlScalarNode>().Any(item => item.Value == "fan_club_level"))
                    added += indent + "fan_club_level: 0" + newline;
                if (!mapping.Children.Keys.OfType<YamlScalarNode>().Any(item => item.Value == "volume"))
                    added += indent + "volume: 100" + newline;
                edits.Add((at, 0, (at > 0 && !Settings.LineBreaks.Contains(source[at - 1]) ? newline : "") + added));
            }
        }
        var comments = new Dictionary<string, string>
        {
            ["# 大航海身份达到哪一档就欢迎：关闭、舰长、提督、总督；提督表示提督和总督"] = "# 大航海身份门槛：0 关闭，1 舰长及以上，2 提督及以上，3 总督",
            ["# 欢迎动画，下次观看直播间时生效；先开 Aether，再开推流软件"] = "# 进场欢迎：动画。进场动画和欢迎动画共用这个开关；GUI 保存后下一次进场生效，CLI 下次观看时生效",
            ["# true 或 false，映射里有这位观众时，进场在直播画面上播放"] = "",
            ["# 欢迎动画的视频，放在 data/videos/ 里，每行一位观众：UID: 文件名"] = "# 动画名单：一行一位，值是 30、40、50、60，0 表示不播，或视频文件名",
            ["# UID 必须为正整数；文件名只能是 .mp4 或 .webm，不能带路径；空分组表示没有观众"] = "# UID 必须为正整数；视频放在 data/videos/，只能是 .mp4、.webm 文件名，不能带路径",
        };
        // Only scanner-recognized comments may change; a block scalar can contain identical text.
        foreach (var comment in tokens.OfType<Tokens.Comment>())
        {
            var start = LineStart(source, (int)comment.Start.Index);
            var end = (int)comment.End.Index;
            var line = source[start..end];
            if (!comments.TryGetValue(line.TrimStart(' '), out var replacement)) continue;
            edits.Add(replacement.Length == 0 ? (start, LineEnd(source, end) - start, "")
                : ((int)comment.Start.Index, end - (int)comment.Start.Index, replacement));
        }
        return Edited(source, edits);

        void ReplaceScalar(YamlNode node, string value) => edits.Add(ScalarEdit(tokens, node, value, path));
    }

    /// <summary>The 帮它的关键字 came after format 1, 「捣蛋」 where a file leaves it out, and may be no 盲盒查询 keyword. A file that
    /// leaves it out beside a 盲盒查询 keyword of 「捣蛋」 is given the first of <see cref="V1HelperKeywords"/> no 盲盒查询 keyword
    /// is (none is the 报名抽奖's default, 「抽奖」).</summary>
    private static string UpgradeV1(string source, string path)
    {
        var root = RootOf(source);
        var queries = V1BlindBoxQueries.Select(name => (Settings.ChildOf(Settings.ChildOf(root, "blind_box"), name) as YamlScalarNode)?.Value?.Trim()).ToArray();
        if (!queries.Contains("捣蛋") || Settings.ChildOf(Settings.ChildOf(root, "desktop_pet"), "prankster_keyword") is not null) return source;
        return WithFirstLine(source, path, "desktop_pet", "prankster_keyword: " + V1HelperKeywords.First(keyword => !queries.Contains(keyword)));
    }

    /// <summary>Writes <paramref name="line"/> first in the group <paramref name="groupName"/>, an empty one too, or in a new one at
    /// the end.</summary>
    private static string WithFirstLine(string source, string path, string groupName, string line)
    {
        var root = RootOf(source);
        if (root.Style != MappingStyle.Block || !root.Anchor.IsEmpty) throw CannotEdit(path, root);
        var group = Settings.ChildOf(root, groupName);
        var tokens = Settings.Scan(source);
        var newline = Settings.NewlineOf(source);
        var indent = IndentOf(tokens.OfType<Tokens.BlockMappingStart>().First());
        line += newline;
        var (at, text) = group switch
        {
            null => ((int)(tokens.OfType<Tokens.DocumentEnd>().FirstOrDefault()?.Start.Index ?? source.Length), indent + groupName + ":" + newline + indent + "  " + line),
            // (every setting of it commented out, which Settings reads as an empty group)
            YamlScalarNode { Style: ScalarStyle.Plain, Value: "" } when group.Anchor.IsEmpty => (AfterGroupKey(), indent + "  " + line),
            YamlMappingNode { Style: MappingStyle.Block } mapping when mapping.Anchor.IsEmpty =>
                (AfterGroupKey(), IndentOf(tokens.OfType<Tokens.BlockMappingStart>().First(token => token.Start.Index >= mapping.Start.Index)) + line),
            _ => throw CannotEdit(path, group),
        };
        var lead = at > 0 && !Settings.LineBreaks.Contains(source[at - 1]) ? newline : "";
        return source.Insert(at, lead + text);

        // Below the line the root writes the group's key on, an alias where it is one. The colon of an explicit key (? name)
        // stands a line below it, where a line written between them would join the key: that one is refused.
        int AfterGroupKey()
        {
            var key = root.Children.Keys.First(key => key is YamlScalarNode { Value: var name } && name == groupName);
            int written = WrittenAt(tokens, root, key, path), below = LineEnd(source, written);
            return tokens.Any(token => token is Tokens.Value && token.Start.Index >= written && token.Start.Index < below) ? below : throw CannotEdit(path, key);
        }
    }

    /// <summary>Format 3 has no 帮它的关键字: a viewer takes the 捣蛋鬼's side with a 小花花 or a danmaku of 2. Its line goes, with
    /// the Template's comment right above it, and a changed 招人 line, of any character, says 2 where it said {关键字}, which that
    /// kind of line takes no more. The names are frozen here, as V0Guards is.</summary>
    private static string UpgradeV2(string source, string path)
    {
        if (Settings.ChildOf(RootOf(source), "desktop_pet") is not YamlMappingNode group) return source;
        var tokens = Settings.Scan(source);
        // Last line first, so the lines before keep their places.
        foreach (var (key, value) in group.Children.Reverse())
        {
            var name = (key as YamlScalarNode)?.Value ?? "";
            if (name == "prankster_keyword") source = WithoutHelper(key, value);
            else if (name.StartsWith("lines.", StringComparison.Ordinal) && name.EndsWith(".pranksterRecruit", StringComparison.Ordinal)) source = SayingTwo(value);
        }
        return source;

        // A comment the user changed stays; tokens after the line have moved.
        string WithoutHelper(YamlNode key, YamlNode value)
        {
            if (!group.Anchor.IsEmpty) throw CannotEdit(path, group);
            var end = Settings.EndOf(tokens, value);
            if (group.Style != MappingStyle.Block || key.Start.Line != end.Line) throw CannotEdit(path, key);
            int from = LineStart(source, (int)key.Start.Index), to = LineEnd(source, (int)end.Index);
            var comment = CommentAbove(tokens, source, from, V2HelperComment);
            return source[..(comment is null ? from : LineStart(source, (int)comment.Start.Index))] + source[to..];
        }

        // The placeholder is found in what each line reads as: "\u007b关键字}" is one too. A line that spells every one out keeps
        // its own quotes; one that escapes any is written again as Settings writes a line. Each is edited where it stands, so a
        // list over several lines is no matter, and one with no placeholder is not touched. Last line first, as above.
        string SayingTwo(YamlNode lines)
        {
            foreach (var line in lines.AllNodes.OfType<YamlScalarNode>().Reverse())
            {
                if (line.Value is not { } said || !said.Contains(V2Placeholder, StringComparison.Ordinal)) continue;
                if (!group.Anchor.IsEmpty) throw CannotEdit(path, group);
                if (!lines.Anchor.IsEmpty) throw CannotEdit(path, lines);
                var (start, length, _) = ScalarEdit(tokens, line, "", path);
                var written = source.Substring(start, length);
                var spelled = written.Split(V2Placeholder).Length == said.Split(V2Placeholder).Length;
                source = source.Remove(start, length).Insert(start, spelled ? written.Replace(V2Placeholder, "2")
                    : Settings.TextListText([said.Replace(V2Placeholder, "2")])[1..^1]);
            }
            return source;
        }
    }

    /// <summary>Format 4 makes a paper ball lucky 30 times in a hundred by default, not 10, and a double last 20 seconds, not
    /// 10: a lucky_percent still at format 3's default of 10 becomes 30 (the one exception ADR 0011 makes to keeping what
    /// users have), and the Template's comment right above it says 20 seconds. Any other value, and a comment the user
    /// changed, stay. Only the value's scalar is replaced, so unlike UpgradeV2 the group need not be in block style; a key
    /// written as an alias has its comment looked for above the alias, and a group shared through an anchor is refused when
    /// it must change, as its text stands under another key.</summary>
    private static string UpgradeV3(string source, string path)
    {
        if (Settings.ChildOf(RootOf(source), "desktop_pet") is not YamlMappingNode group) return source;
        var (key, value) = group.Children.FirstOrDefault(pair => pair.Key is YamlScalarNode { Value: "lucky_percent" });
        if (key is null) return source;
        var tokens = Settings.Scan(source);
        // Read as format 3's Definition.Percent read it, frozen here as V0Guards is.
        var atV3Default = value is YamlScalarNode { Value: { } text } && int.TryParse(text.Trim(), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var percent) && percent == V3LuckyPercent;
        var comment = CommentAbove(tokens, source, LineStart(source, WrittenAt(tokens, group, key, path)), V3LuckyComment);
        if (!atV3Default && comment is null) return source;
        if (!group.Anchor.IsEmpty) throw CannotEdit(path, group);
        var edits = new List<(int Start, int Length, string Value)>();
        if (atV3Default) edits.Add(ScalarEdit(tokens, value, V4LuckyPercent, path));
        if (comment is not null) edits.Add(((int)comment.Start.Index, (int)(comment.End.Index - comment.Start.Index), V4LuckyComment));
        return Edited(source, edits);
    }

    /// <summary>Format 5 gives the 送礼动画 a volume of its own, which the 进场动画 and 欢迎动画 no longer share: gift_animation.volume
    /// takes entry_animation.volume as format 4 read it, and the Template's comment right above the latter stops saying it covers
    /// the 送礼动画. A file without a gift_animation group is given one only for a volume other than format 4's default of 80: Load
    /// appends the Template's, with 80, to a file without it. Format 4 read no gift_animation.volume, so one a file has all the
    /// same was no one's choice: it takes the entry animation's too, its scalar alone replaced, as UpgradeV3 replaces one.</summary>
    private static string UpgradeV4(string source, string path)
    {
        source = WithoutGiftInVolumeComment(source, path);
        var root = RootOf(source);
        // (a value format 4 refused, it read as 80 too)
        var volume = V4Percent(Settings.ChildOf(Settings.ChildOf(root, "entry_animation"), "volume")) ?? V4Volume;
        var written = volume.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var gift = Settings.ChildOf(root, "gift_animation");
        if (gift is not YamlMappingNode group || Settings.ChildOf(group, "volume") is not { } current)
            return gift is null && volume == V4Volume ? source : WithFirstLine(source, path, "gift_animation", "volume: " + written);
        if (V4Percent(current) == volume) return source;
        if (!group.Anchor.IsEmpty) throw CannotEdit(path, group);
        return Edited(source, [ScalarEdit(Settings.Scan(source), current, written, path)]);
    }

    /// <summary>A volume as format 4's Definition.Percent read it, frozen here as V0Guards is; null for one it refused.</summary>
    private static int? V4Percent(YamlNode? volume) => volume is YamlScalarNode { Value: { } text }
        && int.TryParse(text.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var percent)
        && percent is >= 0 and <= 100 ? percent : null;

    /// <summary>The Template's comment right above entry_animation.volume, written as format 4 wrote it, says it covers the 进场动画 and
    /// 欢迎动画 only; a comment the user changed stays.</summary>
    private static string WithoutGiftInVolumeComment(string source, string path)
    {
        if (Settings.ChildOf(RootOf(source), "entry_animation") is not YamlMappingNode group
            || group.Children.Keys.FirstOrDefault(key => key is YamlScalarNode { Value: "volume" }) is not { } key) return source;
        var tokens = Settings.Scan(source);
        var comment = CommentAbove(tokens, source, LineStart(source, WrittenAt(tokens, group, key, path)), V4VolumeComment);
        return comment is null ? source : Edited(source, [((int)comment.Start.Index, (int)(comment.End.Index - comment.Start.Index), V5VolumeComment)]);
    }

    /// <summary>Where <paramref name="group"/> writes <paramref name="key"/>. An aliased key's node has the place of its anchor,
    /// the last of its name before the alias, as YAML lets a name be anchored again; so the key is the alias among the group's
    /// own keys whose anchor that is. YamlDotNet ends a collection node where it starts, so the group's own are told by depth.
    /// A key written where its node is stands on the line of its name, which its tag or anchor may come a line above. A key
    /// it cannot place is refused.</summary>
    private static int WrittenAt(List<Tokens.Token> tokens, YamlMappingNode group, YamlNode key, string path)
    {
        var name = (int)tokens.OfType<Tokens.Scalar>().First(token => Within(token, key)).Start.Index;
        if (key.Anchor.IsEmpty) return name;
        var depth = 0;
        for (var i = tokens.FindIndex(token => token.Start.Index >= group.Start.Index); i < tokens.Count; i++)
        {
            if (tokens[i] is Tokens.BlockMappingStart or Tokens.BlockSequenceStart or Tokens.FlowMappingStart or Tokens.FlowSequenceStart) depth++;
            // (at the group's end with no alias of it: the key is anchored where it is written, in the group)
            else if (tokens[i] is Tokens.BlockEnd or Tokens.FlowMappingEnd or Tokens.FlowSequenceEnd && --depth == 0)
                return name >= group.Start.Index && name < tokens[i].End.Index ? name : throw CannotEdit(path, key);
            else if (depth == 1 && tokens[i] is Tokens.AnchorAlias alias && alias.Value == key.Anchor && IsKeyOf(tokens.GetRange(0, i)))
                return (int)alias.Start.Index;
        }
        throw CannotEdit(path, key);

        // Whether the alias after these tokens stands for a key, past any comment, and its anchor is key's.
        bool IsKeyOf(List<Tokens.Token> before)
        {
            if (before.Last(token => token is not Tokens.Comment) is not Tokens.Key) return false;
            var anchor = before.Last(token => token is Tokens.Anchor named && named.Value == key.Anchor);
            return anchor.Start.Index >= key.Start.Index && anchor.Start.Index < key.End.Index;
        }
    }

    /// <summary>Marks a file the steps changed, or the program writes to, as the current format: its format_version, or one above
    /// the comments that lead its first group, as in Template, so they stay with the group they describe.</summary>
    private static string WithVersion(string source, string path)
    {
        var root = RootOf(source);
        var tokens = Settings.Scan(source);
        var version = CurrentVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Settings.ChildOf(root, "format_version") is { } current) return Edited(source, [ScalarEdit(tokens, current, version, path)]);
        if (root.Style != MappingStyle.Block) throw CannotEdit(path, root);
        var first = tokens.OfType<Tokens.BlockMappingStart>().First();
        var indent = IndentOf(first);
        var lead = tokens.IndexOf(first);
        while (lead > 0 && tokens[lead - 1] is Tokens.Comment { IsInline: false }) lead--;
        var at = LineStart(source, (int)tokens[lead].Start.Index);
        if (!string.IsNullOrWhiteSpace(source[at..(int)tokens[lead].Start.Index])) throw CannotEdit(path, root);
        var newline = Settings.NewlineOf(source);
        return source.Insert(at, indent + "# 设置文件格式版本，由程序维护" + newline + indent + "format_version: " + version + newline + newline);
    }

    /// <summary>Makes <paramref name="edits"/> last first, so the ones before keep their places, and a replacement before an
    /// insert at the same offset, so an insert is never removed as the text it precedes.</summary>
    private static string Edited(string source, IEnumerable<(int Start, int Length, string Value)> edits)
    {
        foreach (var edit in edits.OrderByDescending(edit => edit.Start).ThenByDescending(edit => edit.Length))
            source = source.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Value);
        return source;
    }

    /// <summary>The comment on the line right above the one starting at <paramref name="from"/>, if it reads
    /// <paramref name="text"/> past its indent. Only a scanner-recognized one counts: a block scalar can hold the same text.</summary>
    private static Tokens.Comment? CommentAbove(List<Tokens.Token> tokens, string source, int from, string text) =>
        tokens.OfType<Tokens.Comment>().FirstOrDefault(token => token.End.Index < from && LineEnd(source, (int)token.End.Index) == from
            && source[LineStart(source, (int)token.Start.Index)..(int)token.End.Index].TrimStart(' ') == text);

    /// <summary>Replaces only <paramref name="node"/>'s scalar token, keeping its tag and the whitespace around it.</summary>
    private static (int Start, int Length, string Value) ScalarEdit(List<Tokens.Token> tokens, YamlNode node, string value, string path)
    {
        // Alias nodes point at their anchor definition, which may belong to an unrelated setting.
        if (!node.Anchor.IsEmpty) throw CannotEdit(path, node);
        var scalar = tokens.OfType<Tokens.Scalar>().FirstOrDefault(token => Within(token, node));
        if (scalar is null || scalar.Start.Line != scalar.End.Line) throw CannotEdit(path, node);
        return ((int)scalar.Start.Index, (int)(scalar.End.Index - scalar.Start.Index), value);
    }

    private static bool Within(Tokens.Token token, YamlNode node) => token.Start.Index >= node.Start.Index && token.End.Index <= node.End.Index;

    private static YamlMappingNode RootOf(string source)
    {
        var yaml = new YamlStream();
        yaml.Load(new StringReader(source));
        return (YamlMappingNode)yaml.Documents[0].RootNode;
    }

    /// <summary>The spaces before <paramref name="token"/> on its line, which a line written beside it takes.</summary>
    private static string IndentOf(Tokens.Token token) => new(' ', (int)token.Start.Column - 1);

    private static int LineStart(string source, int at)
    {
        while (at > 0 && !Settings.LineBreaks.Contains(source[at - 1])) at--;
        return at;
    }

    private static int LineEnd(string source, int at)
    {
        while (at < source.Length && !Settings.LineBreaks.Contains(source[at])) at++;
        return at == source.Length ? at : at + (source.AsSpan(at).StartsWith("\r\n") ? 2 : 1);
    }

    private static SettingsException CannotEdit(string path, YamlNode node) => new(path, node.Start.Line, "升级",
        "不能安全地逐行升级，请将相关分组改成每项一行的块状写法，并移除锚点后重试。");
}
