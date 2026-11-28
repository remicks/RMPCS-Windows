using System.Security.Cryptography;
namespace RMPCS.Core;

// Tray menu actions (v0.13.12). Built-in actions are a fixed catalog: programs resolve only to
// absolute System32/Windows paths with fixed arguments, settings pages are fixed URIs, and
// native/app actions are fixed handlers. Custom commands are user-entered and are always
// launched as the signed-in user (never with RMPCS's administrator rights).
public enum TrayActionKind { Program, Uri, Native, App, Custom }
public enum TrayConfirm { Never, Power, Always }

public sealed record TrayActionDefinition(string Key, string Label, string Category, TrayActionKind Kind, string Target, string Arguments = "", TrayConfirm Confirm = TrayConfirm.Never)
{
    public string Display => $"{Label} · {Category}";
    public override string ToString() => Display;
}
public sealed record TrayCustomCommand(string Id, string Name, string Path, string Arguments);
public sealed record TrayMenuEntry(string Action, string Submenu);

public sealed record TrayMenuPreferences
{
    public bool Enabled { get; init; } = true;
    public bool ConfirmPower { get; init; } = true;
    public TrayMenuEntry[] Items { get; init; } = TrayActions.Recommended();
    public TrayCustomCommand[] Custom { get; init; } = [];
    public TrayMenuPreferences Normalize()
    {
        var custom = (Custom ?? []).Where(c => c is not null).Select(TrayActions.CleanCustom).OfType<TrayCustomCommand>().DistinctBy(c => c.Id).Take(TrayActions.MaximumCustom).ToArray();
        var ids = custom.Select(c => "custom:" + c.Id).ToHashSet(StringComparer.Ordinal);
        var items = (Items ?? []).Where(i => i is not null && (TrayActions.Find(i.Action) is not null || ids.Contains(i.Action)))
            .Select(i => new TrayMenuEntry(i.Action, TrayActions.CleanSubmenu(i.Submenu))).DistinctBy(i => i.Action).Take(TrayActions.MaximumItems).ToArray();
        return this with { Items = items, Custom = custom };
    }
    // Records compare arrays by reference. Preference saving and undo rely on value equality,
    // so tray menus compare by content.
    public bool Equals(TrayMenuPreferences? other) => other is not null && Enabled == other.Enabled && ConfirmPower == other.ConfirmPower &&
        (Items ?? []).SequenceEqual(other.Items ?? []) && (Custom ?? []).SequenceEqual(other.Custom ?? []);
    public override int GetHashCode()
    {
        var hash = new HashCode(); hash.Add(Enabled); hash.Add(ConfirmPower);
        foreach (var item in Items ?? []) hash.Add(item);
        foreach (var command in Custom ?? []) hash.Add(command);
        return hash.ToHashCode();
    }
}

public abstract record TrayMenuNode;
public sealed record TrayMenuAction(TrayActionDefinition Action) : TrayMenuNode;
public sealed record TrayMenuGroup(string Name, IReadOnlyList<TrayActionDefinition> Actions) : TrayMenuNode;

public static class TrayActions
{
    public const int MaximumItems = 40, MaximumCustom = 16, MaximumName = 48, MaximumSubmenu = 32, MaximumPath = 260, MaximumArguments = 512;
    public static readonly string[] Categories = ["RMPCS", "Windows tools", "System & admin tools", "Control Panel", "Settings pages", "Folders", "Power & session", "Quick actions"];
    private static TrayActionDefinition P(string key, string label, string category, string target, string args = "", TrayConfirm confirm = TrayConfirm.Never) => new(key, label, category, TrayActionKind.Program, target, args, confirm);
    private static TrayActionDefinition U(string key, string label, string uri) => new(key, label, "Settings pages", TrayActionKind.Uri, uri);
    private static TrayActionDefinition N(string key, string label, string category, TrayConfirm confirm = TrayConfirm.Never) => new(key, label, category, TrayActionKind.Native, key, "", confirm);
    private static TrayActionDefinition A(string key, string label) => new(key, label, "RMPCS", TrayActionKind.App, key);
    private static TrayActionDefinition F(string key, string label, string shellFolder) => P(key, label, "Folders", "Windows:explorer.exe", shellFolder);
    private static TrayActionDefinition C(string key, string label, string args) => P(key, label, "Control Panel", "System32:control.exe", args);

