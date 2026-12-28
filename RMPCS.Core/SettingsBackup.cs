using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace RMPCS.Core;

public sealed record SettingsBackupDocument(string Format,int Schema,string AppVersion,DateTimeOffset CreatedUtc,string PreferencesJson,string Sha256);
public static class SettingsBackup
{
    public const int MaximumBytes=262144;
    public static string Export(AppPreferences preferences,string version,bool includeCustomCommands=false)
    {
        var clean=preferences.Normalize();if(!includeCustomCommands)clean=WithoutCustom(clean);
        // The local feed is an account-local disclosure choice, not a portable preference.
        clean=clean with{Overlay=clean.Overlay with{Temperatures=clean.Overlay.Temperatures with{ShareTemperatures=false}}};
        string json=clean.ToJson();var document=new SettingsBackupDocument("RMPCS.Settings",1,version,DateTimeOffset.UtcNow,json,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))));
        string output=JsonSerializer.Serialize(document,JsonDepth.Indented);if(Encoding.UTF8.GetByteCount(output)>MaximumBytes)throw new InvalidDataException("Settings backup exceeds the supported size.");return output;
    }
    public static AppPreferences Import(string text,bool includeCustomCommands=false)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaximumBytes)throw new InvalidDataException("Settings backup is too large.");
        SettingsBackupDocument data;
        try{data=JsonSerializer.Deserialize<SettingsBackupDocument>(text,JsonDepth.Of(4))??throw new InvalidDataException("Empty backup.");}
        catch(JsonException ex){throw new InvalidDataException("This is not a supported settings backup.",ex);}
        if(data.Format!="RMPCS.Settings"||data.Schema!=1||data.PreferencesJson is null||data.PreferencesJson.Length>65536||data.Sha256 is null||data.Sha256!=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.PreferencesJson))))throw new InvalidDataException("Backup format, version or integrity check failed. Existing settings were not changed.");
        AppPreferences prefs;try{prefs=AppPreferences.Parse(data.PreferencesJson);}catch(JsonException ex){throw new InvalidDataException("Backup preferences are invalid.",ex);}
        // Restoring data never implicitly starts network checks, low-level reads, local sharing, shortcuts or shell reservations.
        prefs=prefs with{CheckUpdatesOnLaunch=false,SidebarEnabled=false,SidebarReserveSpace=false,Overlay=prefs.Overlay with{Enabled=false,Hotkey=false,Gaming=prefs.Overlay.Gaming with{Enabled=false},Temperatures=prefs.Overlay.Temperatures with{Enabled=false,Onboard=false,ShareTemperatures=false}}};
        prefs=prefs with{TrayMenu=prefs.TrayMenu with{ConfirmPower=true}};
        return (includeCustomCommands?prefs:WithoutCustom(prefs)).Normalize();
    }
    private static AppPreferences WithoutCustom(AppPreferences prefs)=>prefs with{TrayMenu=prefs.TrayMenu with{Custom=[],Items=prefs.TrayMenu.Items.Where(i=>!i.Action.StartsWith("custom:",StringComparison.Ordinal)).ToArray()}};
    public static void SaveFile(string path,string content)
    {
        SafeFileScope.LocalFile(path);using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);DiagnosticArchive.ValidateDestination(stream,path);using var writer=new StreamWriter(stream,new UTF8Encoding(false));writer.Write(content);
    }
    public static string ReadFile(string path)
    {
        SafeFileScope.LocalFile(path);using var stream=WindowsFile.OpenLogRead(path,Path.GetDirectoryName(Path.GetFullPath(path))!,MaximumBytes);using var reader=new StreamReader(stream,new UTF8Encoding(false,true),true);return reader.ReadToEnd();
    }
}
