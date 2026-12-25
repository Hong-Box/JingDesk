#define AppName "简境桌面 JingDesk"
#define AppVersion "1.2.0"
#ifndef Payload
#define Payload ".."
#endif
#ifndef OutputPath
#define OutputPath "."
#endif
[Setup]
AppId={{801FAFBE-B24A-4F6E-96F2-B163CCB76774}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Hong
DefaultDirName={localappdata}\Programs\Hong\LiteDesk
DefaultGroupName=简境桌面
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
Compression=lzma2/normal
SolidCompression=yes
OutputDir={#OutputPath}
OutputBaseFilename=JingDesk-1.2.0-Setup-x64
UninstallDisplayIcon={app}\简境桌面.exe
DisableProgramGroupPage=yes
UsePreviousTasks=no
SetupIconFile=..\src\desk.ico
AppMutex=Local\Hong.LiteDesk.1.normal
[Languages]
Name: "zhcn"; MessagesFile: "ChineseSimplified.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "startup"; Description: "随 Windows 登录自动启动（推荐）"; GroupDescription: "开机启动："
Name: "desktopicon"; Description: "创建桌面快捷方式"; Flags: unchecked
[Files]
Source: "{#Payload}\简境桌面.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\使用说明.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD_PARTY_NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\简境桌面"; Filename: "{app}\简境桌面.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\简境桌面"; Filename: "{app}\简境桌面.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\简境桌面.exe"; Description: "启动简境桌面"; Flags: postinstall nowait skipifsilent unchecked
[Code]
#include "StartupPolicy.iss"

const
  RunSubkey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValue = 'Hong.LiteDesk.Autostart';

var
  LastTaskDir: String;
  WantedStartup: Boolean;

function RegGetValueW(hKey: LongWord; lpSubKey, lpValue: String; dwFlags: LongWord;
  var pdwType: LongWord; pvData: LongWord; var pcbData: LongWord): Longint;
  external 'RegGetValueW@advapi32.dll stdcall';

function ReadStartup(var V: String; var IsString: Boolean): Boolean;
var Kind, Bytes: LongWord;
begin
  V := ''; IsString := False;
  Result := RegValueExists(HKCU, RunSubkey, RunValue);
  if not Result then Exit;
  // RRF_RT_REG_SZ: other registry types are not owned even when their text looks similar.
  Kind := 0; Bytes := 0;
  IsString := (RegGetValueW($80000001, RunSubkey, RunValue, $00000002, Kind, 0, Bytes) = 0) and (Kind = 1);
  if IsString then IsString := RegQueryStringValue(HKCU, RunSubkey, RunValue, V);
end;

function NewCommand(Dir: String): String;
begin Result := '"' + AddBackslash(Dir) + '简境桌面.exe"'; end;

function OldCommand(Dir: String): String;
begin Result := '"' + AddBackslash(Dir) + '轻桌面.exe"'; end;

function StartupDefault(Dir: String): Boolean;
var V: String; Exists, IsString, Owned, Upgrading: Boolean;
begin
  Exists := ReadStartup(V, IsString);
  Owned := OwnedStartup(Exists, IsString, V, NewCommand(Dir), OldCommand(Dir));
  Upgrading := FileExists(AddBackslash(Dir) + '简境桌面.exe') or FileExists(AddBackslash(Dir) + '轻桌面.exe');
  Result := DefaultStartupChoice(Upgrading, Exists, Owned);
end;

function HasExplicitTasks(): Boolean;
var I: Integer; Arg: String;
begin
  Result := False;
  for I := 1 to ParamCount do begin
    Arg := Uppercase(ParamStr(I));
    if (Pos('/TASKS=', Arg) = 1) or (Pos('/MERGETASKS=', Arg) = 1) then begin
      Result := True; Exit;
    end;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
var Dir, Tasks: String;
begin
  if (CurPageID <> wpSelectTasks) or HasExplicitTasks() then Exit;
  Dir := WizardDirValue();
  if CompareText(Dir, LastTaskDir) = 0 then Exit;
  LastTaskDir := Dir;
  Tasks := '';
  if StartupDefault(Dir) then Tasks := 'startup';
  if WizardIsTaskSelected('desktopicon') then begin
    if Tasks <> '' then Tasks := Tasks + ',';
    Tasks := Tasks + 'desktopicon';
  end;
  WizardSelectTasks(Tasks);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  WantedStartup := WizardIsTaskSelected('startup');
  if WizardSilent() and not HasExplicitTasks() then
    WantedStartup := StartupDefault(WizardDirValue());
end;

procedure CurStepChanged(CurStep: TSetupStep);
var V, Dir, Command: String; Exists, IsString, Owned, Success: Boolean; Change: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  Dir := ExpandConstant('{app}');
  Command := NewCommand(Dir);
  Exists := ReadStartup(V, IsString);
  Owned := OwnedStartup(Exists, IsString, V, Command, OldCommand(Dir));
  Change := StartupChange(Exists, Owned, WantedStartup, V, Command);
  Success := True;
  if Change = 1 then
    Success := RegWriteStringValue(HKCU, RunSubkey, RunValue, Command)
  else if Change = -1 then
    Success := RegDeleteValue(HKCU, RunSubkey, RunValue)
  else if Change = 2 then
    Success := False;
  if not Success then begin
    Log('Startup was not changed (foreign entry or registry write failed).');
    if not WizardSilent() then MsgBox('安装已完成，但开机启动未修改。若已有其他路径的启动项，请先检查系统启动设置，再在简境桌面的偏好设置中调整。', mbInformation, MB_OK);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var V, E: String; Exists, IsString: Boolean;
begin
  if CurUninstallStep <> usUninstall then Exit;
  E := NewCommand(ExpandConstant('{app}'));
  Exists := ReadStartup(V, IsString);
  if Exists and IsString and (CompareText(V,E)=0) then
    RegDeleteValue(HKCU, RunSubkey, RunValue);
end;