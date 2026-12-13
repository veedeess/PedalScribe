using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PedalScribe
{
    sealed class MainForm : Form
    {
        const string AppName = "PedalScribe";

        readonly AudioEngine engine = new AudioEngine();
        readonly MarkerSet markers = new MarkerSet();
        readonly FootPedal pedal = new FootPedal();
        WaveformPeaks peaks;

        readonly WaveformView wave = new WaveformView();
        readonly TimecodeDisplay timecode = new TimecodeDisplay();
        readonly LevelMeter meter = new LevelMeter();
        readonly PedalIndicator pedalInd = new PedalIndicator();
        readonly SegmentedToggle playMode = new SegmentedToggle("Play pedal", "Tap", "Hold");
        readonly SegmentedToggle rwffMode = new SegmentedToggle("RW/FF pedals", "Tap", "Hold");
        readonly TransportButton btnStart, btnRw, btnPlay, btnFf, btnEnd, btnMarker;
        readonly TrackBar volume;
        readonly Label volLabel;
        readonly NumericUpDown speed;
        readonly ToolStripStatusLabel stFile, stAnalysis, stPedal, stRaw;
        readonly ToolTip tips = new ToolTip();
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly string startupFile;

        double lastTick;

        // Rewind / fast-forward ("scrub") state. Inputs: pedal, keyboard, on-screen buttons.
        bool pedalL, pedalC, pedalR;
        bool rwLatch, ffLatch;   // RW/FF pedal "Tap" mode: latched on until tapped again
        bool keyRw, keyFf, btnRwDown, btnFfDown;
        bool spaceDown, f9Down, mDown;
        int scrubDir;            // -1 rewinding, +1 fast-forwarding, 0 idle
        bool resumeAfterScrub;   // was playing when scrub began
        double scrubPos;

        public MainForm(string fileToOpen)
        {
            startupFile = fileToOpen;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = AppName;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Size = new Size(1520, 640);
            MinimumSize = new Size(900, 380);
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;
            KeyPreview = false;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---------- menu ----------
            var menu = new MenuStrip { Dock = DockStyle.Top };
            var mFile = new ToolStripMenuItem("&File");
            mFile.DropDownItems.Add(new ToolStripMenuItem("&Open…", null, (s, e) => ShowOpenDialog()) { ShortcutKeys = Keys.Control | Keys.O });
            mFile.DropDownItems.Add(new ToolStripSeparator());
            mFile.DropDownItems.Add(new ToolStripMenuItem("E&xit", null, (s, e) => Close()));
            var mView = new ToolStripMenuItem("&View");
            mView.DropDownItems.Add(new ToolStripMenuItem("Zoom &In", null, (s, e) => wave.ZoomBy(0.5)) { ShortcutKeys = Keys.Control | Keys.D1 });
            mView.DropDownItems.Add(new ToolStripMenuItem("Zoom &Out", null, (s, e) => wave.ZoomBy(2.0)) { ShortcutKeys = Keys.Control | Keys.D3 });
            mView.DropDownItems.Add(new ToolStripMenuItem("&Fit Whole File", null, (s, e) => wave.FitAll()) { ShortcutKeys = Keys.Control | Keys.F });
            mMarkers = new ToolStripMenuItem("&Markers");
            mMarkers.DropDownOpening += (s, e) => BuildMarkersMenu();
            BuildMarkersMenu();
            var mHelp = new ToolStripMenuItem("&Help");
            mHelp.DropDownItems.Add(new ToolStripMenuItem("&Controls && Foot Pedal…", null, (s, e) => ShowHelp()) { ShortcutKeys = Keys.F1 });
            menu.Items.AddRange(new ToolStripItem[] { mFile, mView, mMarkers, mHelp });
            Theme.Style(menu);
            MainMenuStrip = menu;

            // ---------- transport bar ----------
            var top = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = Theme.Panel };
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                Padding = new Padding(8, 4, 8, 0),
                BackColor = Theme.Panel
            };
            btnStart = new TransportButton(TransportKind.SkipStart, "Skip to start (Home)", tips);
            btnRw = new TransportButton(TransportKind.Rewind, "Rewind — hold (Left arrow / F7 / left pedal)", tips);
            btnPlay = new TransportButton(TransportKind.Play, "Play / Pause (Space / F9 / center pedal)", tips);
            btnFf = new TransportButton(TransportKind.FastForward, "Fast-forward — hold (Right arrow / F8 / right pedal)", tips);
            btnEnd = new TransportButton(TransportKind.SkipEnd, "Skip to end (End)", tips);
            btnPlay.Size = new Size(52, 52);
            btnPlay.Margin = new Padding(3, 2, 3, 2);

            btnStart.Pressed += (s, e) => SeekTo(0);
            btnEnd.Pressed += (s, e) => SeekTo(engine.Duration);
            btnMarker = new TransportButton(TransportKind.Marker, "Add a marker at the playhead (M)\nNumber keys 1–9 (0 = 10) jump to markers", tips);
            btnMarker.Margin = new Padding(12, 5, 3, 5);
            btnMarker.Pressed += (s, e) => AddMarker();
            btnPlay.Pressed += (s, e) => TogglePlay();
            btnRw.Pressed += (s, e) => { btnRwDown = true; UpdateScrub(); };
            btnRw.Released += (s, e) => { btnRwDown = false; UpdateScrub(); };
            btnFf.Pressed += (s, e) => { btnFfDown = true; UpdateScrub(); };
            btnFf.Released += (s, e) => { btnFfDown = false; UpdateScrub(); };

            // volume + speed
            var settings = new Panel { Size = new Size(230, 56), Margin = new Padding(8, 2, 4, 2), BackColor = Theme.Panel };
            volLabel = new Label { Text = "Vol 100%", AutoSize = false, Size = new Size(70, 20), Location = new Point(0, 6), ForeColor = Theme.TextDim, TextAlign = ContentAlignment.MiddleLeft };
            volume = new TrackBar
            {
                Minimum = 0, Maximum = 200, Value = 100, TickStyle = TickStyle.None,
                AutoSize = false, Size = new Size(156, 26), Location = new Point(70, 3),
                BackColor = Theme.Panel, TabStop = false
            };
            volume.ValueChanged += (s, e) =>
            {
                engine.Volume = volume.Value / 100f;
                volLabel.Text = "Vol " + volume.Value + "%";
            };
            tips.SetToolTip(volume, "Playback volume (up to 200% for quiet recordings)");
            var spLabel = new Label { Text = "RW/FF speed", AutoSize = false, Size = new Size(80, 20), Location = new Point(0, 33), ForeColor = Theme.TextDim, TextAlign = ContentAlignment.MiddleLeft };
            speed = new NumericUpDown
            {
                Minimum = 1, Maximum = 30, Value = 5, DecimalPlaces = 1, Increment = 0.5m,
                Size = new Size(58, 22), Location = new Point(84, 32),
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true   // arrows/spinner only, so number keys stay free for markers
            };
            speed.BackColor = Color.FromArgb(28, 28, 30);
            speed.ForeColor = Theme.Text;
            tips.SetToolTip(speed, "How fast rewind / fast-forward move while held (× real time)");
            var xLabel = new Label { Text = "× real time", AutoSize = true, Location = new Point(146, 35), ForeColor = Theme.TextDim };
            settings.Controls.AddRange(new Control[] { volLabel, volume, spLabel, speed, xLabel });

            playMode.Selected = LoadHoldMode("playpedal.txt", false) ? 1 : 0;
            playMode.SelectedChanged += (s, e) => SaveHoldMode("playpedal.txt", playMode.Selected == 1);
            tips.SetToolTip(playMode, "Center pedal behavior:\nTap – tap to play, tap again to pause\nHold – plays while held, pauses when released");

            rwffMode.Selected = LoadHoldMode("rwffpedal.txt", true) ? 1 : 0;
            rwffMode.Margin = new Padding(0, 2, 6, 2);
            rwffMode.SelectedChanged += (s, e) =>
            {
                SaveHoldMode("rwffpedal.txt", rwffMode.Selected == 1);
                rwLatch = ffLatch = false;
                UpdateScrub();
            };
            tips.SetToolTip(rwffMode, "Left/right pedal behavior:\nTap – tap to start rewinding / fast-forwarding, tap again to stop\n         (tap center to stop and play)\nHold – moves while held, stops when released");

            flow.Controls.AddRange(new Control[] { btnStart, btnRw, btnPlay, btnFf, btnEnd, btnMarker, timecode, meter, settings, pedalInd, playMode, rwffMode });
            top.Controls.Add(flow);

            // ---------- status bar ----------
            var status = new StatusStrip { SizingGrip = true };
            stFile = new ToolStripStatusLabel("No file loaded") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stAnalysis = new ToolStripStatusLabel("");
            stPedal = new ToolStripStatusLabel("Looking for foot pedal…");
            stRaw = new ToolStripStatusLabel("") { ToolTipText = "Last raw pedal report (for troubleshooting)" };
            status.Items.AddRange(new ToolStripItem[] { stFile, stAnalysis, stPedal, stRaw });
            Theme.Style(status);

            // ---------- waveform ----------
            wave.Dock = DockStyle.Fill;
            wave.SeekRequested += SeekTo;
            wave.Markers = markers;
            wave.MarkerAddRequested += t => markers.Add(t);
            wave.MarkerRenameRequested += RenameMarker;
            wave.MarkerDeleteRequested += m => markers.Remove(m);
            markers.Changed += (s, e) => wave.Invalidate();

            // Dock order: last added docks first (outermost).
            Controls.Add(wave);
            Controls.Add(top);
            Controls.Add(menu);
            Controls.Add(status);

            // ---------- wiring ----------
            timer.Tick += (s, e) => Tick();
            engine.PlaybackEnded += (s, e) => btnPlay.IsPlaying = false;

            pedal.ButtonsChanged += mask => Ui(() => OnPedal(mask));
            pedal.StatusChanged += (connected, text) => Ui(() =>
            {
                pedalInd.Connected = connected;
                tips.SetToolTip(pedalInd, text);
                stPedal.Text = connected ? "Pedal: " + text : text;
                if (!connected) { stRaw.Text = ""; pedalInd.SetState(false, false, false); }
            });
            pedal.RawReport += hex => Ui(() => stRaw.Text = "[" + hex + "]");
        }

        // ---------------- lifecycle ----------------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(Handle);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            pedal.Start();
            timer.Start();
            if (!string.IsNullOrEmpty(startupFile)) OpenFile(startupFile);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // key-ups go elsewhere once we lose focus; don't leave a key "held"
            keyRw = keyFf = spaceDown = f9Down = false;
            UpdateScrub();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            pedal.Dispose();
            peaks?.Dispose();
            engine.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                OpenFile(files[0]);
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        // ---------------- files ----------------

        void ShowOpenDialog()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Open audio",
                Filter = "Audio files|*.mp3;*.wav;*.m4a;*.wma;*.aac;*.mp4|MP3 files|*.mp3|All files|*.*"
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) OpenFile(dlg.FileName);
            }
        }

        void OpenFile(string path)
        {
            scrubDir = 0;
            resumeAfterScrub = false;
            peaks?.Dispose();
            peaks = null;
            try
            {
                engine.Load(path);
            }
            catch (Exception ex)
            {
                wave.SetSource(null, 0, 44100);
                markers.LoadFor(null);
                Text = AppName;
                stFile.Text = "No file loaded";
                MessageBox.Show(this, "Couldn't open that file.\n\n" + ex.Message, AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            peaks = new WaveformPeaks(path, engine.TotalFrames, engine.Channels);
            markers.LoadFor(path);
            wave.SetSource(peaks, engine.Duration, engine.SampleRate);
            meter.Channels = engine.Channels;

            string ch = engine.Channels == 1 ? "mono" : engine.Channels == 2 ? "stereo" : engine.Channels + " ch";
            string name = Path.GetFileName(path);
            Text = name + " — " + AppName;
            stFile.Text = name + "    ·    " + engine.SampleRate + " Hz " + ch + "    ·    " + U.Clock(engine.Duration, 0);
        }

        // ---------------- transport ----------------

        void TogglePlay()
        {
            if (!engine.IsLoaded) return;
            if (scrubDir != 0)
            {
                // tapped play while holding RW/FF: decide what happens on release
                resumeAfterScrub = !resumeAfterScrub;
                return;
            }
            if (engine.IsPlaying)
            {
                engine.Pause();
            }
            else
            {
                if (engine.Position >= engine.Duration - 0.05) engine.Seek(0);
                SafePlay();
                wave.Follow(engine.Position, true);
            }
        }

        void SafePlay()
        {
            try { engine.Play(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't start playback (is an audio output device connected?)\n\n" + ex.Message,
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void SeekTo(double t)
        {
            if (!engine.IsLoaded) return;
            t = U.Clamp(t, 0, engine.Duration);
            if (scrubDir != 0) { scrubPos = t; return; }
            try { engine.Seek(t); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Playback error.\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Combines every RW/FF input into one direction. While held, playback is
        /// paused and the playhead moves at the RW/FF speed; on release, playback
        /// resumes from the new spot if it was playing before.
        /// </summary>
        void UpdateScrub()
        {
            bool tapScrub = rwffMode.Selected == 0;
            bool rw = (tapScrub ? rwLatch : pedalL) || keyRw || btnRwDown;
            bool ff = (tapScrub ? ffLatch : pedalR) || keyFf || btnFfDown;
            int want = (rw && !ff) ? -1 : (ff && !rw) ? 1 : (rw && ff ? scrubDir : 0);
            if (!engine.IsLoaded) want = 0;

            if (want != 0 && scrubDir == 0)
            {
                resumeAfterScrub = engine.IsPlaying;
                engine.Pause();
                scrubPos = engine.Position;
            }
            else if (want == 0 && scrubDir != 0)
            {
                scrubDir = 0;
                engine.Seek(scrubPos);
                if (resumeAfterScrub) SafePlay();
                resumeAfterScrub = false;
            }
            scrubDir = want;
        }

        void HoldPlay(bool down)
        {
            if (!engine.IsLoaded) return;
            if (scrubDir != 0) { resumeAfterScrub = down; return; }
            if (down)
            {
                if (engine.IsPlaying) return;
                if (engine.Position >= engine.Duration - 0.05) engine.Seek(0);
                SafePlay();
                wave.Follow(engine.Position, true);
            }
            else engine.Pause();
        }

        static string SettingsFile(string name) =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName, name);

        static bool LoadHoldMode(string name, bool defaultHold)
        {
            try
            {
                string f = SettingsFile(name);
                if (!File.Exists(f)) return defaultHold;
                return File.ReadAllText(f).Trim() == "hold";
            }
            catch { return defaultHold; }
        }

        static void SaveHoldMode(string name, bool hold)
        {
            try
            {
                string f = SettingsFile(name);
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f, hold ? "hold" : "tap");
            }
            catch { }
        }

        void OnPedal(int mask)
        {
            bool l = (mask & FootPedal.Left) != 0;
            bool c = (mask & FootPedal.Center) != 0;
            bool r = (mask & FootPedal.Right) != 0;

            bool centerHandled = false;
            if (rwffMode.Selected == 0)
            {
                // Tap mode for RW/FF: tap to start, tap the same pedal again to stop,
                // tap the other one to switch direction.
                if (l && !pedalL) { rwLatch = !rwLatch; if (rwLatch) ffLatch = false; }
                if (r && !pedalR) { ffLatch = !ffLatch; if (ffLatch) rwLatch = false; }
                // Center while rewinding/fast-forwarding: stop there and play.
                if (c && !pedalC && (rwLatch || ffLatch))
                {
                    rwLatch = ffLatch = false;
                    resumeAfterScrub = true;
                    centerHandled = true;
                }
            }

            if (centerHandled) { }
            else if (playMode.Selected == 1)
            {
                // Hold mode: play while the center pedal is down, pause on release
                if (c && !pedalC) HoldPlay(true);
                else if (!c && pedalC) HoldPlay(false);
            }
            else if (c && !pedalC) TogglePlay();
            pedalL = l;
            pedalC = c;
            pedalR = r;
            pedalInd.SetState(l, c, r);
            UpdateScrub();
        }

        /// <summary>Called by HotkeyFilter for every key down/up while this window is active.</summary>
        public bool HandleHotkey(Keys key, bool down, bool textEntry)
        {
            if ((ModifierKeys & (Keys.Control | Keys.Alt)) != 0) return false;
            switch (key)
            {
                case Keys.Space:
                    if (textEntry) return false;
                    if (down && !spaceDown) TogglePlay();
                    spaceDown = down;
                    return true;
                case Keys.F9:
                    if (down && !f9Down) TogglePlay();
                    f9Down = down;
                    return true;
                case Keys.Left:
                case Keys.F7:
                    if (textEntry && key == Keys.Left) return false;
                    if (keyRw != down) { keyRw = down; UpdateScrub(); }
                    return true;
                case Keys.Right:
                case Keys.F8:
                    if (textEntry && key == Keys.Right) return false;
                    if (keyFf != down) { keyFf = down; UpdateScrub(); }
                    return true;
                case Keys.Home:
                    if (textEntry) return false;
                    if (down) SeekTo(0);
                    return true;
                case Keys.End:
                    if (textEntry) return false;
                    if (down) SeekTo(engine.Duration);
                    return true;
                case Keys.M:
                    if (textEntry) return false;
                    if (down && !mDown) AddMarker();
                    mDown = down;
                    return true;
            }

            int digit = -1;
            if (key >= Keys.D0 && key <= Keys.D9) digit = key - Keys.D0;
            else if (key >= Keys.NumPad0 && key <= Keys.NumPad9) digit = key - Keys.NumPad0;
            if (digit >= 0)
            {
                if (textEntry || (ModifierKeys & Keys.Shift) != 0) return false;
                if (down) JumpToMarker(digit == 0 ? 10 : digit);
                return true;
            }
            return false;
        }

        // ---------------- markers ----------------

        readonly ToolStripMenuItem mMarkers;

        void AddMarker()
        {
            if (!engine.IsLoaded) return;
            markers.Add(scrubDir != 0 ? scrubPos : engine.Position);
        }

        void JumpToMarker(int number)
        {
            var m = markers.Get(number);
            if (m == null) return;
            SeekTo(m.Time);
            wave.Follow(m.Time, true);
        }

        void RenameMarker(Marker m)
        {
            var label = Prompt.Show(this, "Marker " + m.Number, "Label for marker " + m.Number + " (" + U.Clock(m.Time, 1) + "):", m.Label);
            if (label != null) markers.Rename(m, label);
        }

        void BuildMarkersMenu()
        {
            var items = mMarkers.DropDownItems;
            items.Clear();
            var add = new ToolStripMenuItem("&Add Marker at Playhead", null, (s, e) => AddMarker()) { ShortcutKeyDisplayString = "M", Enabled = engine.IsLoaded };
            items.Add(add);
            if (markers.Count > 0)
            {
                items.Add(new ToolStripSeparator());
                foreach (var m in markers.ByNumber)
                {
                    var mk = m;
                    string text = U.Clock(mk.Time, 1) + "    " + mk.Display;
                    var it = new ToolStripMenuItem(text, null, (s, e) => JumpToMarker(mk.Number));
                    if (mk.Number <= 10) it.ShortcutKeyDisplayString = (mk.Number % 10).ToString();
                    items.Add(it);
                }
                items.Add(new ToolStripSeparator());
                items.Add(new ToolStripMenuItem("&Clear All Markers…", null, (s, e) =>
                {
                    if (MessageBox.Show(this, "Delete all " + markers.Count + " markers for this file?", AppName,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        markers.Clear();
                }));
            }
            Theme.StyleDropDown(mMarkers);
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = U.Clamp(now - lastTick, 0, 0.1);
            lastTick = now;

            if (scrubDir != 0 && engine.IsLoaded)
            {
                scrubPos = U.Clamp(scrubPos + scrubDir * (double)speed.Value * dt, 0, engine.Duration);
                // a latched RW/FF lets go by itself at the start / end of the file
                bool atEdge = (scrubDir < 0 && scrubPos <= 0) || (scrubDir > 0 && scrubPos >= engine.Duration);
                engine.Seek(scrubPos); // engine is paused while scrubbing, so this just moves the playhead
                if (atEdge && (rwLatch || ffLatch)) { rwLatch = ffLatch = false; UpdateScrub(); }
            }

            double pos = engine.Position;
            wave.Playhead = pos;
            wave.Follow(pos, scrubDir != 0);
            wave.Invalidate();
            timecode.SetTime(pos, engine.Duration);

            engine.TakePeaks(out float l, out float r);
            if (!engine.IsPlaying) l = r = 0;
            meter.Push(l, r);

            btnPlay.IsPlaying = engine.IsPlaying || (scrubDir != 0 && resumeAfterScrub);
            btnRw.Lit = scrubDir < 0;
            btnFf.Lit = scrubDir > 0;

            string a = "";
            if (peaks != null && !peaks.IsComplete) a = "Drawing waveform " + (int)(peaks.Progress * 100) + "%";
            if (stAnalysis.Text != a) stAnalysis.Text = a;
        }

        void ShowHelp()
        {
            MessageBox.Show(this,
                "FOOT PEDAL (VEC Infinity IN-USB-3)\n" +
                "   Left pedal  –  rewind (hold, or tap on/off with RW/FF pedals: Tap)\n" +
                "   Center pedal  –  play / pause (Play pedal: Tap)\n" +
                "                         or play while held (Play pedal: Hold)\n" +
                "   Right pedal  –  fast-forward (hold, or tap on/off with RW/FF pedals: Tap)\n" +
                "   The pedal works even when another program (Word, Eclipse…) is in front.\n\n" +
                "KEYBOARD (when this window is active)\n" +
                "   Space or F9  –  play / pause\n" +
                "   Left arrow or F7  –  hold to rewind\n" +
                "   Right arrow or F8  –  hold to fast-forward\n" +
                "   Home / End  –  jump to start / end\n" +
                "   M  –  add a marker at the playhead (or the flag button)\n" +
                "   1–9, 0  –  jump to marker 1–9, 10\n" +
                "   Ctrl+O open   ·   Ctrl+1 zoom in   ·   Ctrl+3 zoom out   ·   Ctrl+F fit\n\n" +
                "MOUSE\n" +
                "   Click the waveform to jump there\n" +
                "   Wheel to zoom   ·   Shift+wheel to scroll\n" +
                "   Click a marker flag to jump · double-click to label · right-click to rename/delete\n" +
                "   Right-click the waveform to add a marker there\n\n" +
                "RW/FF speed sets how fast the playhead moves while a pedal is held.",
                AppName + " — Controls", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
