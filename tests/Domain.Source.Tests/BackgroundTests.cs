using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>
/// The background editor (Matt, 2026-12-27/28): Origins and Histories as record types, each scored
/// against its own budget, edited in the Records tab under a record-type selector, and drawn in the
/// book from their own layouts, each entry closing with its questions for the DM.
/// </summary>
public class BackgroundTests
{
    static Valuation Rates(SourceRepo repo) => Valuation.Load(repo.Data, out _)!;

    [Fact]
    public void Origins_score_against_their_budget_line_by_line()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var rates = Rates(repo);
        Assert.Equal((10, 8), (rates.Origin!.Target, rates.History!.Target));

        // Harborfolk: a list with Silandra on it (1), open to maritime languages (1), 2 points, the +1 (4), Dock Talk (2).
        var harbor = BackgroundScorer.Score(repo.Data, rates, "origin.harborfolk")!;
        Assert.Equal(10, harbor.Total);
        Assert.Equal(1, harbor.Lines.Single(l => l.Label == "Exclusive on the list").Points);
        Assert.Equal(1, harbor.Lines.Single(l => l.Label == "Open beyond the list").Points);
        Assert.Equal(2, harbor.Lines.Single(l => l.Label == "Language points").Points);
        Assert.Equal(("Physique or Attention", 4), (harbor.Lines.Single(l => l.Label == "Attribute (+1)").Value, harbor.Lines.Single(l => l.Label == "Attribute (+1)").Points));
        Assert.Equal(2, harbor.FeaturePoints);

        // Highborn: a granted court language (1) and an important contact (1).
        var high = BackgroundScorer.Score(repo.Data, rates, "origin.highborn")!;
        Assert.Equal(10, high.Total);
        Assert.Equal(1, high.Lines.Single(l => l.Label == "Languages granted").Points);
        Assert.Equal(1, high.Lines.Single(l => l.Label == "Contact").Points);

