; Inno Setup script for the Zodiark Launcher installer (ZodiarkLauncherSetup-<version>.exe).
; build.bat compiles it when Inno Setup 6 is installed; it needs bin\ZodiarkLauncher.exe and the
; pictures in obj\ that the launcher draws during the build.

#define ExePath AddBackslash(SourcePath) + "..\bin\ZodiarkLauncher.exe"
#if !FileExists(ExePath)
  #error bin\ZodiarkLauncher.exe is missing: run build.bat first.
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr ParseVersion(ExePath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)

[Setup]
; The AppId stays the same as when this was the Calamity Launcher (up to 1.1.1), so that this
; installer upgrades those installations.
AppId={{8B3F2C1E-5D4A-4E7B-9C61-2A0F7D3E4B19}
AppName=Zodiark Launcher
AppVersion={#AppVersion}
AppVerName=Zodiark Launcher {#AppVersion}
AppPublisher=Zodiark Launcher contributors
AppPublisherURL=https://github.com/forty4ngels/zodiark-launcher
AppSupportURL=https://github.com/forty4ngels/zodiark-launcher/issues
VersionInfoVersion={#AppVersion}
; Installs for the current user without an administrator prompt (into %LOCALAPPDATA%\Programs);
; before the wizard opens, setup asks whether to install for this user only or for all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesInstallIn64BitMode=x64compatible
DefaultDirName={autopf}\Zodiark Launcher
DisableProgramGroupPage=yes
DisableWelcomePage=no
MinVersion=10.0
WizardStyle=modern
WizardImageFile=..\obj\wizard-100.bmp,..\obj\wizard-200.bmp
WizardSmallImageFile=..\obj\wizard-small-100.bmp,..\obj\wizard-small-200.bmp
SetupIconFile=..\obj\zodiark.ico
UninstallDisplayIcon={app}\ZodiarkLauncher.exe
UninstallDisplayName=Zodiark Launcher
CloseApplications=yes
OutputDir=..\bin
OutputBaseFilename=ZodiarkLauncherSetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; An upgrade from the Calamity Launcher (up to 1.1.1): its shortcuts and program file go, the new
; ones below take their place. The program file goes last, because it is what the check looks for.
Type: files; Name: "{autoprograms}\Calamity Launcher.lnk"; Check: UpgradesOldName
Type: files; Name: "{autodesktop}\Calamity Launcher.lnk"; Check: UpgradesOldName
Type: files; Name: "{app}\CalamityLauncher.exe"; Check: UpgradesOldName

[Files]
Source: "..\bin\ZodiarkLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\FAQ.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\banner-*.png"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Zodiark Launcher"; Filename: "{app}\ZodiarkLauncher.exe"
Name: "{autodesktop}\Zodiark Launcher"; Filename: "{app}\ZodiarkLauncher.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ZodiarkLauncher.exe"; Description: "{cm:LaunchProgram,Zodiark Launcher}"; Flags: nowait postinstall skipifsilent

; The launcher's settings (%APPDATA%\ZodiarkLauncher) are left in place on uninstall, so a reinstall
; remembers them. A banner.png you added to the install folder is left too.

[Code]
function UpgradesOldName: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\CalamityLauncher.exe'));
end;

{ Uninstalling while the launcher is open would leave its program file behind, without an entry to remove it. }
function ProgramIsOpen: Boolean;
var
  Exe: String;
  F: TFileStream;
begin
  Result := False;
  Exe := ExpandConstant('{app}\ZodiarkLauncher.exe');
  if not FileExists(Exe) then exit;
  try
    F := TFileStream.Create(Exe, fmOpenReadWrite or fmShareDenyNone);
    F.Free;
  except
    Result := True;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and ProgramIsOpen do
    Result := SuppressibleMsgBox('Zodiark Launcher is still open. Close it, then choose Retry.', mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;
