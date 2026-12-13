using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PedalScribe
{
    /// <summary>
    /// Track view: time ruler on top, one lane per channel,
    /// peak waveform with a lighter RMS core, red playhead.
    /// Click to jump, wheel to zoom, Shift+wheel to scroll.
    /// </summary>
    sealed class WaveformView : Control
    {
        public const int RulerHeight = 24;

        readonly HScrollBar scroll;
        readonly Font rulerFont = new Font("Segoe UI", 8f);
        readonly Font msgFont = new Font("Segoe UI", 11f);
        readonly Stopwatch sw = Stopwatch.StartNew();

        WaveformPeaks peaks;
        double duration;
        int sampleRate = 44100;
        double viewStart;     // seconds at left edge
        double spp = 0.01;    // seconds per pixel
        bool fitMode = true;
        bool lastVisible = true;
        bool updatingScroll;

        Bitmap cache;
        int[] pixels;
        bool dirty = true;
        int renderedDone = -1;
        bool renderedComplete;
        long lastRenderMs;

        public double Playhead { get; set; }

        /// <summary>User clicked the waveform/ruler at this time (seconds).</summary>
        public event Action<double> SeekRequested;

        // ---- markers ----
        public static readonly Color MarkerColor = Color.FromArgb(255, 208, 70);
        public MarkerSet Markers { get; set; }
        public event Action<double> MarkerAddRequested;
        public event Action<Marker> MarkerRenameRequested;
        public event Action<Marker> MarkerDeleteRequested;
        readonly List<KeyValuePair<Rectangle, Marker>> flagHits = new List<KeyValuePair<Rectangle, Marker>>();
        readonly Font flagFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        public WaveformView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Theme.TrackBgEmpty;

            scroll = new HScrollBar { Dock = DockStyle.Bottom, TabStop = false };
            scroll.ValueChanged += (s, e) =>
            {
                if (updatingScroll) return;
                fitMode = false;
                viewStart = scroll.Value * spp;
                ClampView();
                dirty = true;
                Invalidate();
            };
            Controls.Add(scroll);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkNative(scroll);
        }

        int W => Math.Max(1, ClientSize.Width);
        int AreaH => Math.Max(0, ClientSize.Height - scroll.Height);
        double MinSpp => 128.0 / sampleRate;                    // most zoomed in
        double MaxSpp => Math.Max(MinSpp, duration / W);          // whole file fits
        public double ViewSeconds => W * spp;

        public void SetSource(WaveformPeaks p, double dur, int sr)
        {
            peaks = p;
            duration = Math.Max(0, dur);
            sampleRate = sr > 0 ? sr : 44100;
            renderedDone = -1;
            Playhead = 0;
            FitAll();
        }

        public void FitAll()
        {
            fitMode = true;
            spp = MaxSpp;
            viewStart = 0;
            AfterViewChange();
        }

        /// <summary>Zoom keeping the playhead (or view centre) in place.</summary>
        public void ZoomBy(double factor)
        {
            double end = viewStart + ViewSeconds;
            double anchor = (Playhead >= viewStart && Playhead <= end) ? Playhead : viewStart + ViewSeconds / 2;
            ZoomAt(factor, anchor);
        }

        public void ZoomAt(double factor, double anchorTime)
        {
            if (duration <= 0) return;
            double ax = (anchorTime - viewStart) / spp;
            spp = U.Clamp(spp * factor, MinSpp, MaxSpp);
            fitMode = spp >= MaxSpp - 1e-12;
            viewStart = anchorTime - ax * spp;
            AfterViewChange();
        }

        /// <summary>
        /// Page the view to keep the playhead on screen (page turn).
        /// force: follow even if the user had scrolled away (used when scrubbing / starting play).
        /// </summary>
        public void Follow(double pos, bool force)
        {
            if (duration <= 0) return;
            double vw = ViewSeconds, end = viewStart + vw;
            bool visible = pos >= viewStart && pos <= end;
            if (!visible && (lastVisible || force))
            {
                viewStart = pos > end ? pos - vw * 0.04 : pos - vw * 0.85;
                fitMode = false;
                AfterViewChange();
                visible = true;
            }
            lastVisible = visible;
        }

        void ClampView()
        {
            double maxStart = Math.Max(0, duration - W * spp);
            viewStart = U.Clamp(viewStart, 0, maxStart);
        }

        void AfterViewChange()
        {
            ClampView();
            UpdateScroll();
            dirty = true;
            Invalidate();
        }

        void UpdateScroll()
        {
            updatingScroll = true;
            try
            {
                long total = duration > 0 ? (long)Math.Ceiling(duration / spp) : 0;
                int totalPx = (int)Math.Min(int.MaxValue / 2, total);
                int large = W;
                if (totalPx <= large)
                {
                    scroll.Value = 0;
                    scroll.Maximum = 0;
                    scroll.LargeChange = 1;
                    scroll.Enabled = false;
                }
                else
                {
                    scroll.Enabled = true;
                    scroll.Minimum = 0;
                    scroll.Maximum = totalPx;
                    scroll.LargeChange = large;
                    scroll.SmallChange = Math.Max(1, large / 20);
                    int v = (int)Math.Round(viewStart / spp);
                    scroll.Value = U.Clamp(v, 0, Math.Max(0, totalPx - large + 1));
                }
            }
            finally { updatingScroll = false; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (duration <= 0) { dirty = true; return; }
            if (fitMode) FitAll();
            else
            {
                spp = U.Clamp(spp, MinSpp, MaxSpp);
                AfterViewChange();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (duration <= 0 || e.Delta == 0) return;
            if ((ModifierKeys & Keys.Shift) != 0)
            {
                fitMode = false;
                viewStart -= e.Delta / 120.0 * ViewSeconds * 0.15;
                AfterViewChange();
            }
            else
            {
                double t = viewStart + e.X * spp;
                ZoomAt(Math.Pow(0.8, e.Delta / 120.0), t);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (duration <= 0 || e.Y >= AreaH) return;
            var hit = HitFlag(e.Location);
            if (e.Button == MouseButtons.Right) { ShowMarkerMenu(hit, e.Location); return; }
            if (e.Button != MouseButtons.Left) return;
            double t = hit != null ? hit.Time : U.Clamp(viewStart + e.X * spp, 0, duration);
            lastVisible = true;
            SeekRequested?.Invoke(t);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            var hit = HitFlag(e.Location);
            if (hit != null) MarkerRenameRequested?.Invoke(hit);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var want = HitFlag(e.Location) != null ? Cursors.Hand : Cursors.Default;
            if (Cursor != want) Cursor = want;
        }

        Marker HitFlag(Point p)
        {
            for (int i = flagHits.Count - 1; i >= 0; i--)
                if (flagHits[i].Key.Contains(p)) return flagHits[i].Value;
            return null;
        }

        void ShowMarkerMenu(Marker hit, Point at)
        {
            menu.Items.Clear();
            if (hit != null)
            {
                menu.Items.Add("Rename marker " + hit.Number + "…", null, (s, e) => MarkerRenameRequested?.Invoke(hit));
                menu.Items.Add("Delete marker " + hit.Number, null, (s, e) => MarkerDeleteRequested?.Invoke(hit));
            }
            else
            {
                double t = U.Clamp(viewStart + at.X * spp, 0, duration);
                menu.Items.Add("Add marker here", null, (s, e) => MarkerAddRequested?.Invoke(t));
            }
            Theme.Style(menu);
            menu.Show(this, at);
        }

        void DrawMarkers(Graphics g)
        {
            flagHits.Clear();
            if (Markers == null || duration <= 0) return;
            int top = RulerHeight + 2;
            using (var line = new Pen(Color.FromArgb(190, MarkerColor)) { DashStyle = DashStyle.Dash })
            using (var fill = new SolidBrush(MarkerColor))
            {
                foreach (var m in Markers.ByTime)
                {
                    double x = (m.Time - viewStart) / spp;
                    if (x < -300 || x > W) continue;
                    int xi = (int)Math.Round(x);
                    g.DrawLine(line, xi, RulerHeight, xi, AreaH - 1);

                    string text = m.Display;
                    if (text.Length > 28) text = text.Substring(0, 27) + "…";
                    var sz = TextRenderer.MeasureText(text, flagFont, Size.Empty, TextFormatFlags.NoPadding);
                    var r = new Rectangle(xi, top, sz.Width + 10, 16);
                    g.FillRectangle(fill, r);
                    TextRenderer.DrawText(g, text, flagFont, r, Color.FromArgb(24, 24, 26),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    var hitBox = r;
                    hitBox.Inflate(2, 2);
                    flagHits.Add(new KeyValuePair<Rectangle, Marker>(hitBox, m));
                }
            }
        }

        // ---------------- rendering ----------------

        void Render()
        {
            int w = W, h = AreaH;
            if (h <= RulerHeight + 8) return;
            if (cache == null || cache.Width != w || cache.Height != h)
            {
                cache?.Dispose();
                cache = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                pixels = new int[w * h];
            }
            int[] px = pixels;

            int cRuler = Theme.RulerBg.ToArgb();
            int cBg = Theme.TrackBg.ToArgb();
            int cEmpty = Theme.TrackBgEmpty.ToArgb();
            int cWave = Theme.Wave.ToArgb();
            int cRms = Theme.WaveRms.ToArgb();
            int cCenter = Theme.CenterLine.ToArgb();
            int cSep = Theme.Border.ToArgb();

            Fill(px, 0, RulerHeight * w, cRuler);
            Fill(px, RulerHeight * w, (RulerHeight + 1) * w, cSep);
            Fill(px, (RulerHeight + 1) * w, h * w, cEmpty);

            int xEnd = duration > 0 ? (int)Math.Min(w, Math.Ceiling((duration - viewStart) / spp)) : 0;
            int nch = peaks != null ? peaks.Channels : 1;
            int top0 = RulerHeight + 1;
            int chH = (h - top0) / nch;

            for (int c = 0; c < nch; c++)
            {
                int top = top0 + c * chH;
                int bottom = (c == nch - 1) ? h - 1 : top + chH - 2;
                int mid = (top + bottom) / 2;
                int half = Math.Max(1, (bottom - top) / 2 - 2);

                for (int y = top; y <= bottom; y++) Fill(px, y * w, y * w + xEnd, cBg);
                Fill(px, mid * w, mid * w + xEnd, cCenter);
                if (c < nch - 1) { int sy = top + chH - 1; Fill(px, sy * w, sy * w + w, cSep); }

                if (peaks == null) continue;
                double fpp = spp * sampleRate;
                for (int x = 0; x < xEnd; x++)
                {
                    double f0 = (viewStart + x * spp) * sampleRate;
                    if (!peaks.GetRange(c, f0, f0 + fpp, out float mn, out float mx, out float rms)) continue;

                    int yT = mid - (int)Math.Round(mx * half);
                    int yB = mid - (int)Math.Round(mn * half);
                    yT = U.Clamp(yT, top, bottom);
                    yB = U.Clamp(yB, top, bottom);
                    if (yB < yT) yB = yT;
                    VLine(px, w, x, yT, yB, cWave);

                    int rT = Math.Max(yT, mid - (int)Math.Round(rms * half));
                    int rB = Math.Min(yB, mid + (int)Math.Round(rms * half));
                    if (rB >= rT) VLine(px, w, x, rT, rB, cRms);
                }
            }

            var data = cache.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(px, y * w, IntPtr.Add(data.Scan0, y * data.Stride), w);
            }
            finally { cache.UnlockBits(data); }

            using (var g = Graphics.FromImage(cache))
            {
                DrawRuler(g, w);

                if (peaks != null)
                {
                    for (int c = 0; c < nch; c++)
                    {
                        string label = nch == 1 ? "Mono" : (c == 0 ? "L" : "R");
                        TextRenderer.DrawText(g, label, rulerFont, new Point(6, top0 + c * chH + 4), Theme.TextDim, TextFormatFlags.NoPadding);
                    }
                    string note = null;
                    if (peaks.Error != null) note = "Waveform unavailable: " + peaks.Error;
                    else if (!peaks.IsComplete) note = "Drawing waveform… " + (int)(peaks.Progress * 100) + "%";
                    if (note != null)
                    {
                        var sz = TextRenderer.MeasureText(note, rulerFont);
                        TextRenderer.DrawText(g, note, rulerFont, new Point(w - sz.Width - 10, top0 + 4), Theme.TextDim, TextFormatFlags.NoPadding);
                    }
                }
                else
                {
                    TextRenderer.DrawText(g, "Open an audio file (Ctrl+O) or drag one here", msgFont,
                        new Rectangle(0, top0, w, h - top0), Theme.TextDim,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }

            renderedDone = peaks?.Done0 ?? -1;
            renderedComplete = peaks?.IsComplete ?? false;
            lastRenderMs = sw.ElapsedMilliseconds;
            dirty = false;
        }

        void DrawRuler(Graphics g, int w)
        {
            if (duration <= 0) return;
            double[] steps = { 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400 };
            double major = steps[steps.Length - 1];
            foreach (double s in steps) { if (s / spp >= 85) { major = s; break; } }
            double minor = major / 5;
            int dec = major < 0.1 ? 2 : (major < 1 ? 1 : 0);
            bool hours = duration >= 3600;

            double tStart = Math.Floor(viewStart / minor) * minor;
            double tEnd = Math.Min(duration, viewStart + w * spp);
            using (var pen = new Pen(Theme.TextDim))
            {
                for (long i = 0; i < 100000; i++)
                {
                    double t = tStart + i * minor;
                    if (t > tEnd) break;
                    if (t < viewStart - 1e-9) continue;
                    int x = (int)Math.Round((t - viewStart) / spp);
                    double q = t / major;
                    bool isMajor = Math.Abs(q - Math.Round(q)) < 1e-6;
                    g.DrawLine(pen, x, RulerHeight - (isMajor ? 10 : 4), x, RulerHeight - 1);
                    if (isMajor)
                        TextRenderer.DrawText(g, U.RulerLabel(t, dec, hours), rulerFont, new Point(x + 3, 3), Theme.Text, TextFormatFlags.NoPadding);
                }
            }
        }

        static void Fill(int[] px, int from, int to, int color)
        {
            if (to > px.Length) to = px.Length;
            for (int i = from; i < to; i++) px[i] = color;
        }

        static void VLine(int[] px, int w, int x, int y0, int y1, int color)
        {
            for (int y = y0, i = y0 * w + x; y <= y1; y++, i += w) px[i] = color;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (peaks != null && !dirty)
            {
                bool more = peaks.Done0 != renderedDone || peaks.IsComplete != renderedComplete;
                if (more && (sw.ElapsedMilliseconds - lastRenderMs > 150 || peaks.IsComplete)) dirty = true;
            }
            if (dirty || cache == null || cache.Width != W || cache.Height != AreaH) Render();

            if (cache != null) g.DrawImageUnscaled(cache, 0, 0);
            else g.Clear(BackColor);

            DrawMarkers(g);

            if (duration > 0)
            {
                double x = (Playhead - viewStart) / spp;
                if (x >= -1 && x <= W + 1)
                {
                    int xi = (int)Math.Round(x);
                    using (var pen = new Pen(Theme.Playhead))
                        g.DrawLine(pen, xi, 0, xi, AreaH - 1);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var b = new SolidBrush(Theme.Playhead))
                        g.FillPolygon(b, new[] { new PointF(xi - 6, 0), new PointF(xi + 6, 0), new PointF(xi, 9) });
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                cache?.Dispose();
                flagFont.Dispose();
                menu.Dispose();
                rulerFont.Dispose();
                msgFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
