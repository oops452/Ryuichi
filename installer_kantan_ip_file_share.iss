#define MyAppName "かんたんIPファイル共有"
#define MyAppVersion "0.1.1"
#define MyAppPublisher "KOTO SOFT"
#define MyAppExeName "KantanIpFileShare.exe"
#define FirewallRuleName "KantanIpFileShare TCP 50505"

[Setup]
AppId={{A6F3E79A-0F2C-4D4A-9D20-6BC807E2C501}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\KOTO SOFT\{#MyAppName}
DefaultGroupName=KOTO SOFT\{#MyAppName}
DisableProgramGroupPage=yes
OutputDir=F:\installer_output_ip_share
OutputBaseFilename=KantanIpFileShare_Setup_v0_1_1
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayName={#MyAppName} v{#MyAppVersion}
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=F:\project\KantanIpFileShare\KantanIpFileShare.ico
PrivilegesRequired=admin

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "desktopicon"; Description: "デスクトップにショートカットを作成する"; GroupDescription: "追加アイコン:"

[Files]
Source: "F:\project\KantanIpFileShare\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{cmd}"; Parameters: "/C netsh advfirewall firewall delete rule name=""{#FirewallRuleName}"" >nul 2>nul"; Flags: runhidden
Filename: "{cmd}"; Parameters: "/C netsh advfirewall firewall add rule name=""{#FirewallRuleName}"" dir=in action=allow program=""{app}\{#MyAppExeName}"" enable=yes protocol=TCP localport=50505 profile=any"; Flags: runhidden
Filename: "{app}\{#MyAppExeName}"; Description: "{#MyAppName} を起動する"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C netsh advfirewall firewall delete rule name=""{#FirewallRuleName}"" >nul 2>nul"; Flags: runhidden