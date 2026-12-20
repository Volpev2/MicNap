// Checks for the parts of MicNap that need no microphone, no registry and no window.

using System;
using System.Collections.Generic;

namespace MicNap.Tests
{
    internal static class Tests
    {
        private static int _failed;

        private static int Main()
        {
            ShortcutsThatWork();
            ShortcutsThatAreRefused();
            ErrorDescription();
            TickSound();

            Console.WriteLine(_failed == 0 ? "All tests passed." : _failed + " test(s) failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void ShortcutsThatWork()
        {
            var cases = new Dictionary<string, string>
            {
                ["Ctrl+Alt+M"] = "Ctrl+Alt+M",
                ["ctrl + shift + f9"] = "Ctrl+Shift+F9",
                ["Control+Alt+Space"] = "Ctrl+Alt+Space",
                ["Win+Alt+1"] = "Win+Alt+1",
                ["Ctrl+D1"] = "Ctrl+1",
            };

            foreach ((string text, string expected) in cases)
            {
                bool ok = Hotkey.TryParse(text, out uint modifiers, out _, out string display);
                Check(ok && modifiers != 0 && display == expected, $"\"{text}\" should be accepted as {expected} (got {(ok ? display : "refused")})");
            }
        }

        private static void ShortcutsThatAreRefused()
        {
            string[] refused =
            {
                "",            // empty
                "M",           // no modifier: would capture normal typing
                "Ctrl+Alt",    // no key
                "Ctrl+M+N",    // two keys
                "Ctrl+77",     // a number, not a key name
                "Ctrl+A, B",   // a list of keys
                "Alt+ShiftKey", // a modifier used as the key
                "Ctrl+LWin",
                "Ctrl+Banana", // not a key
            };

            foreach (string text in refused)
            {
                Check(!Hotkey.TryParse(text, out _, out _, out _), $"\"{text}\" should be refused");
            }
        }

        private static void ErrorDescription()
        {
            string text = ErrorLog.Describe(new InvalidOperationException("boom"), "Install");
            Check(text.Contains("While:   Install", StringComparison.Ordinal), "the error log names what MicNap was doing");
            Check(text.Contains("InvalidOperationException: boom", StringComparison.Ordinal), "the error log contains the error");
            Check(text.Contains("MicNap:  ", StringComparison.Ordinal), "the error log contains the version");
        }

        private static void TickSound()
        {
            byte[] wav = Feedback.CreateTick(700, Settings.DefaultSoundVolume);
            string header = System.Text.Encoding.ASCII.GetString(wav, 0, 4) + System.Text.Encoding.ASCII.GetString(wav, 8, 4);
            Check(header == "RIFFWAVE", "the tick is a valid WAV file");
            Check(wav.Length == 44 + (int)(0.15 * 44100) * 2, "the tick lasts 150 ms, with no silence before it");

            double defaultPeak = Loudest(wav) / (double)short.MaxValue;
            Check(defaultPeak > 0.44 && defaultPeak < 0.46, "at the default volume the tick peaks at 45% of full scale");
            Check(Loudest(Feedback.CreateTick(700, 100)) <= short.MaxValue * 0.91, "at volume 100 the tick never goes above 90%");
            Check(Loudest(Feedback.CreateTick(700, 0)) == 0, "at volume 0 the tick is silent");
            Check(Loudest(Feedback.CreateTick(700, 20)) < Loudest(Feedback.CreateTick(700, 80)), "a higher volume gives a louder tick");
        }

        private static int Loudest(byte[] wav)
        {
            int loudest = 0;
            for (int i = 44; i < wav.Length; i += 2)
            {
                loudest = Math.Max(loudest, Math.Abs((int)BitConverter.ToInt16(wav, i)));
            }

            return loudest;
        }

        private static void Check(bool condition, string description)
        {
            if (condition)
            {
                Console.WriteLine("  ok    " + description);
            }
            else
            {
                Console.WriteLine("  FAIL  " + description);
                _failed++;
            }
        }
    }
}
