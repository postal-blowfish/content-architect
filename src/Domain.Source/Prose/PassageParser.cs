using System.Text.RegularExpressions;

namespace Domain.Source.Prose;

/// <summary>
/// Reads a .passage file: YAML front matter between --- lines, then blocks separated by blank lines.
/// <code>
/// # Headline ^h.id          ## Header ^sec.id
/// [callout] A styled paragraph. ^p.k3f9
/// - bullet / 1. numbered list (the list's ^id trails its last item)
/// ::: sidebar ^p.x2c1 ... :::          (containers; nest with more colons: :::: table holds ::: cell)
/// @@card[power.uppercut]
/// &lt;!-- comment --&gt;
/// </code>
/// </summary>
public static partial class PassageParser
{
    [GeneratedRegex(@"(?:^|\s)\^(?<id>[a-z][a-z0-9]*(?:[.-][a-z0-9]+)+)\s*$")]
    private static partial Regex TrailingId();
    [GeneratedRegex(@"^(?<colons>:{3,})\s*(?<name>[a-z][a-z0-9-]*)\s*(?:\^(?<id>\S+))?\s*$")]
    private static partial Regex FenceOpen();
    [GeneratedRegex(@"^(?<colons>:{3,})\s*$")]
    private static partial Regex FenceClose();
    [GeneratedRegex(@"^(?<hashes>#{1,6})\s+(?<text>.+)$")]
    private static partial Regex HeadingLine();
    [GeneratedRegex(@"^@@(?<kind>[a-z]+)\[(?<target>[^\]]+)\]")]
    private static partial Regex EmbedLine();
    [GeneratedRegex(@"^(?<num>\d+)\.\s+(?<text>.*)$")]
    private static partial Regex OrderedItem();
    [GeneratedRegex(@"^-\s+(?<text>.*)$")]
    private static partial Regex BulletItem();
    [GeneratedRegex(@"^\[(?<style>[a-z][a-z0-9-]*)\]\s+")]
    private static partial Regex StyleTag();

    public static Passage Parse(string text, string file, string fullPath, DiagnosticBag diags)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        int bodyStart = 0;
        var front = new Dictionary<string, object?>();

        if (lines.Length > 0 && lines[0].Trim() == "---")
        {
            int close = Array.FindIndex(lines, 1, l => l.Trim() == "---");
            if (close < 0)
            {
                diags.Error(file, 1, "Front matter starts with --- but never closes.");
            }
            else
            {
                try { front = Yaml.LoadMap(string.Join("\n", lines[1..close])); }
                catch (Exception ex) { diags.Error(file, 2, $"Front matter: {ex.Message}"); }
                bodyStart = close + 1;
            }
        }

        var passage = new Passage
        {
            Id = front.Str("id") ?? "",
            File = file,
            FullPath = fullPath,
            Lines = lines,
            FrontMatter = front,
        };
        if (passage.Id.Length == 0)
            diags.Error(file, 1, "Passage has no id in its front matter.");

