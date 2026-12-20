// Colours of the setup window and the tray guide, in a light and a dark version that follow Windows.

using System;
using System.Drawing;
using Microsoft.Win32;

namespace MicNap
{
    internal sealed record Theme(
        bool IsDark,
        Color Background,
        Color Text,
        Color SecondaryText,
        Color Border,
        Color SecondaryButton,
        Color Accent,
        Color OnAccent,
        Color AccentText,
        Color Danger,
        Color OnDanger)
    {
        // Colour pairs chosen for at least 4.5:1 text contrast in both themes.
        public static readonly Theme Dark = new(
            IsDark: true,
            Background: Color.FromArgb(0x1E, 0x22, 0x28),
            Text: Color.FromArgb(0xF2, 0xF3, 0xF5),
            SecondaryText: Color.FromArgb(0xA9, 0xB1, 0xBC),
            Border: Color.FromArgb(0x4A, 0x52, 0x5E),
            SecondaryButton: Color.FromArgb(0x2C, 0x32, 0x3A),
            Accent: Color.FromArgb(0x34, 0xD3, 0x6B),
            OnAccent: Color.FromArgb(0x0E, 0x1A, 0x12),
            AccentText: Color.FromArgb(0x34, 0xD3, 0x6B),
            Danger: Color.FromArgb(0xFF, 0x6B, 0x6B),
            OnDanger: Color.FromArgb(0x1E, 0x10, 0x10));

        public static readonly Theme Light = new(
            IsDark: false,
            Background: Color.FromArgb(0xF7, 0xF8, 0xFA),
            Text: Color.FromArgb(0x1B, 0x1D, 0x21),
            SecondaryText: Color.FromArgb(0x5C, 0x63, 0x6E),
            Border: Color.FromArgb(0xC9, 0xCE, 0xD6),
            SecondaryButton: Color.FromArgb(0xFF, 0xFF, 0xFF),
            Accent: Color.FromArgb(0x16, 0x7F, 0x45),
            OnAccent: Color.White,
            AccentText: Color.FromArgb(0x16, 0x7F, 0x45),
            Danger: Color.FromArgb(0xC4, 0x2B, 0x1C),
            OnDanger: Color.White);

        /// <summary>Dark if Windows apps use dark mode (Settings → Personalisation → Colours).</summary>
        public static Theme FromWindows()
        {
            // For checking both looks while developing: MICNAP_THEME=light or dark.
            string? forced = Environment.GetEnvironmentVariable("MICNAP_THEME");
            if (string.Equals(forced, "dark", StringComparison.OrdinalIgnoreCase))
            {
                return Dark;
            }

            if (string.Equals(forced, "light", StringComparison.OrdinalIgnoreCase))
            {
                return Light;
            }

            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int light && light == 0 ? Dark : Light;
            }
            catch (System.Security.SecurityException)
            {
                return Light;
            }
        }
    }
}
