// MicNap: one click in the tray mutes (or unmutes) every microphone for the whole system.
// Runs as the normal user, uses no network, collects no data.
//
// How it starts:
//   MicNap.exe --uninstall      -> uninstall (what Settings > Apps runs)
//   MicNap.exe from elsewhere   -> offers to install (or update) itself for this user
//   add --silent to either      -> the same with no window (used by winget); exit code 0 = done
//   the installed MicNap.exe    -> the tray app

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Windows DLLs are loaded only from the System32 folder, never from the folder of the .exe
// (a copy planted next to it could otherwise be loaded instead).
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace MicNap
{
    internal static class Program
    {
        // "Local\" = one MicNap per signed-in user session.
        private const string MutexName = @"Local\MicNap-6F0B2C1E-3A57-4C8E-9D2B-7E1A5B9C4D03";

        private static int _crashShown;

        [STAThread]
        private static int Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            CatchUnexpectedErrors();
            bool silent = HasArgument(args, Installer.SilentArgument);

            if (HasArgument(args, Installer.UninstallArgument))
            {
                if (silent)
                {
                    return Installer.UninstallSilently();
                }

                Installer.Uninstall();
                return 0;
            }

            if (!Installer.IsRunningInstalledCopy)
            {
                if (silent)
                {
                    return Installer.InstallSilently();
                }

                Installer.OfferInstall();
                return 0;
            }

            using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                // Already running: its icon is in the tray. Start nothing else.
                return 0;
            }

            using var app = new TrayApp();
            Application.Run(app);
            GC.KeepAlive(mutex);
            return 0;
        }

        private static bool HasArgument(string[] args, string argument) =>
            Array.Exists(args, a => string.Equals(a, argument, StringComparison.OrdinalIgnoreCase));

        /// <summary>An error nobody expected is written to the local error log, and the user is told
        /// where to find it, instead of Windows' generic crash dialog.</summary>
        private static void CatchUnexpectedErrors()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => ReportCrash(e.Exception, "window");
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    ReportCrash(ex, "background");
                }
            };
        }

        private static void ReportCrash(Exception error, string where)
        {
            ErrorLog.Write(ErrorLog.Describe(error, "unexpected error (" + where + ")"));

            // One message only, even if more errors follow while it is open.
            if (Interlocked.Exchange(ref _crashShown, 1) == 0)
            {
                MessageBox.Show(
                    "MicNap ran into an unexpected problem and has to close.\n\n"
                    + "The details were saved on this PC (nothing was sent) in:\n" + ErrorLog.FilePath + "\n\n"
                    + "You can attach that file to a bug report on GitHub.",
                    "MicNap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Environment.Exit(1);
        }
    }
}
