namespace RMPCS.Core;
/// <summary>A navigation entry: a group (Page is null) or a page with a Segoe Fluent/MDL2 icon glyph.</summary>
public sealed record FunctionNode(string Label, string? Page, IReadOnlyList<FunctionNode> Children, string? Icon = null)
{
    /// <summary>Group headers are shown in capitals, like RustyLlama's navigation.</summary>
    public string Caption => Label.ToUpperInvariant();
}
public static class FunctionTree
{
    private static FunctionNode Leaf(string key, string icon) => new(PageCatalog.All.Single(p => p.Key == key).Label, key, [], icon);
    public static IReadOnlyList<FunctionNode> Roots { get; } = new[] {
        new FunctionNode("System", null, [Leaf("Health", ""), Leaf("Apps", "")]),
        new("Monitoring", null, [Leaf("Overlay", "")]),
        new("PC care", null, [Leaf("Maintenance", ""), Leaf("Drives", ""), Leaf("FileCleanup", "")]),
        new("Startup & automation", null, [Leaf("Startup", ""), Leaf("Automation", "")]),
        new("Diagnostics & recovery", null, [Leaf("Diagnostics", ""), Leaf("Protection", ""), Leaf("History", "")]),
        new("Personalization & support", null, [Leaf("Settings", ""), Leaf("Help", "")]) };
}
