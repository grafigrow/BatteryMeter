# Antigravity prompt — BatteryMeter by GrafiGrow (copy-paste)

Paste the block below into Antigravity on the Windows 11 PC. It finishes everything the source delivery started: build, test, real screenshots, demo video, GitHub release, Store name reservation, MSIX, WACK, and the Partner Center submission.

---

You are working on Mustafiz's Windows 11 PC. Finish the BatteryMeter by GrafiGrow v1.0.0 release. The complete source is in the folder `BatteryMeter-v1.0.0` — extract it to `C:\dev\BatteryMeter` if it is still a zip. Read `README.md`, `BUILD-NOTES.md`, `STORE-LISTING.md` and `DEMO-STORYBOARD.md` in that folder first and follow them. Do the steps in order. Stop and tell me if any step fails — do not skip ahead and do not guess.

Ground rules for the whole job:
- Never fake a screenshot. Every Store screenshot must be a real capture of the running app on this PC.
- Never upload a package that has not passed the Windows App Certification Kit (WACK). If WACK fails, fix it and re-test.
- Do not press Submit in Partner Center until you have shown me the completed submission summary and I confirm.
- The app collects no data and makes no internet requests. Do not add any telemetry, account, or network call.
- Accounts: GitHub `grafigrow`, Partner Center `mustafiz01623@gmail.com`, Google sign-in `contactfiz0.1@gmail.com` if a browser sign-in is needed.

Step 1 — GitHub repo. Create a public repo named `BatteryMeter` under the `grafigrow` account (use the `gh` CLI if it is installed and signed in, otherwise the browser while signed in as grafigrow). Push the whole `C:\dev\BatteryMeter` folder, MIT license included. Tell me the repo URL.

Step 2 — Build and test. Open PowerShell in `C:\dev\BatteryMeter` and run `.\scripts\build.ps1` (it compiles with the built-in Windows C# compiler, csc.exe). Fix any compile error and rebuild until it succeeds. Then run the full `.\scripts\test.ps1` — the app must launch, the taskbar strip must show live battery % / health % / time left, double-click must open the details window, the right-click menu must work, and it must survive an Explorer restart. If Inno Setup is installed, also build the Setup.exe installer. Tell me the build result and the exe size.

Step 3 — Real screenshots. With the app running on this PC, capture the 4 Store screenshots at exactly 1366x768 following the shot list in `DEMO-STORYBOARD.md` (taskbar strip, details window, wear history, charge alert). Save them in `C:\dev\BatteryMeter\store-assets\screenshots\`. Show me each one.

Step 4 — Demo video. Record the ~55-second showcase exactly as scripted in `DEMO-STORYBOARD.md` on a clean desktop: no other windows open, no file names that look like pirated movies, no copyrighted material anywhere in frame. Save it as `BatteryMeter-Demo-55s.mp4` in the repo folder and show it to me.

Step 5 — Privacy page. The shared privacy page at https://grafigrow.github.io/NetSpeedMeter/privacy.html currently covers NetSpeedMeter and SysMeter only. In the `grafigrow/NetSpeedMeter` repo, add one line covering BatteryMeter with the same wording (no data collection, everything local). Push it and verify the page loads with the new line.

Step 6 — Reserve the Store name. In Partner Center (signed in as mustafiz01623@gmail.com), reserve the app name "BatteryMeter by GrafiGrow". Tell me the Store ID and the Package Identity Name it gives you. Then open `C:\dev\BatteryMeter\store\msix\AppxManifest.xml` and replace the PLACEHOLDER Identity Name with the real one. Do not pack the MSIX before this step.

Step 7 — MSIX and WACK. Pack the MSIX with the MSIX Packaging Tool (or makeappx, following `BUILD-NOTES.md`), install it on this PC, and confirm the widget appears, the values move, and it auto-starts with Windows. Then run the Windows App Certification Kit on the .msix. The result must be PASS. If it fails, fix it, rebuild, and re-test.

Step 8 — GitHub release. Publish release v1.0.0 on the repo with the Setup.exe and Portable zip attached, plus SHA256SUMS.

Step 9 — Partner Center submission. Fill in the submission exactly as specified in `STORE-LISTING.md`: Free price, all markets, category Utilities & tools, the privacy URL from Step 5, the description, features, keywords, screenshots from Step 3, and the runFullTrust justification. Set it to publish automatically on pass. Show me the full submission summary and wait for my confirmation before pressing Submit.

Final report: GitHub repo URL, release URL, Store ID and Store URL, WACK result, and confirmation that the submission is ready (or submitted, if I confirmed).
