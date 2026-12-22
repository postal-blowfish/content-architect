namespace Domain.Source.Data;

/// <summary>
/// A subspecies' derived, unscored foci (Matt, 2026-12-22): take the domain of its attribute
/// focus; resilience focus is that domain's life pool, restoration focus its energy pool.
/// A disposition focus (Grit, Alacrity) leaves the attribute to the player, so every domain
/// one of its attributes sits in is a possible answer.
/// </summary>
public sealed record Foci(
    IReadOnlyList<string> Attributes,
    IReadOnlyList<string> Domains,
    IReadOnlyList<string> Resilience,
    IReadOnlyList<string> Restoration)
{
    /// <summary>True when the attribute focus is a disposition, so the player picks.</summary>
    public bool PlayerPicks => Attributes.Count > 1;
    /// <summary>True when every domain involved names both its pools.</summary>
    public bool Complete => Domains.Count > 0 && Resilience.Count == Domains.Count && Restoration.Count == Domains.Count;

    public static Foci Of(DataStore data, Record subspecies)
    {
        var focus = subspecies.Get("attribute");
        var attrs = new List<Record>();
        if (focus is not null && data.TryGet(focus, out var target))
        {
            if (target.Schema.Type == "attribute") attrs.Add(target);
            else attrs.AddRange(data.OfType("attribute").Where(a => a.Get("disposition") == target.Id));
        }

        var domains = attrs.Select(a => a.Get("domain")).OfType<string>().Distinct().ToList();
        List<string> Pools(string field) => domains
            .Select(d => data.TryGet(d, out var dom) ? dom.Get(field) : null)
            .OfType<string>().Distinct().ToList();
        return new Foci(attrs.Select(a => a.Id).ToList(), domains, Pools("life_pool"), Pools("energy_pool"));
    }
}
