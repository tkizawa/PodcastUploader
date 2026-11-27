; PodcastUploader - Inno Setup Script
; プロジェクトルール:
; - スタンドアロンインストーラは exe 形式で .\Installer フォルダに作成し、ファイル名にはバージョン番号を含めること。
; - 実行環境のアーキテクチャ (x64, arm64 等) に合わせたものを作成すること。
; - 多言語 (日本語・英語) に対応すること。

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0.1"
#endif

#ifndef MyAppArch
  #define MyAppArch "x64"
#endif

#ifndef MyOutputDir
  #define MyOutputDir "Installer"
#endif

#ifndef MySourceDir
  #define MySourceDir "bin\Release\net10.0-windows\win-" + MyAppArch + "\publish"
#endif

#define MyAppName "PodcastUploader"
#define MyAppPublisher "Tomokazu Kizawa"
#define MyAppExeName "PodcastUploader.exe"
#define MyOutputBaseFilename "PodcastUploader_Setup_v" + MyAppVersion + "_" + MyAppArch

[Setup]
AppId={{155766DD-3053-4903-A1ED-B4832B9C69C4}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
LicenseFile=LICENSE
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
OutputDir={#MyOutputDir}
OutputBaseFilename={#MyOutputBaseFilename}
SetupIconFile=Resources\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

#if MyAppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MySourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
