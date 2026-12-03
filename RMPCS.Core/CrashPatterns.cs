using System.Text;

namespace RMPCS.Core;

// v0.15.6 crash grouping: repeated app crashes grouped by app and faulting module, plus modules that several different
// apps crashed in (a shared component such as a graphics driver), each with a plain-language hint. Hints are starting
// points, not a diagnosis.
public sealed record CrashGroup(string App, string Module, int Times, DateTime LatestUtc, string Hint);
public sealed record SharedModule(string Module, int Apps, int Times, string Hint);

public static class CrashPatterns
{
    private static readonly (string[] Modules, string Hint)[] Hints =
    [
        (["nvwgf2umx.dll", "nvwgf2um.dll", "nvd3dumx.dll", "nvoglv64.dll", "nvlddmkm.sys", "nvcuda64.dll"], "NVIDIA graphics driver: install the current driver from NVIDIA or the PC maker."),
        (["atidxx64.dll", "atiumd64.dll", "amdxx64.dll", "atio6axx.dll", "amdxc64.dll", "atikmdag.sys"], "AMD graphics driver: install the current driver from AMD or the PC maker."),
        (["igd10iumd64.dll", "igd12umd64.dll", "igdumdim64.dll", "ig9icd64.dll", "igc64.dll", "igxelpicd64.dll"], "Intel graphics driver: install the current driver from Intel or the PC maker."),
        (["d3d11.dll", "d3d12.dll", "d3d12core.dll", "dxgi.dll", "d3d9.dll"], "DirectX graphics: often a graphics driver or game overlay; update the graphics driver first."),
        (["kernelbase.dll"], "The app stopped on an error it didn't handle; update or repair the app."),
        (["ntdll.dll"], "Inside a core Windows library, usually caused by the app itself or an add-on loaded into it; update or repair the app."),
        (["ucrtbase.dll", "msvcrt.dll", "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll"], "C/C++ runtime: update the app, or repair the Microsoft Visual C++ Redistributable in Installed apps."),
        (["clr.dll", "coreclr.dll", "mscorwks.dll", "clrjit.dll"], ".NET runtime: update the app; repairing .NET from Installed apps can help."),
        (["combase.dll", "ole32.dll", "rpcrt4.dll"], "A Windows component the app talks through; usually fixed by updating the app or Windows."),
        (["explorerframe.dll", "shell32.dll", "windows.storage.dll"], "File Explorer or a shell extension: recently added context-menu or cloud-storage add-ons are common causes."),
        (["audioses.dll", "audioeng.dll", "xaudio2_9.dll"], "Windows audio: updating the audio driver can help."),
    ];

    public static string Hint(string module, string app)
    {
        string name = module.Trim().ToLowerInvariant();
        if (name.Length == 0 || name == "unknown") return "No module was recorded.";
        foreach (var (modules, hint) in Hints) if (modules.Contains(name)) return hint;
        if (name.Equals(Path.GetFileName(app), StringComparison.OrdinalIgnoreCase)) return "The app's own code: update or reinstall the app, or report it to its maker.";
        return "An add-on, driver or part of the app; searching for the module name with the app name usually finds the owner.";
    }

    private static string Module(CrashEvent e) => e.Detail.StartsWith("module ", StringComparison.Ordinal) ? e.Detail[7..] : e.Detail;

    public static IReadOnlyList<CrashGroup> Groups(IEnumerable<CrashEvent> events, int minimum = 2) =>
        events.Where(e => e.Kind == "crash").GroupBy(e => (App: e.Name.ToLowerInvariant(), Module: Module(e).ToLowerInvariant()))
            .Where(g => g.Count() >= minimum)
            .Select(g => { var last = g.MaxBy(e => e.At)!; string module = Module(last); return new CrashGroup(last.Name, module, g.Count(), last.At, Hint(module, last.Name)); })
            .OrderByDescending(g => g.Times).ThenByDescending(g => g.LatestUtc).ToArray();

    public static IReadOnlyList<SharedModule> Shared(IEnumerable<CrashEvent> events) =>
        events.Where(e => e.Kind == "crash" && Module(e) is { Length: > 0 } m && !m.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => Module(e).ToLowerInvariant())
            .Select(g => (Module: Module(g.First()), Apps: g.Select(e => e.Name.ToLowerInvariant()).Distinct().Count(), Times: g.Count()))
            .Where(m => m.Apps >= 2 && !m.Module.Equals("kernelbase.dll", StringComparison.OrdinalIgnoreCase) && !m.Module.Equals("ntdll.dll", StringComparison.OrdinalIgnoreCase))
            .Select(m => new SharedModule(m.Module, m.Apps, m.Times, Hint(m.Module, "")))
            .OrderByDescending(m => m.Apps).ThenByDescending(m => m.Times).ToArray();

    public static string Format(IReadOnlyList<CrashEvent> events)
    {
        var groups = Groups(events); var shared = Shared(events);
        if (groups.Count == 0 && shared.Count == 0) return "";
        var text = new StringBuilder("Repeated crash patterns:\n");
        foreach (var m in shared.Take(5)) text.AppendLine($"  • {m.Apps} different apps crashed in {m.Module} ({m.Times} times). {m.Hint}");
        foreach (var g in groups.Take(8)) text.AppendLine($"  • {g.App} crashed in {g.Module} ×{g.Times}, latest {g.LatestUtc.ToLocalTime():g}. {g.Hint}");
        return text.ToString();
    }
}
