using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PedalScribe
{
    static class Theme
    {
        public static readonly Color Window = Color.FromArgb(30, 30, 32);
        public static readonly Color Panel = Color.FromArgb(40, 40, 43);
        public static readonly Color PanelLight = Color.FromArgb(58, 58, 63);
        public static readonly Color Border = Color.FromArgb(66, 66, 72);
        public static readonly Color Text = Color.FromArgb(220, 220, 222);
        public static readonly Color TextDim = Color.FromArgb(140, 140, 146);
        public static readonly Color Accent = Color.FromArgb(66, 132, 230);

        public static readonly Color RulerBg = Color.FromArgb(46, 46, 50);
        public static readonly Color TrackBg = Color.FromArgb(36, 39, 44);
        public static readonly Color TrackBgEmpty = Color.FromArgb(26, 26, 28);
        public static readonly Color CenterLine = Color.FromArgb(62, 68, 78);
        public static readonly Color Wave = Color.FromArgb(70, 118, 205);
        public static readonly Color WaveRms = Color.FromArgb(128, 168, 236);
        public static readonly Color Playhead = Color.FromArgb(255, 92, 72);
        public static readonly Color Lcd = Color.FromArgb(112, 228, 142);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        /// <summary>Dark title bar on Windows 10 (20H1+) and 11.</summary>
        public static void DarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref on, 4);
            }
            catch { }
        }

        /// <summary>Dark native scrollbars (Windows 10 1809+).</summary>
        public static void DarkNative(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
        }

        public static void Style(ToolStrip strip)
        {
            strip.Renderer = new DarkRenderer();
            strip.BackColor = Panel;
            strip.ForeColor = Text;
            foreach (ToolStripItem item in strip.Items) StyleItem(item);
        }

        public static void StyleDropDown(ToolStripDropDownItem dd) => StyleItem(dd);

        static void StyleItem(ToolStripItem item)
        {
            item.ForeColor = Text;
            if (item is ToolStripDropDownItem dd)
            {
                dd.DropDown.Renderer = new DarkRenderer();
                dd.DropDown.BackColor = Panel;
                dd.DropDown.ForeColor = Text;
                foreach (ToolStripItem sub in dd.DropDownItems) StyleItem(sub);
            }
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextDim;
            base.OnRenderItemText(e);
        }
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        static readonly Color P = Theme.Panel, H = Theme.PanelLight, B = Theme.Border;
        public override Color MenuStripGradientBegin => P;
        public override Color MenuStripGradientEnd => P;
        public override Color ToolStripDropDownBackground => P;
        public override Color ImageMarginGradientBegin => P;
        public override Color ImageMarginGradientMiddle => P;
        public override Color ImageMarginGradientEnd => P;
        public override Color MenuItemSelected => H;
        public override Color MenuItemSelectedGradientBegin => H;
        public override Color MenuItemSelectedGradientEnd => H;
        public override Color MenuItemPressedGradientBegin => H;
        public override Color MenuItemPressedGradientMiddle => H;
        public override Color MenuItemPressedGradientEnd => H;
        public override Color MenuItemBorder => B;
        public override Color MenuBorder => B;
        public override Color SeparatorDark => B;
        public override Color SeparatorLight => B;
        public override Color StatusStripGradientBegin => P;
        public override Color StatusStripGradientEnd => P;
        public override Color ToolStripBorder => P;
        public override Color ToolStripGradientBegin => P;
        public override Color ToolStripGradientMiddle => P;
        public override Color ToolStripGradientEnd => P;
    }
}
