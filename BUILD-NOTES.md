# BatteryMeter by GrafiGrow — v1.0.0 build notes

**Status: source complete, compile-checked on Linux (Mono mcs). NOT yet built on Windows, NOT WACK-tested, NOT Store-listed. Nothing here claims otherwise.**

## What is ready (in ~/workspace/tools-income-plan/batterymeter/)
- `src/` — 10 C# WinForms files, 2,821 lines, .NET Framework 4.x, zero deps (mirrors NetSpeedMeter/SysMeter: taskbar strip, WMI `Win32_Battery` + `GetSystemPowerStatus`, details window with wear-history graph, 80%/20% charge alerts, JSON in `%LocalAppData%\BatteryMeter\`, no telemetry, no-admin, no-battery graceful state).
- `scripts/build.ps1` + `test.ps1`, `installer/BatteryMeter.iss`, `store/msix/AppxManifest.xml` (Identity Name `Grafigrow.BatteryMeterbyGrafiGrow` = **PLACEHOLDER**, real Publisher `CN=E50B39C4-8452-4092-B79E-38E3241AF382`).
- `README.md`, `CHANGELOG.md`, `LICENSE` (MIT).
- `store-assets/` — 10 images, all exact dimensions verified (icon 512/300, tiles 44/71/150/310, wide 310×150, logo 50, splash 620×300, banner 1280×640) + reproducible `build_assets.py`.
- `STORE-LISTING.md` — title, description, 6 features, 5 keywords, runFullTrust justification.
- `DEMO-STORYBOARD.md` — 6 scenes, ~55s professional showcase + 4-screenshot shot list. All visuals marked "capture on PC after build". Store-safe rules explicit.
- Compile proof: Mono `mcs` clean build, 0 errors, 0 warnings, 64,512-byte PE32 GUI exe (`/tmp/BatteryMeter.exe` — Linux verification artifact only, NOT shippable; rebuild on Windows). Unit tests in `test.ps1` pass under Mono. Two real bugs were found and fixed during verification (CS0170 definite-assignment; DetailsForm layout overlap).

## Still needs Mustafiz's Windows PC (in order)
1. Push to GitHub: create repo `grafigrow/BatteryMeter` (Muse cannot create it — known GitHub App 403), push this folder, release v1.0.0 (Setup.exe + Portable ZIP + SHA256SUMS).
2. On the PC: `.\scripts\build.ps1` with `csc.exe`, then full `.\scripts\test.ps1` (incl. live launch + mutex check).
3. Capture the 4 real Store screenshots (1920×1080) per `DEMO-STORYBOARD.md` shot list + record the 55s demo video. Never fake screenshots.
4. Add one BatteryMeter line to the shared privacy page (repo `grafigrow/NetSpeedMeter`, `privacy.html` — currently covers NetSpeedMeter + SysMeter only).
5. Reserve "BatteryMeter by GrafiGrow" in Partner Center FIRST, then replace the placeholder Identity Name in `store/msix/AppxManifest.xml` with the exact reserved name.
6. Pack the MSIX (MSIX Packaging Tool route per the NetSpeedMeter guide), install-test it, run WACK — must PASS before upload.
7. Submit to the Store (Free, Utilities & tools, listing copy from `STORE-LISTING.md`).

## Notes
- `store/msix/build_icons.py` is a spare copy of the icon builder; the canonical one is `store-assets/build_assets.py`.
- AutoSub remains app #3 in the Store queue; BatteryMeter is the next NEW build after it.
