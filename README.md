# SteelSeries Indicator – Arctis Nova 5

[![Latest release](https://img.shields.io/github/v/release/dashibo/ArctisNova5_BT_Widget?label=download)](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)
[![Support me on Ko-fi](https://img.shields.io/badge/Ko--fi-Support%20me-29ABE0?logo=kofi&logoColor=white)](https://ko-fi.com/devnull53891)

**English** · [Deutsch](#deutsch)

A tiny taskbar widget (Windows 11) for the **SteelSeries Arctis Nova 5 / 5X**:
battery percentage, connection (2.4 GHz / Bluetooth), color-coded warning levels and a charge-alert popup.
Available in English and German (follows the Windows language or can be set manually).

![Widget in the taskbar](docs/widget.png)

<img src="docs/settings.png" width="420" alt="Settings"> <img src="docs/popup.png" width="386" alt="Charge alert popup">

## Download
Grab the latest EXE from **[Releases](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)**:

- `SteelSeriesIndicator.exe` – tiny (~0.3 MB), needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- `SteelSeriesIndicator-standalone.exe` – larger, runs without any runtime

No installer: put the EXE in a permanent folder, start it and enable “Start with Windows” in the settings.
The USB dongle of the headset must be plugged in.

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
Settings: `%APPDATA%\SteelSeriesIndicator\settings.json`.

## Build
```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```
Releases are built by GitHub Actions: pushing a tag `vX.Y.Z` publishes both EXEs with SHA-256 checksums.

## Support
If you like the tool, you can buy me a coffee: **https://ko-fi.com/devnull53891** ☕

---

## Deutsch

Kleines Taskleisten-Widget (Windows 11) für das **SteelSeries Arctis Nova 5 / 5X**:
Akkustand in Prozent, Verbindung (2,4 GHz / Bluetooth), farbige Warnstufen und ein Lade-Popup.
Auf Deutsch und Englisch (folgt der Windows-Sprache oder manuell einstellbar).

### Download & Start
Die aktuelle EXE gibt es unter **[Releases](https://github.com/dashibo/ArctisNova5_BT_Widget/releases/latest)**:
`SteelSeriesIndicator.exe` (klein, braucht die .NET 10 Desktop Runtime) oder
`SteelSeriesIndicator-standalone.exe` (größer, läuft ohne Voraussetzungen).
Kein Installer: EXE in einen festen Ordner legen, starten und in den Einstellungen „Mit Windows starten“ aktivieren.

- **Linksklick** aufs Widget oder Tray-Symbol → Einstellungen
- **Rechtsklick** → Menü (Aktualisieren, Einstellungen, Ko-fi, Beenden)

### Farben (Standard „Ampel“)
| Akku | Farbe |
|---|---|
| > 20 % | Grün |
| ≤ 20 % | Gelb |
| < 10 % | Rot (pulsiert) |
| lädt | Blau mit Blitz |

Optional: Orange als Zwischenstufe, Schema „Verlauf“ (stufenlos) oder „Dezent“ (neutral bis zur Warnung).

### Unterstützen
Wenn dir das Tool gefällt, freue ich mich über einen Kaffee: **https://ko-fi.com/devnull53891** ☕
