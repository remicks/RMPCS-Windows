using System.Text.Json;

namespace RMPCS.Core;

// Shared, cached serializer options (creating JsonSerializerOptions per call rebuilds its metadata cache).
internal static class JsonDepth
{
    private static readonly JsonSerializerOptions[] Cache = Enumerable.Range(0, 17).Select(d => new JsonSerializerOptions { MaxDepth = Math.Max(1, d) }).ToArray();
    public static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    public static JsonSerializerOptions Of(int maxDepth) => Cache[Math.Clamp(maxDepth, 1, Cache.Length - 1)];
}
