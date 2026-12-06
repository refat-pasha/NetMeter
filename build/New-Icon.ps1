<#
.SYNOPSIS
    Draws build\NetMeter.ico: the app's mark as one 64px image.

.DESCRIPTION
    The icon is generated rather than checked in as an opaque binary so it stays in step
    with the colours in Theme.cs, and so its construction is reviewable. One size is
    written on purpose: Windows scales whatever it is not given, and a single 64px image
    stays readable at the small sizes while keeping the container readable by every
    tool on the machine.

    The mark is the same idea as the tray icon: a download arrow and an upload arrow, in
    the app's own green and purple, on the app's dark surface.
#>
[CmdletBinding()]
param(
    # Computed in the body, not here: Windows PowerShell leaves $PSScriptRoot empty in a
    # param default when the script is run with -File.
    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'

if (-not $OutputPath) {
    $here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
    $OutputPath = Join-Path $here 'NetMeter.ico'
}

Add-Type -AssemblyName System.Drawing

# Kept in step with Theme.cs (Surface, Download, Upload).
$Surface  = [System.Drawing.Color]::FromArgb(24, 30, 40)
$Download = [System.Drawing.Color]::FromArgb(74, 222, 152)
$Upload   = [System.Drawing.Color]::FromArgb(167, 139, 250)

function New-Mark([int] $size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)

    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $u = $size / 64.0

    # Rounded plate, so the mark still reads at 16px instead of dissolving into the corner.
    $plate = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 14 * $u
    $d = $r * 2
    $plate.AddArc((New-Object System.Drawing.RectangleF(0, 0, $d, $d)), 180, 90)
    $plate.AddArc((New-Object System.Drawing.RectangleF(($size - $d), 0, $d, $d)), 270, 90)
    $plate.AddArc((New-Object System.Drawing.RectangleF(($size - $d), ($size - $d), $d, $d)), 0, 90)
    $plate.AddArc((New-Object System.Drawing.RectangleF(0, ($size - $d), $d, $d)), 90, 90)
    $plate.CloseFigure()

    $plateBrush = New-Object System.Drawing.SolidBrush($Surface)
    $g.FillPath($plateBrush, $plate)
    $plateBrush.Dispose()

    $platePen = New-Object System.Drawing.Pen($Surface, (4 * $u))
    $g.DrawPath($platePen, $plate)
    $platePen.Dispose()

    $u1 = $size / 32.0

    # Two arrows side by side: download on the left, upload on the right.
    $arrows = @(
        @{ X = 6 * $u1;  Colour = $Download; Down = $true },
        @{ X = 18 * $u1; Colour = $Upload;   Down = $false }
    )

    foreach ($arrow in $arrows) {
        $w = 8 * $u1
        $h = 20 * $u1
        $x = $arrow.X
        $y = 6 * $u1

        $stemW = $w * 0.40
        $stemX = $x + (($w - $stemW) / 2)

        if ($arrow.Down) {
            $stemTop = $y
            $stemBot = $y + ($h * 0.60)
            $headTop = $y + ($h * 0.40)
            $tipY    = $y + $h
        } else {
            $stemTop = $y + ($h * 0.40)
            $stemBot = $y + $h
            $headTop = $y + ($h * 0.60)
            $tipY    = $y
        }

        $brush = New-Object System.Drawing.SolidBrush($arrow.Colour)

        # Stem and head filled as two plain shapes rather than combined into one
        # GraphicsPath. A path holding a rectangle and a polygon fills under the
        # alternate rule, so where the head overlaps the stem the two cancel and the
        # arrow comes out hollow.
        $g.FillRectangle($brush, $stemX, $stemTop, $stemW, ($stemBot - $stemTop))

        $head = [System.Drawing.PointF[]] @(
            (New-Object System.Drawing.PointF($x, $headTop)),
            (New-Object System.Drawing.PointF(($x + $w), $headTop)),
            (New-Object System.Drawing.PointF(($x + ($w / 2)), $tipY))
        )

        $g.FillPolygon($brush, $head)

        $brush.Dispose()
    }

    $plate.Dispose()
    $g.Dispose()

    return $bmp
}


# Written by GDI+ rather than by hand. Building an .ico container by hand is a well
# documented format and an easy one to get subtly wrong - a 91-byte file that no reader
# will accept is the sort of mistake that looks fine until something tries to open it.
# Icon.FromHandle followed by Icon.Save produces a file that every tool can read.
#
# One size, not seven. Windows scales whatever it is not given, and the small sizes are
# the ones it actually asks for, so shipping 16/24/32/48/64 by hand buys sharpness in
# large-icon views at the cost of a container that only half the tools on a machine
# understand.
$size = 64

$bitmap = New-Mark $size

$handle = $bitmap.GetHicon()

try {
    $icon = [System.Drawing.Icon]::FromHandle($handle)

    try {
        # Clone before saving: the stream below would otherwise truncate the shared copy.
        $saved = $icon.Clone()
    }
    finally {
        $icon.Dispose()
    }

    $stream = [System.IO.File]::Create($OutputPath)

    try {
        $saved.Save($stream)
    }
    finally {
        $stream.Dispose()
        $saved.Dispose()
    }
}
finally {
    $bitmap.Dispose()

    # The handle came from GetHicon, so it is an icon handle and is ours to destroy -
    # with DestroyIcon, not DeleteObject: icon handles are not GDI objects, and
    # DeleteObject refuses them, so the old call returned false and leaked the handle
    # while the comment claimed it was being freed.
    Add-Type -Namespace NetMeter.Icon -Name User32 -MemberDefinition '
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr handle);
    '

    [void][NetMeter.Icon.User32]::DestroyIcon($handle)
}

Write-Host ("Wrote {0} ({1:N0} bytes, {2}x{2})." -f $OutputPath, (Get-Item $OutputPath).Length, $size) -ForegroundColor Green