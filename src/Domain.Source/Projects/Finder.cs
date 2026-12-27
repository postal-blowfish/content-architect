using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Prose;

namespace Domain.Source.Projects;

public sealed class FindException(string message) : InvalidOperationException(message);

/// <summary>What to look for, and where: all of the project, the book's text, or the rules records.</summary>
public sealed record FindQuery(string Text, bool MatchCase = false, bool WholeWords = false, string Scope = FindScopes.All);

public static class FindScopes
{
    public const string All = "all";
    /// <summary>The book: paragraphs, and the titles and names of the publication, chapters, sections and sidebars.</summary>
    public const string Text = "text";
    /// <summary>The records: the ruleset's and the book's own (its product record), and the aliases.</summary>
    public const string Rules = "rules";
    public static readonly string[] Every = [All, Text, Rules];
}

/// <summary>
/// One place the text was found. <see cref="File"/>, <see cref="Line"/> (1-based) and
/// <see cref="Column"/> (0-based) say where in the saved file; <see cref="Where"/> says it in the
/// project's own words. <see cref="Kind"/> is block, record or item (a title or name), and
/// <see cref="Target"/> what to open for it: the section or sidebar holding a block, a record's ID,
/// or the chapter, section or sidebar a name belongs to. <see cref="Block"/> is a block's own ID.
/// For a record, <see cref="Type"/> is its type, and <see cref="Target"/> is where the Records tab
/// shows it: a species, subspecies or feature opens its subspecies.
/// </summary>
public sealed record FindHit(string File, int Line, int Column, string Match, string Where, string Kind, string? Target, string? Block,
                             string Before, string After, string? Type = null);

/// <summary>Names one hit to replace: where it is and what it matched, so a stale one is refused, not misplaced.</summary>
public sealed record FindHitRef(string File, int Line, int Column, string Match);

public sealed record ReplaceResult(int Replaced, IReadOnlyList<string> Files);

/// <summary>
/// Find, and find and replace, across the whole project (Matt, 2026-12-26), in the text as it's saved,
/// markup included: @[domain.body], **bold**, {dropword:Imagine} and the rest are found as written.
/// It looks at what's written, never at the files' structure: block IDs (^p.k3f9), id: lines, field
/// names, the lists of block IDs and folders, and the generated comments are left out, so a replace
/// can't break an ID or a file. Chapter, section and sidebar files give their title, name and
/// headline; records give every value. A replace that would leave the project with an error it
/// didn't have is undone, file for file, and says why.
/// </summary>
public static partial class Finder
{
    /// <summary>The longest a hit's text on either side of the match is shown.</summary>
    const int Context = 48;

    [GeneratedRegex(@"\s\^[A-Za-z][\w.-]*\s*$")]
    private static partial Regex IdToken();
    [GeneratedRegex(@"^(\s*(?:-\s+)?)([A-Za-z_][\w-]*)(\s*:)(\s|$)")]
    private static partial Regex KeyLine();
    [GeneratedRegex(@"^\s*-\s+\S+\s*$")]
    private static partial Regex BareItem();

    static readonly string[] NamedKeys = ["title", "name", "headline"];

    /// <summary>A searchable file: where it is, what it's called, and how its lines are read.</summary>
    sealed record Source(string Rel, string Kind, Func<int, (string Where, string? Target, string? Block)> Place, bool Prose, bool AllValues, string? Type = null);

    /// <summary>Where the Records tab shows a record: a species, subspecies or feature opens its subspecies; others are themselves.</summary>
    static string Opens(Record rec)
    {
        var id = rec.Schema.Type == "feature" && rec.Get("belongs_to") is { Length: > 0 } owner ? owner : rec.Id;
        return id.StartsWith("species.", StringComparison.Ordinal) ? "subspecies." + id["species.".Length..] : id;
    }

