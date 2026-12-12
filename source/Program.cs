using System;
using System.Windows.Forms;

namespace PedalScribe
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
#if NET
            ApplicationConfiguration.Initialize();
#else
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
#endif
            var form = new MainForm(args.Length > 0 ? args[0] : null);
            Application.AddMessageFilter(new HotkeyFilter(form));
            Application.Run(form);
        }
    }

    /// <summary>
    /// Catches Space / arrows / F7-F9 before any control sees them, so the
    /// transport keys work no matter which control has focus.
    /// </summary>
    sealed class HotkeyFilter : IMessageFilter
    {
        const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101;
        readonly MainForm form;

        public HotkeyFilter(MainForm form) { this.form = form; }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_KEYDOWN && m.Msg != WM_KEYUP) return false;
            if (Form.ActiveForm != form) return false;

            var key = (Keys)(int)(m.WParam.ToInt64() & 0xFFFF);
            var ctl = Control.FromHandle(m.HWnd);
            // Real text boxes keep their keys; the speed spin-box doesn't (it only needs Up/Down).
            bool textEntry = ctl is TextBoxBase && !(ctl.Parent is NumericUpDown);
            return form.HandleHotkey(key, m.Msg == WM_KEYDOWN, textEntry);
        }
    }
}
