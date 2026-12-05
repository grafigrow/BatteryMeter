# BatteryMeter

**A lightweight, ultra-clean laptop battery-health monitor for Windows 10 and Windows 11.**

[![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square&logo=windows)](https://github.com/grafigrow/BatteryMeter/releases)
[![.NET Framework 4.x](https://img.shields.io/badge/.NET%20Framework-4.x%20Built--in-512BD4?style=flat-square)](https://github.com/grafigrow/BatteryMeter)
[![License: MIT](https://img.shields.io/badge/License-MIT-34D399?style=flat-square)](LICENSE)

> **Zero bloat. Zero dependencies. ~60 KB binary.**
> BatteryMeter sits right on your Windows 10/11 taskbar (or anywhere on screen) showing battery %, battery health %, and time left — and warns you at 80% to unplug and at 20% to plug in, so the battery lasts years longer.

---

## Why BatteryMeter?

Windows shows you a battery percentage. It never tells you how healthy the battery is — how much of its original capacity is left, how worn it is, or how many charge cycles it has been through. Most battery tools are bloated Electron apps eating 150+ MB of RAM or cluttered with ads.

**BatteryMeter** is built in native C# (.NET Framework 4.x — pre-installed on every Windows 10 & 11 PC and laptop) and uses minimal CPU & memory while giving you everything you actually need:

- **Charge %, Health %, Time Left — on the taskbar** — e.g. `82% · Health 91% · 3h 12m left`. Health is colour-coded: green ≥ 80%, amber 60–79%, red below 60%.
- **Battery Details & Wear History** — Double-click the strip for design capacity vs full-charge capacity, wear %, cycle count (where the firmware reports it), voltage, charge/discharge rate, and manufacturer — plus a wear-history graph drawn from daily snapshots, so you can see the battery ageing before it fails.
- **Charge Alerts** — A balloon notification at 80% while charging ("unplug to protect the battery") and at 20% while discharging ("plug in"). Fired once per charge cycle — never spammed. Toggleable from the right-click menu.
- **Taskbar Snap & Always-on-Top** — Automatically snaps cleanly next to the Windows 10/11 system tray and stays visible above the taskbar, even after `Win+D` or Explorer restarts.
- **Per-Monitor High-DPI Crispness** — Scales cleanly on 100%, 125%, 150%, 175%, and 200% laptop displays and multi-monitor setups.
- **Two Layout Styles** — Switch between **Two-Line Stacked (Compact)** and **Single-Line Horizontal** from the right-click menu.
- **Fullscreen Auto-Hide** — Automatically hides during fullscreen games or movies so it never distracts you.
- **Sleep/Wake Safe** — Re-reads the battery after sleep, hibernation, and session unlock, so no stale or spiked values survive a resume.
- **Desktop-safe** — A PC with no battery shows a clean "No battery detected" state in the strip and the details window. It never crashes and never invents a value.
- **Start with Windows & Lock Position** — Toggle anytime via right-click; no admin rights required.

---

## Controls & Tips

| Action | Result |
| :--- | :--- |
| **Drag widget** | Move anywhere or snap back to the taskbar |
| **Right-click widget or tray icon** | Open settings (Layout, Opacity, Charge Alerts, Startup, Auto-Hide, Reset) |
| **Double-click widget or tray icon** | Open **Battery Details & Wear History** |
| **Left-click tray icon** | Quickly show / hide the battery meter |
| **`BatteryMeter.exe --reset`** | Recover widget position back to the taskbar (also in Start Menu) |

User settings and wear history are stored locally in:

```text
%LocalAppData%\BatteryMeter\
├── settings.json
└── history.json
```

Zero telemetry. Zero internet requests made by the app itself.

---

## How the numbers are read

- **Live charge %, AC state, time left / time to full:** `GetSystemPowerStatus` (kernel32), polled every second — cheap and instant.
- **Design capacity, full-charge capacity, cycle count, manufacturer, chemistry:** WMI `root\WMI` `BatteryStaticData` (the only WMI class that reports cycle count), polled every 60 seconds; `Win32_Battery` is the fallback for capacities. Anything the firmware does not report is shown as **"Not reported"** — never guessed.
- **Voltage and charge/discharge rate:** WMI `root\WMI` `BatteryStatus` (`Voltage`, `Rate` in mW). If the firmware hides the rate, BatteryMeter estimates it from the charge-% change over time against the full-charge capacity.
- **Health %** = full-charge capacity ÷ design capacity. **Wear %** = 100 − health.
- **Wear history:** one snapshot per day is appended to `history.json` (up to 2 years kept). The graph in the details window is drawn only from those real snapshots — no fabricated data.

---

## Build From Source (Windows 10 / 11)

No Visual Studio or external SDK needed — BatteryMeter compiles with the built-in Windows .NET Framework C# compiler (`csc.exe`):

```powershell
git clone https://github.com/grafigrow/BatteryMeter.git
cd BatteryMeter
.\scripts\build.ps1
```

This produces `dist\BatteryMeter.exe`, a portable ZIP, and (if Inno Setup 6 is installed) a Setup installer, plus `dist\SHA256SUMS.txt`.

Run the verification suite after building:

```powershell
.\scripts\test.ps1
```

It checks binary metadata, compiles and runs unit tests against the core logic (health %, time formatting, rate formatting, settings validation, history round-trip), verifies the portable ZIP and installer, and tests the live launch plus the single-instance mutex.

## Microsoft Store (MSIX)

The Store package is built on a Windows PC from the template in `store/msix/AppxManifest.xml` — see the NetSpeedMeter MSIX guide for the step-by-step (MSIX Packaging Tool route, WACK pass before upload). **Before packing, reserve "BatteryMeter by GrafiGrow" in Partner Center and replace the Identity Name in the manifest with the exact name Partner Center gives you** — the manifest currently carries the expected name as a clearly-marked placeholder. The Publisher ID in the manifest is the real GrafiGrow publisher ID, shared with NetSpeedMeter and SysMeter. Generate the tile art with:

```powershell
pip install pillow
python store\msix\build_icons.py
```

> **Build status (honest):** v1.0.0 source **compiles cleanly with Mono's `mcs` on Linux (0 errors, 0 warnings, 64,512-byte exe)** and the unit tests in `scripts\test.ps1` **pass under Mono** (health %, time/rate formatting, settings validation, history round-trip). `mcs` is not Microsoft's `csc.exe`, and the GUI has not been run — so the Windows `csc.exe` build (`.\scripts\build.ps1`), the full `.\scripts\test.ps1` run (including live launch + mutex check), and the WACK check on the MSIX still have to be done on a Windows 10/11 PC before any Store upload. Nothing here claims a Windows build, a WACK pass, or a Store listing until those have actually happened.
