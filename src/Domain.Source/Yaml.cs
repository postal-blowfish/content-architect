using System.Collections;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Domain.Source;

/// <summary>Loads YAML into plain dictionaries, lists and strings (key order is kept).</summary>
public static class Yaml
{
    static readonly IDeserializer Deserializer = new DeserializerBuilder().Build();

    public static Dictionary<string, object?> LoadMap(string text)
    {
        var raw = Deserializer.Deserialize<object?>(text);
        if (raw is null) return new();
        return Normalize(raw) as Dictionary<string, object?>
            ?? throw new FormatException("Expected a YAML mapping at the top level.");
    }

    /// <summary>Loads a YAML file, reporting a parse error as a diagnostic instead of throwing.</summary>
    public static Dictionary<string, object?>? TryLoadFile(string path, string displayPath, DiagnosticBag diags)
    {
        try
        {
            return LoadMap(File.ReadAllText(path));
        }
        catch (YamlException ex)
        {
            diags.Error(displayPath, (int)ex.Start.Line, $"YAML: {ex.InnerException?.Message ?? ex.Message}");
        }
        catch (FormatException ex)
        {
            diags.Error(displayPath, 0, ex.Message);
        }
        return null;
    }

    public static object? Normalize(object? value) => value switch
    {
        IDictionary<object, object?> map => map
            .ToDictionary(e => e.Key.ToString()!, e => Normalize(e.Value)),
        IDictionary map => map.Keys.Cast<object>()
            .ToDictionary(k => k.ToString()!, k => Normalize(map[k])),
        IList list when value is not string => list.Cast<object?>().Select(Normalize).ToList(),
        _ => value,
    };

    public static string? Str(this Dictionary<string, object?> map, string key) =>
        map.TryGetValue(key, out var v) && v is string s ? s : null;

    public static List<string> StrList(this Dictionary<string, object?> map, string key) =>
        map.TryGetValue(key, out var v) && v is List<object?> l
            ? l.Select(x => x?.ToString() ?? "").ToList()
            : new();

    public static Dictionary<string, object?>? Map(this Dictionary<string, object?> map, string key) =>
        map.TryGetValue(key, out var v) ? v as Dictionary<string, object?> : null;
}
