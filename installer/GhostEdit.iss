#ifndef AppVersion
  #error AppVersion must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef AppNumericVersion
  #error AppNumericVersion must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef VersionTag
  #error VersionTag must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef PayloadDir
  #error PayloadDir must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef OutputDir
  #error OutputDir must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef SetupIconPath
  #error SetupIconPath must be passed by Build-GhostEditInstaller.ps1
#endif
#ifndef AppPublisher
  #define AppPublisher ""
#endif

[Setup]
; Fixed GhostEdit identity. Keep this value aligned with winget manifests.
AppId={{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1}
AppName=GhostEdit
AppPublisher={#AppPublisher}
AppVersion={#AppVersion}
AppVerName=GhostEdit {#VersionTag}
DefaultDirName={localappdata}\Programs\GhostEdit
DefaultGroupName=GhostEdit
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\GhostEdit.App.exe
UninstallDisplayName=GhostEdit
VersionInfoDescription=GhostEdit installer
VersionInfoProductName=GhostEdit
VersionInfoProductVersion={#AppNumericVersion}
OutputDir={#OutputDir}
OutputBaseFilename=GhostEdit-{#VersionTag}-x64-setup
SetupIconFile={#SetupIconPath}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
PrivilegesRequired=lowest
Uninstallable=yes
CloseApplications=no
RestartIfNeededByRun=no
DisableWelcomePage=no
DisableDirPage=no
DisableReadyPage=no
DisableFinishedPage=no
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=no
ChangesEnvironment=no
CreateUninstallRegKey=yes
UninstallRestartComputer=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\GhostEdit"; Filename: "{app}\GhostEdit.App.exe"
Name: "{autodesktop}\GhostEdit"; Filename: "{app}\GhostEdit.App.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GhostEdit.App.exe"; Description: "Launch GhostEdit"; Flags: postinstall skipifsilent nowait
