# Internet Speed Meter (Windows Taskbar)

A lightweight, portable native Windows desktop utility (~62 KB executable) that displays real-time internet download and upload speeds directly on your Windows 10/11 taskbar (or anywhere on your screen).

## Features

- **Ultra-Lightweight**: Single standalone `InternetSpeedMeter.exe` built with the built-in Windows .NET Framework 4 compiler (`csc.exe`). No heavy installers or background services.
- **Taskbar & Free Positioning**:
  - Click and drag the speed meter anywhere on your taskbar or desktop.
  - Remembers your exact last position (`LastX`, `LastY`) across restarts in `settings.ini`.
  - Quick presets (`Taskbar Right (Near Tray)`, `Taskbar Left`, screen corners) plus fine-grained `X` / `Y` coordinates in Settings.
  - Lock position toggle to prevent accidental dragging.
  - Keeps itself visible above the Windows 10/11 taskbar and auto-hides when fullscreen apps or games are active.
- **Flexible Speed Units**:
  - **Bytes/sec**: `B/s`, `KB/s`, `MB/s`, `GB/s` (auto-scaling or fixed `MB/s`).
  - **Bits/sec**: `bps`, `Kbps`, `Mbps`, `Gbps` (auto-scaling or fixed `Mbps`).
  - **Unit Label Format**: `Standard (MB/s · Mbps)`, `Uppercase (MBPS · KBPS)`, or `Lowercase (mbps · kbps)`.
- **Full Customization Panel** (double-click the meter or right-click → **Settings...**):
  - Network adapter selector (`Auto` or specific Wi-Fi / Ethernet / VPN adapter).
  - Decimal precision (`0`, `1`, or `2` decimal places) and update interval (`500 ms` – `3000 ms`).
  - Layout modes (`Two Lines` stacked or `Single Line` side-by-side), indicator prefixes (`↓ / ↑`, `D: / U:`, download-only, upload-only), and swap order.
  - Font family, size, bold toggle, custom Download/Upload/Background colors, opacity slider (down to 0% transparent), corner radius, and padding.
  - Theme presets (`Dark Pill`, `Light Pill`, `Clear (Light)`, `Clear (Dark)`).
  - Enabled to **start automatically with Windows** by default (can be toggled anytime in Settings).
  - Live session download/upload totals.

## Usage

1. Run `InternetSpeedMeter.exe`.
2. Drag the widget to your preferred spot on the taskbar (or anywhere on screen).
3. **Double-click** the meter (or **right-click** the meter / system tray icon → **Settings...**) to customize units (`MBPS` / `mbps` / `MB/s`), appearance, and position.

Settings are stored automatically in `settings.ini` next to `InternetSpeedMeter.exe` (or in `%AppData%\InternetSpeedMeter\settings.ini` if the folder is read-only).

## Building from Source

Run `build.bat` or:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```
