using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

namespace PedalScribe
{
    /// <summary>
    /// Reads the VEC Infinity USB foot pedal (IN-USB-1/2/3, USB ID 05F3:00FF)
    /// directly over HID. Works whether or not this window has focus.
    ///
    /// Each input report is [reportId, buttons, ...]; buttons bit 0 = left,
    /// bit 1 = center, bit 2 = right. Reconnects automatically if unplugged.
    /// </summary>
    sealed class FootPedal : IDisposable
    {
        public const int VendorVec = 0x05F3;
        public const int ProductInfinity = 0x00FF;

        public const int Left = 1, Center = 2, Right = 4;

        /// <summary>Button mask changed (raised on the pedal thread).</summary>
        public event Action<int> ButtonsChanged;
        /// <summary>(connected, description) — raised on the pedal thread.</summary>
        public event Action<bool, string> StatusChanged;
        /// <summary>Raw report bytes as hex, for troubleshooting.</summary>
        public event Action<string> RawReport;

        Thread thread;
        volatile bool stopping;
        int lastMask;
        string lastStatus;

        public void Start()
        {
            if (thread != null) return;
            thread = new Thread(Run) { IsBackground = true, Name = "FootPedal" };
            thread.Start();
        }

        void Run()
        {
            while (!stopping)
            {
                HidStream stream = null;
                string name = null;
                int maxLen = 0;

                try
                {
                    foreach (var d in Candidates())
                    {
                        if (d.TryOpen(out HidStream s))
                        {
                            stream = s;
                            name = SafeName(d);
                            maxLen = d.GetMaxInputReportLength();
                            break;
                        }
                    }
                }
                catch { }

                if (stream == null)
                {
                    Report(false, "No foot pedal found");
                    Nap(1500);
                    continue;
                }

                Report(true, name);
                try
                {
                    using (stream)
                    {
                        stream.ReadTimeout = 500;
                        var buf = new byte[Math.Max(maxLen, 3)];
                        while (!stopping)
                        {
                            int n;
                            try { n = stream.Read(buf, 0, buf.Length); }
                            catch (TimeoutException) { continue; }
                            if (n <= 0) continue;

                            int mask = (n >= 2 ? buf[1] : buf[0]) & 0x07;
                            RawReport?.Invoke(BitConverter.ToString(buf, 0, n).Replace('-', ' '));
                            if (mask != lastMask)
                            {
                                lastMask = mask;
                                ButtonsChanged?.Invoke(mask);
                            }
                        }
                    }
                }
                catch
                {
                    // unplugged or read error — fall through and reconnect
                }

                if (lastMask != 0)
                {
                    lastMask = 0;
                    ButtonsChanged?.Invoke(0);
                }
                if (!stopping)
                {
                    Report(false, "Foot pedal disconnected");
                    Nap(1000);
                }
            }
        }

        static IEnumerable<HidDevice> Candidates()
        {
            var list = DeviceList.Local.GetHidDevices(VendorVec).Where(d =>
            {
                try { return d.GetMaxInputReportLength() > 0; } catch { return false; }
            }).ToList();
            return list.OrderBy(d => d.ProductID == ProductInfinity ? 0 : 1);
        }

        static string SafeName(HidDevice d)
        {
            string n = null;
            try { n = d.GetProductName(); } catch { }
            if (string.IsNullOrWhiteSpace(n)) n = "VEC foot pedal";
            return n.Trim() + string.Format(" ({0:X4}:{1:X4})", d.VendorID, d.ProductID);
        }

        void Report(bool connected, string text)
        {
            string key = connected + "|" + text;
            if (key == lastStatus) return;
            lastStatus = key;
            StatusChanged?.Invoke(connected, text);
        }

        void Nap(int ms)
        {
            for (int t = 0; t < ms && !stopping; t += 100) Thread.Sleep(100);
        }

        public void Dispose()
        {
            stopping = true;
            try { thread?.Join(800); } catch { }
        }
    }
}
