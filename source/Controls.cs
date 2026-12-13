using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PedalScribe
{
    enum TransportKind { SkipStart, Rewind, Play, FastForward, SkipEnd, Marker }

    static class Glyphs
    {
        /// <summary>Draws a transport symbol centred in r.</summary>
        public static void Draw(Graphics g, TransportKind kind, RectangleF r, Color color, bool playing)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float s = Math.Min(r.Width, r.Height) * 0.22f;
            using (var b = new SolidBrush(color))
            {
                switch (kind)
                {
                    case TransportKind.Play:
                        if (playing)
                        {
                            float bw = s * 0.62f, gap = s * 0.42f;
                            g.FillRectangle(b, cx - gap - bw, cy - s, bw, s * 2);
                            g.FillRectangle(b, cx + gap, cy - s, bw, s * 2);
                        }
                        else
                        {
                            g.FillPolygon(b, new[] {
                                new PointF(cx - s * 0.75f, cy - s), new PointF(cx + s * 1.05f, cy), new PointF(cx - s * 0.75f, cy + s) });
                        }
                        break;
                    case TransportKind.Rewind:
                        Tri(g, b, cx, cy, s, -1, 0);
                        Tri(g, b, cx - s, cy, s, -1, 0);
                        break;
                    case TransportKind.FastForward:
                        Tri(g, b, cx, cy, s, 1, 0);
                        Tri(g, b, cx + s, cy, s, 1, 0);
                        break;
                    case TransportKind.SkipStart:
                        g.FillRectangle(b, cx - s * 0.73f, cy - s, s * 0.32f, s * 2);
                        Tri(g, b, cx - s * 0.28f, cy, s, -1, 0);
                        break;
                    case TransportKind.SkipEnd:
                        g.FillRectangle(b, cx + s * 0.41f, cy - s, s * 0.32f, s * 2);
                        Tri(g, b, cx + s * 0.28f, cy, s, 1, 0);
                        break;
                    case TransportKind.Marker:
                        {
                            float px = cx - s * 0.9f, pw = s * 0.24f, top = cy - s * 1.1f;
                            g.FillRectangle(b, px, top, pw, s * 2.2f);                 // pole
                            g.FillPolygon(b, new[] {                                   // flag
                                new PointF(px + pw, top), new PointF(cx + s * 0.9f, top + s * 0.48f), new PointF(px + pw, top + s * 0.96f) });
                        }
                        break;
                }
            }
        }

        // Triangle pointing dir (+1 right / -1 left) whose tip is at (x, y).
        static void Tri(Graphics g, Brush b, float x, float y, float s, int dir, int _)
        {
            g.FillPolygon(b, new[] {
                new PointF(x, y), new PointF(x - dir * s, y - s), new PointF(x - dir * s, y + s) });
        }
    }

    /// <summary>Round transport button. Not focusable, so it never steals keys.</summary>
    sealed class TransportButton : Control
    {
        public readonly TransportKind Kind;
        bool hover, down, playing, lit;

        public event EventHandler Pressed, Released;

        public TransportButton(TransportKind kind, string tip, ToolTip tt)
        {
            Kind = kind;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Size = new Size(46, 46);
            Margin = new Padding(3, 5, 3, 5);
            BackColor = Theme.Panel;
            Cursor = Cursors.Hand;
            tt.SetToolTip(this, tip);
        }

        public bool IsPlaying { get => playing; set { if (playing != value) { playing = value; Invalidate(); } } }
        public bool Lit { get => lit; set { if (lit != value) { lit = value; Invalidate(); } } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            down = true;
            Invalidate();
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!down) return;
            down = false;
            Invalidate();
            Released?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (down && !Capture)
            {
                down = false;
                Invalidate();
                Released?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color fill = (lit || down) ? Theme.Accent
                       : hover ? Color.FromArgb(78, 78, 86)
                       : Color.FromArgb(60, 60, 66);
            var r = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            using (var p = Theme.RoundRect(r, 9))
            using (var b = new SolidBrush(fill))
            using (var pen = new Pen(Color.FromArgb(84, 84, 92)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            Glyphs.Draw(g, Kind, r, Color.FromArgb(235, 235, 238), playing);
        }
    }

    /// <summary>Big HH:MM:SS.t readout with total length underneath.</summary>
    sealed class TimecodeDisplay : Control
    {
        readonly Font big = new Font("Consolas", 21f, FontStyle.Bold);
        readonly Font small = new Font("Segoe UI", 8.25f);
        string now = U.Clock(0, 1), total = "";

        public TimecodeDisplay()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Size = new Size(200, 52);
            Margin = new Padding(12, 2, 6, 2);
            BackColor = Theme.Panel;
        }

        public void SetTime(double t, double length)
        {
            string a = U.Clock(t, 1);
            string b = length > 0 ? "of " + U.Clock(length, 1) : "no file";
            if (a == now && b == total) return;
            now = a;
            total = b;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var p = Theme.RoundRect(r, 6))
            using (var b = new SolidBrush(Color.FromArgb(18, 18, 20)))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            var top = new Rectangle(0, 2, Width, Height - 18);
            TextRenderer.DrawText(g, now, big, top, Theme.Lcd,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var bot = new Rectangle(0, Height - 18, Width, 16);
            TextRenderer.DrawText(g, total, small, bot, Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { big.Dispose(); small.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>Horizontal L/R peak meter, -60..0 dB, with peak hold.</summary>
    sealed class LevelMeter : Control
    {
        const float MinDb = -60f;
        readonly float[] level = new float[2], hold = new float[2];
        readonly double[] holdAt = new double[2];
        readonly Stopwatch sw = Stopwatch.StartNew();
        readonly Font font = new Font("Segoe UI", 7f);
        double lastT;
        int channels = 2;

        public LevelMeter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Size = new Size(280, 52);
            Margin = new Padding(10, 2, 6, 2);
            BackColor = Theme.Panel;
        }

        public int Channels { get => channels; set { channels = value >= 2 ? 2 : 1; Invalidate(); } }

        public void Push(float l, float r)
        {
            double now = sw.Elapsed.TotalSeconds;
            double dt = U.Clamp(now - lastT, 0, 0.25);
            lastT = now;
            float decay = (float)Math.Pow(10, -26 * dt / 20); // ~26 dB/s fall-off
            float[] v = { l, r };
            for (int c = 0; c < 2; c++)
            {
                level[c] = Math.Max(v[c], level[c] * decay);
                if (level[c] >= hold[c]) { hold[c] = level[c]; holdAt[c] = now; }
                else if (now - holdAt[c] > 1.5) hold[c] = Math.Max(level[c], hold[c] * decay);
            }
            Invalidate();
        }

        static float Frac(float a)
        {
            if (a <= 0.000001f) return 0;
            float db = 20f * (float)Math.Log10(a);
            return U.Clamp((db - MinDb) / -MinDb, 0f, 1f);
        }

        static float FracDb(float db) => (db - MinDb) / -MinDb;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);

            int x0 = 16, x1 = Width - 6, bw = x1 - x0;
            if (bw < 20) return;
            int rows = channels;
            int barTop = 3, barH = rows == 2 ? 12 : 26, gap = 3;
            string[] names = rows == 2 ? new[] { "L", "R" } : new[] { "M" };

            for (int c = 0; c < rows; c++)
            {
                int y = barTop + c * (barH + gap);
                TextRenderer.DrawText(g, names[c], font, new Rectangle(0, y, x0 - 2, barH), Theme.TextDim,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                float lv = Frac(c < level.Length ? (rows == 1 ? Math.Max(level[0], level[1]) : level[c]) : 0);
                float hv = Frac(rows == 1 ? Math.Max(hold[0], hold[1]) : hold[c]);
                int px = (int)(lv * bw);

                DrawZone(g, x0, y, bw, barH, 0f, FracDb(-18), px, Color.FromArgb(48, 190, 92), Color.FromArgb(28, 52, 36));
                DrawZone(g, x0, y, bw, barH, FracDb(-18), FracDb(-6), px, Color.FromArgb(226, 200, 60), Color.FromArgb(56, 52, 28));
                DrawZone(g, x0, y, bw, barH, FracDb(-6), 1f, px, Color.FromArgb(232, 70, 60), Color.FromArgb(60, 30, 30));

                if (hv > 0)
                {
                    int hx = x0 + (int)(hv * bw);
                    using (var pen = new Pen(hv > FracDb(-1) ? Color.FromArgb(255, 110, 100) : Color.FromArgb(230, 230, 230), 2))
                        g.DrawLine(pen, hx, y, hx, y + barH - 1);
                }
            }

            int sy = barTop + rows * barH + (rows - 1) * gap + 2;
            using (var pen = new Pen(Theme.TextDim))
            {
                for (int db = -60; db <= 0; db += 6)
                {
                    int x = x0 + (int)(FracDb(db) * bw);
                    g.DrawLine(pen, x, sy, x, sy + (db % 12 == 0 ? 4 : 2));
                    if (db % 12 == 0)
                    {
                        string t = db.ToString();
                        var sz = TextRenderer.MeasureText(t, font);
                        int tx = U.Clamp(x - sz.Width / 2, 0, Width - sz.Width);
                        TextRenderer.DrawText(g, t, font, new Point(tx, sy + 4), Theme.TextDim, TextFormatFlags.NoPadding);
                    }
                }
            }
        }

        static void DrawZone(Graphics g, int x0, int y, int bw, int h, float fa, float fb, int litPx, Color on, Color off)
        {
            int za = x0 + (int)(fa * bw), zb = x0 + (int)(fb * bw);
            int lit = x0 + litPx;
            using (var bOff = new SolidBrush(off)) g.FillRectangle(bOff, za, y, zb - za, h);
            if (lit > za)
                using (var bOn = new SolidBrush(on)) g.FillRectangle(bOn, za, y, Math.Min(lit, zb) - za, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) font.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Small dark text-entry dialog. Returns null if cancelled.</summary>
    static class Prompt
    {
        public static string Show(IWin32Window owner, string title, string text, string value)
        {
            using (var f = new Form())
            {
                f.AutoScaleDimensions = new SizeF(96F, 96F);
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ShowInTaskbar = false;
                f.ClientSize = new Size(340, 108);
                f.BackColor = Theme.Panel;
                f.ForeColor = Theme.Text;

                var lbl = new Label { Text = text, AutoSize = true, Location = new Point(12, 12), ForeColor = Theme.Text };
                var tb = new TextBox
                {
                    Text = value ?? "", Location = new Point(12, 34), Width = 316,
                    BackColor = Color.FromArgb(28, 28, 30), ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle
                };
                var ok = DarkButton("OK", new Point(172, 72));
                var cancel = DarkButton("Cancel", new Point(253, 72));
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.HandleCreated += (s, e) => Theme.DarkTitleBar(f.Handle);
                f.Shown += (s, e) => { tb.Focus(); tb.SelectAll(); };
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }

        static Button DarkButton(string text, Point at)
        {
            var b = new Button
            {
                Text = text, Location = at, Size = new Size(75, 26), FlatStyle = FlatStyle.Flat,
                BackColor = Theme.PanelLight, ForeColor = Theme.Text, UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Theme.Border;
            return b;
        }
    }

    /// <summary>Two-option switch (e.g. Tap | Hold) with a caption underneath. Not focusable.</summary>
    sealed class SegmentedToggle : Control
    {
        readonly Font font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        readonly Font capFont = new Font("Segoe UI", 7.5f);
        readonly string caption;
        readonly string[] options;
        int selected;

        public event EventHandler SelectedChanged;

        public SegmentedToggle(string caption, string optionA, string optionB)
        {
            this.caption = caption;
            options = new[] { optionA, optionB };
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Size = new Size(112, 52);
            Margin = new Padding(6, 2, 6, 2);
            BackColor = Theme.Panel;
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get => selected;
            set
            {
                value = value == 1 ? 1 : 0;
                if (selected == value) return;
                selected = value;
                Invalidate();
                SelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < 34) Selected = e.X < Width / 2 ? 0 : 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(2.5f, 2.5f, Width - 5, 30);
            using (var p = Theme.RoundRect(r, 6))
            using (var b = new SolidBrush(Color.FromArgb(22, 22, 25)))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            float half = r.Width / 2;
            var sel = new RectangleF(r.X + 2 + selected * half, r.Y + 2, half - 4, r.Height - 4);
            using (var p = Theme.RoundRect(sel, 5))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, p);
            for (int i = 0; i < 2; i++)
            {
                var tr = Rectangle.Round(new RectangleF(r.X + i * half, r.Y, half, r.Height));
                TextRenderer.DrawText(g, options[i], font, tr, i == selected ? Color.White : Theme.TextDim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, caption, capFont, new Rectangle(0, 35, Width, 15), Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { font.Dispose(); capFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>Shows which pedals are down, and whether a pedal is connected.</summary>
    sealed class PedalIndicator : Control
    {
        readonly Font font = new Font("Segoe UI", 7.5f);
        bool l, c, r, connected;

        public PedalIndicator()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Size = new Size(112, 52);
            Margin = new Padding(10, 2, 6, 2);
            BackColor = Theme.Panel;
        }

        public bool Connected { get => connected; set { if (connected != value) { connected = value; Invalidate(); } } }

        public void SetState(bool left, bool center, bool right)
        {
            l = left; c = center; r = right;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int w = (Width - 8) / 3;
            var kinds = new[] { TransportKind.Rewind, TransportKind.Play, TransportKind.FastForward };
            var on = new[] { l, c, r };
            for (int i = 0; i < 3; i++)
            {
                var rect = new RectangleF(2 + i * (w + 2) + 0.5f, 2.5f, w - 1, 30);
                Color fill = !connected ? Color.FromArgb(36, 36, 39)
                           : on[i] ? Theme.Accent : Color.FromArgb(56, 56, 62);
                using (var p = Theme.RoundRect(rect, 5))
                using (var b = new SolidBrush(fill))
                using (var pen = new Pen(Theme.Border))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                Glyphs.Draw(g, kinds[i], rect, connected ? Color.FromArgb(230, 230, 233) : Color.FromArgb(90, 90, 96), false);
            }
            TextRenderer.DrawText(g, connected ? "Foot pedal" : "No pedal", font,
                new Rectangle(0, 35, Width, 15), connected ? Theme.TextDim : Color.FromArgb(200, 120, 90),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) font.Dispose();
            base.Dispose(disposing);
        }
    }
}
