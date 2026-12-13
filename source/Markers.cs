using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PedalScribe
{
    sealed class Marker
    {
        public int Number;
        public double Time;
        public string Label = "";

        public string Display => string.IsNullOrWhiteSpace(Label) ? Number.ToString() : Number + "  " + Label;
    }

    /// <summary>
    /// Numbered markers for the open file. New markers take the lowest free
    /// number (1, 2, 3…), so number keys 1–9 (0 = 10) can jump straight to them.
    /// Saved automatically per audio file under %AppData%\PedalScribe\markers.
    /// </summary>
    sealed class MarkerSet
    {
        readonly List<Marker> list = new List<Marker>();
        string file, audioPath;

        public event EventHandler Changed;

        public int Count => list.Count;
        public IEnumerable<Marker> ByNumber => list.OrderBy(m => m.Number);
        public IEnumerable<Marker> ByTime => list.OrderBy(m => m.Time);
        public Marker Get(int number) => list.FirstOrDefault(m => m.Number == number);

        public Marker Add(double time)
        {
            // don't stack a second marker on the same spot
            var near = list.FirstOrDefault(m => Math.Abs(m.Time - time) < 0.05);
            if (near != null) return near;

            int n = 1;
            while (list.Any(m => m.Number == n)) n++;
            var mk = new Marker { Number = n, Time = time };
            list.Add(mk);
            SaveAndNotify();
            return mk;
        }

        public void Remove(Marker m)
        {
            if (list.Remove(m)) SaveAndNotify();
        }

        public void Rename(Marker m, string label)
        {
            m.Label = (label ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            SaveAndNotify();
        }

        public void Clear()
        {
            if (list.Count == 0) return;
            list.Clear();
            SaveAndNotify();
        }

        /// <summary>Switch to the markers saved for this audio file (null = none).</summary>
        public void LoadFor(string path)
        {
            list.Clear();
            audioPath = path;
            file = path == null ? null : StorePath(path);
            try
            {
                if (file != null && File.Exists(file))
                {
                    foreach (var line in File.ReadAllLines(file))
                    {
                        if (line.StartsWith("#")) continue;
                        var p = line.Split(new[] { '\t' }, 3);
                        if (p.Length < 2) continue;
                        if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) continue;
                        if (!double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double t)) continue;
                        if (list.Any(m => m.Number == n)) continue;
                        list.Add(new Marker { Number = n, Time = t, Label = p.Length > 2 ? p[2] : "" });
                    }
                }
            }
            catch { }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        static string StorePath(string path)
        {
            string full;
            try { full = Path.GetFullPath(path); } catch { full = path; }
            string key;
            using (var sha = SHA1.Create())
                key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(full.ToLowerInvariant()))).Replace("-", "").Substring(0, 12);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PedalScribe", "markers");
            return Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_" + key + ".txt");
        }

        void SaveAndNotify()
        {
            Save();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        void Save()
        {
            if (file == null) return;
            try
            {
                if (list.Count == 0)
                {
                    if (File.Exists(file)) File.Delete(file);
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var sb = new StringBuilder();
                sb.AppendLine("# PedalScribe markers for: " + audioPath);
                foreach (var m in ByNumber)
                    sb.AppendLine(m.Number.ToString(CultureInfo.InvariantCulture) + "\t" +
                                  m.Time.ToString("R", CultureInfo.InvariantCulture) + "\t" + m.Label);
                File.WriteAllText(file, sb.ToString());
            }
            catch { }
        }
    }
}
