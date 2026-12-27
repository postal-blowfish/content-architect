using Domain.Source.Projects;

namespace Domain.Source.Tests;

public class FinderTests
{
    static List<FindHit> Find(string root, string text, bool matchCase = false, bool words = false, string scope = FindScopes.All) =>
        Finder.Find(SourceRepo.Load(root), new FindQuery(text, matchCase, words, scope));

    [Fact]
    public void Text_and_records_are_searched_with_their_markup_and_each_hit_says_where_it_is()
    {
        var hits = Find(TestRepo.SampleRoot, "@[pool.stamina]");
        var block = Assert.Single(hits, h => h.Block == "p.lli5");
        Assert.Equal("block", block.Kind);
        Assert.Equal("passage.marshall.powers", block.Target);
        Assert.Contains("Powers", block.Where);
        Assert.Contains("{power.uppercut.cost}** ", block.Before);
        Assert.Equal("text/ch03-marshall/paragraphs.txt", block.File);

        var records = Find(TestRepo.SampleRoot, "Stone", scope: FindScopes.Rules);
        Assert.NotEmpty(records);
        Assert.All(records, h => { Assert.Equal("record", h.Kind); Assert.StartsWith("../domain-ruleset/", h.File); });
        Assert.DoesNotContain(Find(TestRepo.SampleRoot, "Stone", scope: FindScopes.Text), h => h.Kind == "record");
    }

    [Fact]
    public void Ids_field_names_lists_of_ids_and_comments_are_never_matched()
    {
        Assert.Empty(Find(TestRepo.SampleRoot, "^p.lli5"));
        Assert.Empty(Find(TestRepo.SampleRoot, "p.lli5"));                       // only in the ID token and the section's list
        Assert.Empty(Find(TestRepo.SampleRoot, "passage.marshall.powers"));      // the section's id: line
        Assert.Empty(Find(TestRepo.SampleRoot, "Every paragraph, list, heading")); // the generated comment
        Assert.Empty(Find(TestRepo.SampleRoot, "feature_points"));               // a field's name
        // A section's name is found in its file.
        Assert.Contains(Find(TestRepo.SampleRoot, "Powers", matchCase: true), h => h.Kind == "item" && h.Target == "passage.marshall.powers");
    }

    [Fact]
    public void Whole_words_and_case_narrow_the_hits()
    {
        var any = Find(TestRepo.SampleRoot, "power", scope: FindScopes.Text).Count;
        var words = Find(TestRepo.SampleRoot, "power", words: true, scope: FindScopes.Text).Count;
        var cased = Find(TestRepo.SampleRoot, "Power", matchCase: true, words: true, scope: FindScopes.Text).Count;
        Assert.True(any > words && words >= cased, $"{any} {words} {cased}");
    }

    [Fact]
    public void Replace_all_changes_every_hit_and_follows_a_capital_at_the_start()
    {
        var root = TestRepo.Copy();
        var n = Find(root, "placeholder", words: true, scope: FindScopes.Text).Count;
        var result = Finder.Replace(root, new FindQuery("placeholder", false, true, FindScopes.Text), "stand-in");
        Assert.Equal(n, result.Replaced);
        Assert.Empty(Find(root, "placeholder", words: true, scope: FindScopes.Text));
        var text = File.ReadAllText(Path.Combine(root, "text", "ch03-marshall", "paragraphs.txt"));
        Assert.Contains("Stand-in text. *You are not", text);
        Assert.Contains("^p.e5u7", text);
    }

    [Fact]
    public void Replace_one_changes_only_that_hit_and_a_stale_one_is_refused()
    {
        var root = TestRepo.Copy();
        var hits = Find(root, "Uppercut", matchCase: true, scope: FindScopes.Text);
        Assert.True(hits.Count > 1);
        var one = hits[0];
        var r = Finder.Replace(root, new FindQuery("Uppercut", true, false, FindScopes.Text), "Haymaker", [new FindHitRef(one.File, one.Line, one.Column, one.Match)]);
        Assert.Equal(1, r.Replaced);
        Assert.Equal(hits.Count - 1, Find(root, "Uppercut", matchCase: true, scope: FindScopes.Text).Count);
        Assert.Throws<FindException>(() => Finder.Replace(root, new FindQuery("Uppercut", true, false, FindScopes.Text), "Haymaker", [new FindHitRef(one.File, one.Line, one.Column, one.Match)]));
    }

    [Fact]
    public void A_replace_that_would_break_a_link_is_undone()
    {
        var root = TestRepo.Copy();
        var file = Path.Combine(root, "text", "ch03-marshall", "paragraphs.txt");
        var before = File.ReadAllText(file);
        var ex = Assert.Throws<FindException>(() => Finder.Replace(root, new FindQuery("@[pool.stamina]", true), "@[pool.stamnia]"));
        Assert.Contains("Nothing was replaced", ex.Message);
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void Case_follows_the_match_unless_case_matters()
    {
        Assert.Equal("Haymaker", Finder.CaseLike("Uppercut", "haymaker", false));
        Assert.Equal("HAYMAKER", Finder.CaseLike("UPPERCUT", "haymaker", false));
        Assert.Equal("haymaker", Finder.CaseLike("uppercut", "haymaker", false));
        Assert.Equal("haymaker", Finder.CaseLike("Uppercut", "haymaker", true));
    }
}
