; Aster installer (Inno Setup 6). Built by: .\build.ps1 -Installer
; Per-user install, no administrator rights needed. User settings in %LOCALAPPDATA%\DynamicIsland are kept on uninstall.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\installer-payload"
#endif

[Setup]
AppId={{8F6C2E1A-5B7D-4E9A-9C31-6A2F0D4B7E55}
AppName=Aster
AppVersion={#AppVersion}
AppVerName=Aster {#AppVersion}
AppPublisher=Aster
DefaultDirName={localappdata}\Programs\Aster
DefaultGroupName=Aster
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=Aster-Setup-{#AppVersion}
SetupIconFile=..\src\DynamicIsland\Assets\icon.ico
UninstallDisplayIcon={app}\Aster.exe
UninstallDisplayName=Aster
Compression=lzma2/ultra64
SolidCompression=yes
LZMANumBlockThreads=4
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Aster

[Tasks]
Name: "startup"; Description: "Start Aster when I sign in to Windows"; Flags: unchecked

[Files]
Source: "{#SourceDir}\Aster.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Aster"; Filename: "{app}\Aster.exe"; Comment: "A tiny island for your desktop"

[Registry]
; Same value name the app itself uses (StartupService), so toggling it in Settings stays in sync.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Aster"; ValueData: """{app}\Aster.exe"""; Tasks: startup

[Run]
Filename: "{app}\Aster.exe"; Description: "Launch Aster now"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM Aster.exe"; Flags: runhidden; RunOnceId: "StopAster"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: string;
begin
  // Remove the autostart entry only if it points at this installation.
  if CurUninstallStep = usPostUninstall then
  begin
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Aster', Value) then
    begin
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Aster');
    end;
  end;
end;
