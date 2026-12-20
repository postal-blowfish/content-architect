using System.Text.RegularExpressions;

namespace Domain.Source.Styling;

/// <summary>
/// Writes preset properties back into theme.yaml by editing only the lines that change,
/// so comments, order and layout survive a save from the format editor.
/// </summary>
public static partial class ThemeFile
{
    // A value may be quoted ("#f4edda" holds a #), so a comment is only a # after the value.
    [GeneratedRegex("""^(?<indent>\s+)(?<key>[A-Za-z_][\w-]*):\s*(?<value>"(?:[^"\\]|\\.)*"|'[^']*'|[^#]*?)(?<comment>\s+#.*)?\s*$""")]
    private static partial Regex PropLine();

    public static string SetPresetProps(string yaml, string preset, IReadOnlyDictionary<string, string> props)
    {
        var newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
        var lines = yaml.Replace("\r\n", "\n").Split('\n').ToList();

        int presetsAt = lines.FindIndex(l => l.TrimEnd() == "presets:" || l.StartsWith("presets:"));
        if (presetsAt < 0) throw new InvalidOperationException("theme.yaml has no presets: section.");

        int header = -1;
        for (int i = presetsAt + 1; i < lines.Count; i++)
        {
            if (IsTopLevel(lines[i])) break;
            if (Indent(lines[i]) == 2 && lines[i].Trim().Split('#')[0].Trim() == preset + ":") { header = i; break; }
        }
        if (header < 0) throw new InvalidOperationException($"theme.yaml has no preset named {preset}.");

        int propIndent = -1;
        int end = header + 1;
        for (; end < lines.Count; end++)
        {
            var line = lines[end];
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#')) continue;
            int ind = Indent(line);
            if (ind <= 2) break;
            if (propIndent < 0) propIndent = ind;
        }
        if (propIndent < 0) propIndent = 4;
        // Back up over trailing blank/comment lines so new keys land right after the last property.
        int lastProp = header;
        for (int i = header + 1; i < end; i++)
            if (lines[i].Trim().Length > 0 && !lines[i].TrimStart().StartsWith('#')) lastProp = i;

        foreach (var (key, value) in props)
        {
            int found = -1;
            for (int i = header + 1; i <= lastProp; i++)
            {
                var m = PropLine().Match(lines[i]);
                if (m.Success && m.Groups["indent"].Value.Length == propIndent && m.Groups["key"].Value == key) { found = i; break; }
            }
            var rendered = Quote(value);
            if (found >= 0)
            {
                var m = PropLine().Match(lines[found]);
                lines[found] = $"{m.Groups["indent"].Value}{key}: {rendered}{m.Groups["comment"].Value}";
            }
            else
            {
                lines.Insert(lastProp + 1, $"{new string(' ', propIndent)}{key}: {rendered}");
                lastProp++;
            }
        }
        return string.Join(newline, lines);
    }

    static bool IsTopLevel(string line) => line.Length > 0 && !char.IsWhiteSpace(line[0]) && !line.StartsWith('#');
    static int Indent(string line) => line.Length - line.TrimStart(' ').Length;

    /// <summary>Quotes a value when YAML would otherwise misread it (a # color, a colon, leading symbols).</summary>
    public static string Quote(string value)
    {
        if (value.Length == 0) return "\"\"";
        bool plain = Regex.IsMatch(value, @"^[A-Za-z0-9][A-Za-z0-9 .%()\-]*$") &&
                     !Regex.IsMatch(value, @"^(true|false|yes|no|null|on|off)$", RegexOptions.IgnoreCase);
        return plain ? value : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
