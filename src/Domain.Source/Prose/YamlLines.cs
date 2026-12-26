using System.Text;

namespace Domain.Source.Prose;

/// <summary>
/// Small in-place edits to the YAML files the editor writes (publication, chapter, section and
/// sidebar files): a top-level value, a value under a map such as <c>format:</c>, and an entry in a
/// list. Every other line, comment included, stays as it was.
/// </summary>
public static class YamlLines
{
    static readonly string[] Lists = ["blocks", "sections", "covers", "front", "chapters", "back", "passages"];

    static List<string> Read(string path) =>
        File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();

    static void Write(string path, List<string> lines) =>
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));

    static bool IsKey(string line, string key) => line.StartsWith(key + ":") && (line.Length == key.Length + 1 || line[key.Length + 1] == ' ');

    /// <summary>Where a new top-level key goes: before the first list (blocks:, sections:...), else at the end.</summary>
    static int NewKeyAt(List<string> lines)
    {
        int at = lines.FindIndex(l => Lists.Any(k => IsKey(l, k)));
        return at < 0 ? lines.Count : at;
    }

    /// <summary>Sets a top-level value, or takes it out when <paramref name="value"/> is null.</summary>
    public static void SetTop(string path, string key, string? value)
    {
        var lines = Read(path);
        int at = lines.FindIndex(l => IsKey(l, key));
        if (value is null) { if (at >= 0) lines.RemoveAt(at); }
        else if (at >= 0) lines[at] = $"{key}: {SectionFiles.Scalar(value)}";
        else lines.Insert(NewKeyAt(lines), $"{key}: {SectionFiles.Scalar(value)}");
        Write(path, lines);
    }

    /// <summary>
    /// Sets <paramref name="key"/> under the map <paramref name="parent"/> (made when missing), or
    /// takes it out when <paramref name="value"/> is null, and the map too once it's empty.
    /// </summary>
    public static void SetNested(string path, string parent, string key, string? value)
    {
        var lines = Read(path);
        int head = lines.FindIndex(l => IsKey(l, parent));
        if (head < 0)
        {
            if (value is null) return;
            int at = NewKeyAt(lines);
            lines.InsertRange(at, [$"{parent}:", $"  {key}: {SectionFiles.Scalar(value)}"]);
            Write(path, lines);
            return;
        }
        if (lines[head].Trim() != parent + ":") lines[head] = parent + ":";   // format: {} and the like
        int end = head + 1;
        while (end < lines.Count && (lines[end].StartsWith(' ') || lines[end].Trim().Length == 0 && end + 1 < lines.Count && lines[end + 1].StartsWith(' '))) end++;
        int child = -1;
        for (int i = head + 1; i < end; i++)
            if (lines[i].TrimStart().StartsWith(key + ":") && lines[i].Length - lines[i].TrimStart().Length == 2) child = i;
        if (value is null)
        {
            if (child >= 0) { lines.RemoveAt(child); end--; }
            if (!lines.Skip(head + 1).Take(end - head - 1).Any(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')))
                lines.RemoveRange(head, end - head);
        }
        else if (child >= 0) lines[child] = $"  {key}: {SectionFiles.Scalar(value)}";
        else lines.Insert(end, $"  {key}: {SectionFiles.Scalar(value)}");
        Write(path, lines);
    }

    /// <summary>Puts an entry into a top-level list right after <paramref name="after"/>, or first when null.</summary>
    public static void InsertInList(string path, string list, string entry, string? after)
    {
        var lines = Read(path);
        int head = lines.FindIndex(l => IsKey(l, list));
        if (head < 0) { lines.Add(list + ":"); head = lines.Count - 1; }
        else if (lines[head].Trim() != list + ":") lines[head] = list + ":";
        int at = head + 1;
        if (after is not null)
            for (int i = head + 1; i < lines.Count && (lines[i].TrimStart().StartsWith('-') || lines[i].TrimStart().StartsWith('#')); i++)
                if (Entry(lines[i]) == after) { at = i + 1; break; }
        lines.Insert(at, "  - " + entry);
        Write(path, lines);
    }

    /// <summary>Takes every entry equal to <paramref name="entry"/> out of the file's lists.</summary>
    public static void RemoveFromList(string path, string entry)
    {
        var lines = Read(path);
        lines.RemoveAll(l => l.TrimStart().StartsWith('-') && Entry(l) == entry);
        Write(path, lines);
    }

    static string Entry(string line)
    {
        var s = line.TrimStart().TrimStart('-').Trim();
        int hash = s.IndexOf(" #", StringComparison.Ordinal);
        return hash >= 0 ? s[..hash].Trim() : s;
    }
}
