namespace RMPCS.Core;
public static class AppCacheLayout
{
    public static string Explanation(string kind)=>kind switch
    {
        "chromium" or "electron"=>"Web cache contains downloaded app/page resources; Code Cache contains compiled scripts; GPUCache contains rendering data. These are regenerated, so the next launch/page loads may be slower. Cached offline resources can be lost. Only Cache\\Cache_Data, Code Cache and GPUCache are eligible. Cookies, history, Login Data, Local Storage, IndexedDB, Service Worker, extensions, settings, workspaces and downloads are excluded.",
        "firefox"=>"Firefox cache2\\entries stores downloaded page resources. It rebuilds, so page loads may be slower and cached offline resources can be lost. Cookies, history, saved logins, extensions, settings, session recovery and downloads are excluded.",
        _=>throw new InvalidDataException("Unreviewed app-cache layout.")
    };
    public static IReadOnlyList<string> RelativeFolders(string kind)=>kind switch
    {"chromium" or "electron"=>[@"Cache\Cache_Data","Code Cache","GPUCache"],"firefox"=>[@"cache2\entries"],_=>throw new InvalidDataException("Unreviewed app-cache layout.")};
}
