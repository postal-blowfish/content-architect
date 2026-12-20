using Domain.Source.Data;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source;

/// <summary>The whole source repository loaded into memory: data, theme and the prose tree.</summary>
public sealed class SourceRepo
{
    public required string Root { get; init; }
    public required DataStore Data { get; init; }
    public required Theme Theme { get; init; }
    public required Book Book { get; init; }
    /// <summary>Problems found while reading files (YAML errors, missing files, unclosed fences).</summary>
    public required DiagnosticBag LoadDiagnostics { get; init; }

    public string ThemePath => Path.Combine(Root, "theme.yaml");

    public static SourceRepo Load(string root)
    {
        var diags = new DiagnosticBag();
        var data = DataStore.Load(root, diags);
        var theme = Theme.Load(Path.Combine(root, "theme.yaml"), "theme.yaml", diags);
        var book = BookLoader.Load(root, diags);
        return new SourceRepo { Root = root, Data = data, Theme = theme, Book = book, LoadDiagnostics = diags };
    }

    public IEnumerable<Passage> Passages => Book.Chapters.SelectMany(c => c.Passages);
}
