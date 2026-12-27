using Domain.Source.Checking;
using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Milestone 4: glossary branches and entries Matt makes himself in the Records tab.</summary>
public class GlossaryBranchTests
{
    static void CheckClean(string root) =>
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error);

    [Fact]
    public void A_new_branch_takes_entries_that_text_can_link()
    {
        // Branch and entry names of the tests' own, so they never meet one Matt has made.
        var root = TestRepo.Copy();
        var kin = TestRepo.AddBlankSpecies(root);
        Assert.Equal("../domain-ruleset/schemas/omen.yaml", RecordEditor.NewBranch(root, "omen", null));
        var id = RecordEditor.NewEntry(root, "omen", "dread", new Dictionary<string, string?> { ["domain"] = "domain.ego", ["summary"] = "You flee." });
        Assert.Equal("omen.dread", id);
        var data = SourceRepo.Load(root).Data;
        Assert.Equal("Omens", data.Schemas["omen"].Label);
        Assert.Contains(RecordEditor.Branches(data), b => b.Type == "omen");
        RecordEditor.NewFeature(root, "species." + kin, "Dread Aura", "2", "Targets gain @{omen.dread}.");
        CheckClean(root);
    }

    [Fact]
    public void Branch_and_entry_mistakes_are_turned_down()
    {
        var root = TestRepo.Copy();
        Assert.Contains("already", Assert.Throws<RecordEditException>(() => RecordEditor.NewBranch(root, "damage", null)).Message);
        Assert.Contains("lowercase", Assert.Throws<RecordEditException>(() => RecordEditor.NewBranch(root, "Big Thing!", null)).Message);
        Assert.Contains("domain", Assert.Throws<RecordEditException>(() => RecordEditor.NewEntry(root, "skill", "Athletics", null)).Message);
        Assert.Contains("already", Assert.Throws<RecordEditException>(() => RecordEditor.NewEntry(root, "damage", "Blunt", new Dictionary<string, string?> { ["domain"] = "domain.body" })).Message);
        Assert.Contains("color like", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "skill.endurance", "color", "zz")).Message);
    }

    [Fact]
    public void An_entry_can_be_deleted_only_when_nothing_links_to_it()
    {
        var root = TestRepo.Copy();
        var kin = TestRepo.AddBlankSpecies(root);
        var id = RecordEditor.NewEntry(root, "damage", "frostbite", new Dictionary<string, string?> { ["domain"] = "domain.body" });
        var feature = RecordEditor.NewFeature(root, "species." + kin, "Frost Blood", "4", "Resist @[damage.frostbite].");
        Assert.Contains("still links", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteEntry(root, id)).Message);
        RecordEditor.DeleteFeature(root, feature);
        RecordEditor.DeleteEntry(root, id);
        Assert.False(SourceRepo.Load(root).Data.Records.ContainsKey(id));
        CheckClean(root);
    }
}

public class GlossaryBranchFixTests
{
    [Fact]
    public void A_branch_heading_can_be_changed_and_an_empty_branch_made_here_deleted()
    {
        var root = TestRepo.Copy();
        // Matt's slip on 2026-12-24: the entry's name went in as the branch's heading.
        RecordEditor.NewBranch(root, "aura", "ultravision");
        Assert.Equal("ultravision", SourceRepo.Load(root).Data.Schemas["aura"].Label);
        RecordEditor.SetBranchLabel(root, "aura", "Vision types");
        Assert.Equal("Vision types", SourceRepo.Load(root).Data.Schemas["aura"].Label);

        RecordEditor.NewEntry(root, "aura", "ultravision", null);
        Assert.Contains("still has 1 entry", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteBranch(root, "aura")).Message);
        RecordEditor.DeleteEntry(root, "aura.ultravision");
        RecordEditor.DeleteBranch(root, "aura");
        Assert.False(SourceRepo.Load(root).Data.Schemas.ContainsKey("aura"));
        Assert.False(Directory.Exists(Path.Combine(TestRepo.Rules(root), "data", "auras")));
    }

    [Fact]
    public void A_branch_that_came_with_the_project_isnt_deleted()
    {
        var root = TestRepo.Copy();
        Assert.Contains("came with the project", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteBranch(root, "term")).Message);
        Assert.True(RecordEditor.MadeInEditor(root, SourceRepo.Load(root).Data.Schemas["bonus"]));
    }
}
