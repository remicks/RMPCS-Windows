using SuiteAppearance;
namespace RMPCS.Core;

public static class FontCatalog
{
    public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(SuiteAppearanceCatalog.BundledFonts.Concat(SuiteAppearanceCatalog.WindowsFonts).ToArray());
    public static IReadOnlyList<string> LicenseIds { get; } = Array.AsReadOnly(new[] { "barlow", "rajdhani", "atkinsonhyperlegible", "lato", "poppins", "hind", "ptsans", "oxygen", "outfit", "sora", "ibmplexsans", "sourcesans3", "montserrat", "spacegrotesk", "Inter", "BowlbyOne", "RubikMonoOne", "Bungee", "Chicle", "Shrikhand" });
    public static bool IsWindows(string name) => SuiteAppearanceCatalog.WindowsFonts.Contains(name,StringComparer.Ordinal);
    public static string Normalize(string? value) => Names.Contains(value, StringComparer.Ordinal) ? value! : "Barlow";
}
