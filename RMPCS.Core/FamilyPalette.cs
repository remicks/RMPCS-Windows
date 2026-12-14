using System.Text.Json;

namespace RMPCS.Core;

public static class FamilyPalette
{
    public const int MaximumBytes = 4096;
    private const string Format = "family-palette";

    private static bool IsAccent(string? value) => value is { Length: 7 } && value[0] == '#' &&
        value.Skip(1).All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f');

    public static string Parse(ReadOnlyMemory<byte> json)
    {
        if (json.IsEmpty || json.Length > MaximumBytes)
            throw new FormatException("A palette file must be between 1 and 4096 bytes.");
        try
        {
            if (json.Span.StartsWith("\uFEFF"u8)) json = json[3..];
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 2 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new FormatException("Expected a palette object.");
            string? accent = null;
            bool format = false, version = false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "format" when !format && property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() == Format:
                        format = true; break;
                    case "version" when !version && property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int number) && number == 1:
                        version = true; break;
                    case "accent" when accent is null && property.Value.ValueKind == JsonValueKind.String && IsAccent(property.Value.GetString()):
                        accent = property.Value.GetString(); break;
                    default:
                        throw new FormatException("Unsupported, invalid, duplicate or unexpected palette field.");
                }
            }
            if (!format || !version || accent is null)
                throw new FormatException("A version 1 family palette requires format, version and a #RRGGBB accent.");
            return accent.ToUpperInvariant();
        }
        catch (JsonException ex) { throw new FormatException("The palette file is not valid JSON.", ex); }
    }

    public static byte[] Export(string accent)
    {
        if (!IsAccent(accent)) throw new FormatException("Use a six-digit hexadecimal accent.");
        return JsonSerializer.SerializeToUtf8Bytes(new { format = Format, version = 1, accent = accent.ToUpperInvariant() });
    }

    public static string Read(Stream stream)
    {
        var buffer = new byte[MaximumBytes + 1];
        var size = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return Parse(buffer.AsMemory(0, size));
    }
}
