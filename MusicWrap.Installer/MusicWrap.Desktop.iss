#define AppName "MusicWrap"
#define AppVersion "2026.12.27-alpha.1"
#define AppExeName "MusicWrap.exe"
#define AppId "SilencedSign87.MusicWrap"

[Setup]
AppId={{A8B2D6E1-4C7F-49A3-9D21-6F3E8B5C102A}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=MusicWrap
DefaultDirName={autopf}\MusicWrap
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExeName}
OutputDir=Output
OutputBaseFilename=MusicWrap-Setup
ArchitecturesInstallIn64BitMode=x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=Assets\MusicWrap.ico

[Tasks]
Name: "desktopicon"; Description: "Create desktop shortcut"; GroupDescription: "Shortcuts"; Flags: unchecked

[Files]
Source: "..\publish\**"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Assets\MusicWrap.ico"; DestDir: "{app}"; DestName: "MusicWrap.ico"

[Icons]
Name: "{group}\MusicWrap"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; AppUserModelID: "{#AppId}"; IconFilename: "{app}\MusicWrap.ico"; IconIndex: 0
Name: "{autodesktop}\MusicWrap"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; AppUserModelID: "{#AppId}"; IconFilename: "{app}\MusicWrap.ico"; IconIndex: 0; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch MusicWrap"; Flags: postinstall nowait skipifsilent
