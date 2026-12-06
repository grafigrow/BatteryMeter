$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$OutDir = Join-Path $RootDir "store-assets\screenshots"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$ExePath = Join-Path $RootDir "dist\BatteryMeter.exe"
if (-not (Test-Path $ExePath)) {
    throw "Missing $ExePath. Run .\scripts\build.ps1 first."
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class BatteryCapHelper {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public static List<IntPtr> FindPidWindows(uint pid, string titleContains) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            uint p;
            GetWindowThreadProcessId(h, out p);
            if (p != pid) return true;
            RECT r;
            GetWindowRect(h, out r);
            if ((r.Right - r.Left) < 20 || (r.Bottom - r.Top) < 15) return true;
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, 256);
            if (string.IsNullOrEmpty(titleContains) || sb.ToString().IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) >= 0) {
                list.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static void DoubleClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(60);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    public static void RightClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0008, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0010, 0, 0, 0, UIntPtr.Zero);
    }

    public static void SendEscape() {
        keybd_event(0x1B, 0, 0, UIntPtr.Zero);
        keybd_event(0x1B, 0, 2, UIntPtr.Zero);
    }
}
"@

[BatteryCapHelper]::SetProcessDPIAware() | Out-Null

function Save-FullScreen([string]$fileName) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $outPath = Join-Path $OutDir $fileName
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
    Write-Host "Saved $outPath ($($bounds.Width)x$($bounds.Height))" -ForegroundColor Green
}

Write-Host "Temporarily minimizing open windows for clean BatteryMeter screenshots (~8s)..." -ForegroundColor Cyan
Start-Sleep -Seconds 2
$shell = New-Object -ComObject Shell.Application
$shell.MinimizeAll()
Start-Sleep -Milliseconds 900

Get-Process BatteryMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

$proc = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 3

$stripWins = [BatteryCapHelper]::FindPidWindows([uint32]$proc.Id, "")
if ($stripWins.Count -gt 0) {
    $stripHwnd = $stripWins[0]
    $rect = New-Object BatteryCapHelper+RECT
    [BatteryCapHelper]::GetWindowRect($stripHwnd, [ref]$rect) | Out-Null

    $wWidth = $rect.Right - $rect.Left
    $wHeight = $rect.Bottom - $rect.Top
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $tbHeight = $bounds.Height - $wa.Bottom
    if ($tbHeight -gt 10) {
        $targetY = $wa.Bottom + [int][Math]::Max(2, ($tbHeight - $wHeight) / 2)
        $targetX = [int]($bounds.Width - $wWidth - 260)
        [BatteryCapHelper]::SetWindowPos($stripHwnd, [IntPtr](-1), $targetX, $targetY, 0, 0, 0x0001 -bor 0x0010) | Out-Null
        Start-Sleep -Milliseconds 350
        [BatteryCapHelper]::GetWindowRect($stripHwnd, [ref]$rect) | Out-Null
    }

    $cx = [int](($rect.Left + $rect.Right) / 2)
    $cy = [int](($rect.Top + $rect.Bottom) / 2)

    [BatteryCapHelper]::SetCursorPos([int]($bounds.Width / 2), [int]($bounds.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 300
    Save-FullScreen "01-desktop-banner.png"

    [BatteryCapHelper]::RightClick($cx, $cy)
    Start-Sleep -Milliseconds 600
    Save-FullScreen "02-taskbar-menu.png"
    [BatteryCapHelper]::SendEscape()
    Start-Sleep -Milliseconds 400

    [BatteryCapHelper]::DoubleClick($cx, $cy)
    Start-Sleep -Seconds 3

    $detailsWins = [BatteryCapHelper]::FindPidWindows([uint32]$proc.Id, "Battery Details")
    if ($detailsWins.Count -gt 0) {
        $dHwnd = $detailsWins[0]
        $dRect = New-Object BatteryCapHelper+RECT
        [BatteryCapHelper]::GetWindowRect($dHwnd, [ref]$dRect) | Out-Null
        $dw = $dRect.Right - $dRect.Left
        $dh = $dRect.Bottom - $dRect.Top
        $dx = [int](($bounds.Width - $dw) / 2)
        $dy = [int](($wa.Bottom - $dh) / 2)
        [BatteryCapHelper]::SetWindowPos($dHwnd, [IntPtr](-1), $dx, $dy, 0, 0, 0x0001) | Out-Null
        [BatteryCapHelper]::SetCursorPos([int]($bounds.Width / 2), 80) | Out-Null
        Start-Sleep -Milliseconds 500
        Save-FullScreen "03-details-wear-history.png"
    }
}

Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
$shell.UndoMinimizeAll()
Write-Host "ALL BATTERYMETER SCREENSHOTS CAPTURED in $OutDir" -ForegroundColor Cyan
