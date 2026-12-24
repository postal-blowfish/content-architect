namespace Domain.Source.Data;

/// <summary>One "points per step above a threshold" rate: 1 per 3 above 9.</summary>
public sealed record StepRate(int Points, int Per, int Above)
{
    /// <summary>Counts up from zero, paying a part-step in full: vision 10 at 1 per 3 above 9 scores 1.</summary>
    public int Score(int value)
    {
        if (value <= Above) return 0;
        int per = Math.Max(1, Per);
        return Points * ((value - Above + per - 1) / per);
    }

    public string Describe() => $"{Points} per {(Per == 1 ? "" : Per + " ")}above {Above}";
}

/// <summary>
/// The scoring rates, read from the valuation record (data/valuations/core.yaml). Nothing about
/// scoring lives in code: change a rate there and every species is rescored.
/// </summary>
public sealed class Valuation
{
    public required string Id { get; init; }
    public required int Target { get; init; }
    public required int Tolerance { get; init; }
    public required int FeatureWarning { get; init; }
    public required StepRate Speed { get; init; }
    public required StepRate SkillPoints { get; init; }
    public required StepRate Skills { get; init; }
    public required StepRate VisionRange { get; init; }
    public required StepRate Pools { get; init; }
    public required int PoolMinimum { get; init; }
    public required Dictionary<string, int> VisionType { get; init; }
    public required Dictionary<string, int> Movement { get; init; }
    public required int AttributeRate { get; init; }
    public required int DispositionRate { get; init; }

    /// <summary>The valuation record the scores use: valuation.core, else the first one there is.</summary>
    public static Record? RecordOf(DataStore data) =>
        data.TryGet("valuation.core", out var core) ? core : data.OfType("valuation").FirstOrDefault();

    /// <summary>
    /// Reads the rates, or returns null with the reason when there's no valuation record or it can't
    /// be read (the check reports the field problems themselves).
    /// </summary>
    public static Valuation? Load(DataStore data, out string? problem) => Load(RecordOf(data), out problem);

    public static Valuation? Load(Record? rec, out string? problem)
    {
        problem = null;
        if (rec is null) { problem = "There's no valuation record (data/valuations/core.yaml), so nothing can be scored."; return null; }
        try
        {
            var f = rec.Fields;
            var s = f.Map("species") ?? throw new FormatException("it has no species rates");
            return new Valuation
            {
                Id = rec.Id,
                Target = Int(f, "target"),
                Tolerance = Int(f, "tolerance"),
                FeatureWarning = Int(f, "feature_warning"),
                Speed = Step(s, "speed"),
                SkillPoints = Step(s, "skill_points"),
                Skills = Step(s, "skills"),
                VisionRange = Step(s, "vision_range"),
                Pools = Step(s, "pools"),
                PoolMinimum = Int(Sub(s, "pools"), "minimum_each"),
                VisionType = Ints(Sub(s, "vision_type")),
                Movement = Ints(Sub(s, "movement")),
                AttributeRate = Int(Sub(s, "attribute"), "attribute"),
                DispositionRate = Int(Sub(s, "attribute"), "disposition"),
            };
        }
        catch (FormatException ex)
        {
            problem = $"{rec.Id} can't be read: {ex.Message}.";
            return null;
        }
    }

    static Dictionary<string, object?> Sub(Dictionary<string, object?> m, string key) =>
        m.Map(key) ?? throw new FormatException($"it has no {key} rates");
    static int Int(Dictionary<string, object?> m, string key) =>
        m.TryGetValue(key, out var v) && int.TryParse(v?.ToString(), out var n) ? n : throw new FormatException($"{key} isn't a whole number");
    static StepRate Step(Dictionary<string, object?> m, string key)
    {
        var r = Sub(m, key);
        return new StepRate(Int(r, "points"), Int(r, "per"), Int(r, "above"));
    }
    static Dictionary<string, int> Ints(Dictionary<string, object?> m) =>
        m.ToDictionary(e => e.Key, e => int.TryParse(e.Value?.ToString(), out var n) ? n : throw new FormatException($"{e.Key} isn't a whole number"));
}

