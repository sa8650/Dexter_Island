; Inno Setup 6 script for Desktop Control Center.
;
; Per-user install into %LOCALAPPDATA%\Programs. No elevation is requested, and
; no service, scheduled task, or system-wide registry key is created. The
; application itself offers "start with Windows" as a per-user opt-in.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

; Windows file-version resources are strictly numeric, so a pre-release suffix
; such as "-rc.1" is stripped for VersionInfoVersion only.
#ifndef AppVersionNumeric
  #define AppVersionNumeric "0.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts\release"
#endif

#define AppName "Desktop Control Center"
#define AppPublisher "Dexter Island"
#define AppExeName "DesktopControlCenter.exe"
#define ProjectUrl "https://github.com/sa8650/Dexter_Island"

[Setup]
AppId={{6F1C2D9A-8A4B-4E4E-9E5C-1B7E0B0C4A11}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#ProjectUrl}
AppSupportURL={#ProjectUrl}/issues
AppUpdatesURL={#ProjectUrl}/releases
VersionInfoVersion={#AppVersionNumeric}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} installer
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#OutputDir}
OutputBaseFilename=DesktopControlCenter-{#AppVersion}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExeName}
SetupIconFile=..\src\DesktopControlCenter.App\Resources\app.ico
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Only the install directory is removed. User data in %LOCALAPPDATA%\DesktopControlCenter
; is deliberately preserved so that uninstalling never destroys notes or tasks.
Type: filesandordirs; Name: "{app}"

[Code]
// Ask before removing user data on uninstall; default is to keep it.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\DesktopControlCenter');
    if DirExists(DataDir) then
    begin
      if MsgBox('Also delete your local Desktop Control Center data?' + #13#10 +
                DataDir + #13#10#13#10 +
                'Choose No to keep your notes, tasks and history.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;
