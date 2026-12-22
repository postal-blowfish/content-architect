using Domain.Source;

namespace Domain.Source.Tests;

/// <summary>Helpers: the real repository root, and throwaway copies of it for tests that write files.</summary>
static class TestRepo
{
    public static string RealRoot { get; } =
        Paths.FindRoot(AppContext.BaseDirectory) ?? throw new InvalidOperationException("Repo root not found.");

    /// <summary>Copies the source files and fonts (not docs or build output) to a temp folder.</summary>
    public static string Copy()
    {
        var dest = Path.Combine(Path.GetTempPath(), "domainsrc-test-" + Guid.NewGuid().ToString("N")[..8]);
        foreach (var dir in new[] { "data", "schemas", "text", "fonts", "symbols" })
            CopyDir(Path.Combine(RealRoot, dir), Path.Combine(dest, dir));
        File.Copy(Path.Combine(RealRoot, "theme.yaml"), Path.Combine(dest, "theme.yaml"));
        return dest;
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
