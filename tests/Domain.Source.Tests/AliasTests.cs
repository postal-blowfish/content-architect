using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Aliases: @[body] is shorthand for @[domain.body], and check writes the full address.</summary>
public class AliasTests
{
    static string AddLine(string root, string line)
    {
        var passage = Path.Combine(root, "text", "ch01-branching", "unique.passage");
        File.WriteAllText(passage, File.ReadAllText(passage) + "\n" + line + "\n");
        return passage;
    }

    [Fact]
    public void An_alias_draws_like_the_full_address()
    {
        var root = TestRepo.Copy();
        AddLine(root, "Lean on @[body] here. ^p.tst3");
        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, d => d.Severity == Severity.Error);
        var html = HtmlRenderer.RenderPage(repo);
        Assert.Contains("Lean on <a class=\"domain-ref preset-domain\" href=\"#glossary-domain.body\"", html);
    }

    [Fact]
    public void Check_writes_aliases_as_full_addresses_and_leaves_the_rest()
    {
        var root = TestRepo.Copy();
        var passage = AddLine(root, @"Use @[body], @[ mind |the mind], \@[ego] and @[domain.ego]. ^p.tst4");
        var repo = SourceRepo.Load(root);
        var result = Checker.Check(repo);
        Assert.Contains(result.AliasUses, u => u.File == "text/ch01-branching/unique.passage" && u.Uses == 2);

        Assert.Equal(2, Aliases.ExpandInFiles(repo));
        Assert.EndsWith(@"Use @[domain.body], @[ domain.mind |the mind], \@[ego] and @[domain.ego]. ^p.tst4" + "\n", File.ReadAllText(passage));
        Assert.Empty(Checker.Check(SourceRepo.Load(root)).AliasUses);
    }

    [Fact]
    public void Check_reports_a_bad_alias()
    {
        var root = TestRepo.Copy();
        File.AppendAllText(Aliases.PathIn(root), "crit: term.critical\nBig.Name: domain.body\n");
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("Alias crit points at term.critical, which doesn't exist"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("Alias Big.Name should be lowercase"));
    }

    [Fact]
    public void Setting_and_removing_an_alias_keeps_the_files_comments()
    {
        var root = TestRepo.Copy();
        Aliases.Set(root, "messy", "outcome.messy");
        Aliases.Set(root, "body", "domain.body");
        var text = File.ReadAllText(Aliases.PathIn(root));
        Assert.StartsWith("# Shorthand for symbol addresses", text);
        Assert.EndsWith("ego: domain.ego\nmessy: outcome.messy\n", text);
        Assert.Single(text.Split('\n'), l => l.StartsWith("body:"));

        Assert.True(Aliases.Remove(root, "mind"));
        Assert.False(Aliases.Remove(root, "mind"));
        var aliases = SourceRepo.Load(root).Data.Aliases;
        Assert.Equal(["body", "ego", "messy"], aliases.Keys);
    }
}
