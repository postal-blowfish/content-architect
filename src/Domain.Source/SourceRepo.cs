using Domain.Source.Data;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source;

/// <summary>The whole source repository loaded into memory: data, theme and the prose tree.</summary>
public sealed class SourceRepo
{
    /// <summary>The project's folder: the book (text/, theme.yaml, fonts/), and its rules too when it names no ruleset.</summary>
    public required string Root { get; init; }
    /// <summary>
    /// The folder the rules come from (data/, schemas/, symbols/): the one publication.yaml's
    /// ruleset: line names, or <see cref="Root"/>. A bake from a pinned version points it at that
    /// version's files instead.
    /// </summary>
    public required string RulesetRoot { get; init; }
    /// <summary>publication.yaml's ruleset_version: the ruleset version (a git tag) the book bakes from, if it names one.</summary>
    public string? RulesetVersion { get; init; }
    /// <summary>Whether the rules live in a folder of their own, apart from the book.</summary>
    public bool HasOwnRuleset => !string.Equals(Path.GetFullPath(RulesetRoot), Path.GetFullPath(Root), StringComparison.Ordinal);
    public required DataStore Data { get; init; }
    public required Theme Theme { get; init; }
    public required Book Book { get; init; }
    /// <summary>Problems found while reading files (YAML errors, missing files, unclosed fences).</summary>
    public required DiagnosticBag LoadDiagnostics { get; init; }

    public string ThemePath => Path.Combine(Root, "theme.yaml");

    /// <param name="rulesetRoot">Read the rules from this folder instead of the one publication.yaml names (a bake from a pinned version).</param>
    public static SourceRepo Load(string root, string? rulesetRoot = null)
    {
        var diags = new DiagnosticBag();
        var (named, version) = Paths.RulesetLines(root);
        var rules = rulesetRoot ?? Paths.Ruleset(root);
        if (rulesetRoot is null && named is not null && !Directory.Exists(rules))
            diags.Error("text/publication.yaml", 0, $"ruleset: names {named}, but there's no folder there ({rules}). Clone the ruleset next to the book, or fix the line.");
        var data = DataStore.Load(root, rules, diags);
        var theme = Theme.Load(Path.Combine(root, "theme.yaml"), "theme.yaml", diags);
        var book = BookLoader.Load(root, diags);
        return new SourceRepo { Root = root, RulesetRoot = rules, RulesetVersion = version, Data = data, Theme = theme, Book = book, LoadDiagnostics = diags };
    }

    public IEnumerable<Passage> Passages => Book.All.SelectMany(c => c.Passages);
}
