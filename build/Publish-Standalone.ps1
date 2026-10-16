<#
.SYNOPSIS
    Builds dist\NetMeter.exe: one self-contained file, runnable on any 64-bit Windows.

.DESCRIPTION
    The ordinary build produces a folder of assemblies that only runs where the matching
    .NET runtime is installed. This produces the thing you can hand someone: a single exe
    that carries its own runtime.

    The runtime identifier is passed as a global property rather than set in the project,
    because MSBuild flows global properties to referenced projects and ordinary property
    values are not flowed. Without it, NetMeter.Data would restore its architecture-neutral
    SQLite assets and the native e_sqlite3.dll would be missing from the bundle.

    Trimmed and ReadyToRun are both left off. Trimming breaks WinForms, which resolves
    types reflectively in ways the trimmer cannot see; ReadyToRun would grow the file by
    roughly a third to save startup time nobody would notice on a tray-resident app.

.PARAMETER Configuration
    Release by default.

.PARAMETER OutputDirectory
    Where the exe lands. "dist" by default.

.EXAMPLE
    .\build\Publish-Standalone.ps1
    .\build\Publish-Standalone.ps1 -Configuration Debug
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [string] $OutputDirectory = 'dist'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\NetMeter.App\NetMeter.App.csproj'
$output = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory
} else {
    Join-Path $root $OutputDirectory
}

# A running copy would hold the file open, so the build fails with a confusing error
# about a locked file rather than a useful one.
Get-Process -Name NetMeter -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

if (Test-Path $output) {
    Remove-Item $output -Recurse -Force
}

Write-Host "Publishing a standalone NetMeter.exe to $output" -ForegroundColor Cyan

& dotnet publish $project `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:PublishTrimmed=false `
    -p:PublishReadyToRun=false `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:SatelliteResourceLanguages=en `
    --output $output `
    --nologo

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exe = Join-Path $output 'NetMeter.exe'

if (-not (Test-Path $exe)) {
    throw "The publish reported success but produced no NetMeter.exe in $output."
}

$strays = @(Get-ChildItem $output -File | Where-Object { $_.Name -ne 'NetMeter.exe' })

Write-Host ''
Write-Host ("NetMeter.exe   {0:N1} MB" -f ((Get-Item $exe).Length / 1MB)) -ForegroundColor Green

if ($strays.Count -gt 0) {
    Write-Warning "Expected a single file but $($strays.Count) others were produced: $($strays.Name -join ', ')"
}

Write-Host "Copy that one file anywhere on 64-bit Windows and run it. No installer, no runtime needed."