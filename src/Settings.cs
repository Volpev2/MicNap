// Settings live only in the current user's registry (HKCU): nothing is written next to the .exe,
// nothing is sent anywhere.
//   HKCU\Software\MicNap             Hotkey (text, e.g. "Ctrl+Alt+M"), Initialized (1 after first run),
//                                    SoundVolume (0-100 volume of the tick when toggling, 0 = no sound)
//   HKCU\Software\Microsoft\Windows\CurrentVersion\Run   MicNap = "<quoted path of the .exe>"

using System;
using Microsoft.Win32;

namespace MicNap
{
    internal static class Settings
    {
        public const string DefaultHotkey = "Ctrl+Alt+M";

        public const string AppKeyPath = @"Software\MicNap";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "MicNap";

        public static string Hotkey
        {
            get
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(AppKeyPath);
                return key?.GetValue("Hotkey") is string text && text.Trim().Length > 0
                    ? text.Trim()
                    : DefaultHotkey;
            }
        }

        public const int DefaultSoundVolume = 50;

        /// <summary>Volume of the tick on every toggle, 0 (no sound) to 100.</summary>
        public static int SoundVolume
        {
            get
            {
                try
                {
                    using RegistryKey? key = Registry.CurrentUser.OpenSubKey(AppKeyPath);
                    return key?.GetValue("SoundVolume") is int value ? Math.Clamp(value, 0, 100) : DefaultSoundVolume;
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or System.IO.IOException)
                {
                    return DefaultSoundVolume;
                }
            }

            set
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(AppKeyPath, writable: true);
                key.SetValue("SoundVolume", Math.Clamp(value, 0, 100), RegistryValueKind.DWord);
            }
        }

        /// <summary>Remembers that MicNap has been set up for this user (and writes the default shortcut).
        /// Returns true only the very first time.</summary>
        public static bool RecordFirstRun()
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(AppKeyPath, writable: true);
            if (key.GetValue("Initialized") is int value && value == 1)
            {
                return false;
            }

            key.SetValue("Initialized", 1, RegistryValueKind.DWord);
            if (key.GetValue("Hotkey") == null)
            {
                // Written once so it is easy to find and change in the registry.
                key.SetValue("Hotkey", DefaultHotkey, RegistryValueKind.String);
            }

            return true;
        }

        public static bool StartWithWindows
        {
            get
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(RunValueName) != null;
            }

            set => SetStartWithWindows(value, Environment.ProcessPath ?? string.Empty);
        }

        public static void SetStartWithWindows(bool enabled, string exePath)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                key.SetValue(RunValueName, Quoted(exePath), RegistryValueKind.String);
            }
            else if (key.GetValue(RunValueName) != null)
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
        }

        /// <summary>If the .exe was moved, points the autostart entry at its new place.</summary>
        public static void RepairStartWithWindowsPath()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(RunValueName) is string current
                && !string.Equals(current, QuotedExePath(), StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(RunValueName, QuotedExePath(), RegistryValueKind.String);
            }
        }

        // The path is always quoted, so a folder with spaces can never be misread by Windows.
        private static string QuotedExePath() => Quoted(Environment.ProcessPath ?? string.Empty);

        private static string Quoted(string path) => "\"" + path + "\"";
    }
}
