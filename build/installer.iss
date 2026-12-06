; Net Meter installer.
;
; Builds a real setup.exe: installs to the user's Programs folder, adds a Start menu
; entry and an uninstaller, and can register the app to start at sign-in.
;
; It packages the standalone exe from dist\, which already carries the .NET runtime, so
; there are no prerequisites to detect and the result runs on a clean machine.
;
; Build it with build\Build-Installer.ps1, which publishes the exe first.

#define AppName "Net Meter"
#define AppVersion "1.1.0"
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

; CloseApplications is left on because it is the right mechanism when Restart Manager can
; see the app, and costs nothing when it cannot. It is not sufficient on its own: with a
; tray app that never registers its file usage, Restart Manager reports "Found 0 files to
; register" and the replacement still fails. StopRunningApp below is what actually makes
; an upgrade work.
CloseApplications=yes
CloseApplicationsFilter=*.exe|*.dll|*.pdb
RestartApplications=no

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
; The value name and command line are exactly what the app itself manages (its
; StartupManager writes "NetMeter.NetMeter", with --quiet). A differently-named entry
; left Windows launching the app twice at every sign-in, the settings checkbox
; reporting "off" while it still ran, and a value the uninstaller did not own — so
; after removing the app it pointed at a deleted exe and errored at every sign-in.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; ValueName: "NetMeter.NetMeter"; \
    ValueData: """{app}\{#AppExeName}"" --quiet"; \
    Flags: uninsdeletevalue; Tasks: startup

[Code]
{ Stops a running copy before the new files are written.

  A Windows executable cannot be replaced while it is running, so an upgrade over an
  existing install fails with "DeleteFile failed; code 5 - Access is denied" and the only
  way out is cancelling. Restart Manager is the mechanism designed for this and is enabled
  above, but it found nothing to act on here: the app lives in the tray and never
  registers its file usage, so the log reads "Found 0 files to register with
  RestartManager" and the prompt never appears.

  Since the process is ours and the only thing holding the file open is a monitor the
  user is about to replace anyway, closing it is unambiguous. taskkill reports 128 when
  nothing matched, which is the common case on a first install and is not an error here. }
function StopRunningApp(out WasRunning: Boolean): Boolean;
var
  ResultCode: Integer;
begin
  WasRunning := False;

  Result := Exec(
    ExpandConstant('{sys}\taskkill.exe'),
    '/F /IM {#AppExeName}',
    '',
    SW_HIDE,
    ewWaitUntilTerminated,
    ResultCode);

  { taskkill exits 0 when it terminated something and 128 when nothing matched, which is
    the ordinary case on a first install. }
  WasRunning := Result and (ResultCode = 0);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  WasRunning: Boolean;
begin
  if CurStep <> ssInstall then
  begin
    exit;
  end;

  if not StopRunningApp(WasRunning) then
  begin
    Log('taskkill could not be run; the install continues and may fail if Net Meter is open.');
    exit;
  end;

  if WasRunning then
  begin
    { One short wait, not a loop. taskkill reports the process is gone before Windows has
      finished tearing the image down, but only briefly. An earlier version polled
      taskkill until it stopped matching, which never happened: Exec returns true whenever
      the process was launched, which is always, so the loop ran to its full forty
      iterations and added ten seconds to every install. }
    Sleep(1200);
  end;
end;