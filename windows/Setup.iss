#define MyApp "CozyTing"
#define MyVersion "0.7.4"
#define Build "..\.local\published"
[Setup]
AppId=CozyTing.Windows
AppName=窝爱听 CozyTing
AppVersion={#MyVersion}
AppVerName=窝爱听 CozyTing {#MyVersion}
AppPublisher=CozyTing 本地构建
AppCopyright=CozyTing contributors, AGPL-3.0
DefaultDirName={localappdata}\Programs\CozyTing
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
OutputDir=..\.local\setup
OutputBaseFilename=CozyTing-Windows-{#MyVersion}-x64-Setup
SetupIconFile=Cozy.ico
UninstallDisplayIcon={app}\CozyTing.exe
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
ChangesEnvironment=no
VersionInfoVersion={#MyVersion}.0
[Languages]
Name: "zhcn"; MessagesFile: "..\.local\zh.isl"
[Tasks]
Name: "desktop"; Description: "在桌面创建快捷方式"
Name: "rename"; Description: "将已安装的 VB-CABLE 播放设备 CABLE Input 命名为“小米妙播”"
[Files]
Source: "{#Build}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "NAudio-LICENSE.txt"; DestDir: "{app}"
Source: "Network.ps1"; DestDir: "{app}"
Source: "使用说明.txt"; DestDir: "{app}"
[Icons]
Name: "{userprograms}\窝爱听 CozyTing"; Filename: "{app}\CozyTing.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\窝爱听 CozyTing"; Filename: "{app}\CozyTing.exe"; WorkingDir: "{app}"; Tasks: desktop
[Run]
Filename: "{app}\CozyTing.exe"; Parameters: "--rename-cable"; Flags: runhidden waituntilterminated; Tasks: rename
Filename: "{app}\CozyTing.exe"; Description: "打开窝爱听"; Flags: nowait postinstall skipifsilent
[UninstallDelete]
Type: files; Name: "{localappdata}\CozyTing.Windows\host.bin"
Type: files; Name: "{localappdata}\CozyTing.Windows\host.bin.tmp"
Type: files; Name: "{localappdata}\CozyTing.Windows\peer.bin"
Type: files; Name: "{localappdata}\CozyTing.Windows\peer.bin.tmp"
Type: files; Name: "{localappdata}\CozyTing.Windows\options.json"
Type: files; Name: "{localappdata}\CozyTing.Windows\options.json.tmp"
Type: files; Name: "{localappdata}\CozyTing.Windows\check.log"
Type: files; Name: "{localappdata}\CozyTing.Windows\core.log"
Type: dirifempty; Name: "{localappdata}\CozyTing.Windows"
Type: dirifempty; Name: "{app}"
[Registry]
Root: HKCU; Subkey: "Software\CozyTing.Windows"; ValueName: "RenamedEndpoint"; Flags: dontcreatekey uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\CozyTing.Windows"; ValueName: "DriverTool"; Flags: dontcreatekey uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "CozyTing.Windows"; Flags: dontcreatekey uninsdeletevalue
[Code]
function InitializeSetup: Boolean;
var Root: String;
    Search: TFindRec;
begin
  Result := False;
  Root := ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\');
  if FindFirst(Root + '8.0.*', Search) then
  begin
    try
      repeat
        if FileExists(Root + Search.Name + '\System.Windows.Forms.dll') then
          Result := True;
      until not FindNext(Search);
    finally
      FindClose(Search);
    end;
  end;
  if not Result then SuppressibleMsgBox('请先安装微软 .NET 8 桌面运行时 x64，再重新运行安装程序。', mbError, MB_OK, IDOK);
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Params, Exe: String;
    Code: Integer;
begin
  if CurUninstallStep <> usUninstall then exit;
  Exe := ExpandConstant('{app}\CozyTing.exe');
  Params := '--uninstall';
  if UninstallSilent then Params := Params + ' --quiet';
  if FileExists(Exe) then Exec(Exe, Params, '', SW_SHOWNORMAL, ewWaitUntilTerminated, Code);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Exe: String;
    Code: Integer;
begin
  Result := '';
  Exe := ExpandConstant('{app}\CozyTing.exe');
  if FileExists(Exe) then
    if (not Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code)) or (Code <> 0) then
      Result := '请退出正在运行的窝爱听，再试一次。';
end;
