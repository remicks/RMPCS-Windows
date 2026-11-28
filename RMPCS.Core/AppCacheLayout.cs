namespace RMPCS.Core;
public static class AppCacheLayout
{
    public static IReadOnlyList<string> RelativeFolders(string kind)=>kind switch
    {"chromium" or "electron"=>[@"Cache\Cache_Data","Code Cache","GPUCache"],"firefox"=>[@"cache2\entries"],_=>throw new InvalidDataException("Unreviewed app-cache layout.")};
}
