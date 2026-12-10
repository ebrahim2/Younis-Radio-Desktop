[Setup]
AppName=يونس راديو
AppVersion=10.0
AppPublisher=Younis Radio
DefaultDirName={autopf}\YounisRadio
DefaultGroupName=يونس راديو
OutputDir=installer-out
OutputBaseFilename=Younis-Radio-Setup-v10.0
SetupIconFile=app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "إنشاء اختصار على سطح المكتب"; GroupDescription: "اختصارات إضافية:"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\يونس راديو"; Filename: "{app}\YounisRadioDesktop.exe"; IconFilename: "{app}\app.ico"
Name: "{autodesktop}\يونس راديو"; Filename: "{app}\YounisRadioDesktop.exe"; IconFilename: "{app}\app.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\YounisRadioDesktop.exe"; Description: "تشغيل يونس راديو الآن"; Flags: nowait postinstall skipifsilent
