// Per-user install and uninstall, built into MicNap.exe (no admin rights, no separate setup program).
//
// Install (double-click MicNap.exe from anywhere else):
//   - copies the .exe to %LOCALAPPDATA%\Programs\MicNap\MicNap.exe
//   - Start menu shortcut  %APPDATA%\Microsoft\Windows\Start Menu\Programs\MicNap.lnk
//   - entry in Settings > Apps > Installed apps:
//       HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\MicNap
//   - start with Windows (HKCU Run), then starts the installed copy.
// Silent install or update, with no window (used by winget): "MicNap.exe --silent".
// Uninstall (Windows runs "MicNap.exe --uninstall" from the Apps list; add --silent for no window):
//   - closes the running copy, unblocks the microphones, removes everything above,
//     then deletes its own .exe and folder a moment after it has exited.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MicNap
{
    /// <summary>One install or uninstall step. Background steps (waiting, copying) run off the window's
    /// thread so the window keeps drawing; the others (COM shortcut, audio) run on it.</summary>
    internal sealed record SetupStep(string Label, Action Run, bool Background = false);

    internal static class Installer
    {
        public const string UninstallArgument = "--uninstall";
        public const string SilentArgument = "--silent";

        // Named event the running copy listens to, so the installer and uninstaller can close it politely.
        public const string ExitEventName = @"Local\MicNap-Exit-6F0B2C1E-3A57-4C8E-9D2B-7E1A5B9C4D03";

        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MicNap";

        public static string InstallDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MicNap");

        public static string InstalledExe => Path.Combine(InstallDir, "MicNap.exe");

        private static string StartMenuShortcut => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MicNap.lnk");

        private static string CurrentExe => Environment.ProcessPath ?? string.Empty;

        public static bool IsRunningInstalledCopy =>
            string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

        // ---- Install ---------------------------------------------------------------------------

        /// <summary>Shows the install (or update) window.</summary>
        public static void OfferInstall()
        {
            using var window = new SetupWindow(File.Exists(InstalledExe) ? SetupMode.Update : SetupMode.Install);
            Application.Run(window);
        }

        /// <summary>Installs (or updates) with no window. Returns the exit code: 0 = done, 1 = failed
        /// (the reason is in the error log).</summary>
        public static int InstallSilently() => RunSilently(InstallSteps(), "silent install") ? 0 : 1;

        /// <summary>The install (or update) steps, in order, each with the text the window shows while it runs.</summary>
        public static SetupStep[] InstallSteps() => new[]
        {
            new SetupStep("Closing MicNap, if it's running", CloseRunningCopies, Background: true),
            new SetupStep("Copying the program", () =>
            {
                Directory.CreateDirectory(InstallDir);
                CopyWithRetry(CurrentExe, InstalledExe);
            }, Background: true),
            new SetupStep("Adding the Start menu icon",
                () => Shortcut.Create(StartMenuShortcut, InstalledExe, "Puts every microphone to sleep, or wakes it up")),
            new SetupStep("Adding it to Installed apps", WriteUninstallEntry),
            new SetupStep("Setting up start with Windows", () =>
            {
                // First install: start with Windows. Update: keep the user's choice, new path.
                if (Settings.RecordFirstRun() || Settings.StartWithWindows)
                {
                    Settings.SetStartWithWindows(true, InstalledExe);
                }
            }),
            new SetupStep("Starting MicNap", () => Process.Start(
                new ProcessStartInfo(InstalledExe) { UseShellExecute = false, WorkingDirectory = InstallDir })?.Dispose()),
        };

        private static void WriteUninstallEntry()
        {
            string quotedExe = "\"" + InstalledExe + "\"";
            Version version = typeof(Installer).Assembly.GetName().Version ?? new Version(1, 0, 0);

            using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath, writable: true);
            key.SetValue("DisplayName", "MicNap", RegistryValueKind.String);
            key.SetValue("DisplayVersion", version.ToString(3), RegistryValueKind.String);
            key.SetValue("Publisher", "Luca Protti", RegistryValueKind.String);
            key.SetValue("DisplayIcon", quotedExe + ",0", RegistryValueKind.String);
            key.SetValue("InstallLocation", InstallDir, RegistryValueKind.String);
            key.SetValue("UninstallString", quotedExe + " " + UninstallArgument, RegistryValueKind.String);
            key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
            key.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        // ---- Uninstall -------------------------------------------------------------------------

        /// <summary>Shows the uninstall window; deletes the program file once the window is closed.</summary>
        public static void Uninstall()
        {
            bool done;
            using (var window = new SetupWindow(SetupMode.Uninstall))
            {
                Application.Run(window);
                done = window.Succeeded;
            }

            if (done)
            {
                RemoveProgramFile();
            }
        }

        /// <summary>Uninstalls with no window. Returns the exit code: 0 = done, 1 = failed.</summary>
        public static int UninstallSilently()
        {
            if (!RunSilently(UninstallSteps(), "silent uninstall"))
            {
                return 1;
            }

            RemoveProgramFile();
            return 0;
        }

        private static void RemoveProgramFile()
        {
            if (IsRunningInstalledCopy)
            {
                DeleteSelfAfterExit();
            }
            else
            {
                TryRun(() => File.Delete(InstalledExe));
                TryRun(() => Directory.Delete(InstallDir));
            }
        }

        /// <summary>The uninstall steps. Removing leftovers is best effort: one failure does not stop the rest.
        /// The program file itself is deleted after the window closes (see Uninstall).</summary>
        public static SetupStep[] UninstallSteps() => new[]
        {
            new SetupStep("Closing MicNap", CloseRunningCopies, Background: true),
            new SetupStep("Waking up the microphones", UnblockMicrophones),
            new SetupStep("Removing start with Windows", () => TryRun(() => Settings.SetStartWithWindows(false, InstalledExe))),
            new SetupStep("Removing the Start menu icon", () => TryRun(() => File.Delete(StartMenuShortcut))),
            new SetupStep("Removing it from Installed apps", () =>
            {
                TryRun(() => Registry.CurrentUser.DeleteSubKeyTree(Settings.AppKeyPath, throwOnMissingSubKey: false));
                TryRun(() => Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false));
                TryRun(() => File.Delete(ErrorLog.FilePath));
                TryRun(() => Directory.Delete(ErrorLog.Folder)); // only if empty: never removes anything else
            }),
        };

        private static void UnblockMicrophones()
        {
            // Runs on the setup window's thread, which has a WinForms context.
            SynchronizationContext ui = SynchronizationContext.Current
                ?? throw new InvalidOperationException("Must run on the setup window's thread.");
            using var mic = new MicController(ui);
            mic.Start();
            if (mic.Blocked)
            {
                mic.SetBlocked(false);
            }
        }

        // A running program cannot delete its own file, so a hidden command prompt waits about two
        // seconds (ping to this PC itself, no network) and then deletes the .exe and its empty folder.
        // The paths are fixed by MicNap itself, never taken from outside.
        private static void DeleteSelfAfterExit()
        {
            // The command prompt would expand "%...%" inside a path (for example a user folder with a % in its
            // name) and could delete the wrong file. In that rare case the two leftovers are simply kept.
            if (InstallDir.Contains('%', StringComparison.Ordinal))
            {
                return;
            }

            string command = "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + InstalledExe + "\" & rmdir \"" + InstallDir + "\"";
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath(),
            };
            TryRun(() => Process.Start(start)?.Dispose());
        }

        // ---- Helpers ---------------------------------------------------------------------------

        /// <summary>Runs the steps one after the other on this thread. Stops at the first failure and writes
        /// it to the error log, as the setup window does.</summary>
        private static bool RunSilently(SetupStep[] steps, string context)
        {
            // The audio step needs a WinForms context, as it has in the setup window.
            using var ui = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(ui);

            foreach (SetupStep step in steps)
            {
                try
                {
                    step.Run();
                }
#pragma warning disable CA1031 // Any failure must end as a log entry and an exit code, never as a crash dialog.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    ErrorLog.Write(ErrorLog.Describe(ex, context + ": " + step.Label));
                    return false;
                }
            }

            return true;
        }

        /// <summary>Asks any running MicNap to exit; closes it by force only if it does not answer.
        /// Only one MicNap can run at a time (see Program), so a copy started from any folder must close.</summary>
        private static void CloseRunningCopies()
        {
            if (EventWaitHandle.TryOpenExisting(ExitEventName, out EventWaitHandle? exitEvent))
            {
                using (exitEvent)
                {
                    exitEvent.Set();
                }
            }

            int self = Environment.ProcessId;
            foreach (Process process in Process.GetProcessesByName("MicNap"))
            {
                using (process)
                {
                    try
                    {
                        // Another program may be called MicNap too: only a file that says it is MicNap is closed.
                        if (process.Id == self || !IsMicNap(process))
                        {
                            continue;
                        }

                        if (!process.WaitForExit(5000))
                        {
                            process.Kill(); // e.g. an old version without the exit signal
                            process.WaitForExit(3000);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
                    {
                        // Already gone, or not ours to close.
                    }
                }
            }
        }

        private static bool IsMicNap(Process process)
        {
            string? file = process.MainModule?.FileName;
            return file != null
                && string.Equals(FileVersionInfo.GetVersionInfo(file).ProductName, "MicNap", StringComparison.Ordinal);
        }

        private static void CopyWithRetry(string source, string target)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.Copy(source, target, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 10)
                {
                    Thread.Sleep(300); // the old copy may still be closing
                }
            }
        }

        private static void TryRun(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException
                                           or ArgumentException or System.ComponentModel.Win32Exception)
            {
                // Best effort: one leftover must not stop the rest of the uninstall.
            }
        }
    }
}
