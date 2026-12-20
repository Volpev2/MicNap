# MicNap

A tiny Windows tray app that **puts every microphone to sleep** with one click: a real system-wide mute, not a mute button inside one app.

- **Green** microphone = mic is awake.
- **Red** microphone = mic is napping (muted): every app hears silence.
- **Left click** the tray icon, or press **Ctrl+Alt+M** anywhere: put the mic to sleep / wake it up.
- **Right click**: menu with "Put mic to sleep / Wake up mic", "Start with Windows", a **Sound volume** slider and "Quit".
- A tiny **tick** confirms every toggle: lower when the mic goes to sleep, higher when it wakes up. Set its volume with the slider (all the way left = off); MicNap remembers it.
- Hover the icon to see the state and how many microphones were found.

**Website:** [volpev2.github.io/MicNap](https://volpev2.github.io/MicNap/)

| Awake | Napping |
| --- | --- |
| ![MicNap icon in the taskbar, green: mic is awake](docs/images/tray-awake.png) | ![MicNap icon in the taskbar, red: mic is napping](docs/images/tray-napping.png) |

![The right-click menu](docs/images/menu-dark.png)

![The install window](docs/images/setup-install.png)

## Download and install

1. Download `MicNap.exe` from the [latest release](../../releases/latest).
2. Double-click it and click **Install**.

MicNap appears in the Start menu and in **Settings → Apps → Installed apps**, starts with Windows, and its icon shows up next to the clock. If it lands in the hidden icons (the small **^** arrow), drag it next to the clock.

- To **update**, download the new version and double-click it: the window offers **Update**. Your settings are kept.
- To **uninstall**: Start → **Installed apps** → **MicNap** → **⋯** → **Uninstall**. MicNap wakes your microphones up and removes everything it created.
- **No window** (scripts, IT): `MicNap.exe --silent` installs or updates, `MicNap.exe --uninstall --silent` uninstalls. Exit code 0 means done; on failure the reason is in the error log.

### What you need

- Windows 10 or 11, 64-bit.
- The [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64), unless you download the larger "self-contained" exe from the release, which includes it.

### "Windows protected your PC"

MicNap is not digitally signed yet, so the first time you run it Windows SmartScreen may warn you. Click **More info → Run anyway**. The warning appears because the file is new and unknown to Microsoft, not because something is wrong: all the code is in this repository, and every release is built from it by GitHub Actions. Each release also lists the SHA-256 fingerprint of its files (`SHA256SUMS.txt`): to check your download, run `Get-FileHash MicNap.exe` in PowerShell and compare.

## How it works

MicNap uses the Windows mute switch (Core Audio, the same switch you find in Settings → System → Sound → microphone properties) on **all active microphones**, not only the default one.

- If an app or Windows wakes a microphone up while MicNap has put it to sleep, MicNap mutes it again right away (and double-checks every 10 seconds).
- A microphone plugged in later (for example a USB headset) gets the current state immediately.
- At start, MicNap reads the real state: if every microphone is already muted, it starts "napping", otherwise "awake".
- Waking up unmutes **all** microphones, including one you had muted by hand before.
- If you quit MicNap, the microphones stay as they are: Windows remembers the mute even after a restart.

## Security and privacy

- Runs with your **normal user rights** (`asInvoker` manifest): it never asks to be administrator.
- **No internet access**, no telemetry, no data collected or stored. See [PRIVACY.md](PRIVACY.md).
- While running it writes no files, except a small local error log (`%LOCALAPPDATA%\MicNap\error.log`) if something goes wrong. Everything the installer creates lives in your user profile, and the uninstaller removes it all:
  - the program: `%LOCALAPPDATA%\Programs\MicNap\MicNap.exe`
  - the Start menu icon: `%APPDATA%\Microsoft\Windows\Start Menu\Programs\MicNap.lnk`
  - the Installed apps entry: `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\MicNap`
  - the settings: `HKCU\Software\MicNap` → `Hotkey`, `SoundVolume` and `Initialized`
  - start with Windows: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` → `MicNap` (only while "Start with Windows" is on; the path is quoted)
- Only one copy runs at a time.
- No third-party libraries: only .NET and the Windows APIs.

To report a security problem, see [SECURITY.md](SECURITY.md).

## Change the shortcut

The shortcut is stored in the registry, value `Hotkey` in `HKCU\Software\MicNap`. For example, to use Ctrl+Shift+F9, run this in PowerShell:

```powershell
Set-ItemProperty -Path HKCU:\Software\MicNap -Name Hotkey -Value 'Ctrl+Shift+F9'
```

Then quit and restart MicNap. Allowed modifiers: `Ctrl`, `Alt`, `Shift`, `Win` (at least one), plus one key (a letter, a digit, `F1`…`F12`, and so on). If the shortcut is not valid or another app already uses it, MicNap tells you, and clicking the icon keeps working.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
```

Then, from the project folder:

```powershell
dotnet run --project tests/MicNap.Tests -c Release
dotnet publish MicNap.csproj -c Release -o publish
```

The result is a single small file, `publish\MicNap.exe`. Double-click it in File Explorer to install it.

Code map:

| File | What it does |
| --- | --- |
| `src/Program.cs` | Start-up; one copy at a time |
| `src/TrayApp.cs` | Tray icon, menu, notifications |
| `src/MicController.cs` | Mutes and unmutes every microphone, watches for changes |
| `src/CoreAudio.cs` | Bindings to the Windows Core Audio APIs |
| `src/Hotkey.cs` | Global keyboard shortcut |
| `src/Settings.cs` | Settings in the user registry |
| `src/TrayIcons.cs` | Draws the two tray icons |
| `src/TrayMenu.cs` | The right-click menu (light or dark, status line on top) |
| `src/VolumeSlider.cs` | The sound volume slider in the menu |
| `src/Installer.cs` | Install, update and uninstall steps |
| `src/SetupWindow.cs` | The install/uninstall window (light or dark theme, progress bar) |
| `src/Theme.cs` | Light and dark colours of the setup window |
| `src/FlatButton.cs` | The setup window's rounded buttons |
| `src/TrayGuide.cs` | Animation that shows how to keep the icon on the taskbar |
| `src/ErrorLog.cs` | Local error log, written only when something goes wrong |
| `src/Shapes.cs` | Shared drawing helpers (rounded shapes, Windows 11 window look) |
| `tests/MicNap.Tests` | Automatic tests (no test framework needed) |
| `src/Shortcut.cs` | Creates the Start menu icon |
| `src/Feedback.cs` | The tick sound on every toggle, made in code (no sound files) |
| `tools/make-icon.ps1` | Regenerates `assets/MicNap.ico` |

## How MicNap is made

MicNap was built with AI: the code was written by Claude (Anthropic), using Claude Code, under the direction of Luca Protti. Luca decided what the app does and how it looks, reviewed the changes and tested every version on his own PC. Every change goes through the same automatic tests and code analyzers as any contribution. Found something odd? Please open an issue.

## Contributing

Contributions are welcome! Please read [CONTRIBUTING.md](CONTRIBUTING.md) and our [Code of Conduct](CODE_OF_CONDUCT.md).

## License

MicNap is released under the [Apache License 2.0](LICENSE).
The name "MicNap" and the MicNap icon are not covered by that license: see [TRADEMARKS.md](TRADEMARKS.md).
