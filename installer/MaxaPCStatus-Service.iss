; Услугата за температурите и драйверът PawnIO. Иска администратор само веднъж; програмата го пуска от „Настройки“.
#ifndef AppVersion
  #define AppVersion "1"
#endif

[Setup]
AppId={{0B159124-B354-4866-B1ED-DB135BE949B3}
AppName=MaxaPCStatus Temperature Service
AppVersion={#AppVersion}
AppPublisher=MaxaSoft
AppPublisherURL=https://maxasoft.app
DefaultDirName={commonpf64}\MaxaPCStatus
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputBaseFilename=MaxaPCStatus-Service-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
SetupIconFile=..\src\MaxaPCStatus.App\app.ico
UninstallDisplayName=MaxaPCStatus Temperature Service
#ifdef Sign
SignTool=certum
SignedUninstaller=yes
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#DistDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,\amd64\*,\arm64\*,\x86\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "PawnIO_setup.exe"; Flags: dontcopy

[UninstallRun]
; net изчаква услугата да спре; sc не чака и файловете оставаха заети.
Filename: "{sys}\net.exe"; Parameters: "stop MaxaPCStatus"; Flags: runhidden; RunOnceId: "Stop"
Filename: "{sys}\sc.exe"; Parameters: "delete MaxaPCStatus"; Flags: runhidden; RunOnceId: "Delete"

[Code]
var
  Failed: Boolean;

function Sc(const P: String): Integer;
begin
  if not Exec(ExpandConstant('{sys}\sc.exe'), P, '', SW_HIDE, ewWaitUntilTerminated, Result) then Result := -1;
end;

function HasService: Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\MaxaPCStatus');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if HasService then begin
    Sc('stop MaxaPCStatus');
    Sleep(4000);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
  Exe: String;
begin
  if CurStep <> ssPostInstall then Exit;
  // Драйверът се слага само ако липсва; други програми може вече да го ползват. Без него услугата пак дава дисковете.
  if not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\PawnIO') then begin
    ExtractTemporaryFile('PawnIO_setup.exe');
    if not Exec(ExpandConstant('{tmp}\PawnIO_setup.exe'), '-install -silent', '', SW_HIDE, ewWaitUntilTerminated, Code) then Code := -1;
    Log('PawnIO: ' + IntToStr(Code));
  end;
  Exe := '"\"' + ExpandConstant('{app}\MaxaPCStatus.Service.exe') + '\""';
  if HasService then Code := Sc('config MaxaPCStatus binPath= ' + Exe + ' start= delayed-auto')
  else Code := Sc('create MaxaPCStatus binPath= ' + Exe + ' start= delayed-auto DisplayName= "MaxaPCStatus Temperatures"');
  Log('Service: ' + IntToStr(Code));
  if Code = 0 then begin
    Sc('failure MaxaPCStatus reset= 86400 actions= restart/60000/restart/60000//0');
    Code := Sc('start MaxaPCStatus');
    Log('Start: ' + IntToStr(Code));
  end;
  Failed := Code <> 0;
end;

function GetCustomSetupExitCode: Integer;
begin
  if Failed then Result := 20 else Result := 0;
end;
