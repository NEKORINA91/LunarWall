; Lunar Wall installer (Inno Setup 6, free: https://jrsoftware.org/isinfo.php)
; GitHub builds this for you: see .github/workflows/release.yml

#ifndef AppVersion
  #define AppVersion "0.10.2"
#endif

[Setup]
AppId={{5B1F7C52-6E0B-4C5E-A1D7-2C9E4F0B7A31}
AppName=Lunar Wall
AppVersion={#AppVersion}
AppVerName=Lunar Wall {#AppVersion}
AppPublisher=NEKORINA91
AppPublisherURL=https://github.com/NEKORINA91/LunarWall
AppSupportURL=https://github.com/NEKORINA91/LunarWall/issues
DefaultDirName={autopf}\LunarWall
DisableProgramGroupPage=yes
DisableDirPage=yes
; Just for this account, so no administrator prompt
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=LunarWall-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
InfoBeforeFile=..\PRIVACY.md
SetupIconFile=..\src\app.ico
WizardImageFile=side-100.bmp,side-200.bmp
WizardSmallImageFile=corner-55.bmp,corner-110.bmp
UninstallDisplayName=Lunar Wall
UninstallDisplayIcon={app}\LunarWall.exe
CloseApplications=no

[Tasks]
Name: "desktopicon"; Description: "Put a Lunar Wall icon on the desktop"; Flags: unchecked

[InstallDelete]
; Old pages must never mix with a newer program
Type: filesandordirs; Name: "{app}\web"

[Files]
Source: "..\LunarWall.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LunarWall.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\web\*"; DestDir: "{app}\web"; Flags: recursesubdirs ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PRIVACY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\SECURITY.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Lunar Wall"; Filename: "{app}\LunarWall.exe"
Name: "{autodesktop}\Lunar Wall"; Filename: "{app}\LunarWall.exe"; Tasks: desktopicon

[Registry]
; The app adds this itself if you say yes to "Start with Windows". Uninstalling removes it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "LunarWall"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\LunarWall.exe"; Description: "Open Lunar Wall now"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
procedure CloseLunarWall;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im LunarWall.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(1500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseLunarWall;
  Result := '';
end;

function InitializeUninstall: Boolean;
begin
  CloseLunarWall;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if SuppressibleMsgBox('Delete your Lunar Wall settings too, including saved wallpapers, songs and your to-do list?' + #13#10 + #13#10 +
        'Your own videos and pictures are never deleted.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{localappdata}\LunarWall'), True, True, True);
end;
