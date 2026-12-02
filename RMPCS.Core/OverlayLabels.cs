using System.Text.Json;
namespace RMPCS.Core;

// Labels are presentation only. Metric and provider identities must never use them.
public static class OverlayLabels
{
    public const int MaxLength = 48;
    public static string Clean(string? text) => TemperaturePolicy.Clean(text ?? "", MaxLength).Trim();
    public static Dictionary<string, string> Parse(string? json)
    {
        if (json is null || json.Length > 32768) return new(StringComparer.Ordinal);
        try { return Normalize(JsonSerializer.Deserialize<Dictionary<string, string>>(json, new JsonSerializerOptions { MaxDepth = 3 })); }
        catch (JsonException) { return new(StringComparer.Ordinal); }
    }
    public static string Save(IReadOnlyDictionary<string, string>? labels) => JsonSerializer.Serialize(Normalize(labels).OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => p.Value));
    public static Dictionary<string, string> Normalize(IReadOnlyDictionary<string, string>? labels)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (labels is null) return result;
        foreach (var (key, value) in labels)
        {
            if (!WidgetLayout.ValidKey(key)) continue;
            string clean = Clean(value);
            if (clean.Length > 0) result[key] = clean;
            if (result.Count == 64) break;
        }
        return result;
    }
}
