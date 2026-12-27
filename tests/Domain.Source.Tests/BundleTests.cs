using System.Text.Json.Nodes;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

public class BundleTests
{
    static JsonObject Bundle() => BundleWriter.Build(SourceRepo.Load(TestRepo.SampleRoot));

    [Fact]
    public void Every_record_is_in_the_bundle_with_typed_values()
    {
        var b = Bundle();
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var records = b["records"]!.AsObject();
        Assert.Equal(repo.Data.Records.Count, records.Count);

        var uppercut = records["power.uppercut"]!;
        Assert.Equal("power", (string)uppercut["type"]!);
        Assert.Equal(3, (int)uppercut["cost"]!);
        Assert.Equal("2d20 + PHY | DEF", (string)uppercut["roll"]!);
        Assert.Equal(["melee", "strike"], uppercut["tags"]!.AsArray().Select(x => (string)x!));

        var wolf = records["creature.ash-wolf"]!;
        Assert.Equal(18, (int)wolf["pools"]!["stamina"]!);
    }

    [Fact]
    public void Subspecies_carry_their_derived_foci()
    {
        var sylvan = Bundle()["records"]!["subspecies.sylvan"]!["derived"]!;
        Assert.Equal(["domain.ego"], sylvan["focus_domains"]!.AsArray().Select(x => (string)x!));
        Assert.False((bool)sylvan["player_picks"]!);
        Assert.Equal(["pool.sanity"], sylvan["resilience_focus"]!.AsArray().Select(x => (string)x!));
        Assert.Equal(["pool.faith"], sylvan["restoration_focus"]!.AsArray().Select(x => (string)x!));
        Assert.True((bool)sylvan["complete"]!);
    }

    [Fact]
    public void The_prose_tree_is_keyed_by_id()
    {
        var chapters = Bundle()["prose"]!["chapters"]!.AsArray().Where(c => c!["part"] is null).ToList();
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], chapters.Select(c => (string)c!["id"]!));
        var powers = chapters[2]!["passages"]!.AsArray().Single(p => (string)p!["id"]! == "passage.marshall.powers")!;
        var heading = powers["blocks"]![0]!;
        Assert.Equal("sec.marshall.powers", (string)heading["id"]!);
        Assert.Equal("heading", (string)heading["kind"]!);
        var para = powers["blocks"]![1]!["inlines"]!.AsArray();
        Assert.Contains(para, n => (string?)n!["roll"] == "power.uppercut");
        Assert.Contains(para, n => n!["strong"] is JsonArray s && (string?)s[0]!["value"] == "power.uppercut.cost");
    }

    [Fact]
    public void The_bundle_carries_every_symbol_file()
    {
        var b = Bundle();
        Assert.Equal("body.svg", (string)b["records"]!["domain.body"]!["symbol"]!);
        Assert.Equal("attributes/physique.svg", (string)b["records"]!["attr.physique"]!["symbol"]!);
        var symbols = b["symbols"]!.AsObject();
        // The outcomes and currencies have no records yet, but the game and helper can draw them already.
        Assert.Equal(18, symbols.Count);
        foreach (var name in new[] { "body.svg", "attributes/physique.svg", "outcomes/messy.svg", "currency/feature.svg" })
            Assert.Contains("currentColor", (string)symbols[name]!);
    }
}