    public static IReadOnlyList<TrayActionDefinition> Catalog { get; } = Array.AsReadOnly(new[] {
        A("app.health", "Check my PC"), A("app.maintenance", "Clean up & repair"), A("app.startup", "Startup apps"), A("app.drives", "Drive care"),A("app.filecleanup","Disk cleanup"),
        A("app.diagnostics", "Troubleshooting"), A("app.history", "History"), A("app.settings", "RMPCS settings"), A("app.help", "RMPCS help"),
        A("app.updates", "Check for RMPCS updates"), A("app.wizard", "Run setup wizard"), A("app.logs", "Open RMPCS logs folder"),

        P("win.taskmgr", "Task Manager", "Windows tools", "System32:taskmgr.exe"), P("win.explorer", "File Explorer", "Windows tools", "Windows:explorer.exe"),
        P("win.cmd", "Command Prompt", "Windows tools", "System32:cmd.exe"), P("win.powershell", "Windows PowerShell", "Windows tools", @"System32:WindowsPowerShell\v1.0\powershell.exe"),
        P("win.notepad", "Notepad", "Windows tools", "System32:notepad.exe"), P("win.calc", "Calculator", "Windows tools", "System32:calc.exe"),
        new("win.snip", "Snipping Tool (screen snip)", "Windows tools", TrayActionKind.Uri, "ms-screenclip:"), P("win.charmap", "Character Map", "Windows tools", "System32:charmap.exe"),
        P("win.osk", "On-Screen Keyboard", "Windows tools", "System32:osk.exe"), P("win.magnify", "Magnifier", "Windows tools", "System32:magnify.exe"),
        P("win.mstsc", "Remote Desktop Connection", "Windows tools", "System32:mstsc.exe"), P("win.run", "Run dialog", "Windows tools", "Windows:explorer.exe", "shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}"),

        P("sys.devmgmt", "Device Manager", "System & admin tools", "System32:devmgmt.msc"), P("sys.diskmgmt", "Disk Management", "System & admin tools", "System32:diskmgmt.msc"),
        P("sys.compmgmt", "Computer Management", "System & admin tools", "System32:compmgmt.msc"), P("sys.services", "Services", "System & admin tools", "System32:services.msc"),
        P("sys.eventvwr", "Event Viewer", "System & admin tools", "System32:eventvwr.msc"), P("sys.taskschd", "Task Scheduler", "System & admin tools", "System32:taskschd.msc"),
        P("sys.resmon", "Resource Monitor", "System & admin tools", "System32:resmon.exe"), P("sys.perfmon", "Performance Monitor", "System & admin tools", "System32:perfmon.exe"),
        P("sys.reliability", "Reliability Monitor", "System & admin tools", "System32:perfmon.exe", "/rel"), P("sys.msinfo", "System Information", "System & admin tools", "System32:msinfo32.exe"),
        P("sys.regedit", "Registry Editor", "System & admin tools", "Windows:regedit.exe"), P("sys.msconfig", "System Configuration", "System & admin tools", "System32:msconfig.exe"),
        P("sys.cleanmgr", "Disk Cleanup", "System & admin tools", "System32:cleanmgr.exe"), P("sys.dfrgui", "Defragment and Optimize Drives", "System & admin tools", "System32:dfrgui.exe"),
        P("sys.mdsched", "Windows Memory Diagnostic", "System & admin tools", "System32:MdSched.exe"), P("sys.dxdiag", "DirectX Diagnostic Tool", "System & admin tools", "System32:dxdiag.exe"),

        P("cpl.control", "Control Panel", "Control Panel", "System32:control.exe"), C("cpl.programs", "Programs and Features", "appwiz.cpl"),
        C("cpl.network", "Network Connections", "ncpa.cpl"), C("cpl.sound", "Sound (classic)", "mmsys.cpl"), C("cpl.power", "Power Options", "powercfg.cpl"),
        C("cpl.mouse", "Mouse (classic)", "main.cpl"), C("cpl.internet", "Internet Options", "inetcpl.cpl"), C("cpl.credentials", "Credential Manager", "/name Microsoft.CredentialManager"),
        C("cpl.fonts", "Fonts", "fonts"), P("cpl.system", "Advanced System Properties", "Control Panel", "System32:SystemPropertiesAdvanced.exe"),
        P("cpl.envvars", "Environment Variables", "Control Panel", "System32:rundll32.exe", "sysdm.cpl,EditEnvironmentVariables"),

        U("set.home", "Windows Settings", "ms-settings:"), U("set.update", "Windows Update", "ms-settings:windowsupdate"), U("set.display", "Display", "ms-settings:display"),
        U("set.sound", "Sound", "ms-settings:sound"), U("set.bluetooth", "Bluetooth & devices", "ms-settings:bluetooth"), U("set.network", "Network & internet", "ms-settings:network"),
        U("set.apps", "Installed apps", "ms-settings:appsfeatures"), U("set.startup", "Startup apps (Windows)", "ms-settings:startupapps"), U("set.storage", "Storage", "ms-settings:storagesense"),
        U("set.power", "Power & battery", "ms-settings:powersleep"), U("set.personalization", "Personalization", "ms-settings:personalization"), U("set.notifications", "Notifications", "ms-settings:notifications"),
        U("set.defaultapps", "Default apps", "ms-settings:defaultapps"), U("set.privacy", "Privacy & security", "ms-settings:privacy"), U("set.troubleshoot", "Troubleshoot", "ms-settings:troubleshoot"),
        U("set.datetime", "Date & time", "ms-settings:dateandtime"), new("set.security", "Windows Security", "Settings pages", TrayActionKind.Uri, "windowsdefender:"),

        F("dir.thispc", "This PC", "shell:MyComputerFolder"), F("dir.downloads", "Downloads", "shell:Downloads"), F("dir.documents", "Documents", "shell:Personal"),
        F("dir.desktop", "Desktop", "shell:Desktop"), F("dir.pictures", "Pictures", "shell:My Pictures"), F("dir.recycle", "Recycle Bin folder", "shell:RecycleBinFolder"),
        F("dir.startup", "Startup folder", "shell:Startup"), F("dir.appdata", "AppData (Roaming)", "shell:AppData"), F("dir.localappdata", "AppData (Local)", "shell:Local AppData"),
        N("dir.temp", "Temporary files folder", "Folders"), F("dir.programfiles", "Program Files", "shell:ProgramFiles"),

        N("power.lock", "Lock PC", "Power & session"), N("power.displayoff", "Turn off display", "Power & session"),
        N("power.sleep", "Sleep", "Power & session", TrayConfirm.Power), N("power.hibernate", "Hibernate", "Power & session", TrayConfirm.Power),
        P("power.signout", "Sign out", "Power & session", "System32:shutdown.exe", "/l", TrayConfirm.Power),
        P("power.restart", "Restart", "Power & session", "System32:shutdown.exe", "/r /t 0", TrayConfirm.Power),
        P("power.shutdown", "Shut down", "Power & session", "System32:shutdown.exe", "/s /t 0", TrayConfirm.Power),

        N("quick.recyclebin", "Empty Recycle Bin", "Quick actions", TrayConfirm.Always), N("quick.clipboard", "Clear clipboard", "Quick actions"),
        N("quick.desktop", "Show desktop", "Quick actions"), N("quick.mute", "Mute / unmute sound", "Quick actions"), N("quick.playpause", "Play / pause media", "Quick actions")
    });
    public static TrayActionDefinition? Find(string? key) => key is null ? null : Catalog.FirstOrDefault(a => a.Key == key);

