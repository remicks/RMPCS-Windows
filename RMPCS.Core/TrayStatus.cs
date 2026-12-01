namespace RMPCS.Core;

/// <summary>What the tray icon shows. Ported from RustyLlama's idle/busy/failed tray icon.</summary>
public enum TrayLook { Ready, Busy, Attention, Paused }

public static class TrayStatus
{
    // A running task wins; a result that needs review stays visible until RMPCS is opened;
    // a pause shows only when nothing else needs attention, so it never hides a problem.
    public static TrayLook For(bool busy, bool attention, bool paused) =>
        busy ? TrayLook.Busy : attention ? TrayLook.Attention : paused ? TrayLook.Paused : TrayLook.Ready;

    public static string Tip(TrayLook look) => "Rusty's PC Toolkit • " + look switch
    {
        TrayLook.Busy => "Task running",
        TrayLook.Attention => "Needs review: open History",
        TrayLook.Paused => "Automatic care paused",
        _ => "Ready"
    };

    /// <summary>Only results the user should look at mark the icon; finished, stopped, skipped and deferred runs do not.</summary>
    public static bool NeedsAttention(CompletionNotice notice) => notice == CompletionNotice.NeedsReview;
}

/// <summary>A manual, persistent hold on scheduled maintenance (RustyLlama's Gaming mode, for PC care).</summary>
public static class CarePause
{
    public const string SkippedMessage = "Skipped: automatic care is paused in RMPCS. No maintenance started. Resume it from the tray menu or the navigation pane.";
    public const string UnreadableMessage = "Skipped: the automatic-care pause setting could not be read. No maintenance started.";

    /// <summary>No stored value means not paused. Anything unexpected is unknown (null), and unknown start signals skip the run.</summary>
    public static bool? Interpret(object? stored) => stored switch
    {
        null => false,
        int value when value is 0 or 1 => value == 1,
        _ => null
    };
}

/// <summary>The normal-state window rectangle in device-independent units, kept between launches.</summary>
public sealed record WindowBounds(double Left, double Top, double Width, double Height, bool Maximized)
{
    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

    public string Format() =>
        string.Join(',', new[] { Left, Top, Width, Height }.Select(v => v.ToString("0.##", Invariant))) + (Maximized ? ",max" : ",normal");

    public static WindowBounds? Parse(string? text)
    {
        if (text is null || text.Length > 120) return null;
        var parts = text.Split(',');
        if (parts.Length != 5 || parts[4] is not ("max" or "normal")) return null;
        var values = new double[4];
        for (int i = 0; i < 4; i++)
            if (!double.TryParse(parts[i], System.Globalization.NumberStyles.Float, Invariant, out values[i]) || !double.IsFinite(values[i])) return null;
        // Reject sizes no real window has; on-screen placement is corrected against the monitor work area when shown.
        if (values[2] is < 300 or > 20000 || values[3] is < 200 or > 20000 || Math.Abs(values[0]) > 40000 || Math.Abs(values[1]) > 40000) return null;
        return new(values[0], values[1], values[2], values[3], parts[4] == "max");
    }
}
