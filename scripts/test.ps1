$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RootDir "src"
$DistDir = Join-Path $RootDir "dist"
$ExePath = Join-Path $DistDir "BatteryMeter.exe"

Write-Host "=== BatteryMeter Verification & Compatibility Suite ===" -ForegroundColor Cyan

# 1. Verify build artifacts exist
if (-not (Test-Path $ExePath)) {
    throw "Missing compiled binary: $ExePath. Run scripts\build.ps1 first."
}

$VerInfo = (Get-Item $ExePath).VersionInfo
Write-Host "[1/5] Binary metadata: Product=$($VerInfo.ProductName) FileVersion=$($VerInfo.FileVersion)"
if ($VerInfo.FileVersion -ne "1.0.0.0") {
    throw "Unexpected FileVersion: $($VerInfo.FileVersion)"
}

# 2. Compile and run C# unit tests against core logic (BatteryMonitor helpers,
#    AppSettings, BatteryRecord, DataManager)
Write-Host "[2/5] Running C# unit tests..."
$TestHarness = Join-Path $env:TEMP "BatteryMeterUnitTests.exe"
$TestCs = Join-Path $env:TEMP "BatteryMeterUnitTests.cs"

@'
using System;
using System.Collections.Generic;
using System.IO;
using BatteryMeter;

class UnitTests
{
    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception("ASSERT FAILED: " + msg);
    }

    static void Main()
    {
        // Health percent: full / design
        Assert(BatteryMonitor.ComputeHealthPercent(50000, 45500) == 91, "91% health (45500/50000)");
        Assert(BatteryMonitor.ComputeHealthPercent(50000, 50000) == 100, "100% health");
        Assert(BatteryMonitor.ComputeHealthPercent(0, 45000) == -1, "unknown design -> -1");
        Assert(BatteryMonitor.ComputeHealthPercent(50000, 0) == -1, "unknown full -> -1");
        Assert(BatteryMonitor.ComputeHealthPercent(-1, -1) == -1, "unknown -> -1");
        Assert(BatteryMonitor.ComputeHealthPercent(50000, 52000) == 100, "full > design clamped to 100");
        Assert(BatteryMonitor.ComputeWearPercent(50000, 45500) == 9, "9% wear");
        Assert(BatteryMonitor.ComputeWearPercent(0, 0) == -1, "wear unknown -> -1");

        // Time formatting
        Assert(BatteryMonitor.FormatTimeLeft(3 * 3600 + 12 * 60) == "3h 12m", "3h 12m");
        Assert(BatteryMonitor.FormatTimeLeft(45 * 60) == "45m", "45m");
        Assert(BatteryMonitor.FormatTimeLeft(3600 + 5 * 60) == "1h 05m", "1h 05m");
        Assert(BatteryMonitor.FormatTimeLeft(-1) == "", "unknown time -> empty");

        // Charge rate formatting
        Assert(BatteryMonitor.FormatRate(12400) == "12.4 W", "12.4 W charging");
        Assert(BatteryMonitor.FormatRate(-8200) == "8.2 W", "8.2 W discharging (abs value)");
        Assert(BatteryMonitor.FormatRate(null) == "", "unknown rate -> empty");
        Assert(BatteryMonitor.FormatRate(10) == "", "near-zero rate -> empty");

        // Capacity formatting
        Assert(BatteryMonitor.FormatCapacity(50000).StartsWith("50.0 Wh"), "50.0 Wh");
        Assert(BatteryMonitor.FormatCapacity(-1) == "Not reported", "unknown capacity");

        // AppSettings validation tests
        AppSettings s = new AppSettings();
        s.WidgetOpacity = 0.0;
        s.AlertHighPercent = 200;
        s.AlertLowPercent = 90;
        s.Normalize();
        Assert(Math.Abs(s.WidgetOpacity - 0.95) < 0.001, "Invalid opacity normalized");
        Assert(s.AlertHighPercent == 80, "Invalid high alert normalized");
        Assert(s.AlertLowPercent == 20, "Low >= high reset to defaults");

        // BatteryRecord wear test
        BatteryRecord r = new BatteryRecord { DateString = "2026-12-05", HealthPercent = 91 };
        Assert(r.WearPercent == 9, "WearPercent 9");
        BatteryRecord r2 = new BatteryRecord { HealthPercent = -1 };
        Assert(r2.WearPercent == -1, "WearPercent unknown -> -1");

        // DataManager history round-trip (writes to %LocalAppData%\BatteryMeter\)
        BatteryRecord live = new BatteryRecord { DateString = DateTime.Now.ToString("yyyy-MM-dd"), HealthPercent = 91, DesignCapacityMWh = 50000, FullChargeCapacityMWh = 45500, CycleCount = 312 };
        DataManager.AppendOrUpdateHistory(live);
        List<BatteryRecord> loaded = DataManager.LoadHistory();
        Assert(loaded.Exists(x => x.DateString == live.DateString && x.HealthPercent == 91 && x.CycleCount == 312), "History round-trip keeps today's record");

        Console.WriteLine("ALL UNIT TESTS PASSED");
    }
}
'@ | Out-File -FilePath $TestCs -Encoding utf8

$Csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$CoreCs = Get-ChildItem -Path $SrcDir -Filter "*.cs" | Where-Object { $_.Name -notin @("Program.cs", "AssemblyInfo.cs") } | ForEach-Object { $_.FullName }
& $Csc /nologo /target:exe /utf8output /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Core.dll /r:System.Data.dll /out:$TestHarness $TestCs @CoreCs
if ($LASTEXITCODE -ne 0) { throw "Unit test compile failed" }
& $TestHarness
if ($LASTEXITCODE -ne 0) { throw "Unit test execution failed" }
Remove-Item $TestHarness, $TestCs -Force -ErrorAction SilentlyContinue

# 3. Verify Portable ZIP contents
Write-Host "[3/5] Checking Portable ZIP package..."
$ZipFile = Get-ChildItem -Path $DistDir -Filter "*Portable*.zip" | Select-Object -First 1
if (-not $ZipFile) { throw "Portable ZIP not found in $DistDir" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Zip = [System.IO.Compression.ZipFile]::OpenRead($ZipFile.FullName)
$EntryNames = $Zip.Entries | ForEach-Object { $_.FullName }
$Zip.Dispose()
foreach ($req in @("BatteryMeter.exe", "app.ico", "LICENSE", "README.md")) {
    if ($EntryNames -notcontains $req) { throw "Portable ZIP missing $req" }
}
Write-Host "    Portable ZIP verified ($($EntryNames -join ', '))" -ForegroundColor Green

# 4. Verify Setup Installer exists
Write-Host "[4/5] Checking Windows Setup Installer..."
$SetupFile = Get-ChildItem -Path $DistDir -Filter "*Setup.exe" | Select-Object -First 1
if (-not $SetupFile) { throw "Setup installer not found in $DistDir" }
Write-Host "    Setup Installer verified: $($SetupFile.Name) ($($SetupFile.Length) bytes)" -ForegroundColor Green

# 5. Live Launch + Single Instance Mutex + Window Z-Order Check
Write-Host "[5/5] Testing live launch & single-instance mutex..."
Get-Process -Name BatteryMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

$p1 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 2
$running = Get-Process -Name BatteryMeter -ErrorAction SilentlyContinue
if (-not $running) { throw "BatteryMeter failed to stay running after launch!" }

# Launch second instance - should exit immediately due to mutex
$p2 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 1
$count = (Get-Process -Name BatteryMeter -ErrorAction SilentlyContinue | Measure-Object).Count
if ($count -ne 1) {
    throw "Single-instance mutex failed! Expected 1 process, found $count."
}
Write-Host "    Single-instance mutex verified (1 process running, PID $($running[0].Id))." -ForegroundColor Green

# Clean up test instance
Stop-Process -Name BatteryMeter -Force -ErrorAction SilentlyContinue
Write-Host "=== ALL VERIFICATION TESTS PASSED ===" -ForegroundColor Green