    public static TrayMenuEntry[] Recommended() => [
        new("win.taskmgr", "Windows tools"), new("win.explorer", "Windows tools"), new("cpl.control", "Windows tools"), new("set.home", "Windows tools"),
        new("quick.recyclebin", "Quick actions"), new("power.lock", "Quick actions"), new("power.displayoff", "Quick actions"),
        new("power.sleep", "Power & session"), new("power.signout", "Power & session"), new("power.restart", "Power & session"), new("power.shutdown", "Power & session")];

    public static string Clean(string? text, int limit)
    {
        string clean = new string((text ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator)).ToArray()).Trim();
        return clean.Length > limit ? clean[..limit].TrimEnd() : clean;
    }
    public static string CleanSubmenu(string? name) => Clean(name, MaximumSubmenu);
    public static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();

    // Custom targets: an absolute local path (C:\...) or an https:// link. No UNC/network, device,
    // relative or extended paths, quotes or control characters. Arguments are passed verbatim to the
    // program and are not allowed for links.
    public static string? ValidateCustom(string? name, string? path, string? arguments)
    {
        string n = Clean(name, MaximumName + 1), p = (path ?? "").Trim(), a = (arguments ?? "").Trim();
        if (n.Length == 0) return "Enter a name for the menu item.";
        if (n.Length > MaximumName) return $"Use a name of at most {MaximumName} characters.";
        if (p.Length == 0) return "Enter a program, file, folder or https:// link.";
        if (p.Length > MaximumPath) return $"The path is longer than {MaximumPath} characters.";
        if (p.Any(char.IsControl) || p.Contains('"') || a.Any(char.IsControl)) return "Paths and arguments cannot contain quotes, line breaks or control characters.";
        if (a.Length > MaximumArguments) return $"Arguments are longer than {MaximumArguments} characters.";
        if (p.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(p, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6)) return "Enter a valid https:// link without a user name or password.";
            return a.Length == 0 ? null : "Links cannot have arguments.";
        }
        if (p.Contains("://")) return "Only https:// links are supported.";
        if (p.Length < 3 || !char.IsAsciiLetter(p[0]) || p[1] != ':' || p[2] != '\\' || p.StartsWith(@"\\", StringComparison.Ordinal)) return @"Use a full local path such as C:\Tools\app.exe. Network (\\server) and relative paths are not supported.";
        if (p.Contains(@"\..\") || p.EndsWith(@"\..", StringComparison.Ordinal) || p.IndexOfAny(['<', '>', '|', '?', '*']) >= 0 || p.IndexOf(':', 2) >= 0) return "The path contains characters Windows does not allow in file names.";
        return null;
    }
    public static TrayCustomCommand? CleanCustom(TrayCustomCommand value)
    {
        if (value.Id is null || value.Id.Length != 12 || !value.Id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f')) return null;
        return ValidateCustom(value.Name, value.Path, value.Arguments) is null ? new(value.Id, Clean(value.Name, MaximumName), value.Path.Trim(), (value.Arguments ?? "").Trim()) : null;
    }
    public static TrayActionDefinition Definition(TrayCustomCommand command) => new("custom:" + command.Id, command.Name, "My custom commands", TrayActionKind.Custom, command.Path, command.Arguments);
    public static TrayActionDefinition? Resolve(string action, IReadOnlyList<TrayCustomCommand> custom) =>
        Find(action) ?? custom.Where(c => "custom:" + c.Id == action).Select(Definition).FirstOrDefault();

    // Top-level items stay in order; each submenu appears where its first item was placed.
    public static IReadOnlyList<TrayMenuNode> Layout(TrayMenuPreferences menu)
    {
        var normal = menu.Normalize(); var nodes = new List<TrayMenuNode>(); var groups = new Dictionary<string, List<TrayActionDefinition>>(StringComparer.OrdinalIgnoreCase);
        if (!normal.Enabled) return nodes;
        foreach (var entry in normal.Items)
        {
            var action = Resolve(entry.Action, normal.Custom); if (action is null) continue;
            if (entry.Submenu.Length == 0) { nodes.Add(new TrayMenuAction(action)); continue; }
            if (!groups.TryGetValue(entry.Submenu, out var list)) { list = []; groups[entry.Submenu] = list; nodes.Add(new TrayMenuGroup(entry.Submenu, list)); }
            list.Add(action);
        }
        return nodes;
    }
    public static bool NeedsConfirmation(TrayActionDefinition action, bool confirmPower) => action.Confirm == TrayConfirm.Always || action.Confirm == TrayConfirm.Power && confirmPower;
}
