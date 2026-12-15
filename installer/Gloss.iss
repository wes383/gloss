#define MyAppName "Gloss"
#ifndef MyAppVersion
#define MyAppVersion "0.1.0"
#endif

[Setup]
AppId={{8F3A6B7E-5E4C-4D3A-9A6F-2C1B7D9E4A11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Gloss
DefaultDirName={localappdata}\Programs\Gloss
DefaultGroupName=Gloss
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
OutputDir=..\artifacts\installer
OutputBaseFilename=Gloss-Setup-{#MyAppVersion}
SetupIconFile=..\src\Gloss\Assets\app.ico
UninstallDisplayIcon={app}\Gloss.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\artifacts\publish\Gloss.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Gloss"; Filename: "{app}\Gloss.exe"
Name: "{autodesktop}\Gloss"; Filename: "{app}\Gloss.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Gloss.exe"; Description: "{cm:LaunchProgram,Gloss}"; Flags: nowait postinstall skipifsilent
