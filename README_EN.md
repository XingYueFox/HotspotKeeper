# HotspotKeeper

[![License: Apache-2.0](https://img.shields.io/badge/License-Apache--2.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0080FF.svg)](#)
[![Size](https://img.shields.io/badge/Size-~50%20KB-brightgreen.svg)](#)

A tiny, lightweight Windows **Mobile Hotspot keeper** tray app: it checks the hotspot status regularly to keep it on.

- **Tiny footprint**: A single ~**50 KB** executable, ~15–20 MB RAM usage, 0% CPU when idle, and no .NET SDK or third-party dependencies required.
- **Modern UI**: The tray menu automatically follows the system light/dark theme and uses native rounded corners on Windows 11 (dark mode also works on Windows 10, with square menu windows). Per-monitor DPI aware for crisp rendering on high-resolution screens.
- **Clean exit**: Does not add itself to startup, create scheduled tasks, or install services by default. Choosing **Exit** from the tray menu terminates the process completely. Toggling the hotspot itself is decoupled from the keep-alive logic.
- **Multilingual**: Simplified Chinese (简体中文), Traditional Chinese (繁體中文), English, Russian (Русский), and Japanese (日本語). Follows the system language by default and can be switched instantly from the tray menu.

**[简体中文](README.md)  |  [English]**

---

## Download & Usage

1. Go to [Releases](../../releases) and download the latest archive (e.g. `HotspotKeeper-v0.9.1-win-x64.zip`) and extract it, or download `HotspotKeeper.exe` directly.
2. Double-click `HotspotKeeper.exe` to run it. It immediately checks and turns on the Mobile Hotspot, then stays in the system tray.
   - Runs without administrator privileges (`asInvoker`) and does not require opening any window.
3. **Tray icon colors**:
   - 🟦 Blue `#0080FF`: Hotspot is on and being kept alive
   - 🟧 Orange: Hotspot is off / being started or retried
   - ⬜ Gray: Automatic keep-alive is paused
4. **Double-click the tray icon**: Turn on the hotspot immediately.
5. Optional: Right-click `create-shortcut.ps1` and run with PowerShell to create a desktop shortcut.

## Context Menu

Menu labels below match the English UI:

| Menu item | Description |
| --- | --- |
| Status | Shows the current hotspot status and number of connected devices (not clickable) |
| Keep on (auto) | Checkbox toggle. Unchecking only pauses automatic restart and leaves the current hotspot state unchanged |
| Turn on now | Manually turns on the hotspot once |
| Turn off & pause keep-on | Turns off the hotspot and pauses keep-alive at the same time (so it won't be turned right back on) |
| Start at sign-in | Off by default. When checked, writes to the current user's `HKCU\...\Run` key; unchecking removes it |
| Language | 简体中文 / 繁體中文 / Русский / English / 日本語 — takes effect immediately when clicked |
| Open log folder | Opens the log directory (`%LOCALAPPDATA%\HotspotKeeper\log.txt`) |
| Exit | Removes the tray icon and terminates the process. **Zero background leftovers** when Start at sign-in is disabled |

> If you double-click the exe while it is already running, a dialog (TaskDialog) pops up where you can click **Turn on now** to ask the running background instance to start the hotspot, or **Close** to dismiss it.

## Configuration (`config.ini`)

Place it in the same directory as the exe (auto-generated on first run of `build.ps1`, and included in the Release zip):

```ini
# Check interval in seconds (10-3600). Restart the app after editing.
interval=60
# Uncomment to override UI language: zh-CN / zh-TW / ru / en / ja
# lang=zh-CN
```

- `interval`: Check interval in seconds, from 10 to 3600, default is 60. Restart the app after modifying it to take effect.
- `lang`: If omitted, automatically follows the system UI language. Switching the language from the tray menu writes this value back automatically.

## How It Works & Limitations

- Calls WinRT `NetworkOperatorTetheringManager` (via runtime reflection) to read `TetheringOperationalState` and invoke `StartTetheringAsync()`.
- Only initiates turning on when the state is `Off`; skips when `InTransition` to avoid rapid toggling that could leave the hotspot stuck.
- Listens for system resume-from-sleep events (`PowerModeChanged`) and runs an extra check right after waking up.
- **Only manages the Mobile Hotspot itself**, and does not guarantee that connected clients never disconnect. If Windows cannot turn on the hotspot due to a physical switch / Airplane mode or a disabled network adapter, the app cannot force it on either.
- Does not modify system settings such as registry power-saving timeouts, nor change system proxy or network configurations, by default.

## Build from Source

No Visual Studio or .NET SDK is required — the .NET Framework 4.x compiler built into Windows 10/11 is enough:

```powershell
# Run from the repository root
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

After compilation finishes, `HotspotKeeper.exe` and a default `config.ini` are generated in the current directory.

## File Structure

- `HotspotKeeper.cs`: All C# source code (single-instance check, tray UI, 5-language dictionary, WinRT reflection calls, TaskDialog wrapper)
- `HotspotKeeper.exe.manifest`: Application manifest (PerMonitorV2 DPI awareness + Common Controls v6 modern visual styles + asInvoker)
- `build.ps1`: One-click build script
- `create-shortcut.ps1`: Optional desktop shortcut creator script

## License

Licensed under the [Apache License 2.0](LICENSE).

Icon based on [Material Symbols](https://fonts.google.com/icons) (`wifi-tethering-rounded`, Apache License 2.0).
