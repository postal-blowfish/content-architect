using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Resilience and restoration focus: attribute focus, then its domain, then that domain's pools.</summary>
public class FociTests
{
    [Fact]
    public void An_attribute_focus_follows_its_domain_to_both_pools()
    {
        // Matt's pools (2026-12-23): Body's life pool is Vitality, its energy pool Stamina.
        var data = SourceRepo.Load(TestRepo.SampleRoot).Data;
        var foci = Foci.Of(data, data.Records["subspecies.stoneborn"]);
        Assert.Equal(["attr.physique"], foci.Attributes);
        Assert.Equal(["domain.body"], foci.Domains);
        Assert.Equal(["pool.vitality"], foci.Resilience);
        Assert.Equal(["pool.stamina"], foci.Restoration);
        Assert.True(foci.Complete);
        Assert.False(foci.PlayerPicks);
    }

    [Fact]
    public void A_disposition_focus_leaves_the_pick_to_the_player()
    {
        var data = SourceRepo.Load(TestRepo.SampleRoot).Data;
        var foci = Foci.Of(data, data.Records["subspecies.orsalin"]);
        Assert.True(foci.PlayerPicks);
        Assert.Equal(["attr.empathy", "attr.logic", "attr.physique"], foci.Attributes);
        Assert.Equal(3, foci.Domains.Count);
    }

    [Fact]
    public void Without_domain_pools_the_foci_are_not_worked_out()
    {
        var root = TestRepo.Copy();
        var ego = Path.Combine(TestRepo.Rules(root), "data", "domains", "ego.yaml");
        File.WriteAllText(ego, File.ReadAllText(ego).Replace("life_pool: pool.sanity\n", "").Replace("energy_pool: pool.faith\n", ""));
        var data = SourceRepo.Load(root).Data;
        var foci = Foci.Of(data, data.Records["subspecies.sylvan"]);
        Assert.Equal(["domain.ego"], foci.Domains);
        Assert.Empty(foci.Resilience);
        Assert.False(foci.Complete);
    }
}
