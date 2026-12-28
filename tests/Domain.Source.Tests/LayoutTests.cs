using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;
using Record = Domain.Source.Data.Record;

namespace Domain.Source.Tests;

/// <summary>
/// Record layouts (Matt, 2026-12-28): one layout per record type, a record's own markup when it's
/// adjusted, the revert, and the entry drawn in the Records tab and in the book.
/// </summary>
public class LayoutTests
{
    static Record Rec(SourceRepo repo, string id) => repo.Data.Records[id];

    [Fact]
    public void A_species_entry_draws_its_trunk_then_each_subspecies_default_first()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var md = Layouts.Expand(repo, Rec(repo, "species.stoneborn"));
        Assert.StartsWith("# Stoneborn\n", md);
        Assert.Contains("- **Speed:** 5", md);
        // Features in the species, then the default subspecies with its own header, numbers and features.
        int hide = md.IndexOf("**Stonehide.**"), sub = md.IndexOf("## " + Rec(repo, "subspecies.stoneborn").Name), sense = md.IndexOf("**Stonesense.**");
        Assert.True(hide > 0 && sub > hide && sense > sub, md);
        // A ref becomes a link, so it draws with its symbol; a choice reads with spaces.
        Assert.Contains("+1 @[attr.physique]", md);
        Assert.Contains("24 @[pool.stamina]", md);
        // No token is left unfilled, and the empty description is left out of the book.
        Assert.DoesNotContain("{species.", md);
        Assert.DoesNotContain("{subspecies.", md);
        Assert.DoesNotContain("placeholder", md);
    }

    [Fact]
    public void An_empty_prose_field_shows_as_a_placeholder_in_the_Records_tab()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var md = Layouts.Expand(repo, Rec(repo, "species.stoneborn"), placeholders: true);
        Assert.Contains("[placeholder] Description of Stoneborn", md);
        var html = HtmlRenderer.RenderEntry(repo, Rec(repo, "species.stoneborn"), null);
        Assert.Contains("preset-placeholder", html);
        Assert.Contains("data-record=\"species.stoneborn\"", html);
    }

    [Fact]
    public void Unsaved_values_and_markup_are_drawn_as_typed()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var drafts = new Layouts.Drafts
        {
            Values = new() { ["species.stoneborn"] = new() { ["description"] = "Stout folk of the deep @{body}.\n\nA second paragraph.", ["speed"] = "7" } },
            Markups = new() { ["subspecies.stoneborn"] = "### {subspecies.name}, the standard line\n\n@@entries[subspecies.features]" },
        };
        var md = Layouts.Expand(repo, Rec(repo, "species.stoneborn"), drafts);
        // Prose goes in as markup, links fixed and paragraphs kept.
        Assert.Contains("Stout folk of the deep @[body].\n\nA second paragraph.", md);
        Assert.Contains("- **Speed:** 7", md);
        Assert.Contains(", the standard line", md);
        Assert.DoesNotContain("**Vision:**", md);
        // A layout being typed reaches every record that follows it.
        var lay = Layouts.Expand(repo, Rec(repo, "species.stoneborn"), new Layouts.Drafts { Layouts = new() { ["feature"] = "- {feature.name} ({species.name})" } });
        Assert.Contains("- Stonehide (Stoneborn)", lay);
    }

    [Fact]
    public void A_record_follows_its_layout_until_adjusted_and_revert_brings_it_back()
    {
        var root = TestRepo.Copy();
        var repo = SourceRepo.Load(root);
        var layout = Layouts.Layout(repo, "species").Text;
        Assert.False(Layouts.Layout(repo, "species").Saved);
        Assert.Null(Layouts.Own(repo, Rec(repo, "species.stoneborn")));

        // Adjusting one record keeps a copy of its own, tokens and all, so its values still flow in.
        var file = Layouts.SaveOwn(root, "species.stoneborn", layout.Replace("- **Size:**", "- **Build:**"));
        Assert.Equal("layouts/species/stoneborn.layout", file);
        repo = SourceRepo.Load(root);
        Assert.Contains("{species.size}", Layouts.Own(repo, Rec(repo, "species.stoneborn")));
        Assert.Contains("- **Build:** medium", Layouts.Expand(repo, Rec(repo, "species.stoneborn")));
        Assert.Equal(["species.stoneborn"], Layouts.Adjusted(repo, "species").Select(r => r.Id));

        // A change to the layout reaches the others, not the adjusted one.
        Layouts.SaveLayout(root, "species", layout.Replace("- **Speed:**", "- **Pace:**"));
        repo = SourceRepo.Load(root);
        Assert.True(Layouts.Layout(repo, "species").Saved);
        Assert.Contains("- **Pace:** 6", Layouts.Expand(repo, Rec(repo, "species.drakeborn")));
        Assert.Contains("- **Speed:** 5", Layouts.Expand(repo, Rec(repo, "species.stoneborn")));

        // Revert: the record's copy goes, and it follows the layout again.
        Layouts.Revert(root, "species.stoneborn");
        repo = SourceRepo.Load(root);
        Assert.Null(Layouts.Own(repo, Rec(repo, "species.stoneborn")));
        Assert.Contains("- **Pace:** 5", Layouts.Expand(repo, Rec(repo, "species.stoneborn")));
        Assert.False(Directory.Exists(Path.Combine(root, "layouts", "species")));

        // Markup saved the same as the layout isn't kept as a copy.
        Assert.Null(Layouts.SaveOwn(root, "species.stoneborn", Layouts.Layout(SourceRepo.Load(root), "species").Text + "\n"));
        Assert.False(File.Exists(Path.Combine(root, "layouts", "species", "stoneborn.layout")));

        // And the layout itself can go back to the built-in one.
        Layouts.ResetLayout(root, "species");
        Assert.False(Layouts.Layout(SourceRepo.Load(root), "species").Saved);
    }

    [Fact]
    public void The_first_record_is_the_example_and_other_types_get_a_layout_from_their_schema()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var first = repo.Data.OfType("species").First();
        Assert.Equal(first.Id, Layouts.Examples(repo.Data, "species").First().Id);
        Assert.Equal("subspecies." + first.Slug, Layouts.Examples(repo.Data, "subspecies").First().Id);
        Assert.Equal(["species", "subspecies", "feature", "origin", "history"], Layouts.Types(repo).Select(s => s.Type));

        // A type with no layout of its own: its name as a header, its prose, a line per value.
        var power = Layouts.BuiltIn(repo.Data.Schemas["power"]);
        Assert.StartsWith("## {power.name}", power);
        var md = Layouts.Expand(repo, repo.Data.OfType("power").First());
        Assert.DoesNotContain("{power.", md);
    }

    [Fact]
    public void An_entry_embed_draws_the_record_in_the_book_and_checks_clean()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlocks(root, "ch03-marshall", "foes", "@@entry[species.stoneborn] ^p.ent1", "p.ent1");
        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        var html = HtmlRenderer.RenderPage(repo);
        Assert.Contains("class=\"entry entry-species\" data-record=\"species.stoneborn\" id=\"p.ent1\"", html);
        Assert.Contains(">Stoneborn</h2>", html);
        Assert.DoesNotContain("preset-placeholder", html);

        TestRepo.AddBlocks(root, "ch03-marshall", "foes", "@@entry[species.nobody] ^p.ent2", "p.ent2");
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("species.nobody"));
    }

    [Fact]
    public void A_new_subspecies_starts_without_the_defaults_description()
    {
        var root = TestRepo.Copy();
        RecordEditor.Set(root, "subspecies.stoneborn", "description", "The deep line.");
        var id = RecordEditor.NewSubspecies(root, "species.stoneborn", "Gravel");
        var repo = SourceRepo.Load(root);
        Assert.Equal("The deep line.", Rec(repo, "subspecies.stoneborn").Get("description"));
        Assert.Null(Rec(repo, id).Get("description"));
        // Both now draw in the species' entry, default first, each under its own header.
        var md = Layouts.Expand(repo, Rec(repo, "species.stoneborn"));
        Assert.True(md.IndexOf("The deep line.") < md.IndexOf("## Gravel"), md);
    }

    static Layouts.Drafts OriginDrafts(Dictionary<string, string?> values, string? layout = null) => new()
    {
        Values = new() { ["origin.harborfolk"] = values },
        Layouts = layout is null ? null : new() { ["origin"] = layout },
    };

    const string LanguagesBox = """
        ## {origin.name}

        ::: languages
        **Available Languages:**

        - **Skill Points:** {origin.language_points}
        - **Main List:** {origin.language_list}
        - **Extended List:** {origin.language_list_limit}
        :::

        Closing line.
        """;

    [Fact]
    public void A_box_whose_values_all_drop_out_is_left_out_heading_and_all()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var rec = Rec(repo, "origin.harborfolk");
        // With values in it, the box draws as written.
        var kept = Layouts.Expand(repo, rec, OriginDrafts([], LanguagesBox));
        Assert.Contains("::: languages\n**Available Languages:**", kept);
        Assert.Contains("- **Skill Points:** 2", kept);
        Assert.Contains("\n:::\n", kept);
        // One value left keeps the box, with only that line.
        var one = Layouts.Expand(repo, rec, OriginDrafts(new() { ["language_points"] = "", ["language_list"] = "" }, LanguagesBox));
        Assert.Contains("**Available Languages:**", one);
        Assert.DoesNotContain("Skill Points", one);
        // Every value empty: the box goes, its heading with it, and the rest of the entry stays.
        var none = Layouts.Expand(repo, rec, OriginDrafts(new() { ["language_points"] = "", ["language_list"] = "", ["language_list_limit"] = "" }, LanguagesBox));
        Assert.DoesNotContain("Available Languages", none);
        Assert.DoesNotContain(":::", none);
        Assert.Equal("## Harborfolk\n\nClosing line.", none);
        // The same in the Records tab, so the entry reads there as it prints.
        Assert.DoesNotContain("Available Languages", Layouts.Expand(repo, rec, OriginDrafts(new() { ["language_points"] = "", ["language_list"] = "", ["language_list_limit"] = "" }, LanguagesBox), placeholders: true));
    }

    [Fact]
    public void A_box_with_no_values_in_it_stays_and_an_outer_box_goes_only_when_all_inside_it_goes()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var rec = Rec(repo, "origin.harborfolk");
        const string layout = """
            ::: note
            Fixed words only.
            :::

            :::: outer
            **Contact:** {origin.contact}
            ::: inner
            **Points:** {origin.language_points}
            :::
            ::::
            """;
        var md = Layouts.Expand(repo, rec, OriginDrafts(new() { ["language_points"] = "" }, layout));
        Assert.Contains("::: note\nFixed words only.\n:::", md);
        Assert.Contains(":::: outer", md);
        Assert.DoesNotContain("::: inner", md);
        Assert.DoesNotContain("Points", md);
        var gone = Layouts.Expand(repo, rec, OriginDrafts(new() { ["language_points"] = "", ["contact"] = "" }, layout));
        Assert.DoesNotContain("outer", gone);
        Assert.Contains("Fixed words only.", gone);
    }

    [Fact]
    public void A_pick_one_list_reads_with_or_and_other_lists_keep_commas()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var rec = Rec(repo, "origin.harborfolk");
        const string layout = "- **Attribute:** +1 to {origin.attributes}\n- **Main List:** {origin.language_list}";
        string Line(string attributes) =>
            Layouts.Expand(repo, rec, OriginDrafts(new() { ["attributes"] = attributes }, layout)).Split('\n')[0];
        Assert.Equal("- **Attribute:** +1 to @[attr.physique]", Line("attr.physique"));
        Assert.Equal("- **Attribute:** +1 to @[attr.physique] or @[attr.attention]", Line("attr.physique, attr.attention"));
        Assert.Equal("- **Attribute:** +1 to @[attr.physique], @[attr.talent] or @[attr.attention]", Line("attr.physique, attr.talent, attr.attention"));
        // A list the player gets all of keeps its commas.
        Assert.Contains("- **Main List:** @[skill.common], @[skill.ancestral], @[skill.silandra]", Layouts.Expand(repo, rec, OriginDrafts([], layout)));
        Assert.True(repo.Data.Schemas["origin"].Fields.Single(f => f.Name == "attributes").PickOne);
        Assert.False(repo.Data.Schemas["origin"].Fields.Single(f => f.Name == "language_list").PickOne);
    }
}