/// <summary>One line of a score: what was looked at, its value, and what it scored.</summary>
public sealed record ScoreLine(string Label, string Value, int Points, string Rule, string? Record, string? Field);

/// <summary>One feature counted in a score.</summary>
public sealed record ScoredFeature(string Id, string Name, int Points, string Owner, bool InSpecies);

/// <summary>
/// A problem a score turned up: "error" (a pool under the minimum), "warning" or "info". InCheck is
/// false for one the check already reports in its own words, so it isn't said twice.
/// </summary>
public sealed record ScoreProblem(string Severity, string Message, bool InCheck = true);

/// <summary>
/// A subspecies scored on its species stub and its own stub together (Matt, 2026-12-21), with the
/// line-by-line breakdown, so a total is never a mystery number.
/// </summary>
public sealed class ScoreCard
{
    public required string Subspecies { get; init; }
    public required string Species { get; init; }
    public required string Name { get; init; }
    public required bool IsDefault { get; init; }
    public List<ScoreLine> Lines { get; } = new();
    public List<ScoredFeature> Features { get; } = new();
    public List<ScoreProblem> Problems { get; } = new();
    public int Stats => Lines.Sum(l => l.Points);
    /// <summary>The features' values added up, as typed in on each feature.</summary>
    public int FeaturePoints => Features.Sum(f => f.Points);
    /// <summary>The species' feature budget (feature_points).</summary>
    public int Budget { get; init; }
    /// <summary>True when neither stub lists a feature yet, so the budget stands in for them.</summary>
    public bool UsesBudget => Features.Count == 0;
    public int Total => Stats + (UsesBudget ? Budget : FeaturePoints);
    public int Target { get; init; }
    public int Tolerance { get; init; }
    public int Drift => Total - Target;
}

/// <summary>
/// Scores species and subspecies against the valuation rates. Values can be overlaid without being
/// saved (record ID to field to value), so the editor shows a total change as you type.
/// </summary>
public static class Scorer
{
    public static IEnumerable<ScoreCard> All(DataStore data, Valuation rates) =>
        data.OfType("species")
            .SelectMany(sp => data.OfType("subspecies").Where(s => s.Get("species") == sp.Id)
                .OrderBy(s => s.Slug == sp.Slug ? 0 : 1).ThenBy(s => s.Id, StringComparer.Ordinal))
            .Select(s => Score(data, rates, s.Id)!);

