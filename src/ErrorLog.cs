// A local error log, so a problem can be reported with its details.
//   %LOCALAPPDATA%\MicNap\error.log
// Written only when something goes wrong, kept small, never sent anywhere: the user decides
// whether to attach it to a bug report. The uninstaller deletes it.

using System;
using System.IO;
using System.Text;

namespace MicNap
{
    internal static class ErrorLog
    {
        // Past this size the log starts over, so it can never grow without limit.
        private const long MaxBytes = 64 * 1024;

        public static string Folder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MicNap");

        public static string FilePath => Path.Combine(Folder, "error.log");

        /// <summary>The text that describes an error: when, which version, which Windows, and what happened.</summary>
        public static string Describe(Exception error, string context)
        {
            Version version = typeof(ErrorLog).Assembly.GetName().Version ?? new Version(1, 0, 0);
            return new StringBuilder()
                .Append("Time:    ").AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))
                .Append("MicNap:  ").AppendLine(version.ToString(3))
                .Append("Windows: ").AppendLine(Environment.OSVersion.VersionString)
                .Append("While:   ").AppendLine(context)
                .AppendLine(error.ToString())
                .ToString();
        }

        /// <summary>Adds the error to the log. Never throws: logging must not cause a second problem.</summary>
        public static void Write(string description)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > MaxBytes)
                {
                    file.Delete();
                }

                File.AppendAllText(FilePath, description + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Nowhere to write: the error is still shown on screen.
            }
        }
    }
}
