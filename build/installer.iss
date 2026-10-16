; Net Meter installer.
;
; Builds a real setup.exe: installs to Program Files, adds a Start menu entry and an
; uninstaller, and can register the app to start at sign-in.
;
; It packages the standalone exe from dist\, which already carries the .NET runtime, so
; there are no prerequisites to detect and the result runs on a clean machine.
;
; Build it with build\Build-Installer.ps1, which publishes the exe first.

#define AppName "Net Meter"
#define AppVersion "1.0.0"
#define AppPublisher "Net Meter"
#define AppExeName "NetMeter.exe"
#define SourceDir "..\dist"
#define OutputDir "..\dist\installer"

[Setup]
AppId={{7B3C1F42-9D5E-4A17-B3C8-6E2A5D7F1B90}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\Net Meter
DefaultGroupName={#AppName}
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExeName}
OutputDir={#OutputDir}
OutputBaseFilename=NetMeter-{#AppVersion}-setup
SetupIconFile=..\build\NetMeter.ico
UninstallDisplaySize=52000000
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Per-user by default, so there is no elevation prompt for something that only ever
; writes to its own AppData. Inno Setup defaults to admin, which would prompt for rights
; the install does not need and put the Run key under an administrator's profile rather
; than the one actually signed in. The dialog still offers a machine-wide install.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "startup";   Description: "Start {#AppName} when I sign in to Windows"; GroupDescription: "Startup:"

[Files]
; The single self-contained exe. Nothing else ships with it.
Source: "{#SourceDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}";           Filename: "{app}\{#AppExeName}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}";     Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
; A checkbox, unticked by the user if they would rather not. Skipped on a silent install
; and on a plain upgrade, so reinstalling does not interrupt a running copy.
Filename: "{app}\{#AppExeName}"; Description: "Start {#AppName} now"; \
    Flags: nowait postinstall skipifsilent

[Registry]
; Written by the installer rather than left to the app's own first run, so "start at
; sign-in" is true the moment the install finishes rather than only after first launch.
; The app rewrites this key itself once it has run, so the two stay in agreement.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; ValueName: "NetMeter"; \
    ValueData: """{app}\{#AppExeName}"""; \
    Flags: uninsdeletevalue; Tasks: startup