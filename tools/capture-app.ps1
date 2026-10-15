param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath,

    [Parameter(Mandatory = $true)]
    [string]$OutputDir
)

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class WinCapture2
{
    // Without this, PowerShell runs DPI-unaware and Windows silently *virtualises* every
    // coordinate it hands back: a 575 px window is reported as 460 px. That is why this
    // script used to multiply by the scale factor, and why doing so produced a canvas
    // larger than the window with the app sitting off-centre in its own screenshot.
    // Opting in to per-monitor v2 makes every API report real device pixels, so the
    // numbers can be used as-is.
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    public static readonly IntPtr DpiAwarenessContextPerMonitorAwareV2 = new IntPtr(-4);

    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rc);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rc);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
    [DllImport("user32.dll", SetLastError = true)] public static extern uint GetDpiForWindow(IntPtr hWnd);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

    // HWND_TOPMOST / HWND_NOTOPMOST, used to lift the window above anything that has
    // taken over the desktop while the script was idle.
    public static readonly IntPtr HwndTopmost = new IntPtr(-1);
    public static readonly IntPtr HwndNoTopmost = new IntPtr(-2);

    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoMove = 0x0002;
    public const uint SwpShowWindow = 0x0040;
    public const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    public struct RECT { public int Left, Top, Right, Bottom; }
    public struct POINT { public int X, Y; }
}
"@

$ErrorActionPreference = "Stop"

# Must happen before any window API is used, or the earlier calls are already virtualised.
try {
    if (-not [WinCapture2]::SetProcessDpiAwarenessContext([WinCapture2]::DpiAwarenessContextPerMonitorAwareV2)) {
        Write-Warning "Could not opt in to per-monitor DPI awareness; capture may be scaled incorrectly."
    }
} catch {
    Write-Warning "Per-monitor DPI awareness is unavailable here: $($_.Exception.Message)"
}

# Kill any leftover instance FIRST. The app holds a single-instance mutex, so a second
# launch exits immediately without logging anything, which would look like a failure to
# start when it is really just a collision.
Get-Process -Name NetMeter -ErrorAction SilentlyContinue |
    Stop-Process -Force -ErrorAction SilentlyContinue

Start-Sleep -Seconds 2

# Launch and hold the app for the entire capture, so nothing is torn down mid-screenshot.
$process = Start-Process -FilePath $ExePath -PassThru

$target = $null

try {
    for ($i = 0; $i -lt 40 -and $target -eq $null; $i++) {
        Start-Sleep -Milliseconds 250

        # Poll by process id rather than by name: a launched console host forwards the
        # exit status of the app, and matching on MainWindowHandle handles is unreliable
        # while the tray icon and the form both own windows.
        $candidate = Get-Process -Id $process.Id -ErrorAction SilentlyContinue

        if ($candidate -and $candidate.MainWindowHandle -ne 0) {
            $target = $candidate
        }
    }

    if ($target -eq $null) {
        throw "The app never created a visible window. Log said:`n$((Get-Content (Join-Path $env:APPDATA 'NetMeter\netmeter.log') -ErrorAction SilentlyContinue) -join "`n")"
    }

    $hwnd = $target.MainWindowHandle

    # Restore and raise first, then move. Moving a window that is still hidden confuses the
    # window manager's layout and the capture comes back blank.
    [void][WinCapture2]::ShowWindow($hwnd, 9)
    [void][WinCapture2]::SetForegroundWindow($hwnd)

    # Let the first poll finish so the form has real numbers in it, and so the window
    # finishes being shown and sized by WinForms.
    Start-Sleep -Seconds 6

    # Move it to a clean corner WITHOUT resizing. The app picks its own size from the
    # display DPI, so forcing a size here both stretches the layout away from what a user
    # actually sees and can push the right-hand edge outside the capture canvas.
    $natural = New-Object WinCapture2+RECT
    [void][WinCapture2]::GetWindowRect($hwnd, [ref]$natural)
    [void][WinCapture2]::MoveWindow(
        $hwnd, 200, 120,
        ($natural.Right - $natural.Left), ($natural.Bottom - $natural.Top),
        $true)
    Start-Sleep -Milliseconds 600

    [void][WinCapture2]::SetWindowPos(
        $hwnd, [WinCapture2]::HwndTopmost, 0, 0, 0, 0,
        [WinCapture2]::SwpNoMove -bor [WinCapture2]::SwpNoSize -bor [WinCapture2]::SwpShowWindow)

    Start-Sleep -Milliseconds 600

    $dpi = [WinCapture2]::GetDpiForWindow($hwnd)
    if ($dpi -eq 0) { $dpi = 96 }
    $scale = $dpi / 96.0

    $client = New-Object WinCapture2+RECT
    [void][WinCapture2]::GetClientRect($hwnd, [ref]$client)

    $origin = New-Object WinCapture2+POINT
    $origin.X = 0; $origin.Y = 0
    [void][WinCapture2]::ClientToScreen($hwnd, [ref]$origin)

    # GetClientRect already returns physical pixels for a per-monitor DPI-aware process.
    # Multiplying by the scale again produces a canvas larger than the window, which shows
    # up as the app offset inside its own screenshot with the right-hand edge cut off.
    $w = $client.Right
    $h = $client.Bottom

    Write-Output "Window: $($w)x${h} px  dpi $dpi (scale $scale)  at $($origin.X),$($origin.Y)"

    if (-not (Test-Path $OutputDir)) {
        New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
    }

    $full = Join-Path $OutputDir "full.png"
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.CopyFromScreen($origin.X, $origin.Y, 0, 0, $bmp.Size, [System.Drawing.CopyPixelOperation]::SourceCopy)
    } finally { $g.Dispose() }
    $bmp.Save($full, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()

    Write-Output "FULL: $full"

    $bands = 8
    $bandH = [int]($h / $bands)

    for ($i = 0; $i -lt $bands; $i++) {
        # Overlap neighbouring bands by 4 px so nothing lands exactly on a boundary.
        $y = $origin.Y + ($i * $bandH) - 2
        if ($i -eq 0) { $y = $origin.Y }
        $bh = $bandH + 4

        $b = New-Object System.Drawing.Bitmap($w, $bh)
        $gg = [System.Drawing.Graphics]::FromImage($b)
        try {
            $gg.CopyFromScreen($origin.X, $y, 0, 0, $b.Size, [System.Drawing.CopyPixelOperation]::SourceCopy)
        } finally { $gg.Dispose() }

        $path = Join-Path $OutputDir ("band-" + $i + ".png")
        $b.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $b.Dispose()

        Write-Output "BAND ${i}: $path  (design y=$($i * $bandH), height $bh)"
    }

    $errors = Join-Path $env:APPDATA "DiskMeter\disk-meter.log"
    if (Test-Path $errors) {
        $tail = Get-Content $errors -Tail 4
        Write-Output "--- log tail ---"
        $tail | ForEach-Object { Write-Output "  $_" }
    }
}

finally {
    try {
        if ($target) {
            [void][WinCapture2]::SetWindowPos(
                $target.MainWindowHandle, [WinCapture2]::HwndNoTopmost, 0, 0, 0, 0,
                [WinCapture2]::SwpNoMove -bor [WinCapture2]::SwpNoSize -bor [WinCapture2]::SwpNoActivate)
        }
    } catch { }

    if ($process -and -not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
    }
}
