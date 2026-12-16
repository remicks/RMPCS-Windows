using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RMPCS.Bootstrap
{
    // RMPCS's own look: the app's default Crimson Red accent on its default light or dark surfaces
    // (ThemeCatalog's default palette), following the Windows app mode, and the bundled Barlow font.
    internal static class SetupTheme
    {
        internal static readonly bool HighContrast = SystemInformation.HighContrast;
        internal static readonly bool Dark;
        internal static readonly Color Window, Surface, Raised, Text, Muted, SubtleBorder, SwitchOff, Accent, AccentText, OnAccent, Success;
        private static readonly PrivateFontCollection fonts = new PrivateFontCollection();
        private static readonly FontFamily regular, semibold;
        private static readonly bool semiboldIsBold;

        static SetupTheme()
        {
            Dark = !HighContrast && AppsUseDarkMode();
            if (HighContrast)
            {
                Window = Surface = Raised = SystemColors.Window; Text = Muted = SystemColors.WindowText; SubtleBorder = SwitchOff = SystemColors.WindowText;
                Accent = SystemColors.Highlight; AccentText = SystemColors.HotTrack; OnAccent = SystemColors.HighlightText; Success = SystemColors.WindowText;
            }
            else if (Dark)
            {
                Window = Hex("#111019"); Surface = Hex("#171522"); Raised = Hex("#211E2D"); Text = Hex("#F4F0FF"); Muted = Hex("#AEA6BD");
                SubtleBorder = Hex("#393141"); SwitchOff = Hex("#51495F"); Accent = Hex("#BE2B4E"); AccentText = Hex("#E5577A"); OnAccent = Color.White; Success = Hex("#64E6BA");
            }
            else
            {
                Window = Hex("#F5F7FA"); Surface = Hex("#FFFFFF"); Raised = Hex("#EDF1F6"); Text = Hex("#202938"); Muted = Hex("#526174");
                SubtleBorder = Hex("#DCE2EB"); SwitchOff = Hex("#637083"); Accent = Hex("#BE2B4E"); AccentText = Hex("#BE2B4E"); OnAccent = Color.White; Success = Hex("#18845A");
            }
            try
            {
                foreach (string name in new[] { "FontRegular", "FontSemiBold" }) AddFont(name);
                foreach (FontFamily family in fonts.Families)
                {
                    if (family.Name == "Barlow") regular = family;
                    else if (family.Name.StartsWith("Barlow", StringComparison.Ordinal) && family.Name.IndexOf("Semi", StringComparison.OrdinalIgnoreCase) >= 0) semibold = family;
                }
                if (semibold == null && regular != null && regular.IsStyleAvailable(FontStyle.Bold)) { semibold = regular; semiboldIsBold = true; }
            }
            catch (IOException) { regular = semibold = null; } catch (ArgumentException) { regular = semibold = null; } catch (ExternalException) { regular = semibold = null; }
        }
        private static Color Hex(string value) { return ColorTranslator.FromHtml(value); }
        private static bool AppsUseDarkMode()
        {
            try { using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) { object value = key == null ? null : key.GetValue("AppsUseLightTheme"); return value is int && (int)value == 0; } }
            catch (System.Security.SecurityException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (IOException) { return false; }
        }
        // The font stays registered for the life of the process so GDI text (labels, switches) can use it too.
        private static void AddFont(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null || stream.Length <= 0 || stream.Length > 4 * 1024 * 1024) return;
                var data = new byte[stream.Length]; int read = 0, count;
                while (read < data.Length && (count = stream.Read(data, read, data.Length - read)) > 0) read += count;
                if (read != data.Length) return;
                IntPtr memory = Marshal.AllocCoTaskMem(data.Length); Marshal.Copy(data, 0, memory, data.Length);
                fonts.AddMemoryFont(memory, data.Length);
                uint installed = 0; AddFontMemResourceEx(memory, (uint)data.Length, IntPtr.Zero, ref installed);
            }
        }
        internal static Font Ui(float size) { return regular != null ? new Font(regular, size, FontStyle.Regular) : new Font("Segoe UI", size); }
        internal static Font Strong(float size)
        {
            if (semibold != null) return new Font(semibold, size, semiboldIsBold ? FontStyle.Bold : FontStyle.Regular);
            return new Font("Segoe UI Semibold", size);
        }
        internal static bool BundledFont { get { return regular != null; } }
        internal static Label MakeLabel(string text, int x, int y, int w, int h, Font font, Color color)
        { return new Label { Text = text, Left = x, Top = y, Width = w, Height = h, ForeColor = color, Font = font, BackColor = Color.Transparent, UseMnemonic = false }; }
        internal static void StyleButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = primary ? Accent : SubtleBorder;
            button.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(Accent, 0.15f) : SubtleBorder;
            button.BackColor = primary ? Accent : Raised; button.ForeColor = primary ? OnAccent : Text;
            button.Font = primary ? Strong(10) : Ui(10); button.TextAlign = ContentAlignment.MiddleCenter; button.Cursor = Cursors.Hand; button.UseVisualStyleBackColor = false;
        }
        // Dark title bar to match a dark window (Windows 10 2004 and later; ignored elsewhere).
        internal static void TitleBar(IntPtr window)
        {
            if (!Dark) return;
            int on = 1;
            try { DwmSetWindowAttribute(window, 20, ref on, sizeof(int)); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
        [DllImport("gdi32.dll", ExactSpelling = true)] private static extern IntPtr AddFontMemResourceEx(IntPtr font, uint length, IntPtr reserved, ref uint fonts);
        [DllImport("dwmapi.dll", ExactSpelling = true)] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }

    // WinForms' stock flat disabled text can be nearly black against the dark shell.
    // Keep the native button semantics and only paint the disabled appearance.
    internal sealed class SetupButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled || SetupTheme.HighContrast) { base.OnPaint(e); return; }
            var box = ClientRectangle;
            e.Graphics.Clear(SetupTheme.Raised);
            using (var border = new Pen(SetupTheme.SubtleBorder))
                e.Graphics.DrawRectangle(border,0,0,box.Width-1,box.Height-1);
            TextRenderer.DrawText(e.Graphics,Text,Font,box,SetupTheme.Muted,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
    }

    // An on/off switch like the app's SettingSwitch. It stays a CheckBox, so keyboard, Space and
    // screen readers work as before; only the drawing changes. Disabled switches keep readable text.
    internal sealed class SwitchBox : CheckBox
    {
        internal SwitchBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            AutoSize = false; Cursor = Cursors.Hand; Height = 30; BackColor = SetupTheme.Window; ForeColor = SetupTheme.Text; Font = SetupTheme.Ui(10.5f);
        }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(1, (Height - 20) / 2, 40, 20);
            Color fill = Checked ? SetupTheme.Accent : SetupTheme.SwitchOff;
            if (!Enabled) fill = Color.FromArgb(120, fill);
            using (var path = Rounded(track, 10)) using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            int thumb = 14, x = Checked ? track.Right - thumb - 3 : track.Left + 3;
            using (var brush = new SolidBrush(SetupTheme.HighContrast ? SystemColors.Window : Color.White)) g.FillEllipse(brush, x, track.Top + 3, thumb, thumb);
            var text = new Rectangle(54, 0, Width - 54, Height);
            TextRenderer.DrawText(g, Text, Font, text, Enabled ? ForeColor : SetupTheme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(0, 0, Width, Height), ForeColor, BackColor);
        }
        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath(); int d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 90, 180); path.AddArc(r.Right - d, r.Top, d, d, 270, 180); path.CloseFigure(); return path;
        }
    }
    // A slim progress bar in the accent colour. It stays a ProgressBar (Value, Style, accessibility);
    // only the drawing changes, with a gliding segment for Marquee.
    internal sealed class ThemedProgress : ProgressBar
    {
        private readonly Timer tick = new Timer { Interval = 30 };
        private int offset;
        internal ThemedProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            tick.Tick += delegate { if (Style == ProgressBarStyle.Marquee) offset = (offset + 6) % Math.Max(1, Width + Width / 3); Invalidate(); };
        }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); tick.Enabled = Visible; }
        protected override void Dispose(bool disposing) { if (disposing) tick.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : SetupTheme.Window);
            using (var track = new SolidBrush(SetupTheme.Raised)) g.FillRectangle(track, 0, 0, Width, Height);
            using (var fill = new SolidBrush(SetupTheme.Accent))
            {
                if (Style == ProgressBarStyle.Marquee) { int w = Width / 3; g.FillRectangle(fill, offset - w, 0, w, Height); }
                else if (Maximum > Minimum) g.FillRectangle(fill, 0, 0, (int)((long)Width * (Value - Minimum) / (Maximum - Minimum)), Height);
            }
        }
    }
}
