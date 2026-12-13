#define MyAppName "Younis Radio"
#define MyAppVersion "14.4"
#define MyAppPublisher "Younis Radio"
#define MyAppExeName "YounisRadioDesktop.exe"

[Setup]
AppId={{B8F7E3D2-4A91-4C5E-8B1A-1440YOUNIS00}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\YounisRadio
DefaultGroupName={#MyAppName}
OutputDir=dist
OutputBaseFilename=Younis-Radio-Setup-v14.4
SetupIconFile=app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "تشغيل يونس راديو v14.4"; Flags: nowait postinstall skipifsilent
