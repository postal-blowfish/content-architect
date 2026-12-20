using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Prose;

namespace Domain.Source.Styling;

/// <summary>One place the text names a preset: a [style] tag or a ::: container.</summary>
public sealed record Usage(Passage Passage, Block Block)
{
    public string File => Passage.File;
    public int Line => Block.Line;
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
        foreach (var group in Find(repo, from).GroupBy(u => u.Passage))
        {
            var passage = group.Key;
            var lines = passage.Lines.ToArray();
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
            passage.Lines = lines;
            var original = System.IO.File.ReadAllText(passage.FullPath);
            var nl = original.Contains("\r\n") ? "\r\n" : "\n";
            System.IO.File.WriteAllText(passage.FullPath, string.Join(nl, lines), new UTF8Encoding(false));
        }
        return changed;
    }
}
