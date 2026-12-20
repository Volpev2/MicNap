// A system-wide keyboard shortcut (RegisterHotKey) received by a hidden message-only window.

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MicNap
{
    internal sealed class Hotkey : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312;
        private const int HotkeyId = 1;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModWin = 0x0008;
        private const uint ModNoRepeat = 0x4000;
        private static readonly IntPtr HwndMessage = new(-3);

        private bool _registered;

        public Hotkey()
        {
            CreateHandle(new CreateParams { Parent = HwndMessage });
        }

        public event EventHandler? Pressed;

        /// <summary>Text shown in the menu, e.g. "Ctrl+Alt+M"; empty when no shortcut is active.</summary>
        public string DisplayText { get; private set; } = string.Empty;

        /// <summary>Registers a shortcut like "Ctrl+Alt+M". False if the text is invalid or another app already uses it.</summary>
        public bool TryRegister(string text)
        {
            Unregister();
            if (!TryParse(text, out uint modifiers, out Keys key, out string display))
            {
                return false;
            }

            _registered = RegisterHotKey(Handle, HotkeyId, modifiers | ModNoRepeat, (uint)key);
            DisplayText = _registered ? display : string.Empty;
            return _registered;
        }

        public void Dispose()
        {
            Unregister();
            DestroyHandle();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey && m.WParam == (IntPtr)HotkeyId)
            {
                Pressed?.Invoke(this, EventArgs.Empty);
                return;
            }

            base.WndProc(ref m);
        }

        private void Unregister()
        {
            if (_registered)
            {
                UnregisterHotKey(Handle, HotkeyId);
                _registered = false;
                DisplayText = string.Empty;
            }
        }

        internal static bool TryParse(string text, out uint modifiers, out Keys key, out string display)
        {
            modifiers = 0;
            key = Keys.None;
            display = string.Empty;

            string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var names = new System.Collections.Generic.List<string>();
            foreach (string part in parts)
            {
                switch (part.ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModControl;
                        names.Add("Ctrl");
                        break;
                    case "alt":
                        modifiers |= ModAlt;
                        names.Add("Alt");
                        break;
                    case "shift":
                        modifiers |= ModShift;
                        names.Add("Shift");
                        break;
                    case "win":
                        modifiers |= ModWin;
                        names.Add("Win");
                        break;
                    default:
                        if (key != Keys.None || !TryParseKey(part, out key))
                        {
                            return false;
                        }

                        names.Add(key is >= Keys.D0 and <= Keys.D9 ? ((int)(key - Keys.D0)).ToString(CultureInfo.InvariantCulture) : key.ToString());
                        break;
                }
            }

            // A shortcut needs a key and at least one modifier, so normal typing is never captured.
            if (key == Keys.None || modifiers == 0)
            {
                return false;
            }

            display = string.Join("+", names);
            return true;
        }

        /// <summary>One real key: a digit ("1"), or a key name like "M" or "F9". Numbers like "77" and lists
        /// like "A, B", which the enum parser would otherwise accept, are refused, and so are modifier keys.</summary>
        private static bool TryParseKey(string text, out Keys key)
        {
            key = Keys.None;
            if (text.Length == 1 && char.IsAsciiDigit(text[0]))
            {
                key = Keys.D0 + (text[0] - '0');
                return true;
            }

            return char.IsAsciiLetter(text[0])
                && !text.Contains(',', StringComparison.Ordinal)
                && Enum.TryParse(text, ignoreCase: true, out key)
                && Enum.IsDefined(key)
                && key != Keys.None
                && (key & Keys.Modifiers) == 0
                && key is not (Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
                    or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
                    or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin);
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
