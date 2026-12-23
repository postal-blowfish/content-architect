using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Prose;

namespace Domain.Source.Styling;

/// <summary>One place the text names a preset: a [style] tag or a ::: container.</summary>
public sealed record Usage(Passage Passage, Block Block)
{
    /// <summary>A sidebar file's box: the preset is named in the sidebar file, not in the text.</summary>
    public Sidebar? Sidebar => Block is Container { IdLine: < 0 } c ? Passage.Chapter?.Sidebars.FirstOrDefault(s => s.Id == c.Id) : null;
    public string File => Sidebar?.File ?? Passage.File;
    public int Line => Sidebar is null ? Block.Line : 0;
    public override string ToString() => $"{File}:{Line}";
}

/// <summary>Finds and renames the places text names a preset.</summary>
public static class PresetUsage
{
    public static List<Usage> Find(SourceRepo repo, string preset) =>
        repo.Passages
            .SelectMany(p => p.AllBlocks().Select(b => (p, b)))
            .Where(x => x.b is Paragraph { Style: var s } && s == preset || x.b is Container c && c.Name == preset)
            .Select(x => new Usage(x.p, x.b))
            .ToList();

    public static Dictionary<string, int> CountAll(SourceRepo repo)
    {
        var counts = new Dictionary<string, int>();
        foreach (var b in repo.Passages.SelectMany(p => p.AllBlocks()))
        {
            var name = b switch { Paragraph { Style: { } s } => s, Container c => c.Name, _ => null };
            if (name is not null) counts[name] = counts.GetValueOrDefault(name) + 1;
        }
        return counts;
    }

    /// <summary>Rewrites every [from] tag and ::: from fence in the passage files to use <paramref name="to"/>.</summary>
    public static int RenameInText(SourceRepo repo, string from, string to)
    {
        int changed = 0;
        var tag = new Regex(@"^(\s*)\[" + Regex.Escape(from) + @"\]");
        var fence = new Regex(@"^(\s*:{3,}\s*)" + Regex.Escape(from) + @"(?=\s|\^|$)");
        var uses = Find(repo, from);
        foreach (var u in uses.Where(u => u.Sidebar is not null))
        {
            var path = Path.Combine(repo.Root, u.Sidebar!.File);
            var lines = System.IO.File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
            var at = lines.FindIndex(l => l.StartsWith("preset:"));
            if (at >= 0) lines[at] = "preset: " + to; else lines.Add("preset: " + to);
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            changed++;
        }
        // Sections of one chapter share its paragraphs.txt, so group by file, not by passage.
        foreach (var group in uses.Where(u => u.Sidebar is null).GroupBy(u => u.Passage.FullPath))
        {
            var passages = group.Select(g => g.Passage).Distinct().ToList();
            var lines = passages[0].Lines.ToArray();
            foreach (var u in group)
            {
                if (u.Block is Paragraph)
                {
                    int i = u.Block.Line - 1;
                    lines[i] = tag.Replace(lines[i], "$1[" + to + "]", 1);
                }
                else
                {
                    int i = u.Block.IdLine;
                    lines[i] = fence.Replace(lines[i], "${1}" + to, 1);
                }
                changed++;
            }
            foreach (var p in passages) p.Lines = lines;
            var original = System.IO.File.ReadAllText(group.Key);
            var nl = original.Contains("\r\n") ? "\r\n" : "\n";
            System.IO.File.WriteAllText(group.Key, string.Join(nl, lines), new UTF8Encoding(false));
        }
        return changed;
    }
}