    public static ScoreCard? Score(DataStore data, Valuation rates, string subspeciesId,
                                   IReadOnlyDictionary<string, Dictionary<string, string?>>? overlay = null)
    {
        if (!data.TryGet(subspeciesId, out var sub) || sub.Schema.Type != "subspecies") return null;
        string? Get(Record r, string field) =>
            overlay is not null && overlay.TryGetValue(r.Id, out var o) && o.TryGetValue(field, out var v) ? v : r.Get(field);

        var speciesId = Get(sub, "species") ?? "";
        data.TryGet(speciesId, out var species);
        var card = new ScoreCard
        {
            Subspecies = sub.Id,
            Species = speciesId,
            Name = species is null ? sub.Name : sub.Slug == species.Slug ? species.Name : $"{species.Name}: {sub.Name}",
            IsDefault = species is not null && sub.Slug == species.Slug,
            Budget = species is null ? 0 : Num(Get(species, "feature_points")) ?? 0,
            Target = rates.Target,
            Tolerance = rates.Tolerance,
        };

        void Step(Record? r, string field, string label, StepRate rate)
        {
            if (r is null) return;
            var raw = Get(r, field);
            if (Num(raw) is not { } n)
            {
                card.Problems.Add(new("error", $"{label} isn't a whole number ({raw ?? "empty"}), so it scores nothing."));
                card.Lines.Add(new(label, raw ?? "", 0, rate.Describe(), r.Id, field));
                return;
            }
            card.Lines.Add(new(label, n.ToString(), rate.Score(n), rate.Describe(), r.Id, field));
        }

        Step(species, "speed", "Speed", rates.Speed);
        Step(species, "skill_points", "Skill points", rates.SkillPoints);
        Step(sub, "skills", "Skill list", rates.Skills);
        Step(sub, "vision_range", "Vision range", rates.VisionRange);

        var vision = Get(sub, "vision_type") ?? "";
        card.Lines.Add(new("Vision type", vision, rates.VisionType.GetValueOrDefault(vision), "by type", sub.Id, "vision_type"));
        if (!rates.VisionType.ContainsKey(vision)) card.Problems.Add(new("error", $"The rates have no value for vision type {(vision == "" ? "(none)" : vision)}."));

        var pools = new[] { "stamina", "mana", "faith" }.Select(p => (p, Num(Get(sub, p)))).ToList();
        foreach (var (p, n) in pools)
            if (n is null) card.Problems.Add(new("error", $"{Cap(p)} isn't a whole number."));
            else if (n < rates.PoolMinimum) card.Problems.Add(new("error", $"{Cap(p)} is {n}; every pool needs at least {rates.PoolMinimum}."));
        var poolTotal = pools.Sum(x => x.Item2 ?? 0);
        card.Lines.Add(new("Pools", string.Join(" / ", pools.Select(x => x.Item2?.ToString() ?? "?")) + $" = {poolTotal}",
            rates.Pools.Score(poolTotal), rates.Pools.Describe() + " (total)", sub.Id, "stamina"));

        var focus = Get(sub, "attribute");
        int attrPoints = 0;
        string attrName = focus ?? "";
        if (focus is not null && data.TryGet(focus, out var target))
        {
            attrName = "+1 " + target.Name;
            attrPoints = target.Schema.Type == "disposition" ? rates.DispositionRate : rates.AttributeRate;
        }
        card.Lines.Add(new("Attribute", attrName, attrPoints, "set attribute or disposition", sub.Id, "attribute"));

        var move = Get(sub, "movement") ?? "";
        card.Lines.Add(new("Movement", move, rates.Movement.GetValueOrDefault(move), "by mode", sub.Id, "movement"));
        if (!rates.Movement.ContainsKey(move)) card.Problems.Add(new("error", $"The rates have no value for movement {(move == "" ? "(none)" : move)}."));

        void Features(Record? owner, bool inSpecies)
        {
            if (owner is null) return;
            foreach (var id in owner.Fields.StrList("features"))
            {
                if (!data.TryGet(id, out var f)) { card.Problems.Add(new("error", $"{owner.Id} lists {id}, which doesn't exist.")); continue; }
                var raw = Get(f, "points");
                var pts = Num(raw);
                if (pts is null) card.Problems.Add(new("error", $"{Get(f, "name") ?? f.Id} has no value yet ({raw ?? "empty"})."));
                else if (pts > rates.FeatureWarning)
                    card.Problems.Add(new("warning", $"{Get(f, "name") ?? f.Id} is worth {pts}; above {rates.FeatureWarning} for one feature is a warning sign."));
                card.Features.Add(new(f.Id, Get(f, "name") ?? f.Id, pts ?? 0, owner.Id, inSpecies));
            }
        }
        Features(species, true);
        Features(sub, false);

        if (!card.UsesBudget && card.FeaturePoints != card.Budget)
            card.Problems.Add(new("info", $"The features add up to {card.FeaturePoints}; the budget is {card.Budget}."));
        if (!card.UsesBudget && species is not null && species.Fields.StrList("features").Count == 0)
            card.Problems.Add(new("error", "At least one feature belongs in the species itself.", InCheck: false));
        if (Math.Abs(card.Drift) > card.Tolerance)
            card.Problems.Add(new("warning", $"Scores {card.Total}, {Math.Abs(card.Drift)} {(card.Drift > 0 ? "above" : "below")} the target of {card.Target}."));
        return card;
    }

    static int? Num(string? s) => int.TryParse(s, out var n) ? n : null;
    static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
}