    static Regex Pattern(FindQuery q)
    {
        if (string.IsNullOrEmpty(q.Text)) throw new FindException("Type what to look for.");
        var body = Regex.Escape(q.Text);
        if (q.WholeWords) body = @"(?<![\p{L}\p{N}_])" + body + @"(?![\p{L}\p{N}_])";
        return new Regex(body, (q.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant);
    }

    static IEnumerable<Source> Sources(SourceRepo repo, string scope)
    {
        if (scope is FindScopes.All or FindScopes.Text)
        {
            var book = repo.Book;
            yield return new(book.File, "item", _ => ("The publication", book.Id, null), Prose: false, AllValues: false);
            foreach (var ch in book.All)
            {
                var label = ch.Number is { } n ? $"Chapter {n}: {ch.Title}" : ch.Title;
                yield return new(ch.File, "item", _ => (label, ch.Id, null), false, false);
                if (ch.ParagraphsFile is { } para)
                {
                    var owners = Owners(ch);
                    var lines = ReadLines(Path.Combine(repo.Root, para));
                    yield return new(para, "block", line =>
                    {
                        var block = BlockAt(lines, line);
                        if (block is not null && owners.TryGetValue(block, out var o)) return ($"{label} \u203a {o.Name}", o.Id, block);
                        return (label, null, block);
                    }, true, false);
                }
                foreach (var p in ch.Passages.Where(p => p.SectionFile is not null))
                    yield return new(p.SectionFile!, "item", _ => ($"{label} \u203a {p.Name}", p.Id, null), false, false);
                foreach (var sb in ch.Sidebars)
                    yield return new(sb.File, "item", _ => ($"{label} \u203a {sb.Name}", sb.Id, null), false, false);
            }
        }
        if (scope is FindScopes.All or FindScopes.Rules)
        {
            foreach (var rec in repo.Data.Records.Values.OrderBy(r => r.File, StringComparer.Ordinal))
            {
                var name = rec.Get("name") is { Length: > 0 } nm ? $"{nm} ({rec.Schema.Label})" : $"{rec.Id} ({rec.Schema.Label})";
                var opens = Opens(rec);
                yield return new(rec.File, "record", _ => (name, opens, null), false, true, rec.Schema.Type);
            }
            var aliases = Aliases.PathIn(repo.RulesetRoot);
            if (File.Exists(aliases))
                yield return new(Paths.Rel(repo.Root, aliases), "record", _ => ("Aliases", null, null), false, true);
        }
    }

    /// <summary>Each block's section or sidebar, by block ID (a box's inner blocks go with the box's owner).</summary>
    static Dictionary<string, (string Id, string Name)> Owners(Chapter ch)
    {
        var owners = new Dictionary<string, (string, string)>();
        void Add(Block b, (string, string) owner)
        {
            if (b.Id is { } id) owners.TryAdd(id, owner);
            if (b is Container c) foreach (var k in c.Children) Add(k, owner);
        }
        var sidebars = ch.Sidebars.ToDictionary(s => s.Id);
        foreach (var p in ch.Passages)
            foreach (var b in p.Blocks)
            {
                if (b is Container box && box.Id is { } sid && sidebars.TryGetValue(sid, out var sb))
                {
                    owners.TryAdd(sid, (sb.Id, sb.Name));
                    foreach (var k in box.Children) Add(k, (sb.Id, sb.Name));
                }
                else Add(b, (p.Id, p.Name));
            }
        return owners;
    }

    /// <summary>The block a line of paragraphs.txt belongs to: the ID that ends it, on that line or the next lines before a blank one.</summary>
    static string? BlockAt(string[] lines, int line)
    {
        for (int i = line - 1; i < lines.Length && lines[i].Trim().Length > 0; i++)
            if (IdToken().Match(lines[i]) is { Success: true } m) return m.Value.Trim()[1..];
        return null;
    }

    static string[] ReadLines(string path) =>
        File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n").Split('\n') : [];

    /// <summary>
    /// The parts of each line that hold writing, as (start, length): a whole prose line less its ID
    /// and comments; in a YAML file, the value after a field's name, a list item, or a line of a
    /// folded block, never an id: line, a field name or a comment.
    /// </summary>
    static IEnumerable<(int Line, int Start, int Length)> Spans(string[] lines, Source s)
    {
        bool inComment = false;
        string? scalarKey = null;   // the field whose folded or literal block these lines continue
        int scalarIndent = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            var text = lines[i];
            if (s.Prose)
            {
                if (inComment || text.TrimStart().StartsWith("<!--"))
                {
                    inComment = !text.Contains("-->");
                    continue;
                }
                var end = IdToken().Match(text) is { Success: true } id ? id.Index : text.Length;
                if (end > 0) yield return (i + 1, 0, end);
                continue;
            }

            var trimmed = text.TrimStart();
            var indent = text.Length - trimmed.Length;
            if (scalarKey is not null)
            {
                if (trimmed.Length == 0) continue;
                if (indent > scalarIndent)
                {
                    if (s.AllValues || NamedKeys.Contains(scalarKey)) yield return (i + 1, indent, trimmed.TrimEnd().Length);
                    continue;
                }
                scalarKey = null;
            }
            if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
            var k = KeyLine().Match(text);
            if (k.Success)
            {
                var key = k.Groups[2].Value;
                var valueStart = k.Index + k.Length;
                var value = text[valueStart..];
                var bare = value.Trim();
                if (bare is ">" or "|" or ">-" or "|-" or ">+" or "|+") { scalarKey = key; scalarIndent = indent; continue; }
                if (key == "id" || !(s.AllValues || NamedKeys.Contains(key))) continue;
                var lead = value.Length - value.TrimStart().Length;
                var comment = CommentAt(value);
                var len = (comment >= 0 ? comment : value.Length) - lead;
                var part = value.Substring(lead, Math.Max(0, len)).TrimEnd();
                if (part.Length > 0) yield return (i + 1, valueStart + lead, part.Length);
                continue;
            }
            // A list item: in a record it's a value (a tag); in a chapter, section or sidebar it's an ID or a folder.
            if (s.AllValues && trimmed.StartsWith("- "))
            {
                var start = indent + 2 + (trimmed.Length - 2 - trimmed[2..].TrimStart().Length);
                var item = text[start..];
                var comment = CommentAt(item);
                var part = (comment >= 0 ? item[..comment] : item).TrimEnd();
                if (part.Length > 0) yield return (i + 1, start, part.Length);
            }
        }
    }

