using System.Windows;
using System.Windows.Media;
using RMPCS.Core;

namespace RMPCS.App;

internal static class FontManager
{
    private static readonly Uri ResourceBase = new("pack://application:,,,/");
    private static readonly Lazy<HashSet<string>> NativeFamilies = new(() => Fonts.SystemFontFamilies
        .Where(family=>!string.IsNullOrWhiteSpace(family.Source)).Select(family=>family.Source)
        .ToHashSet(StringComparer.OrdinalIgnoreCase));
    internal static bool HasNativeFamily(string name) => NativeFamilies.Value.Contains(name);
    internal static FontFamily Family(string name)
    {
        name=FontCatalog.Normalize(name);
        if(FontCatalog.IsWindows(name))
        {
            var requested=name=="Windows system"?"Segoe UI Variable Text":name;
            return new FontFamily(HasNativeFamily(requested)?requested:"Segoe UI");
        }
        return new FontFamily(ResourceBase,"./Fonts/#"+name);
    }
    internal static void Apply(AppPreferences preferences)
    {
        Application.Current.Resources["UiFontFamily"] = Family(preferences.UiFont);
        Application.Current.Resources["HeadingFontFamily"] = Family(preferences.UiFont == "Windows system" ? "Windows system" : preferences.UiFont);
    }
}
