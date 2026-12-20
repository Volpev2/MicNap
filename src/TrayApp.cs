// The tray icon, its menu and the glue between the controller, the shortcut and the settings.
// Texts shown to the user are in English, with a playful "nap" theme: muted = napping, unmuted = awake.

using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MicNap
{
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly MicController _mic;
        private readonly Hotkey _hotkey;
        private Icon _iconWorks;
        private Icon _iconBlocked;
        private bool _lightTaskbar;
        private readonly TrayMenu _menu;
        private readonly EventWaitHandle _exitEvent;
        private readonly RegisteredWaitHandle _exitWait;
        private string? _lastProblem;

        public TrayApp()
        {
            _lightTaskbar = IsTaskbarLight();
            (_iconWorks, _iconBlocked) = CreateIcons(_lightTaskbar);

            _menu = new TrayMenu(_lightTaskbar);
            _menu.ToggleItem.Click += (_, _) => UserToggle();
            _menu.AutostartItem.Click += (_, _) => ToggleAutostart();
            _menu.Volume.Committed += (_, volume) => SaveSoundVolume(volume);
            _menu.QuitItem.Click += (_, _) => ExitThread();
            _menu.Opening += (_, _) =>
            {
                _menu.AutostartItem.Checked = SafeReadAutostart();
                _menu.Volume.Value = Settings.SoundVolume;
            };

            _tray = new NotifyIcon
            {
                Icon = _iconWorks,
                Text = "MicNap",
                ContextMenuStrip = _menu,
                Visible = true,
            };
            _tray.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    UserToggle();
                }
            };

            // Creating the menu (a WinForms control) installed the UI thread's context: Windows' callbacks
            // and the exit signal are posted to it, so they always run on this thread.
            SynchronizationContext ui = SynchronizationContext.Current
                ?? throw new InvalidOperationException("MicNap must start on the UI thread.");

            _mic = new MicController(ui);
            _mic.StateChanged += (_, _) => UpdateUi();
            _mic.Problem += (_, message) => ShowProblem(message);

            _hotkey = new Hotkey();
            _hotkey.Pressed += (_, _) => UserToggle();

            // The installer and uninstaller set this event to close the running copy politely.
            _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.ExitEventName);
            _exitWait = ThreadPool.RegisterWaitForSingleObject(
                _exitEvent, (_, _) => ui.Post(_ => ExitThread(), null), null, Timeout.Infinite, executeOnlyOnce: true);

            // Redraw the tray icon in the right colours when the Windows theme changes.
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            SetUpAutostart();
            RegisterHotkey();
            _mic.Start();
            UpdateUi();
        }

        protected override void ExitThreadCore()
        {
            // The microphones keep their current state: Windows remembers it even after MicNap closes.
            _tray.Visible = false;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _exitWait.Unregister(null);
            _exitEvent.Dispose();
            _hotkey.Dispose();
            _mic.Dispose();
            _tray.Dispose();
            _menu.Dispose();
            _iconWorks.Dispose();
            _iconBlocked.Dispose();
            base.ExitThreadCore();
        }

        private static (Icon Works, Icon Blocked) CreateIcons(bool lightTaskbar)
        {
            int size = SystemInformation.SmallIconSize.Width;
            return (TrayIcons.Create(blocked: false, size, lightTaskbar), TrayIcons.Create(blocked: true, size, lightTaskbar));
        }

        /// <summary>Light taskbar? (Settings → Personalisation → Colours → "Choose your default Windows mode".)</summary>
        private static bool IsTaskbarLight()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("SystemUsesLightTheme") is int light && light == 1;
            }
            catch (System.Security.SecurityException)
            {
                return false;
            }
        }

        private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General)
            {
                return;
            }

            bool light = IsTaskbarLight();
            if (light == _lightTaskbar)
            {
                return;
            }

            _lightTaskbar = light;
            Icon oldWorks = _iconWorks;
            Icon oldBlocked = _iconBlocked;
            (_iconWorks, _iconBlocked) = CreateIcons(light);
            _menu.SetTheme(light);
            UpdateUi();
            oldWorks.Dispose();
            oldBlocked.Dispose();
        }

        private void UserToggle()
        {
            Feedback.Toggling(!_mic.Blocked);
            _mic.Toggle();
        }

        private void UpdateUi()
        {
            bool blocked = _mic.Blocked;
            _tray.Icon = blocked ? _iconBlocked : _iconWorks;
            _menu.SetState(blocked, _mic.MicrophoneCount, _hotkey.DisplayText);

            // "muted" stays in the text on purpose: the nap theme is fun, the state must still be unmistakable.
            string devices = _mic.MicrophoneCount switch
            {
                0 => "no mic found",
                1 => "1 mic",
                int n => n + " mics",
            };
            string tooltip = blocked
                ? "MicNap: mic is napping \U0001F4A4 (muted, " + devices + ")"
                : "MicNap: mic is awake (" + devices + ")";

            // Tray tooltips are limited to 127 characters.
            _tray.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        }

        private void SetUpAutostart()
        {
            try
            {
                if (Settings.RecordFirstRun())
                {
                    Settings.StartWithWindows = true; // on by default
                }
                else
                {
                    Settings.RepairStartWithWindowsPath();
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                ShowProblem("Couldn't save the settings in the user registry.");
            }
        }

        private void ToggleAutostart()
        {
            try
            {
                Settings.StartWithWindows = !Settings.StartWithWindows;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                ShowProblem("Couldn't change the start with Windows setting.");
            }
        }

        private void SaveSoundVolume(int volume)
        {
            try
            {
                Settings.SoundVolume = volume;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                ShowProblem("Couldn't save the sound volume.");
            }

            Feedback.Preview(volume); // let the user hear the level just chosen
        }

        private static bool SafeReadAutostart()
        {
            try
            {
                return Settings.StartWithWindows;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or System.IO.IOException)
            {
                return false;
            }
        }

        private void RegisterHotkey()
        {
            string wanted = Settings.Hotkey;
            if (!_hotkey.TryRegister(wanted))
            {
                ShowProblem("The shortcut " + wanted + " isn't available (not valid, or already used by another app). " +
                    "Clicking the tray icon still works.");
            }
        }

        private void ShowProblem(string message)
        {
            // Avoid repeating the same balloon over and over (e.g. the watchdog retrying).
            if (message == _lastProblem)
            {
                return;
            }

            _lastProblem = message;
            _tray.ShowBalloonTip(5000, "MicNap", message, ToolTipIcon.Warning);
        }
    }
}
