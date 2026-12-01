using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RMPCS.Core;

namespace RMPCS.App;

// Status variants of the tray icon (ported from RustyLlama): the RMPCS shield with a small badge in the
// lower-right corner. Fixed badge colours keep each state recognisable in every theme and accent.
internal static class TrayIconFactory
{
    internal static Color? BadgeColor(TrayLook look) => look switch
    {
        TrayLook.Busy => Color.FromRgb(0x2F, 0x80, 0xED),      // blue: a task is running
        TrayLook.Attention => Color.FromRgb(0xE5, 0x48, 0x4D), // red: a run needs review
        TrayLook.Paused => Color.FromRgb(0x6B, 0x72, 0x80),    // grey: automatic care is paused
        _ => null
    };

    /// <summary>Returns a new HICON the caller must destroy, or IntPtr.Zero if it could not be drawn.</summary>
    public static IntPtr Create(TrayLook look, int size = 32)
    {
        var decoder = BitmapDecoder.Create(new Uri(Path.Combine(AppContext.BaseDirectory, "RMPCS.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapSource frame = decoder.Frames.OrderBy(f => Math.Abs(f.PixelWidth - size)).ThenByDescending(f => f.Format.BitsPerPixel).First();
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(frame, new Rect(0, 0, size, size));
            if (BadgeColor(look) is Color fill) DrawBadge(dc, look, fill, size);
        }
        var target = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var straight = new FormatConvertedBitmap(target, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[size * size * 4];
        straight.CopyPixels(pixels, size * 4, 0);
        IntPtr color = CreateBitmap(size, size, 1, 32, pixels);
        IntPtr mask = CreateBitmap(size, size, 1, 1, new byte[(size + 15) / 16 * 2 * size]); // all zero: the colour alpha decides
        try
        {
            if (color == IntPtr.Zero || mask == IntPtr.Zero) return IntPtr.Zero;
            var info = new IconInfo { IsIcon = true, Mask = mask, Color = color };
            return CreateIconIndirect(ref info);
        }
        finally { if (color != IntPtr.Zero) DeleteObject(color); if (mask != IntPtr.Zero) DeleteObject(mask); }
    }

    private static void DrawBadge(DrawingContext dc, TrayLook look, Color fill, int size)
    {
        double r = size * 0.25, cx = size - r - 0.5, cy = size - r - 0.5, unit = size / 32.0;
        dc.DrawEllipse(new SolidColorBrush(fill), new Pen(Brushes.White, 2 * unit), new Point(cx, cy), r, r);
        var mark = Brushes.White;
        switch (look)
        {
            case TrayLook.Attention: // exclamation mark
                dc.DrawRectangle(mark, null, new Rect(cx - 1.1 * unit, cy - 4.6 * unit, 2.2 * unit, 5.6 * unit));
                dc.DrawEllipse(mark, null, new Point(cx, cy + 3.4 * unit), 1.2 * unit, 1.2 * unit);
                break;
            case TrayLook.Paused: // pause bars
                dc.DrawRectangle(mark, null, new Rect(cx - 3.2 * unit, cy - 3.6 * unit, 2.2 * unit, 7.2 * unit));
                dc.DrawRectangle(mark, null, new Rect(cx + 1.0 * unit, cy - 3.6 * unit, 2.2 * unit, 7.2 * unit));
                break;
            case TrayLook.Busy: // three dots: working
                for (int i = -1; i <= 1; i++) dc.DrawEllipse(mark, null, new Point(cx + i * 3.4 * unit, cy), 1.2 * unit, 1.2 * unit);
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo { [MarshalAs(UnmanagedType.Bool)] public bool IsIcon; public int HotspotX, HotspotY; public IntPtr Mask, Color; }
    [DllImport("gdi32.dll")] private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr CreateIconIndirect(ref IconInfo info);
}