        passage.Blocks.AddRange(ParseBlocks(lines, bodyStart, lines.Length, file, diags));
        return passage;
    }

    /// <summary>The blocks of a file with no front matter: a chapter's paragraphs.txt.</summary>
    public static List<Block> ParseBody(string[] lines, string file, DiagnosticBag diags) =>
        ParseBlocks(lines, 0, lines.Length, file, diags);

    static List<Block> ParseBlocks(string[] lines, int start, int end, string file, DiagnosticBag diags)
    {
        var blocks = new List<Block>();
        int i = start;
        while (i < end)
        {
            var line = lines[i];
            var trimmed = line.Trim();
            if (trimmed.Length == 0) { i++; continue; }

            // <!-- comment -->
            if (trimmed.StartsWith("<!--"))
            {
                int j = i;
                while (j < end && !lines[j].Contains("-->")) j++;
                if (j >= end) { diags.Error(file, i + 1, "Comment never closes with -->."); j = end - 1; }
                blocks.Add(new Comment { Text = string.Join("\n", lines[i..(j + 1)]), Line = i + 1, IdLine = i, EndLine = j });
                i = j + 1;
                continue;
            }

            // ::: container
            var fence = FenceOpen().Match(trimmed);
            if (fence.Success)
            {
                var colons = fence.Groups["colons"].Value;
                int close = FindClose(lines, i + 1, end, colons);
                if (close < 0)
                {
                    diags.Error(file, i + 1, $"'{colons} {fence.Groups["name"].Value}' never closes with a '{colons}' line.");
                    close = end;
                }
                var container = new Container
                {
                    Name = fence.Groups["name"].Value,
                    Id = fence.Groups["id"].Success ? fence.Groups["id"].Value : null,
                    Line = i + 1,
                    IdLine = i,
                    EndLine = Math.Min(close, end - 1),
                };
                container.Children.AddRange(ParseBlocks(lines, i + 1, close, file, diags));
                blocks.Add(container);
                i = Math.Min(close + 1, end);
                continue;
            }
            if (FenceClose().IsMatch(trimmed))
            {
                diags.Error(file, i + 1, "A closing fence with no container open.");
                i++;
                continue;
            }

            // # heading
            var heading = HeadingLine().Match(trimmed);
            if (heading.Success)
            {
                var (body, id) = SplitId(heading.Groups["text"].Value);
                var inlines = InlineParser.Parse(body.Trim());
                blocks.Add(new Heading
                {
                    Level = heading.Groups["hashes"].Value.Length,
                    Inlines = inlines,
                    PlainText = InlineParser.Plain(inlines),
                    Id = id,
                    Line = i + 1,
                    IdLine = i,
                    EndLine = i,
                });
                i++;
                continue;
            }

            // @@embed[target]
            var embed = EmbedLine().Match(trimmed);
            if (embed.Success)
            {
                var (_, id) = SplitId(trimmed);
                blocks.Add(new Embed
                {
                    Kind = embed.Groups["kind"].Value,
                    Target = embed.Groups["target"].Value.Trim(),
                    Id = id,
                    Line = i + 1,
                    IdLine = i,
                    EndLine = i,
                });
                i++;
                continue;
            }

            // - list / 1. list
            if (OrderedItem().IsMatch(trimmed) || BulletItem().IsMatch(trimmed))
            {
                bool ordered = OrderedItem().IsMatch(trimmed);
                var items = new List<string>();
                int first = i;
                int startNum = ordered ? int.Parse(OrderedItem().Match(trimmed).Groups["num"].Value) : 1;
                while (i < end && lines[i].Trim().Length > 0)
                {
                    var t = lines[i].Trim();
                    var item = ordered ? OrderedItem().Match(t) : BulletItem().Match(t);
                    if (item.Success && !char.IsWhiteSpace(lines[i][0]))
                        items.Add(item.Groups["text"].Value);
                    else if (char.IsWhiteSpace(lines[i][0]) || IsIdOnly(t))
                        items[^1] += " " + t;   // indented continuation, or a ^id on its own line
                    else
                        break;
                    i++;
                }
                var (lastText, id) = SplitId(items[^1]);
                items[^1] = lastText;
                var list = new ListBlock { Ordered = ordered, Start = startNum, Id = id, Line = first + 1, IdLine = i - 1, EndLine = i - 1 };
                foreach (var it in items) list.Items.Add(InlineParser.Parse(it.Trim()));
                blocks.Add(list);
                continue;
            }

            // paragraph: runs to the next blank line or structural line
            {
                int first = i;
                var parts = new List<string>();
                while (i < end)
                {
                    var t = lines[i].Trim();
                    if (t.Length == 0 || (i > first && (FenceOpen().IsMatch(t) || FenceClose().IsMatch(t) || HeadingLine().IsMatch(t) || t.StartsWith("<!--"))))
                        break;
                    parts.Add(t);
                    i++;
                }
                var (text, id) = SplitId(string.Join(" ", parts));
                string? style = null;
                var tag = StyleTag().Match(text);
                if (tag.Success)
                {
                    style = tag.Groups["style"].Value;
                    text = text[tag.Length..];
                }
                blocks.Add(new Paragraph
                {
                    Style = style,
                    Inlines = InlineParser.Parse(text.Trim()),
                    Id = id,
                    Line = first + 1,
                    IdLine = i - 1,
                    EndLine = i - 1,
                });
            }
        }
        return blocks;
    }

    /// <summary>Finds the closing fence for a container, skipping nested containers that use the same colon count.</summary>
    static int FindClose(string[] lines, int from, int end, string colons)
    {
        int depth = 0;
        for (int i = from; i < end; i++)
        {
            var t = lines[i].Trim();
            var open = FenceOpen().Match(t);
            if (open.Success && open.Groups["colons"].Value == colons) depth++;
            else if (FenceClose().Match(t) is { Success: true } c && c.Groups["colons"].Value == colons)
            {
                if (depth == 0) return i;
                depth--;
            }
        }
        return -1;
    }

    static bool IsIdOnly(string t) => t.StartsWith('^') && TrailingId().IsMatch(" " + t);

    /// <summary>Splits a trailing " ^id" off a block's text.</summary>
    public static (string Text, string? Id) SplitId(string text)
    {
        var m = TrailingId().Match(text);
        return m.Success ? (text[..m.Index].TrimEnd(), m.Groups["id"].Value) : (text, null);
    }
}
