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
- Lightweight: single small EXE, no installer, no SteelSeries GG required

## Download
Grab the latest EXE from **[Releases](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)**:

- `SteelSeriesIndicator.exe` – tiny (~0.3 MB), needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- `SteelSeriesIndicator-standalone.exe` – larger, runs without any runtime

No installer: put the EXE in a permanent folder, start it and enable “Start with Windows” in the settings.
The USB dongle of the headset must be plugged in.
Windows SmartScreen may warn because the EXE is not code-signed → *More info* → *Run anyway*.

## Usage
- **Left-click** the widget or tray icon → settings
- **Right-click** → menu (refresh, settings, Ko-fi, exit)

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

## Build
```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```
Releases are built by GitHub Actions: pushing a tag `vX.Y.Z` publishes both EXEs with SHA-256 checksums.

## Support
If you like the tool, you can buy me a coffee: **https://ko-fi.com/devnull53891** ☕

## License
[MIT](LICENSE) © dashibo

Not affiliated with or endorsed by SteelSeries. “SteelSeries” and “Arctis” are trademarks of their respective owner.
