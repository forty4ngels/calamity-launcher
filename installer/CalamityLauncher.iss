; Inno Setup script for the Calamity Launcher installer (CalamitySetup-<version>.exe).
; build.bat compiles it when Inno Setup 6 is installed; it needs bin\CalamityLauncher.exe and the
; pictures in obj\ that the launcher draws during the build.

#define ExePath AddBackslash(SourcePath) + "..\bin\CalamityLauncher.exe"
#if !FileExists(ExePath)
  #error bin\CalamityLauncher.exe is missing: run build.bat first.
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr ParseVersion(ExePath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)

[Setup]
AppId={{8B3F2C1E-5D4A-4E7B-9C61-2A0F7D3E4B19}
AppName=Calamity Launcher
AppVersion={#AppVersion}
AppVerName=Calamity Launcher {#AppVersion}
AppPublisher=Calamity Launcher contributors
AppPublisherURL=https://github.com/forty4ngels/calamity-launcher
AppSupportURL=https://github.com/forty4ngels/calamity-launcher/issues
VersionInfoVersion={#AppVersion}
; Installs for the current user without an administrator prompt (into %LOCALAPPDATA%\Programs);
; before the wizard opens, setup asks whether to install for this user only or for all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesInstallIn64BitMode=x64compatible
DefaultDirName={autopf}\Calamity Launcher
DisableProgramGroupPage=yes
DisableWelcomePage=no
MinVersion=10.0
WizardStyle=modern
WizardImageFile=..\obj\wizard-100.bmp,..\obj\wizard-200.bmp
WizardSmallImageFile=..\obj\wizard-small-100.bmp,..\obj\wizard-small-200.bmp
SetupIconFile=..\obj\calamity.ico
UninstallDisplayIcon={app}\CalamityLauncher.exe
UninstallDisplayName=Calamity Launcher
CloseApplications=yes
OutputDir=..\bin
OutputBaseFilename=CalamitySetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\bin\CalamityLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Calamity Launcher"; Filename: "{app}\CalamityLauncher.exe"
Name: "{autodesktop}\Calamity Launcher"; Filename: "{app}\CalamityLauncher.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\CalamityLauncher.exe"; Description: "{cm:LaunchProgram,Calamity Launcher}"; Flags: nowait postinstall skipifsilent

; The launcher's settings (%APPDATA%\CalamityLauncher) are left in place on uninstall, so a reinstall
; remembers them. A banner.png you added to the install folder is left too.
