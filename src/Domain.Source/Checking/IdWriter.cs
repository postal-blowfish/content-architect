using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Prose;

namespace Domain.Source.Checking;

/// <summary>
/// Adds IDs to blocks the writer left without one, writing them into the passage files:
/// paragraphs, lists and containers get short random codes (^p.k3f9); headings get readable
/// ones from their text (^h.slug for a Headline, ^sec.slug for a Header).
/// </summary>
public static partial class IdWriter
{
    const string Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonSlug();

    public static int AddMissing(SourceRepo repo, IEnumerable<(Passage Passage, Block Block)> missing, Random? random = null)
    {
        random ??= Random.Shared;
        var used = new SourceIndex(repo).AllIds();
        int added = 0;

        // Sections of one chapter share its paragraphs.txt, so group by file, not by passage.
        foreach (var group in missing.GroupBy(m => m.Passage.FullPath))
        {
            var passages = group.Select(g => g.Passage).Distinct().ToList();
            var lines = passages[0].Lines.ToArray();
            foreach (var (_, block) in group)
            {
                var id = block is Heading h ? HeadingId(h, used) : RandomId(used, random);
                used.Add(id);
                lines[block.IdLine] = lines[block.IdLine].TrimEnd() + " ^" + id;
                block.Id = id;
                added++;
            }
            foreach (var p in passages) p.Lines = lines;
            var original = File.ReadAllText(group.Key);
            var newline = original.Contains("\r\n") ? "\r\n" : "\n";
            File.WriteAllText(group.Key, string.Join(newline, lines), new UTF8Encoding(false));
        }
        return added;
    }

    public static string HeadingId(Heading h, HashSet<string> used)
    {
        var slug = NonSlug().Replace(h.PlainText.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0) slug = "heading";
        var baseId = (h.Level == 1 ? "h." : "sec.") + slug;
        var id = baseId;
        for (int n = 2; used.Contains(id); n++) id = $"{baseId}-{n}";
        return id;
    }

    public static string RandomId(HashSet<string> used, Random random)
    {
        while (true)
        {
            var chars = new char[4];
            for (int i = 0; i < chars.Length; i++) chars[i] = Alphabet[random.Next(Alphabet.Length)];
            chars[0] = Alphabet[random.Next(26)]; // start with a letter
            var id = "p." + new string(chars);
            if (!used.Contains(id)) return id;
        }
    }
}
