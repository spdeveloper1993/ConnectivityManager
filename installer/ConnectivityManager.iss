; Inno Setup script - built by build-installer.ps1
#define AppName    "Connectivity Manager"
#define AppVersion "2.0"
#define AppExe     "ConnectivityManager.exe"

[Setup]
AppId={{B7C1E5A2-4F3D-4C8E-9A57-2D6F1E0C9B31}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=SP
AppCopyright=Developed by SP
AppComments=Developed by SP. Vibe-coded with Claude Code.
AppPublisherURL=https://github.com/spdeveloper1993/ConnectivityManager
AppSupportURL=https://github.com/spdeveloper1993/ConnectivityManager/issues
AppUpdatesURL=https://github.com/spdeveloper1993/ConnectivityManager/releases
VersionInfoCompany=SP
VersionInfoDescription={#AppName} Setup - Developed by SP
VersionInfoCopyright=Developed by SP
SetupIconFile=..\app.ico
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=Output
OutputBaseFilename=ConnectivityManager-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; per-user install by default (no admin needed); the wizard lets the user choose all-users instead
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Messages]
; "Developed by SP" on the setup wizard pages
BeveledLabel=Developed by SP  ·  Vibe-coded with Claude Code
WelcomeLabel2=This will install [name/ver] on your computer.%n%nDeveloped by SP. Vibe-coded with Claude Code.%n%nIt is recommended that you close all other applications before continuing.
FinishedHeadingLabel=Completing the [name] Setup Wizard%nDeveloped by SP

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[InstallDelete]
; clear files from older multi-file builds (e.g. the blocked ConnectivityManager.dll); settings live in %APPDATA%, not here
Type: filesandordirs; Name: "{app}\*"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifexist "MicrosoftEdgeWebview2Setup.exe"
Source: "MicrosoftEdgeWebview2Setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: not WebView2Installed
#endif

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
#ifexist "MicrosoftEdgeWebview2Setup.exe"
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "Installing Microsoft Edge WebView2 Runtime (needed for in-app web pages)..."; Flags: waituntilterminated; Check: not WebView2Installed
#endif
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
const
  WebView2Key = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function WebView2Installed: Boolean;
var
  v: String;
begin
  Result := False;
  if RegQueryStringValue(HKLM32, WebView2Key, 'pv', v) then
    Result := (v <> '') and (v <> '0.0.0.0');
  if (not Result) and RegQueryStringValue(HKCU, WebView2Key, 'pv', v) then
    Result := (v <> '') and (v <> '0.0.0.0');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if MsgBox('Also delete the saved server list, credentials and settings for this Windows user?',
              mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{userappdata}\ConnectivityManager'), True, True, True);
end;
