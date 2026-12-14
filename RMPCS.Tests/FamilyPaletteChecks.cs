using System.Text;
using RMPCS.Core;

internal static class FamilyPaletteChecks
{
    public static void Run(Action<bool, string> check)
    {
        static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);
        static bool Rejected(byte[] bytes)
        {
            try { FamilyPalette.Parse(bytes); return false; }
            catch (FormatException) { return true; }
        }
        const string shared = """{"format":"family-palette","version":1,"accent":"#12aBcD"}""";
        check(FamilyPalette.Parse(Bytes(shared)) == "#12ABCD", "palette interoperability accepts a shared v1 document");
        const string bom = "\uFEFF";
        var atLimit = bom + shared + new string(' ', FamilyPalette.MaximumBytes - Bytes(bom + shared).Length);
        check(FamilyPalette.Parse(Bytes(atLimit)) == "#12ABCD" && Rejected(Bytes(atLimit + " ")), "optional UTF-8 BOM counts toward the palette size limit");
        check(Encoding.UTF8.GetString(FamilyPalette.Export("#12abcd")) ==
            """{"format":"family-palette","version":1,"accent":"#12ABCD"}""", "palette export contains only schema and accent");
        foreach (var bad in new[]
        {
            shared.Replace("family-palette", "other"),
            shared.Replace("version\":1", "version\":2"),
            shared.Replace("#12aBcD", "#１２aBcD"),
            shared.Replace("#12aBcD", "#123"),
            shared.Replace("}", ",\"accent\":\"#FFFFFF\"}"),
            shared.Replace("}", ",\"path\":\"settings.json\"}"),
            shared[..^1]
        }) check(Rejected(Bytes(bad)), "malformed, unexpected, duplicate or unsupported palettes are rejected");
        check(Rejected(Bytes(shared + new string(' ', 4096))), "oversized palettes are rejected before parsing");
        using var stream = new MemoryStream(Bytes(shared));
        check(FamilyPalette.Read(stream) == "#12ABCD", "bounded stream input round-trips a family palette");
    }
}
