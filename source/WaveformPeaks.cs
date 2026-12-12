using System;
using System.Threading;
using NAudio.Wave;

namespace PedalScribe
{
    /// <summary>
    /// Decodes the whole file once on a background thread and keeps a
    /// min/max/RMS pyramid (128-frame buckets, then x8 per level) so the
    /// waveform can be drawn at any zoom instantly. Playback can start before
    /// this finishes; the waveform fills in as it goes.
    /// </summary>
    sealed class WaveformPeaks : IDisposable
    {
        public const int BaseBucket = 128;
        const int Shift = 3; // 8x per level

        public readonly int Channels;
        public readonly int Levels;
        public readonly int Capacity;

        readonly float[][][] min, max, sum; // [level][channel][bucket]
        readonly long expectedFrames;
        readonly CancellationTokenSource cts = new CancellationTokenSource();

        volatile int done0;
        volatile bool complete;
        volatile string error;

        public int Done0 => done0;
        public bool IsComplete => complete;
        public string Error => error;
        public double Progress => expectedFrames <= 0 ? 0 : Math.Min(1.0, (double)done0 * BaseBucket / expectedFrames);

        public WaveformPeaks(string path, long expectedFrames, int channels)
        {
            this.expectedFrames = expectedFrames;
            Channels = Math.Max(1, Math.Min(2, channels));

            long cap = expectedFrames / BaseBucket;
            cap += cap / 50 + 64; // MP3 length estimates can be a little short
            Capacity = (int)Math.Min(int.MaxValue / 2, cap);

            int lv = 1;
            while (lv < 9 && (Capacity >> (Shift * lv)) > 0) lv++;
            Levels = lv;

            min = new float[Levels][][];
            max = new float[Levels][][];
            sum = new float[Levels][][];
            for (int L = 0; L < Levels; L++)
            {
                int n = (Capacity >> (Shift * L)) + 1;
                min[L] = new float[Channels][];
                max[L] = new float[Channels][];
                sum[L] = new float[Channels][];
                for (int c = 0; c < Channels; c++)
                {
                    min[L][c] = new float[n];
                    max[L][c] = new float[n];
                    sum[L][c] = new float[n];
                }
            }

            var t = new Thread(() => Run(path))
            {
                IsBackground = true,
                Name = "WaveformAnalysis",
                Priority = ThreadPriority.BelowNormal
            };
            t.Start();
        }

        public static long BucketFrames(int level) => (long)BaseBucket << (Shift * level);

        void Run(string path)
        {
            try
            {
                using (var r = new AudioFileReader(path))
                {
                    int ch = r.WaveFormat.Channels;
                    int dch = Channels;
                    var buf = new float[ch * 16384];
                    var mn = new float[dch];
                    var mx = new float[dch];
                    var ss = new double[dch];
                    ResetAcc(mn, mx, ss);

                    int inBucket = 0, b = 0;
                    bool full = false;
                    var token = cts.Token;

                    while (!full && !token.IsCancellationRequested)
                    {
                        int n = r.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        int frames = n / ch;
                        for (int f = 0, i = 0; f < frames; f++, i += ch)
                        {
                            for (int c = 0; c < dch; c++)
                            {
                                float v = buf[i + c];
                                if (v < mn[c]) mn[c] = v;
                                if (v > mx[c]) mx[c] = v;
                                ss[c] += v * v;
                            }
                            if (++inBucket == BaseBucket)
                            {
                                if (b >= Capacity) { full = true; break; }
                                Commit(b, mn, mx, ss);
                                b++;
                                done0 = b;
                                inBucket = 0;
                                ResetAcc(mn, mx, ss);
                            }
                        }
                    }

                    if (!full && inBucket > 0 && b < Capacity && !token.IsCancellationRequested)
                    {
                        Commit(b, mn, mx, ss);
                        b++;
                        done0 = b;
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            complete = true;
        }

        static void ResetAcc(float[] mn, float[] mx, double[] ss)
        {
            for (int c = 0; c < mn.Length; c++)
            {
                mn[c] = float.MaxValue;
                mx[c] = float.MinValue;
                ss[c] = 0;
            }
        }

        void Commit(int b, float[] mn, float[] mx, double[] ss)
        {
            for (int c = 0; c < Channels; c++)
            {
                float a = mn[c], z = mx[c], s = (float)ss[c];
                min[0][c][b] = a;
                max[0][c][b] = z;
                sum[0][c][b] = s;
                for (int L = 1; L < Levels; L++)
                {
                    int sh = Shift * L;
                    int p = b >> sh;
                    bool first = (b & ((1 << sh) - 1)) == 0;
                    if (first)
                    {
                        min[L][c][p] = a;
                        max[L][c][p] = z;
                        sum[L][c][p] = s;
                    }
                    else
                    {
                        if (a < min[L][c][p]) min[L][c][p] = a;
                        if (z > max[L][c][p]) max[L][c][p] = z;
                        sum[L][c][p] += s;
                    }
                }
            }
        }

        /// <summary>Min/max/RMS for frames [f0, f1) of a channel. False if not analysed yet.</summary>
        public bool GetRange(int c, double f0, double f1, out float mn, out float mx, out float rms)
        {
            mn = mx = rms = 0;
            if (c >= Channels) c = Channels - 1;

            double span = f1 - f0;
            int L = 0;
            while (L + 1 < Levels && BucketFrames(L + 1) <= span) L++;

            long bf = BucketFrames(L);
            int sh = Shift * L;
            long avail = ((long)done0 + (1L << sh) - 1) >> sh;
            long b0 = (long)Math.Floor(f0 / bf);
            long b1 = (long)Math.Ceiling(f1 / bf);
            if (b0 < 0) b0 = 0;
            if (b1 <= b0) b1 = b0 + 1;
            if (b1 > avail) b1 = avail;
            if (b0 >= b1) return false;

            var amin = min[L][c];
            var amax = max[L][c];
            var asum = sum[L][c];
            float a = float.MaxValue, z = float.MinValue;
            double s = 0;
            for (long b = b0; b < b1; b++)
            {
                if (amin[b] < a) a = amin[b];
                if (amax[b] > z) z = amax[b];
                s += asum[b];
            }
            mn = a;
            mx = z;
            rms = (float)Math.Sqrt(s / ((b1 - b0) * (double)bf));
            return true;
        }

        public void Dispose() => cts.Cancel();
    }
}
