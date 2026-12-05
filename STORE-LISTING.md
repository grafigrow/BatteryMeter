# BatteryMeter by GrafiGrow — Microsoft Store Listing (v1.0.0)

## Store title

BatteryMeter by GrafiGrow

## Short description (one line)

Know your laptop battery's real health — charge, health %, and time left, right on your taskbar.

## Full description

BatteryMeter by GrafiGrow puts your laptop battery's real condition on the taskbar, where you can see it at a glance. The taskbar strip shows your current charge, your battery's health percentage, and the estimated time left, so you always know how much usable battery you actually have — not just the charge percentage Windows shows.

Open the details window for the full picture: design capacity versus full-charge capacity, wear percentage, cycle count, voltage, and charge/discharge rate, plus your wear history over time. Set charge alerts at 80% (time to unplug) and 20% (time to plug in) to look after your battery's lifespan. BatteryMeter reads your battery's own firmware data and keeps everything on your device — no account, no telemetry, no data leaves your PC.

## Features

- Taskbar strip showing battery %, health %, and time left at a glance
- Battery health from real firmware data — design vs. full-charge capacity and wear %
- Details window with cycle count, voltage, charge/discharge rate, and wear history
- Charge alerts at 80% (unplug) and 20% (plug in) to protect battery lifespan
- Works on Windows 10 & 11 laptops — no admin rights required
- No account, no ads, no telemetry — all data stays on your device

## Keywords

1. battery health
2. battery monitor
3. laptop battery
4. battery wear
5. taskbar battery

## Category

Utilities & tools

## Age rating

Everyone / 3+. No user-generated content, no chat, no purchases, no ads. The app only reads the device's own battery data and displays it locally.

## runFullTrust justification (paste in Partner Center)

BatteryMeter by GrafiGrow requires the runFullTrust capability because it is a desktop taskbar widget, not a UWP app. It reads battery firmware data via WMI Win32_Battery and the GetSystemPowerStatus API, and draws a taskbar widget that stays visible next to the system tray. It runs as a standard user process with no admin elevation. It collects no data and sends no telemetry — all battery data is read locally and stays on the device.

## Privacy page — action needed before submission

⚠️ The shared privacy page https://grafigrow.github.io/NetSpeedMeter/privacy.html currently covers NetSpeedMeter + SysMeter only. It needs one BatteryMeter line added (stating that BatteryMeter collects no data) before this app is submitted. Do NOT edit the live page without checking the repo first — flag this to Mustafiz / whoever owns the privacy page.
