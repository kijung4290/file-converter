; 파일 변환기 설치 프로그램 (Inno Setup 6)
; 빌드: iscc /DAppVersion=1.0.0 installer\FileConverter.iss
; dist\portable 에 dotnet publish 결과가 있어야 한다.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{6E0B3C2A-7A51-4D7E-9C3B-2F1E8A4D5C61}
AppName=파일 변환기
AppVersion={#AppVersion}
AppPublisher=wonjumin
DefaultDirName={localappdata}\Programs\FileConverter
DefaultGroupName=파일 변환기
DisableProgramGroupPage=yes
; 관리자 권한 없이 현재 사용자에게만 설치 (메뉴도 HKCU에 등록)
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=FileConverter-Setup-{#AppVersion}
SetupIconFile=..\src\FileConverter\app.ico
UninstallDisplayIcon={app}\FileConverter.exe
UninstallDisplayName=파일 변환기
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
; 업데이트할 때 닫은 프로그램은 [Run]의 --register가 다시 실행한다
RestartApplications=no

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Files]
Source: "..\dist\portable\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\파일 변환기"; Filename: "{app}\FileConverter.exe"

[Run]
; 설치가 끝나면 Shift+우클릭 메뉴를 등록한다.
Filename: "{app}\FileConverter.exe"; Parameters: "--register"; Flags: runhidden waituntilterminated
Filename: "{app}\FileConverter.exe"; Description: "파일 변환기 열기"; Flags: postinstall nowait skipifsilent unchecked

[UninstallRun]
Filename: "{app}\FileConverter.exe"; Parameters: "--unregister"; Flags: runhidden waituntilterminated; RunOnceId: "Unregister"
