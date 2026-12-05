# Changelog

All notable changes to BatteryMeter by GrafiGrow will be documented here.

## [1.0.0] - 2026-12-05

### Added
- Taskbar strip showing battery %, health %, and time left (e.g. `82% · Health 91% · 3h 12m left`), with a small battery icon whose fill tracks the charge level.
- Two layout styles: Two-Line Stacked (Compact) and Single-Line Horizontal, switchable from the right-click menu.
- Double-click details window: design capacity vs full-charge capacity, wear %, cycle count (where the firmware reports it), voltage, charge/discharge rate, manufacturer, device name, and chemistry — plus a GDI+ wear-history graph drawn from daily snapshots, with CSV export and history clearing.
- Charge alerts: balloon notification at 80% while charging ("unplug to protect the battery") and at 20% while discharging ("plug in"), fired once per charge cycle, user-toggleable.
- Daily wear snapshots in `%LocalAppData%\BatteryMeter\history.json` (one per day, up to 2 years kept).
- Fullscreen auto-hide, sleep/wake-safe re-polling, per-monitor High-DPI support, start-with-Windows toggle, tray icon, drag-to-move with taskbar snap, opacity settings, and `--reset` position recovery.
- Desktop-safe "No battery detected" state — never crashes, never invents a value.
- Build script (`scripts\build.ps1`, csc.exe, zero dependencies), verification suite (`scripts\test.ps1`), Inno Setup installer (`installer\BatteryMeter.iss`), and MSIX manifest template (`store\msix\AppxManifest.xml`, Identity Name placeholder pending Partner Center reservation).

### Notes
- v1.0.0 source compiles cleanly with Mono's `mcs` on Linux (0 errors, 0 warnings; unit tests pass under Mono). The Windows `csc.exe` build, the full `scripts\test.ps1` run, and the WACK check are still to be done on a Windows 10/11 PC — see README "Build status".
