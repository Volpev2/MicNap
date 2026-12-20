# Contributing to MicNap

Thanks for wanting to help! Bug reports, ideas, translations of the docs and code are all welcome.

## Before you start

- **Small fixes** (typos, small bugs): just open a pull request.
- **New features or bigger changes**: open an issue first, so we can agree on the idea before you spend time on it. MicNap aims to stay tiny and simple.
- Please follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Contributor License Agreement (CLA)

Before your pull request can be merged, you need to accept the [MicNap CLA](CLA.md): tick the CLA box in the pull request form. A pull request without the tick is not merged.

In short: you keep the copyright of your work, and you allow the project to use and relicense it. This keeps the project able to change its license in the future without having to find every past contributor.

## Building and testing

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project tests/MicNap.Tests -c Release
dotnet publish MicNap.csproj -c Release -o publish
```

The first command runs the automatic tests (they must all pass), the second builds the app. GitHub runs both on every pull request.

Then double-click `publish\MicNap.exe` in File Explorer to install your build, and check that:

- clicking the tray icon and pressing the shortcut both put every microphone to sleep and wake them up (check in Settings → System → Sound);
- install, update and uninstall still work from the setup window;
- the build succeeds: Microsoft's code analyzers are on, and any warning stops the build.

To see the setup window in the other theme, set `MICNAP_THEME` to `light` or `dark` before starting the exe.

## Project rules

These are part of what MicNap promises its users. Pull requests that break them can't be accepted:

- **No network access** and **no telemetry**, ever.
- **No administrator rights**: the app runs as the normal user (`asInvoker`).
- **No third-party packages**: only .NET and the Windows APIs.
- Settings only in `HKEY_CURRENT_USER`; no files written next to the exe. The only file MicNap writes is its local error log, `%LOCALAPPDATA%\MicNap\error.log`, and only when something goes wrong.
- COM objects are released, and COM errors never crash the app.

## Style

- Code, comments, commit messages and UI texts are in **English**.
- UI texts follow the "nap" theme (muted = napping, unmuted = awake), but must always make the real state clear.
- Follow the style of the code around your change. Keep comments short and explain *why*, not *what*.
- One topic per pull request, with a clear description of what changes and how you tested it.
