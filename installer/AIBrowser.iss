; Inno Setup Script for AI Browser By Bipin
; Compile with Inno Setup (iscc installer\AIBrowser.iss) after running .\scripts\publish.ps1

#define MyAppName "AI Browser By Bipin"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Bipin Bihari"
#define MyAppExeName "AIBrowser.exe"
#define SourceDir "..\artifacts\publish\win-x64"

[Setup]
AppId={{8D6B5E3F-4A21-4F92-9B18-3A6A9B02D7C1}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\AIBrowserByBipin
DefaultGroupName={#MyAppName}
PrivilegesRequired=lowest
OutputDir=..\artifacts\installer
OutputBaseFilename=AIBrowserByBipin-Setup-x64
SetupIconFile=..\src\AIBrowser.App\Resources\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
