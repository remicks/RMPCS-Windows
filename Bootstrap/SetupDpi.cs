using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RMPCS.Bootstrap
{
    // Per-monitor DPI (app.manifest declares PerMonitorV2). The form starts scaled for the system DPI (AutoScaleMode.Dpi).
    // If its monitor uses another scale, or it moves to one, Windows no longer stretches the bitmap (which blurred the
    // text); the layout and fonts are scaled here instead, so text stays sharp and keeps fitting its boxes.
    internal sealed partial class SetupForm
    {
        private const int WmDpiChanged = 0x02E0;
        private int layoutDpi;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            layoutDpi = SystemDpi();
            int windowDpi = 0;
            try { windowDpi = GetDpiForWindow(Handle); } catch (EntryPointNotFoundException) { }
            if (windowDpi > 0 && windowDpi != layoutDpi)
            {
                var center = new Point(Left + Width / 2, Top + Height / 2);
                ApplyDpi(windowDpi);
                Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmDpiChanged && layoutDpi > 0)
            {
                int dpi = (int)((long)m.WParam & 0xFFFF);
                if (dpi > 0 && dpi != layoutDpi)
                {
                    var suggested = (Rect)Marshal.PtrToStructure(m.LParam, typeof(Rect));
                    ApplyDpi(dpi);
                    Bounds = Rectangle.FromLTRB(suggested.Left, suggested.Top, suggested.Right, suggested.Bottom);
                }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private void ApplyDpi(int dpi)
        {
            float factor = dpi / (float)layoutDpi;
            layoutDpi = dpi;
            // Read every font first: a child without its own font would otherwise inherit the already scaled one.
            var fonts = new List<KeyValuePair<Control, Font>>();
            Collect(this, fonts);
            SuspendLayout();
            try
            {
                foreach (var pair in fonts) pair.Key.Font = new Font(pair.Value.FontFamily, pair.Value.Size * factor, pair.Value.Style, pair.Value.Unit);
                Scale(new SizeF(factor, factor));
            }
            finally { ResumeLayout(true); }
        }

        private static void Collect(Control control, List<KeyValuePair<Control, Font>> fonts)
        {
            fonts.Add(new KeyValuePair<Control, Font>(control, control.Font));
            foreach (Control child in control.Controls) Collect(child, fonts);
        }

        // The DPI WinForms used for AutoScaleMode.Dpi when the form was laid out.
        private int SystemDpi()
        {
            using (var graphics = CreateGraphics()) return Math.Max(96, (int)Math.Round(graphics.DpiY));
        }

        [DllImport("user32.dll")] private static extern int GetDpiForWindow(IntPtr window);
        [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    }
}
