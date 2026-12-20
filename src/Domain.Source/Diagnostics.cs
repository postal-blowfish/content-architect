namespace Domain.Source;

public enum Severity { Error, Warning, Info }

/// <summary>One finding from loading or checking the source. Line is 1-based; 0 means "whole file".</summary>
public sealed record Diagnostic(Severity Severity, string File, int Line, string Message)
{
    public override string ToString()
    {
        var where = Line > 0 ? $"{File}:{Line}" : File;
        var tag = Severity switch { Severity.Error => "error", Severity.Warning => "warning", _ => "info" };
        return $"{where}: {tag}: {Message}";
    }
}

public sealed class DiagnosticBag : List<Diagnostic>
{
    public void Error(string file, int line, string message) => Add(new(Severity.Error, file, line, message));
    public void Warn(string file, int line, string message) => Add(new(Severity.Warning, file, line, message));
    public void Info(string file, int line, string message) => Add(new(Severity.Info, file, line, message));
    public bool HasErrors => this.Any(d => d.Severity == Severity.Error);
    public int ErrorCount => this.Count(d => d.Severity == Severity.Error);
    public int WarningCount => this.Count(d => d.Severity == Severity.Warning);
}
