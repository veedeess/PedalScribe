using System;

namespace PedalScribe
{
    static class U
    {
        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>HH:MM:SS with the given number of decimal places.</summary>
        public static string Clock(double seconds, int decimals)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            long scale = 1;
            for (int i = 0; i < decimals; i++) scale *= 10;
            long t = (long)Math.Floor(seconds * scale + 1e-9);
            long whole = t / scale, frac = t % scale;
            long h = whole / 3600, m = (whole / 60) % 60, s = whole % 60;
            string str = h.ToString("00") + ":" + m.ToString("00") + ":" + s.ToString("00");
            if (decimals > 0) str += "." + frac.ToString().PadLeft(decimals, '0');
            return str;
        }

        /// <summary>Compact label for the time ruler: m:ss or h:mm:ss, plus decimals.</summary>
        public static string RulerLabel(double seconds, int decimals, bool withHours)
        {
            if (seconds < 0) seconds = 0;
            long scale = 1;
            for (int i = 0; i < decimals; i++) scale *= 10;
            long t = (long)Math.Round(seconds * scale);
            long whole = t / scale, frac = t % scale;
            long h = whole / 3600, m = (whole / 60) % 60, s = whole % 60;
            string str = withHours
                ? h + ":" + m.ToString("00") + ":" + s.ToString("00")
                : (whole / 60) + ":" + s.ToString("00");
            if (decimals > 0) str += "." + frac.ToString().PadLeft(decimals, '0');
            return str;
        }
    }
}