        // Wildborn is primal: no Common, a point back.
        var wild = BackgroundScorer.Score(repo.Data, rates, "origin.wildborn")!;
        Assert.Equal(-1, wild.Lines.Single(l => l.Label == "Starting languages").Points);
        Assert.Equal(10, wild.Total);
        Assert.DoesNotContain(wild.Problems, p => p.Severity != "info");
    }

    [Fact]
    public void Histories_score_their_skills_money_and_gear_against_their_own_budget()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var rates = Rates(repo);
        // Sailor: 5 points (1), 6 on the list (1), Silandra on it (1), 2d6 money (2), Sea Legs (3).
        var sailor = BackgroundScorer.Score(repo.Data, rates, "history.sailor")!;
        Assert.Equal(8, sailor.Total);
        Assert.Equal(new[] { 1, 1, 1, 2, 0 }, sailor.Lines.Select(l => l.Points));
        // Soldier: heavy armor costs 2, and 2d4 money 1.
        var soldier = BackgroundScorer.Score(repo.Data, rates, "history.soldier")!;
        Assert.Equal(8, soldier.Total);
        Assert.Equal(2, soldier.Lines.Single(l => l.Label == "Weapon or armor").Points);

        // Values typed and not saved yet are scored as you type: a list comes as IDs joined with commas.
        var overlay = new Dictionary<string, Dictionary<string, string?>>
        {
            ["history.sailor"] = new() { ["skill_list"] = "skill.athletics, skill.perception", ["money"] = "1d10 + 20" },
        };
        var typed = BackgroundScorer.Score(repo.Data, rates, "history.sailor", overlay)!;
        Assert.Equal(1 + 0 + 0 + 0 + 0 + 3, typed.Total);
        Assert.Contains(typed.Problems, p => p.Severity == "warning" && p.Message.Contains("below the history budget of 8"));
    }

    [Fact]
    public void Check_reports_an_Origin_or_History_off_its_budget()
    {
        var root = TestRepo.Copy();
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Message.Contains("origin.") || d.Message.Contains("history."));
        RecordEditor.Set(root, "feature.dock-talk", "points", "5");
        var d = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(d, x => x.Severity == Severity.Warning && x.Message.Contains("Harborfolk (origin.harborfolk): Scores 13, 3 above the origin budget of 10."));
    }

    [Fact]
    public void A_list_field_is_edited_as_its_IDs_and_checked()
    {
        var root = TestRepo.Copy();
        var form = RecordEditor.Form(SourceRepo.Load(root).Data, "origin.harborfolk")!;
        var list = form.Fields.Single(f => f.Key == "language_list");
        Assert.Equal("skill.common, skill.ancestral, skill.silandra", list.Value);
        Assert.Contains(list.Options, o => o.Id == "skill.silandra" && o.Group == "language");
        Assert.Contains(form.Fields, f => f.Key == "attributes" && f.Type == "refs");
        Assert.DoesNotContain(form.Fields, f => f.Key == "features");

        RecordEditor.Set(root, "origin.harborfolk", "language_list", "skill.common, skill.silandra");
        Assert.Equal(["skill.common", "skill.silandra"], SourceRepo.Load(root).Data.Records["origin.harborfolk"].Fields.StrList("language_list"));
        Assert.Contains("isn't a record", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "origin.harborfolk", "language_list", "skill.nothing")).Message);
        Assert.Contains("isn't a record", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "origin.harborfolk", "attributes", "skill.common")).Message);
        RecordEditor.Set(root, "origin.harborfolk", "language_list", "");
        Assert.False(SourceRepo.Load(root).Data.Records["origin.harborfolk"].Has("language_list"));
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, x => x.Severity == Severity.Error);
    }

    [Fact]
    public void A_new_Origin_starts_from_the_values_of_the_one_open_and_goes_with_its_features()
    {
        var root = TestRepo.Copy();
        var id = RecordEditor.NewLike(root, "origin.harborfolk", "Riverfolk");
        Assert.Equal("origin.riverfolk", id);
        var repo = SourceRepo.Load(root);
        var rec = repo.Data.Records[id];
        Assert.Equal(("Riverfolk", "To write.", "limited"), (rec.Name, rec.Get("summary"), rec.Get("language_list_open")));
        Assert.Equal(["attr.physique", "attr.attention"], rec.Fields.StrList("attributes"));
        Assert.Empty(rec.Fields.StrList("features"));
        Assert.Null(rec.Get("questions"));
        Assert.Contains("already", Assert.Throws<RecordEditException>(() => RecordEditor.NewLike(root, "origin.harborfolk", "Riverfolk")).Message);

        var feature = RecordEditor.NewFeature(root, id, "River Talk", "2", "Boatmen like you.");
        // Its grants came with it (8), and its new feature adds 2.
        Assert.Equal(10, BackgroundScorer.Score(SourceRepo.Load(root).Data, Rates(SourceRepo.Load(root)), id)!.Total);
        RecordEditor.DeleteWithFeatures(root, id);
        var after = SourceRepo.Load(root).Data;
        Assert.False(after.Records.ContainsKey(id) || after.Records.ContainsKey(feature));
        Assert.Throws<RecordEditException>(() => RecordEditor.DeleteWithFeatures(root, "species.stoneborn"));
    }

    [Fact]
    public void An_entry_draws_from_its_layout_leaves_out_grants_it_lacks_and_ends_with_questions_for_the_DM()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var md = Layouts.Expand(repo, repo.Data.Records["origin.harborfolk"]);
        Assert.StartsWith("## Harborfolk\n", md);
        Assert.Contains("- **Attribute:** +1 to one of @[attr.physique], @[attr.attention]", md);
        Assert.Contains("- **Language points:** 2, for @[skill.common], @[skill.ancestral], @[skill.silandra]", md);
        Assert.Contains("**Dock Talk.** Your first social check", md);
        // Harborfolk grants no language of its own, so that line is left out; the questions close it.
        Assert.DoesNotContain("Also at rank 1", md);
        Assert.True(md.IndexOf("### Questions for your DM") > md.IndexOf("**Dock Talk.**"));
        Assert.EndsWith("- Who is your contact from home, and what are they to you?", md);

        var soldier = Layouts.Expand(repo, repo.Data.Records["history.soldier"]);
        Assert.Contains("- **Starting money:** 1d10 + 2d4 × 10", soldier);
        Assert.Contains("Describe the organization that gifted you the armor", soldier);
        Assert.Contains(Layouts.Types(repo), s => s.Type == "origin");
        Assert.Contains(Layouts.Types(repo), s => s.Type == "history");
        // A chapter can draw one with @@entry, like a species.
        Assert.Contains("Dock Talk", HtmlRenderer.RenderEntry(repo, repo.Data.Records["origin.harborfolk"], null, new HtmlOptions()));
    }

    [Fact]
    public void The_records_tab_has_a_record_type_selector_kept_for_next_time()
    {
        Assert.Contains("<select id=\"record-type\"", RecordsPage.Html);
        Assert.Contains("localStorage.setItem('records.type'", RecordsPage.Html);
        Assert.Contains("/api/records/list?type=", RecordsPage.Html);
        Assert.Contains("function openRecord(id, keepScroll)", RecordsPage.Html);
    }
}
