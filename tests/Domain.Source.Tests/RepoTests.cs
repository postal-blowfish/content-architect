using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

public class RepoTests
{
    [Fact]
    public void The_real_source_checks_clean()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var result = Checker.Check(repo);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == Severity.Error);
        // Two kinds of warning are there by design while the book is being written: a link written
        // before its target (a section not written yet), and a species' score breaking the valuation's
        // own guidelines (a feature above feature_warning, a total off target), which a rules system
        // does on purpose in places (Matt, 2026-12-26). Any other warning is a real problem.
        var rates = Domain.Source.Data.Valuation.Load(repo.Data, out _);
        var scoreWarnings = rates is null ? new HashSet<string>() : Domain.Source.Data.Scorer.All(repo.Data, rates)
            .SelectMany(c => c.Problems.Where(p => p.Severity == "warning").Select(p => $"{c.Name} ({c.Subspecies}): {p.Message}"))
            .ToHashSet();
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == Severity.Warning
            && !d.Message.Contains("drawn as a link still to come") && !scoreWarnings.Contains(d.Message));
    }

    /// <summary>
    /// The bs3 sample is Matt's text: converting it to the source format may change markup only.
    /// Every word of the sample (minus its bracketed layout notes) must appear, in order, in the chapters.
    /// </summary>
    [Fact]
    public void Sample_prose_is_unchanged()
    {
        var sample = File.ReadAllText(Path.Combine(TestRepo.EditorRoot, "docs", "samples", "bs3-source.md")).Replace("\r\n", "\n");
        var body = sample[(sample.IndexOf("\n---\n", StringComparison.Ordinal) + 5)..];
        var sampleLines = body.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && l != "---" && !l.StartsWith("TITLE:") && !Regex.IsMatch(l, @"^Cell \d+:$"))
            .Select(l => Regex.Replace(l, @"^\[[^\]]+\]\s*", ""))   // [margin note], [table: ...], [key rule callout]
            .Select(l => Regex.Replace(l, @"^\[[^\]]+\]\s*", ""));  // a second note, like [sketch of ...]
        var expected = Words(string.Join(" ", sampleLines));

        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var actualText = new List<string>();
        foreach (var p in repo.Passages.Where(p => p.Chapter?.Id is "chapter.branching" or "chapter.essence"))
            foreach (var b in p.AllBlocks())
            {
                string Plain(IEnumerable<Inline> x) =>
                    InlineParser.Plain(x, r => repo.Data.TryGet(r.Target, out var rec) ? rec.Name : r.Target);
                switch (b)
                {
                    case Heading h: actualText.Add(Plain(h.Inlines)); break;
                    case Paragraph para: actualText.Add(Plain(para.Inlines)); break;
                    case ListBlock l: actualText.AddRange(l.Items.Select(Plain)); break;
                }
            }
        var actual = Words(string.Join(" ", actualText));
        Assert.Equal(expected, actual);
    }

    static List<string> Words(string s) =>
        Regex.Split(s.Replace("**", ""), @"\s+")
            .Where(w => w.Length > 0)
            .Where(w => !Regex.IsMatch(w, @"^(\d+\.|-|#+)$"))   // list and heading markers are markup (a spaced dash drops on both sides)
            .ToList();

    [Fact]
    public void Check_reports_broken_references_and_unknown_styles()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "text", "ch02-essence", "paragraphs.txt");
        File.AppendAllText(path, "\n[shout] Hello @[domain.soul] and {domain.body.nope}.\n\n::: banner\nx\n:::\n");
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(diags, d => d.Message.Contains("[shout]"));
        Assert.Contains(diags, d => d.Message.Contains("@[domain.soul]"));
        Assert.Contains(diags, d => d.Message.Contains("has no field nope"));
        Assert.Contains(diags, d => d.Message.Contains("'banner'"));
    }

    [Fact]
    public void Check_adds_missing_ids_to_the_files()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "text", "ch02-essence", "paragraphs.txt");
        var baseline = Checker.Check(SourceRepo.Load(root)).MissingIds.Count;
        File.AppendAllText(path, "\nA new paragraph.\n\n## A New Header\n");
        var repo = SourceRepo.Load(root);
        var result = Checker.Check(repo);
        Assert.Equal(baseline + 2, result.MissingIds.Count);
        IdWriter.AddMissing(repo, result.MissingIds);

        var text = File.ReadAllText(path);
        Assert.Matches(@"A new paragraph\. \^p\.[a-z][a-z0-9]{3}\n", text);
        Assert.Contains("## A New Header ^sec.a-new-header", text);
        Assert.Empty(Checker.Check(SourceRepo.Load(root)).MissingIds);
    }

    [Fact]
    public void Theme_save_keeps_comments_and_changes_only_the_value()
    {
        var root = TestRepo.Copy();
        var themePath = Path.Combine(root, "theme.yaml");
        var before = File.ReadAllText(themePath);
        var endnoteBackground = SourceRepo.Load(root).Theme.Presets["endnote"].Get("background");
        var after = ThemeFile.SetPresetProps(before, "sidebar", new Dictionary<string, string>
        {
            ["background"] = "#123456",
            ["shadow"] = "none",
        });
        var beforeLines = before.Replace("\r\n", "\n").Split('\n');
        var afterLines = after.Replace("\r\n", "\n").Split('\n');
        // The existing background is replaced in place; only the new key adds a line.
        Assert.Equal(beforeLines.Length + 1, afterLines.Length);
        Assert.Single(afterLines, l => l == "    background: \"#123456\"");
        var sidebar = afterLines.SkipWhile(l => l != "  sidebar:").Skip(1).TakeWhile(l => l.StartsWith("    ") || l.Length == 0);
        Assert.Single(sidebar, l => l.StartsWith("    background:"));
        Assert.Contains("    shadow: none", afterLines);
        Assert.Equal(beforeLines.Where(l => l.TrimStart().StartsWith('#')), afterLines.Where(l => l.TrimStart().StartsWith('#')));
        File.WriteAllText(themePath, after);
        var theme = SourceRepo.Load(root).Theme;
        Assert.Equal("#123456", theme.Presets["sidebar"].Get("background"));
        Assert.Equal("none", theme.Presets["sidebar"].Get("shadow"));
        Assert.Equal(endnoteBackground, theme.Presets["endnote"].Get("background"));
    }
}

public class RulesetFolderTests
{
    [Fact]
    public void A_book_reads_its_rules_from_the_ruleset_folder_its_publication_names()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        Assert.True(repo.HasOwnRuleset);
        Assert.Equal(Path.GetFullPath(Path.Combine(TestRepo.SampleRoot, "..", "domain-ruleset")), repo.RulesetRoot);
        // Rules come from the ruleset; the book's own record (its title and byline) from the book.
        Assert.StartsWith("../domain-ruleset/data/", repo.Data.Records["domain.body"].File);
        Assert.Equal("data/products/core-codex.yaml", repo.Data.Records["product.core-codex"].File);
        Assert.Equal("domain.body", repo.Data.Aliases["body"]);
    }

    [Fact]
    public void A_missing_ruleset_folder_is_named_plainly()
    {
        var root = TestRepo.Copy();
        Directory.Move(TestRepo.Rules(root), TestRepo.Rules(root) + "-gone");
        var repo = SourceRepo.Load(root);
        Assert.Contains(repo.LoadDiagnostics, d => d.Severity == Severity.Error && d.Message.Contains("ruleset: names ../domain-ruleset"));
    }
}
