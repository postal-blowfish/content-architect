using System.Text.RegularExpressions;

namespace Domain.Source.Styling;

/// <summary>
/// Edits theme.yaml by changing only the lines involved, so comments, order and layout survive.
/// The file has three sections (fonts, roles, presets), each a map of items, each item a map of
/// scalar properties:
/// <code>
/// presets:          # section, column 0
///   sidebar:        # item, indented 2
///     kind: container   # property, indented 4
/// </code>
/// </summary>
public static partial class ThemeFile
{
    // A value may be quoted ("#f4edda" holds a #), so a comment is only a # after the value.
    [GeneratedRegex("""^(?<indent>\s+)(?<key>[A-Za-z_][\w-]*):\s*(?<value>"(?:[^"\\]|\\.)*"|'[^']*'|[^#]*?)(?<comment>\s+#.*)?\s*$""")]
    private static partial Regex PropLine();
    [GeneratedRegex(@"^  (?<name>[^\s#:][^#:]*?):\s*(?<comment>#.*)?$")]
    private static partial Regex ItemLine();

    /// <summary>Sets properties of an item; a null value removes the property's line.</summary>
    public static string SetProps(string yaml, string section, string item, IReadOnlyDictionary<string, string?> props)
    {
        var (lines, nl) = Split(yaml);
        var (secStart, secEnd) = FindSection(lines, section) ?? throw new InvalidOperationException($"theme.yaml has no {section}: section.");
        var header = FindItem(lines, secStart, secEnd, item);
        if (header < 0) throw new InvalidOperationException($"theme.yaml has no {section} entry named {item}.");

        foreach (var (key, value) in props)
        {
            var (end, propIndent) = ItemExtent(lines, header, secEnd);
            int found = -1;
            for (int i = header + 1; i < end; i++)
            {
                var m = PropLine().Match(lines[i]);
                if (m.Success && m.Groups["indent"].Value.Length == propIndent && m.Groups["key"].Value == key) { found = i; break; }
            }
            if (value is null)
            {
                if (found >= 0) { lines.RemoveAt(found); secEnd--; }
            }
            else if (found >= 0)
            {
                var m = PropLine().Match(lines[found]);
                lines[found] = $"{m.Groups["indent"].Value}{key}: {Quote(value)}{m.Groups["comment"].Value}";
            }
            else
            {
                lines.Insert(end, $"{new string(' ', propIndent)}{key}: {Quote(value)}");
                secEnd++;
            }
        }
        return string.Join(nl, lines);
    }

    /// <summary>Adds an item at the end of its section, creating the section if the file has none.</summary>
    public static string AddItem(string yaml, string section, string item, IReadOnlyDictionary<string, string> props)
    {
        var (lines, nl) = Split(yaml);
        var block = new List<string> { $"  {item}:" };
        block.AddRange(props.Select(kv => $"    {kv.Key}: {Quote(kv.Value)}"));

        if (FindSection(lines, section) is not var (secStart, secEnd))
        {
            while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
            lines.Add("");
            lines.Add($"{section}:");
            lines.AddRange(block);
            lines.Add("");
            return string.Join(nl, lines);
        }
        if (FindItem(lines, secStart, secEnd, item) >= 0)
            throw new InvalidOperationException($"theme.yaml already has a {section} entry named {item}.");

        // After the section's last indented line, so comments that introduce the next section stay with it.
        int insertAt = secStart + 1;
        for (int i = secStart + 1; i < secEnd; i++)
            if (lines[i].Trim().Length > 0 && Indent(lines[i]) > 0) insertAt = i + 1;
        lines.InsertRange(insertAt, block);
        return string.Join(nl, lines);
    }

    /// <summary>Removes an item and its property lines (and comments indented inside it).</summary>
    public static string RemoveItem(string yaml, string section, string item)
    {
        var (lines, nl) = Split(yaml);
        var (secStart, secEnd) = FindSection(lines, section) ?? throw new InvalidOperationException($"theme.yaml has no {section}: section.");
        var header = FindItem(lines, secStart, secEnd, item);
        if (header < 0) throw new InvalidOperationException($"theme.yaml has no {section} entry named {item}.");
        var (end, _) = ItemExtent(lines, header, secEnd);
        lines.RemoveRange(header, end - header);
        return string.Join(nl, lines);
    }

    /// <summary>Renames an item, keeping its properties, position and any comment on its line.</summary>
    public static string RenameItem(string yaml, string section, string from, string to)
    {
        var (lines, nl) = Split(yaml);
        var (secStart, secEnd) = FindSection(lines, section) ?? throw new InvalidOperationException($"theme.yaml has no {section}: section.");
        var header = FindItem(lines, secStart, secEnd, from);
        if (header < 0) throw new InvalidOperationException($"theme.yaml has no {section} entry named {from}.");
        if (FindItem(lines, secStart, secEnd, to) >= 0)
            throw new InvalidOperationException($"theme.yaml already has a {section} entry named {to}.");
        var m = ItemLine().Match(lines[header]);
        var comment = m.Groups["comment"].Success ? "  " + m.Groups["comment"].Value : "";
        lines[header] = $"  {to}:{comment}";
        return string.Join(nl, lines);
    }

