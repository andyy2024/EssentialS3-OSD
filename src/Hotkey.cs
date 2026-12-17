using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    /// <summary>Registers a system-wide hotkey and raises <see cref="Pressed"/> when it fires.</summary>
    class Hotkey : NativeWindow, IDisposable
    {
        const int WM_HOTKEY = 0x0312;
        const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;
        const int HotkeyId = 1;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public event EventHandler Pressed;
        bool registered;

        public Hotkey()
        {
            CreateHandle(new CreateParams());
        }

        /// <summary>Registers e.g. "Ctrl+Alt+S". Returns false with an error message if it can't.</summary>
        public bool Register(string text, out string error)
        {
            Unregister();
            uint mods;
            Keys key;
            if (!TryParse(text, out mods, out key))
            {
                error = Lang.T("Couldn't understand the hotkey \"{0}\". Change it under Settings.", text);
                return false;
            }
            if (!RegisterHotKey(Handle, HotkeyId, mods | MOD_NOREPEAT, (uint)key))
            {
                error = Lang.T("The hotkey {0} is already used by another program. Change it under Settings.", text);
                return false;
            }
            registered = true;
            error = null;
            return true;
        }

        public void Unregister()
        {
            if (registered) UnregisterHotKey(Handle, HotkeyId);
            registered = false;
        }

        static bool TryParse(string text, out uint mods, out Keys key)
        {
            mods = 0;
            key = Keys.None;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var rawPart in text.Split('+'))
            {
                var part = rawPart.Trim();
                switch (part.ToLowerInvariant())
                {
                    case "ctrl": case "control": mods |= MOD_CONTROL; continue;
                    case "alt": mods |= MOD_ALT; continue;
                    case "shift": mods |= MOD_SHIFT; continue;
                    case "win": case "windows": mods |= MOD_WIN; continue;
                }
                if (key != Keys.None) return false;
                if (part.Length == 1 && char.IsDigit(part[0])) part = "D" + part;
                try { key = (Keys)Enum.Parse(typeof(Keys), part, true); }
                catch (ArgumentException) { return false; }
            }
            return key != Keys.None && mods != 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                var handler = Pressed;
                if (handler != null) handler(this, EventArgs.Empty);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Unregister();
            DestroyHandle();
        }
    }
}
