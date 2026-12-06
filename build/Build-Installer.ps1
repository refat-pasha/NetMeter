<#
.SYNOPSIS
    Builds dist\installer\NetMeter-<version>-setup.exe: a real installer for Net Meter.

.DESCRIPTION
    Runs the two things needed in order - the standalone exe, then the Inno Setup
    compiler over installer.iss - and fails loudly if either is missing.

    The exe is built first rather than assumed, because installer.iss packages whatever is
    in dist\. Compiling the installer against a stale exe would ship yesterday's build
    under today's version number, which is the kind of thing nobody notices until a bug
    that was fixed two days ago is reported again.

    Inno Setup is a prerequisite and is not installed by this script. It is a per-user
    install, available through the package manager:

        winget install JRSoftware.InnoSetup

.PARAMETER Configuration
    Release by default.

.PARAMETER OutputDirectory
    Where the installer lands. "dist\installer" by default.

.EXAMPLE
    .\build\Build-Installer.ps1

.EXAMPLE
    .\build\Build-Installer.ps1 -SkipPublish
    Recompiles the installer against the exe already in dist\.
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [string] $OutputDirectory = 'dist\installer',
    [switch] $SkipPublish
)

$ErrorActionPreference = 'Stop'

$here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$root = Split-Path -Parent $here

function Find-InnoCompiler {
    $candidates = @(
        { Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe' },
        { Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe' },
        { Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe' }
    )

    foreach ($candidate in $candidates) {
        try {
            $path = & $candidate
        }
        catch {
            # The env var behind this candidate is absent (a 32-bit host, say): skip
            # it rather than aborting the whole search.
            continue
        }

        if ($path -and (Test-Path $path)) {
            return $path
        }
    }

    return $null
}

if (-not $SkipPublish) {
    Write-Host 'Building the standalone exe first.' -ForegroundColor Cyan

    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'Publish-Standalone.ps1') `
        -Configuration $Configuration

    if ($LASTEXITCODE -ne 0) {
        throw 'The standalone publish failed, so there is nothing to package.'
    }
}

$exe = Join-Path $root 'dist\NetMeter.exe'

if (-not (Test-Path $exe)) {
    throw "No NetMeter.exe in dist\. Run this script without -SkipPublish, or run build\Publish-Standalone.ps1 first."
}

$icon = Join-Path $here 'NetMeter.ico'

if (-not (Test-Path $icon)) {
    Write-Host 'Generating the application icon.' -ForegroundColor Cyan
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'New-Icon.ps1')

    if ($LASTEXITCODE -ne 0) {
        throw 'The icon generator failed, so the installer would be built without its icon.'
    }
}

$iscc = Find-InnoCompiler

if (-not $iscc) {
    throw @'
Inno Setup was not found. It is a prerequisite for building the installer:

    winget install JRSoftware.InnoSetup

Or drop the exe from dist\ on its own; it runs on any 64-bit Windows without installing.
'@
}

$output = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory
} else {
    Join-Path $root $OutputDirectory
}

New-Item -ItemType Directory -Path $output -Force | Out-Null

Write-Host ''
Write-Host 'Compiling the installer.' -ForegroundColor Cyan

# ISCC resolves SourceDir and OutputDir in the script relative to the script's own
# folder, so the working directory stays here while it runs. /O then overrides the
# script's OutputDir with the caller's: without it, -OutputDirectory was accepted,
# ignored by the compiler, and the script then failed to find the setup.exe it had
# just been told to look for somewhere else.
Push-Location $here

try {
    & $iscc "/O$output" (Join-Path $here 'installer.iss')

    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

$setup = Get-ChildItem $output -Filter '*-setup.exe' | Sort-Object LastWriteTime -Descending | Select-Object -First 1

if (-not $setup) {
    throw "The compiler reported success but produced no setup.exe in $output."
}

Write-Host ''
Write-Host ("{0}  ({1:N1} MB)" -f $setup.FullName, ($setup.Length / 1MB)) -ForegroundColor Green
Write-Host 'Run it to install. It adds a Start menu entry, an uninstaller, and an optional desktop shortcut.'