    /// <summary>Each property of an item with the comment written after it ("#fcf9f1" -> "page"), for those that have one.</summary>
    public static Dictionary<string, string> PropComments(string yaml, string section, string item)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var (lines, _) = Split(yaml);
        if (FindSection(lines, section) is not var (secStart, secEnd)) return result;
        var header = FindItem(lines, secStart, secEnd, item);
        if (header < 0) return result;
        var (end, indent) = ItemExtent(lines, header, secEnd);
        for (int i = header + 1; i < end; i++)
        {
            var m = PropLine().Match(lines[i]);
            if (!m.Success || m.Groups["indent"].Value.Length != indent || !m.Groups["comment"].Success) continue;
            var key = m.Groups["key"].Value;
            // A quoted key ("#fcf9f1": ...) isn't matched by PropLine's key; read it by hand.
            result[key] = m.Groups["comment"].Value.Trim().TrimStart('#').Trim();
        }
        for (int i = header + 1; i < end; i++)
        {
            var q = Regex.Match(lines[i], "^\\s+\"(?<key>[^\"]+)\":\\s*(?<value>\"[^\"]*\"|[^#]*?)\\s+#\\s*(?<comment>.*)$");
            if (q.Success) result[q.Groups["key"].Value] = q.Groups["comment"].Value.Trim();
        }
        return result;
    }

    /// <summary>Sets a property whose key is quoted in the file ("#fcf9f1": ...); a null value removes its line.</summary>
    public static string RemoveQuotedProp(string yaml, string section, string item, string key)
    {
        var (lines, nl) = Split(yaml);
        if (FindSection(lines, section) is not var (secStart, secEnd)) return yaml;
        var header = FindItem(lines, secStart, secEnd, item);
        if (header < 0) return yaml;
        var (end, _) = ItemExtent(lines, header, secEnd);
        for (int i = header + 1; i < end; i++)
            if (Regex.IsMatch(lines[i], "^\\s+\"" + Regex.Escape(key) + "\":", RegexOptions.IgnoreCase)) { lines.RemoveAt(i); break; }
        return string.Join(nl, lines);
    }

    // ---- Structure ---------------------------------------------------------------------

    static (List<string>, string) Split(string yaml)
    {
        var nl = yaml.Contains("\r\n") ? "\r\n" : "\n";
        return (yaml.Replace("\r\n", "\n").Split('\n').ToList(), nl);
    }

    /// <summary>The section's "name:" line and the index of the next top-level key (or the end).</summary>
    static (int Start, int End)? FindSection(List<string> lines, string section)
    {
        int start = lines.FindIndex(l => IsTopLevel(l) && l.Split('#')[0].TrimEnd() == section + ":");
        if (start < 0) return null;
        int end = start + 1;
        while (end < lines.Count && !IsTopLevel(lines[end])) end++;
        return (start, end);
    }

    static int FindItem(List<string> lines, int secStart, int secEnd, string item)
    {
        for (int i = secStart + 1; i < secEnd; i++)
        {
            var m = ItemLine().Match(lines[i]);
            if (m.Success && m.Groups["name"].Value.Trim() == item) return i;
        }
        return -1;
    }

    /// <summary>
    /// The line after an item's last property (its own comment lines count; blank lines and the
    /// next item's comments don't), and the indent its properties use.
    /// </summary>
    static (int End, int PropIndent) ItemExtent(List<string> lines, int header, int secEnd)
    {
        int end = header + 1, propIndent = -1;
        for (int i = header + 1; i < secEnd; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0) continue;
            int ind = Indent(line);
            if (ind <= 2) break;
            if (propIndent < 0 && !line.TrimStart().StartsWith('#')) propIndent = ind;
            end = i + 1;
        }
        return (end, propIndent < 0 ? 4 : propIndent);
    }

    static bool IsTopLevel(string line) => line.Length > 0 && !char.IsWhiteSpace(line[0]) && line[0] != '#';
    static int Indent(string line) => line.Length - line.TrimStart(' ').Length;

    /// <summary>Quotes a value when YAML would otherwise misread it (a # color, a colon, a path, leading symbols).</summary>
    public static string Quote(string value)
    {
        if (value.Length == 0) return "\"\"";
        bool plain = Regex.IsMatch(value, @"^[A-Za-z0-9][A-Za-z0-9 .%()\-]*$") &&
                     !value.EndsWith(' ') &&
                     !Regex.IsMatch(value, @"^(true|false|yes|no|null|on|off|~)$", RegexOptions.IgnoreCase);
        return plain ? value : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    /// <summary>Kept for callers that set preset properties only.</summary>
    public static string SetPresetProps(string yaml, string preset, IReadOnlyDictionary<string, string> props) =>
        SetProps(yaml, "presets", preset, props.ToDictionary(kv => kv.Key, kv => (string?)kv.Value));
}
