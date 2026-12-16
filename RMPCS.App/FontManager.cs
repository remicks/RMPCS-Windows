using System.Windows;
using System.Windows.Media;
using RMPCS.Core;

namespace RMPCS.App;

internal static class FontManager
{
    private static readonly Uri ResourceBase = new("pack://application:,,,/");
    internal static FontFamily Family(string name)
    {
        name=FontCatalog.Normalize(name);
        if(FontCatalog.IsWindows(name))
            return new FontFamily(name=="Windows system"?"Segoe UI Variable Text, Segoe UI":name=="Segoe UI"?"Segoe UI":name+", Segoe UI");
        return new FontFamily(ResourceBase,"./Fonts/#"+name);
    }
    internal static void Apply(AppPreferences preferences)
    {
        Application.Current.Resources["UiFontFamily"] = Family(preferences.UiFont);
        Application.Current.Resources["HeadingFontFamily"] = Family(preferences.UiFont == "Windows system" ? "Windows system" : preferences.UiFont);
    }
}
