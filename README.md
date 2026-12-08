# SteelSeries Indicator – Arctis Nova 5

[![Latest release](https://img.shields.io/github/v/release/dashibo/ArctisNova5_BT_Widget?label=download)](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Support me on Ko-fi](https://img.shields.io/badge/Ko--fi-Support%20me-29ABE0?logo=kofi&logoColor=white)](https://ko-fi.com/devnull53891)

A tiny taskbar widget (Windows 11) for the **SteelSeries Arctis Nova 5 / 5X**:
battery percentage, connection (2.4 GHz / Bluetooth), color-coded warning levels and a charge-alert popup.
The app is available in English and German (it follows the Windows language or can be set manually).

![Widget in the taskbar](docs/widget.png)

<img src="docs/settings.png" width="420" alt="Settings"> <img src="docs/popup.png" width="386" alt="Charge alert popup">

## Features
- Battery percentage and connection type, embedded right next to the system tray
- Color-coded levels, configurable thresholds and three color schemes
- Charge-alert popup at a chosen percentage, with optional sound and reminders
- Optional tray icon with the percentage
- Optional update check: once a day via GitHub Releases, verified with SHA-256, installed only after you confirm
- Lightweight: one small EXE (~11 MB RAM), no SteelSeries GG required

## Download & install
Get the latest version from **[Releases](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)**:

| File | |
|---|---|
| **`SteelSeriesIndicator-Setup.exe`** | **Recommended.** Installs per user (no admin rights), adds a Start menu entry, optional autostart and an uninstall entry. Installs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) from Microsoft if it is missing. |
| `SteelSeriesIndicator.exe` | Portable, tiny (~0.3 MB), needs the .NET 10 Desktop Runtime. |
| `SteelSeriesIndicator-standalone.exe` | Portable, larger (~50 MB), runs without any runtime. |

**Setup:** run it, choose *Start with Windows*, done.
**Portable:** put the EXE in a permanent folder, start it and enable *Start with Windows* in the settings.

The USB dongle of the headset must be plugged in.
Windows SmartScreen may warn because the EXE is not code-signed → *More info* → *Run anyway*.

**Uninstall:** *Settings → Apps → SteelSeries Indicator* (setup), or exit the widget and delete the EXE (portable).
Settings live in `%APPDATA%\SteelSeriesIndicator` and can be deleted as well.

## Usage
- **Left-click** the widget or tray icon → settings
- **Right-click** → menu: refresh battery status, settings, check for updates, Ko-fi, version, exit
- Starting the app again (e.g. from the Start menu) while it runs opens the settings
- The app follows the Windows language (English or German); change it under *Settings → Language*

## Updates
Updates are **off by default**. Enable *Check GitHub for updates once a day* in the settings, or press *Check now*.
When a new version is out, you get a notification; after you confirm, the matching EXE is downloaded from
the GitHub release, checked against its SHA-256 checksum and swapped in, and the app restarts.
You can also simply run a newer setup: it detects the installed version, closes the running widget,
updates it (settings and autostart choice are kept) and starts it again. Installing an older version asks first.
The check only calls the public GitHub API (`api.github.com/repos/dashibo/ArctisNova5_BT_Widget/releases/latest`) and sends nothing about you.

## Colors (default “Traffic light”)
| Battery | Color |
|---|---|
| > 20 % | Green |
| ≤ 20 % | Yellow |
| < 10 % | Red (pulsing) |
| charging | Blue with bolt |

Optional: orange as an intermediate step, “Gradient” (smooth) or “Subtle” (neutral until a warning).

## How it works
Reads the USB base station directly via HID (interface 3, usage page 0xFFC0, request `00 B0`):
byte 1 = `02` → headset off, byte 3 = battery %, byte 4 = `01` → charging.
Settings are stored in `%APPDATA%\SteelSeriesIndicator\settings.json`.
*Start with Windows* is a per-user Task Scheduler task (`\SteelSeriesIndicator`, runs at sign-in, no admin rights);
the registry Run entry used before 1.3.0 is migrated automatically, because Windows does not start it reliably on every system.

## Build
```
dotnet test tests/SteelSeriesIndicator.Tests
dotnet publish SteelSeriesIndicator.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o out/fd
ISCC /DAppVersion=1.1.0 installer\SteelSeriesIndicator.iss   # optional: setup (Inno Setup 6)
```
Releases are built by GitHub Actions: pushing a tag `vX.Y.Z` runs the tests and publishes the setup and both EXEs with SHA-256 checksums.

## Support
If you like the tool, you can buy me a coffee: **https://ko-fi.com/devnull53891** ☕

## License
[MIT](LICENSE) © dashibo

Not affiliated with or endorsed by SteelSeries. “SteelSeries” and “Arctis” are trademarks of their respective owner.
