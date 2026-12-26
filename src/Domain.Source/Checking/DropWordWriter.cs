using System.Text;
using Domain.Source.Prose;

namespace Domain.Source.Checking;

/// <summary>
/// Writes each chapter's drop word into its text (Matt, 2026-12-26: the automatic drop word "should
/// take that word and put it in a dropword markup, so i can see that in the markup view"). The
/// opening paragraph's first word becomes {dropword:Word}; nothing else on the line changes.
/// </summary>
public static class DropWordWriter
{
    public static int WriteIn(IEnumerable<(Passage Passage, Paragraph Paragraph, string Word)> missing)
    {
        int written = 0;
        foreach (var group in missing.GroupBy(m => m.Passage.FullPath))
        {
            var passages = group.Select(g => g.Passage).Distinct().ToList();
            var lines = passages[0].Lines.ToArray();
            foreach (var (_, para, word) in group)
            {
                var at = para.Line - 1;
                if (at < 0 || at >= lines.Length) continue;
                var line = lines[at];
                var start = line.Length - line.TrimStart().Length;
                if (string.CompareOrdinal(line, start, word, 0, word.Length) != 0) continue;
                lines[at] = line[..start] + "{dropword:" + word + "}" + line[(start + word.Length)..];
                written++;
            }
            foreach (var p in passages) p.Lines = lines;
            var original = File.ReadAllText(group.Key);
            var newline = original.Contains("\r\n") ? "\r\n" : "\n";
            File.WriteAllText(group.Key, string.Join(newline, lines), new UTF8Encoding(false));
        }
        return written;
    }
}
