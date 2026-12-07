#define AppName "NextStar Desktop"
#define AppVersion "2.1.0"
#define AppPublisher "NextStar Football Intelligence"
#define AppExe "NextStar.Desktop.exe"

[Setup]
AppId={{8C83D9DF-7E08-48D2-83F6-7352CA351C64}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\NextStar
DefaultGroupName=NextStar Desktop
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
OutputDir=..\artifacts
OutputBaseFilename=NextStar-Setup-{#AppVersion}
SetupIconFile=..\src\NextStar.Desktop\Assets\nextstar.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
Uninstallable=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"; Flags: unchecked

[Files]
Source: "..\artifacts\NextStarDesktop\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\NextStar Desktop"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\NextStar Desktop"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Lancer NextStar Desktop"; Flags: postinstall nowait skipifsilent
