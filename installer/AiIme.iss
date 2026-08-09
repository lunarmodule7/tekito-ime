; Tekito IME for Windows インストーラー(Inno Setup)
; 設計書§8: 自己完結型シングルファイルexeを %LocalAppData% へ非管理者インストールする。
;
; ビルド手順:
;   1. dotnet publish ..\src\AiIme\AiIme.csproj -c Release -r win-x64 --self-contained ^
;        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ..\publish
;   2. ISCC.exe AiIme.iss   (Inno Setup Compiler。 https://jrsoftware.org/isinfo.php)
;   -> installer\Output\TekitoIME-Setup.exe が生成される

#define MyAppName "Tekito IME"
#define MyAppDirName "TekitoIME"
#define MyAppVersion "0.2.0"
#define MyAppExeName "TekitoIME.exe"
#define MyPublishDir "..\publish"

[Setup]
AppId={{9B4B9C2B-6A9B-4E3F-8C5A-6B1E7B7C9A11}}
; App.xaml.cs の SingleInstanceMutexName と同じ値。実機テストで判明した問題への対処:
; 本アプリはトレイに常駐する設計のため、起動したまま再インストール/アンインストールすると
; 実行中のexe自体を削除できず残ってしまう(Windowsは実行中のPEファイルを削除できないため)。
; AppMutexを指定することで、インストーラー/アンインストーラーが起動中のインスタンスを検出し、
; 終了を促してから処理を続行できるようにする。
AppMutex=AiIme-SingleInstance-9F2E1B7A-6C1D-4E5F-8A2B-3C4D5E6F7A8B
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppName} Project
DefaultDirName={localappdata}\{#MyAppDirName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; 管理者権限を要求しない(ユーザー単位インストール、UACプロンプトなし)
PrivilegesRequired=lowest
OutputDir=Output
OutputBaseFilename=TekitoIME-Setup
Compression=lzma2
SolidCompression=yes
; 署名なし・ローカル動作を起点とする現段階の方針(基本設計書§8・§10)。
; 広範配布に切り替える際はここで SignTool 設定を追加する。
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Files]
Source: "{#MyPublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Readme"; Filename: "{app}\README.txt"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\README.txt"; Description: "Readme.txt を表示する"; Flags: postinstall shellexec skipifsilent unchecked

[UninstallDelete]
; アプリ終了時に自動起動設定(レジストリRunキー)はアプリ自身が管理するため、
; アンインストール時に %LocalAppData%\TekitoIME フォルダの設定・辞書DBも合わせて削除するかは
; ユーザーデータ保護の観点から残す(手動削除を案内)。
