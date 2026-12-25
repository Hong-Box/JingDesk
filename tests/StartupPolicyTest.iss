#ifndef OutputPath
#define OutputPath "."
#endif
[Setup]
AppName=JingDesk Startup Policy Test
AppVersion=1.2.0
DefaultDirName={tmp}\JingDesk-Policy-Test
OutputDir={#OutputPath}
OutputBaseFilename=StartupPolicyTest
PrivilegesRequired=lowest
Uninstallable=no
CreateUninstallRegKey=no
DisableProgramGroupPage=yes
[Code]
#include "..\packaging\StartupPolicy.iss"
var Count: Integer;
procedure Check(Ok: Boolean; Name: String);
begin
  if not Ok then RaiseException('FAIL ' + Name);
  Count := Count + 1;
end;
function InitializeSetup(): Boolean;
var N,O,F,Msg,Path: String;
begin
  Result := False;
  Path := ExpandConstant('{src}\startup-policy-result.txt');
  N := '"C:\Users\X\Programs\Hong\LiteDesk\简境桌面.exe"';
  O := '"C:\Users\X\Programs\Hong\LiteDesk\轻桌面.exe"';
  F := '"D:\Other\Portable\简境桌面.exe"';
  try
    Count := 0;
    Check(DefaultStartupChoice(False,False,False),'fresh install selected');
    Check(not DefaultStartupChoice(True,False,False),'upgrade disabled preserved');
    Check(DefaultStartupChoice(True,True,True),'upgrade enabled preserved');
    Check(not DefaultStartupChoice(False,True,False),'foreign entry not selected fresh');
    Check(not DefaultStartupChoice(True,True,False),'foreign entry not selected upgrade');
    Check(OwnedStartup(True,True,N,N,O),'exact new owned');
    Check(OwnedStartup(True,True,O,N,O),'exact legacy owned');
    Check(not OwnedStartup(True,True,F,N,O),'foreign path preserved');
    Check(not OwnedStartup(True,True,N+' /flag',N,O),'extra arguments foreign');
    Check(not OwnedStartup(True,False,N,N,O),'wrong registry type foreign');
    Check(StartupChange(False,False,True,'',N)=1,'fresh enabled');
    Check(StartupChange(False,False,False,'',N)=0,'fresh cancelled');
    Check(StartupChange(True,True,True,O,N)=1,'legacy migration');
    Check(StartupChange(True,True,True,N,N)=0,'exact current no op');
    Check(StartupChange(True,True,False,O,N)=-1,'legacy explicit disable');
    Check(StartupChange(True,True,False,N,N)=-1,'current explicit disable');
    Check(StartupChange(True,False,True,F,N)=2,'foreign enable conflict');
    Check(StartupChange(True,False,False,F,N)=0,'foreign disable no op');
    Msg := 'PASS ' + IntToStr(Count) + ' startup installer policy assertions; no registry or installation actions.';
    SaveStringToFile(Path,Msg,False);
  except
    SaveStringToFile(Path,GetExceptionMessage(),False);
  end;
end;