    /// <summary>Where a YAML comment starts in a value (a # after a space, outside quotes), or -1.</summary>
    static int CommentAt(string value)
    {
        char quote = '\0';
        for (int i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if ((c == '"' || c == '\'') && (i == 0 || value[i - 1] == ' ')) { quote = c; continue; }
            if (c == '#' && (i == 0 || value[i - 1] is ' ' or '\t')) return i;
        }
        return -1;
    }

    /// <summary>Every place the text is found, in reading order: the book first, then the records.</summary>
    public static List<FindHit> Find(SourceRepo repo, FindQuery q)
    {
        var pattern = Pattern(q);
        if (!FindScopes.Every.Contains(q.Scope)) throw new FindException($"Look in one of: {string.Join(", ", FindScopes.Every)}.");
        var hits = new List<FindHit>();
        var seen = new HashSet<string>();
        foreach (var s in Sources(repo, q.Scope))
        {
            if (!seen.Add(s.Rel)) continue;
            var lines = ReadLines(Path.Combine(repo.Root, s.Rel));
            foreach (var (line, start, length) in Spans(lines, s))
            {
                var text = lines[line - 1];
                foreach (Match m in pattern.Matches(text.Substring(start, length)))
                {
                    var col = start + m.Index;
                    var (where, target, block) = s.Place(line);
                    var before = text[..col];
                    var after = text[(col + m.Length)..(start + length)];
                    hits.Add(new FindHit(s.Rel, line, col, m.Value, where, s.Kind, target, block,
                        before.Length > Context ? "\u2026" + before[^Context..] : before,
                        after.Length > Context ? after[..Context] + "\u2026" : after, s.Type));
                }
            }
        }
        return hits;
    }

