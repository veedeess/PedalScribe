using System;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace PedalScribe
{
    /// <summary>
    /// Wraps the decode chain so a retired output device can never read from
    /// the file again after we've moved on (seek / pause / new file).
    /// </summary>
    sealed class GatedProvider : ISampleProvider
    {
        readonly ISampleProvider source;
        readonly object gate;
        bool closed;

        public GatedProvider(ISampleProvider source, object gate) { this.source = source; this.gate = gate; }

        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            lock (gate)
            {
                if (closed) return 0;
                return source.Read(buffer, offset, count);
            }
        }

        public void Close() { lock (gate) closed = true; }
    }

    /// <summary>
    /// File loading + playback. Pause and seek tear down the output device and
    /// start a fresh one at the new position, which keeps the playhead exact.
    /// </summary>
    sealed class AudioEngine : IDisposable
    {
        readonly object gate = new object();
        readonly object meterLock = new object();

        AudioFileReader reader;
        MeteringSampleProvider meter;
        WaveOutEvent output;
        GatedProvider gated;

        double baseTime, pausedTime;
        long lastRawPos, posWraps;
        float volume = 1f;
        float pendL, pendR;

        public bool IsLoaded => reader != null;
        public bool IsPlaying { get; private set; }
        public double Duration { get; private set; }
        public int SampleRate { get; private set; }
        public int Channels { get; private set; }
        public long TotalFrames { get; private set; }
        public string FilePath { get; private set; }

        public event EventHandler PlaybackEnded;

        public float Volume
        {
            get => volume;
            set
            {
                volume = value;
                lock (gate) { if (reader != null) reader.Volume = value; }
            }
        }

        public void Load(string path)
        {
            Unload();
            var r = new AudioFileReader(path);
            r.Volume = volume;
            reader = r;
            SampleRate = r.WaveFormat.SampleRate;
            Channels = r.WaveFormat.Channels;
            TotalFrames = r.Length / r.WaveFormat.BlockAlign;
            Duration = r.TotalTime.TotalSeconds;
            meter = new MeteringSampleProvider(r, Math.Max(1, SampleRate / 50)); // ~20 ms meter updates
            meter.StreamVolume += OnStreamVolume;
            FilePath = path;
            pausedTime = 0;
            IsPlaying = false;
        }

        public void Unload()
        {
            StopOutput();
            IsPlaying = false;
            lock (gate)
            {
                reader?.Dispose();
                reader = null;
            }
            meter = null;
            Duration = 0;
            pausedTime = 0;
            FilePath = null;
        }

        /// <summary>Current playback position in seconds (what you're hearing).</summary>
        public double Position
        {
            get
            {
                var o = output;
                if (!IsPlaying || o == null) return pausedTime;
                try
                {
                    long raw = o.GetPosition();
                    if (raw < lastRawPos) posWraps++;          // waveOut byte counter is 32-bit
                    lastRawPos = raw;
                    long bytes = raw + posWraps * 0x100000000L;
                    double played = bytes / (double)o.OutputWaveFormat.AverageBytesPerSecond;
                    return Math.Min(Duration, baseTime + played);
                }
                catch
                {
                    return baseTime;
                }
            }
        }

        public void Play()
        {
            if (!IsLoaded || IsPlaying) return;
            StartOutput(pausedTime);
        }

        public void Pause()
        {
            if (!IsPlaying) return;
            pausedTime = Position;
            StopOutput();
            IsPlaying = false;
        }

        public void Seek(double seconds)
        {
            if (!IsLoaded) return;
            seconds = U.Clamp(seconds, 0, Duration);
            if (IsPlaying) StartOutput(seconds);
            else pausedTime = seconds;
        }

        void StartOutput(double t)
        {
            StopOutput();
            lock (gate) reader.CurrentTime = TimeSpan.FromSeconds(t);
            baseTime = t;
            pausedTime = t;
            lastRawPos = 0;
            posWraps = 0;

            gated = new GatedProvider(meter, gate);
            var o = new WaveOutEvent { DesiredLatency = 150, NumberOfBuffers = 3 };
            o.PlaybackStopped += OnPlaybackStopped;
            try
            {
                o.Init(gated, true);   // 16-bit output
                output = o;
                o.Play();
                IsPlaying = true;
            }
            catch
            {
                o.PlaybackStopped -= OnPlaybackStopped;
                o.Dispose();
                output = null;
                gated = null;
                IsPlaying = false;
                throw;
            }
        }

        void StopOutput()
        {
            var o = output;
            output = null;
            gated?.Close();
            gated = null;
            if (o != null)
            {
                o.PlaybackStopped -= OnPlaybackStopped;
                try { o.Dispose(); } catch { }
            }
        }

        // Raised on the UI thread (WaveOutEvent captures the sync context).
        void OnPlaybackStopped(object sender, StoppedEventArgs e)
        {
            if (!ReferenceEquals(sender, output)) return;
            double where = e.Exception == null ? Duration : Position;
            StopOutput();
            IsPlaying = false;
            pausedTime = where;
            PlaybackEnded?.Invoke(this, EventArgs.Empty);
        }

        void OnStreamVolume(object sender, StreamVolumeEventArgs e)
        {
            var v = e.MaxSampleValues;
            if (v == null || v.Length == 0) return;
            lock (meterLock)
            {
                pendL = Math.Max(pendL, v[0]);
                pendR = Math.Max(pendR, v.Length > 1 ? v[1] : v[0]);
            }
        }

        /// <summary>Peak levels since the last call (0..1+).</summary>
        public void TakePeaks(out float left, out float right)
        {
            lock (meterLock)
            {
                left = pendL;
                right = pendR;
                pendL = pendR = 0;
            }
        }

        public void Dispose() => Unload();
    }
}
