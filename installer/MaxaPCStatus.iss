; Инсталатор на MaxaPCStatus (Inno Setup 6/7). Прави го build.mjs. Само за потребителя, без администраторски права –
; затова тихото обновяване не пита нищо. Пази копие от себе си за връщане назад.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef DistDir
  #define DistDir "..\dist\MaxaPCStatus"
#endif

[Setup]
AppId={{2629FC6F-0966-4D95-84B6-25352A1D0943}
AppName=MaxaPCStatus
AppVersion={#AppVersion}
AppVerName=MaxaPCStatus {#AppVersion}
AppPublisher=MaxaSoft
AppPublisherURL=https://maxasoft.app
VersionInfoVersion={#AppVersion}
VersionInfoDescription=MaxaPCStatus Setup
VersionInfoCopyright=© 2026 Ognyan Zdravkov (MaxaSoft), MIT
DefaultDirName={localappdata}\Programs\MaxaPCStatus
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputBaseFilename=MaxaPCStatus-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
; Предлага езика на Windows; ако не е сред 21-те – първия, английския. Обновяването пази вече избрания.
LanguageDetectionMethod=uilanguage
CloseApplications=force
RestartApplications=no
; Логото на MaxaSoft горе вдясно в прозорците на инсталатора.
WizardSmallImageFile=maxasoft-logo-128.png
SetupIconFile=..\src\MaxaPCStatus.App\app.ico
UninstallDisplayIcon={app}\MaxaPCStatus.exe
UninstallDisplayName=MaxaPCStatus
#ifdef Sign
SignTool=certum
SignedUninstaller=yes
#endif

[Languages]
; Английският е пръв: той е резервният. Избраният тук език става езикът на програмата (language.txt).
; Редовете и текстовете ги прави build.mjs от www\i18n.
#include LangFile

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Програмата е първа: ако е отворена и не може да се затвори, инсталирането спира, преди да е променило нещо.
Source: "{#DistDir}\MaxaPCStatus.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#DistDir}\MaxaPCStatus*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#DistDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,\danni\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{srcexe}"; DestDir: "{app}\update"; DestName: "MaxaPCStatus-Setup-{#AppVersion}.exe"; Flags: external ignoreversion

[Icons]
Name: "{autoprograms}\MaxaPCStatus"; Filename: "{app}\MaxaPCStatus.exe"
Name: "{autodesktop}\MaxaPCStatus"; Filename: "{app}\MaxaPCStatus.exe"; Tasks: desktopicon

[Registry]
; Тръгва с Windows, освен ако потребителят го е изключил от „Настройки“.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MaxaPCStatus"; ValueData: """{app}\MaxaPCStatus.exe"" --fon"; Flags: uninsdeletevalue; Check: WantsTray

[Run]
Filename: "{app}\MaxaPCStatus.exe"; Description: "{cm:StartApp}"; Flags: postinstall nowait skipifsilent

[UninstallRun]
; Адресът за телефона е записан в Tailscale, а не при нас, затова се маха оттам.
Filename: "{commonpf64}\Tailscale\tailscale.exe"; Parameters: "serve --https=47816 off"; Flags: runhidden skipifdoesntexist; RunOnceId: "Phone"

[UninstallDelete]
Type: files; Name: "{app}\language.txt"
Type: filesandordirs; Name: "{localappdata}\MaxaPCStatus"

[Code]
// Старите копия за връщане се махат чак след успешно инсталиране.
procedure CurStepChanged(CurStep: TSetupStep);
var
  R: TFindRec;
  D, L: String;
begin
  if CurStep <> ssPostInstall then Exit;
  L := ActiveLanguage;
  StringChangeEx(L, '_', '-', True);
  SaveStringToFile(ExpandConstant('{app}\language.txt'), AnsiString(L), False);
  D := ExpandConstant('{app}\update\');
  if FindFirst(D + 'MaxaPCStatus-Setup-*.exe', R) then
  try
    repeat
      if CompareText(R.Name, 'MaxaPCStatus-Setup-{#AppVersion}.exe') <> 0 then DeleteFile(D + R.Name);
    until not FindNext(R);
  finally
    FindClose(R);
  end;
end;

// Работещите копия от нашата папка. С Stop ги спира принудително. Чужди копия не се пипат.
function Running(const Stop: Boolean): Integer;
var
  Wmi, List, P: Variant;
  I: Integer;
begin
  Result := 0;
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Wmi := Wmi.ConnectServer('.', 'root\cimv2');
    List := Wmi.ExecQuery('SELECT * FROM Win32_Process WHERE Name = ''MaxaPCStatus.exe''');
    for I := 0 to List.Count - 1 do begin
      P := List.ItemIndex(I);
      if not VarIsNull(P.ExecutablePath) then
        if CompareText(P.ExecutablePath, ExpandConstant('{app}\MaxaPCStatus.exe')) = 0 then begin
          Result := Result + 1;
          if Stop then P.Terminate();
        end;
    end;
  except
    Log('Running: ' + GetExceptionMessage);
  end;
end;

// Помощникът за мрежата работи с права на администратор и пътят му не се вижда. Той спира сам, щом програмата я няма.
function Helpers: Integer;
var
  Wmi: Variant;
begin
  Result := 0;
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Result := Wmi.ConnectServer('.', 'root\cimv2').ExecQuery('SELECT * FROM Win32_Process WHERE Name = ''MaxaPCStatus.exe'' AND ExecutablePath IS NULL').Count;
  except
    Log('Helpers: ' + GetExceptionMessage);
  end;
end;

// Polite: програмата знае --krai (от 0.14.3) и се затваря сама.
procedure CloseProgram(const Polite: Boolean);
var
  Code, I: Integer;
begin
  if Running(False) = 0 then Exit;
  // Повтаря се: програма, която тъкмо тръгва, още не слуша и първата молба се губи.
  if Polite then
    for I := 0 to 39 do begin
      if I mod 6 = 0 then Exec(ExpandConstant('{app}\MaxaPCStatus.exe'), '--krai', '', SW_HIDE, ewWaitUntilTerminated, Code);
      Sleep(500);
      if Running(False) = 0 then Break;
    end;
  if Running(True) > 0 then Log('Stopped by force');
  for I := 1 to 20 do begin
    if Helpers = 0 then Break;
    Sleep(500);
  end;
  // Прозорецът (WebView2) пуска файловете си малко след програмата.
  Sleep(2000);
end;

// Програмата тръгва с Windows и обикновено работи: без това процесът, файловете и данните ѝ остават след махането.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Service: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  CloseProgram(True);
  // Програмите, преместени на друга видеокарта, стават както са били.
  Exec(ExpandConstant('{app}\MaxaPCStatus.exe'), '--varni', '', SW_HIDE, ewWaitUntilTerminated, Code);
  // Услугата е сложена с права на администратор, затова Windows пита веднъж и за махането ѝ.
  Service := ExpandConstant('{commonpf64}\MaxaPCStatus\unins000.exe');
  if FileExists(Service) then begin
    if not ShellExec('runas', Service, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, Code) then
      Log('Service not removed: ' + SysErrorMessage(Code));
  end;
end;

// Windows не може да затвори помощника вместо нас и обновяването се отказваше, докато се мери мрежата.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  V: Int64;
begin
  Result := '';
  CloseProgram(GetPackedVersion(ExpandConstant('{app}\MaxaPCStatus.exe'), V) and (ComparePackedVersion(V, PackVersionComponents(0, 14, 3, 0)) >= 0));
end;

function WantsTray: Boolean;
var
  S: AnsiString;
begin
  Result := not (LoadStringFromFile(ExpandConstant('{localappdata}\MaxaPCStatus\nastroyki.json'), S) and (Pos('"Tray":false', String(S)) > 0));
end;

function HasDesktopRuntime10: Boolean;
var
  R: TFindRec;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), R) then
  try
    repeat
      if R.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then Result := True;
    until Result or not FindNext(R);
  finally
    FindClose(R);
  end;
end;

function HasWebView2: Boolean;
var
  V, K: String;
begin
  K := '\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := (RegQueryStringValue(HKLM32, 'SOFTWARE' + K, 'pv', V) or RegQueryStringValue(HKCU, 'Software' + K, 'pv', V)) and (V <> '') and (V <> '0.0.0.0');
end;

function Ask(const Message, Url: String): Boolean;
var
  Code: Integer;
begin
  Result := False;
  if SuppressibleMsgBox(CustomMessage(Message), mbConfirmation, MB_YESNO, IDNO) = IDYES then
    ShellExec('open', Url, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  if not HasDesktopRuntime10 then Result := Ask('NeedDotNet', 'https://dotnet.microsoft.com/download/dotnet/10.0')
  else if not HasWebView2 then Result := Ask('NeedWebView', 'https://developer.microsoft.com/microsoft-edge/webview2/');
end;