    /// <summary>
    /// The replacement for one match. When case doesn't matter, it follows the match's: a match in
    /// capitals is replaced in capitals, and one that starts with a capital (a sentence's first word)
    /// starts with one.
    /// </summary>
    public static string CaseLike(string match, string with, bool matchCase)
    {
        if (matchCase || with.Length == 0) return with;
        if (match.Length > 1 && match.Any(char.IsLetter) && match.Where(char.IsLetter).All(char.IsUpper)) return with.ToUpperInvariant();
        if (char.IsUpper(match[0]) && char.IsLower(with[0])) return char.ToUpperInvariant(with[0]) + with[1..];
        return with;
    }

    /// <summary>
    /// Replaces the text everywhere it's found, or only at <paramref name="only"/>, and checks the
    /// project after. If the change leaves an error the project didn't have (a link to nothing, a
    /// broken file), every file is put back as it was and the error is reported.
    /// </summary>
    public static ReplaceResult Replace(string root, FindQuery q, string with, IReadOnlyCollection<FindHitRef>? only = null)
    {
        var repo = SourceRepo.Load(root);
        var hits = Find(repo, q);
        if (only is not null)
        {
            var wanted = only.ToHashSet();
            var chosen = hits.Where(h => wanted.Contains(new FindHitRef(h.File, h.Line, h.Column, h.Match))).ToList();
            if (chosen.Count < wanted.Count)
                throw new FindException("The text has changed since it was found; find it again and pick from the new list.");
            hits = chosen;
        }
        if (hits.Count == 0) return new ReplaceResult(0, []);

        var before = Errors(repo);
        var originals = new Dictionary<string, string>();
        try
        {
            foreach (var group in hits.GroupBy(h => h.File))
            {
                var path = Path.Combine(root, group.Key);
                var raw = File.ReadAllText(path);
                originals[path] = raw;
                var crlf = raw.Contains("\r\n");
                var lines = raw.Replace("\r\n", "\n").Split('\n');
                foreach (var h in group.OrderByDescending(h => h.Line).ThenByDescending(h => h.Column))
                {
                    var line = lines[h.Line - 1];
                    lines[h.Line - 1] = line[..h.Column] + CaseLike(h.Match, with, q.MatchCase) + line[(h.Column + h.Match.Length)..];
                }
                var text = string.Join("\n", lines);
                File.WriteAllText(path, crlf ? text.Replace("\n", "\r\n") : text, new UTF8Encoding(false));
            }
            var after = SourceRepo.Load(root);
            var fresh = Errors(after).Except(before).ToList();
            if (fresh.Count > 0)
            {
                Restore(originals);
                throw new FindException("Nothing was replaced, because the change would leave " +
                    (fresh.Count == 1 ? "this error" : $"{fresh.Count} errors") + ": " + string.Join("; ", fresh.Take(3).Select(e => $"{e.File}: {e.Message}")) + (fresh.Count > 3 ? "; \u2026" : "."));
            }
        }
        catch (Exception ex) when (ex is not FindException)
        {
            Restore(originals);
            throw new FindException($"Nothing was replaced: {ex.Message}");
        }
        return new ReplaceResult(hits.Count, hits.Select(h => h.File).Distinct().ToList());
    }

    static HashSet<(string File, string Message)> Errors(SourceRepo repo) =>
        Checker.Check(repo).Diagnostics.Where(d => d.Severity == Severity.Error).Select(d => (d.File, d.Message)).ToHashSet();

    static void Restore(Dictionary<string, string> originals)
    {
        foreach (var (path, text) in originals) File.WriteAllText(path, text, new UTF8Encoding(false));
    }
}
