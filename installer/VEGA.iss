#define AppName "VEGA"
#define AppVersion "0.2.8"
#define AppDisplayVersion "0.2.8 Preview"
#define AppPublisher "VEGA"
#define AppExeName "VEGA.exe"

[Setup]
AppId=VEGA.DesktopCalendar
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppDisplayVersion}
AppPublisher={#AppPublisher}
DefaultDirName={userpf}\VEGA
DefaultGroupName=VEGA
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\artifacts\github-release\v0.2.8-preview
OutputBaseFilename=VEGA-Setup-0.2.8-preview
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\HaruCalendar\Assets\VEGA.ico
WizardSmallImageFile=..\src\HaruCalendar\Assets\VEGA-logo.png
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
MinVersion=10.0.22000
UninstallDisplayName=VEGA
UninstallDisplayIcon={app}\{#AppExeName}
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
VersionInfoVersion=0.2.8.0
VersionInfoCompany={#AppPublisher}
VersionInfoDescription=VEGA 설치 프로그램
VersionInfoProductName=VEGA
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "바탕 화면에 바로가기 만들기"; GroupDescription: "추가 바로가기:"; Flags: unchecked

[Files]
Source: "..\artifacts\VEGA-installer-payload\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\VEGA"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"
Name: "{userdesktop}\VEGA"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "VEGA 실행"; Flags: nowait postinstall skipifsilent

[Code]
var
  DeleteUserData: Boolean;

function InitializeUninstall(): Boolean;
begin
  DeleteUserData := SuppressibleMsgBox(
    'VEGA의 일정과 설정 데이터도 함께 삭제하시겠습니까?' + #13#10 + #13#10 +
    '아니오를 선택하면 재설치 후 기존 일정을 그대로 사용할 수 있습니다.',
    mbConfirmation,
    MB_YESNO or MB_DEFBUTTON2,
    IDNO) = IDYES;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'VEGA');
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'HaruCalendar');
  end;

  if (CurUninstallStep = usPostUninstall) and DeleteUserData then
    DelTree(ExpandConstant('{localappdata}\HaruCalendar'), True, True, True);
end;
