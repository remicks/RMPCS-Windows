namespace RMPCS.Core;

// v1.0.7 confirmations: the first paragraph of a confirmation is the question ("Move 3 files to the Recycle Bin?")
// and becomes the dialog heading; the rest explains it. Long or multi-line first paragraphs stay in the body.
public static class ConfirmText
{
    public const string FallbackHeading = "Please confirm";
    public const int MaximumHeading = 140;

    public static (string Heading, string Body) Split(string text)
    {
        text = (text ?? "").Trim();
        int gap = text.IndexOf("\n\n", StringComparison.Ordinal);
        string first = gap < 0 ? text : text[..gap];
        if (first.Length == 0 || first.Length > MaximumHeading || first.Contains('\n')) return (FallbackHeading, text);
        return (first, gap < 0 ? "" : text[(gap + 2)..].TrimStart());
    }
}
