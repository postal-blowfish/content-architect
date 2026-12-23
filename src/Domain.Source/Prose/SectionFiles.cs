using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Domain.Source.Prose;

/// <summary>
/// Writes section and sidebar files: new ones (migrate), and an ID added to a list in place,
/// keeping every other line and comment.
/// </summary>
public static partial class SectionFiles
{
    static readonly JsonSerializerOptions Quote = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9 ._'/-]*$")]
    private static partial Regex PlainScalar();

    /// <summary>A value as YAML: plain when that reads the same, else double-quoted.</summary>
    public static string Scalar(string value) =>
        PlainScalar().IsMatch(value) && !value.Contains(": ") && !value.Contains(" #") &&
        value.ToLowerInvariant() is not ("true" or "false" or "yes" or "no" or "on" or "off" or "null")
            ? value
            : JsonSerializer.Serialize(value, Quote);

    /// <summary>The text of a section or sidebar file.</summary>
    public static string Write(string comment, IEnumerable<(string Key, string Value)> fields, IEnumerable<string> blocks)
    {
        var sb = new StringBuilder();
        foreach (var line in comment.Split('\n')) sb.Append("# ").Append(line).Append('\n');
        foreach (var (k, v) in fields) sb.Append(k).Append(": ").Append(Scalar(v)).Append('\n');
        sb.Append("blocks:\n");
        foreach (var id in blocks) sb.Append("  - ").Append(id).Append('\n');
        return sb.ToString();
    }

    /// <summary>Puts <paramref name="id"/> into a file's blocks list, right after <paramref name="after"/> (or first when null).</summary>
    public static void InsertBlock(string path, string id, string? after)
    {
        var lines = File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        var listAt = lines.FindIndex(l => l.TrimEnd() == "blocks:" || l.StartsWith("blocks: []"));
        if (listAt < 0) { lines.Add("blocks:"); listAt = lines.Count - 1; }
        else if (lines[listAt].StartsWith("blocks: []")) lines[listAt] = "blocks:";
        int at = listAt + 1;
        if (after is not null)
        {
            for (int i = listAt + 1; i < lines.Count && lines[i].TrimStart().StartsWith('-'); i++)
                if (lines[i].TrimStart().TrimStart('-').Trim() == after) { at = i + 1; break; }
        }
        lines.Insert(at, "  - " + id);
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    /// <summary>
    /// Places every block no section lists into the section (or sidebar) of the block before it in
    /// paragraphs.txt, right after that block; a block with nothing listed before it opens the first
    /// section. Run after IDs are added, on a freshly loaded repo. Returns how many it placed.
    /// </summary>
    public static int PlaceUnlisted(SourceRepo repo)
    {
        int placed = 0;
        foreach (var chapter in repo.Book.Chapters.Where(c => c.Loose is { Blocks.Count: > 0 }))
        {
            // Every top-level block of paragraphs.txt in file order, and the file that lists each.
            var owner = new Dictionary<string, string>();
            foreach (var p in chapter.Passages)
                foreach (var b in p.Blocks.Where(b => b.Id is not null))
                    owner[b.Id!] = Path.Combine(repo.Root, p.SectionFile!);
            foreach (var sb in chapter.Sidebars)
                foreach (var id in sb.BlockIds) owner.TryAdd(id, Path.Combine(repo.Root, sb.File));

            var inFile = chapter.Passages.SelectMany(p => p.Blocks.Where(b => b.IdLine >= 0)
                    .Concat(p.Blocks.OfType<Container>().Where(c => c.IdLine < 0).SelectMany(c => c.Children)))
                .Concat(chapter.Loose!.Blocks)
                .Where(b => b.Id is not null)
                .DistinctBy(b => b.Id)
                .OrderBy(b => b.Line)
                .ToList();
            var firstSection = chapter.Passages.FirstOrDefault()?.SectionFile;
            foreach (var loose in chapter.Loose.Blocks.Where(b => b.Id is not null).OrderBy(b => b.Line))
            {
                var before = inFile.LastOrDefault(b => b.Line < loose.Line && owner.ContainsKey(b.Id!));
                string target;
                if (before is not null) target = owner[before.Id!];
                else if (firstSection is not null) target = Path.Combine(repo.Root, firstSection);
                else continue;
                InsertBlock(target, loose.Id!, before?.Id);
                owner[loose.Id!] = target;
                placed++;
            }
        }
        return placed;
    }
}
