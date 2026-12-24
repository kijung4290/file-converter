# 파일 변환기

파일을 원하는 형식으로 바로 바꿔 주는 윈도우 프로그램입니다. 탐색기에서 바로 쓰거나 도구 모음에서 작업할 수 있습니다.

### 1. Shift를 누른 채 끌어다 놓기
파일을 **Shift를 누른 채 끌어서** 원하는 폴더에 놓으면, 그 자리에 **바꿀 수 있는 형식(PDF·PNG·JPG·HWPX…)이 펼쳐집니다.** 하나를 고르면 변환된 파일이 **놓은 곳**에 만들어집니다.

- 탐색기 창의 빈 곳에 놓으면 그 폴더에, **폴더 아이콘 위에 놓으면 그 폴더 안에**, 바탕화면에 놓으면 바탕화면에 저장합니다.
- 원본 파일은 **원래 자리에 그대로** 남습니다. 이동하지 않습니다.
- 끄는 동안 커서 옆에 "⇄ 놓으면 변환" 표시가 나타납니다. 도중에 Shift를 떼면 표시가 사라지고 원래대로 이동합니다.
- 변환할 수 없는 파일(예: .txt)은 지금까지처럼 Shift 끌기로 그냥 이동합니다.
- 파일을 먼저 클릭해 선택한 뒤 Shift를 누르고 끌어 주세요. 아무것도 선택하지 않은 채 Shift를 누르고 클릭하면 탐색기가 여러 파일을 범위로 선택합니다.

### 2. Shift + 마우스 오른쪽 클릭
파일을 **Shift + 오른쪽 클릭**하면 선택한 파일에 맞는 메뉴가 표시됩니다. 결과는 원본과 같은 폴더에 저장됩니다.

| 메뉴 | 표시 대상 | 기능 |
|---|---|---|
| 파일 변환 | 지원 문서·PDF·이미지 | PDF, PNG, JPG 등으로 형식 변환 |
| PDF 도구 | PDF | 페이지 편집·추출, 합치기·나누기, 압축, 회전 |
| 이미지 도구 | 이미지 | 이미지 여러 장을 PDF로 합치기, 문자 인식, 회전 |

Shift를 누르고 끌어놓을 때도 같은 분류의 탭이 뜹니다. PDF와 사진을 함께 선택했다면 각 도구 탭에 해당하는 파일만 처리합니다.

### 3. 도구 모음

프로그램을 실행해 파일을 끌어넣거나 **파일 선택**을 누르세요. 도구를 먼저 고르면 해당 형식의 파일을 선택할 수 있습니다. **설정**에서 메뉴 등록과 업데이트를 관리합니다.

- **페이지 편집**은 PDF 하나를 열어 미리보기에서 쪽을 확인하고 위·아래 이동, 90° 회전, 삭제, 다른 PDF 추가를 지원합니다. 초기화를 누르면 원본 순서로 돌아갑니다.
- **특정 페이지 추출**은 1부터 시작합니다. 예를 들어 5쪽 이상인 파일에서 `3-5,1`을 입력하면 3, 4, 5, 1쪽 순서의 사본이 생깁니다. 같은 쪽을 두 번 입력할 수 없습니다.
- **목표 용량으로 압축**은 파일당 1·5·10 MB를 선택하거나 직접 입력합니다(1 MB = 1,000,000바이트). 텍스트는 유지하면서 이미지 압축을 단계적으로 시도합니다. 이미 목표 이내이거나 목표에 도달하지 못하면 사본을 만들지 않습니다. 문서 전체나 사진을 외부로 전송하지 않습니다.

### 공통
- 여러 파일을 한꺼번에 선택해도 됩니다. 창 하나에서 차례로 처리합니다.
- 한글·Office 문서는 해당 프로그램이 직접 변환하고, PDF 합치기는 쪽을 다시 압축하지 않습니다.
- 인터넷에 파일을 올리지 않습니다. 모든 변환은 내 PC 안에서 이루어집니다.

## 지원하는 변환

| 원본 | 바꿀 수 있는 형식 | 필요한 프로그램 |
|---|---|---|
| HWP | PDF, HWPX, PNG, JPG | 한글 |
| HWPX | PDF, HWP, PNG, JPG | 한글 |
| DOC | PDF, DOCX, PNG, JPG | Microsoft Word |
| DOCX · RTF · ODT | PDF, PNG, JPG | Microsoft Word |
| XLS | PDF, XLSX | Microsoft Excel |
| XLSX · ODS | PDF | Microsoft Excel |
| PPT | PDF, PPTX, PNG, JPG | Microsoft PowerPoint |
| PPTX · ODP | PDF, PNG, JPG | Microsoft PowerPoint |
| PDF | PNG, JPG, **여러 PDF 하나로 합치기**, **쪽별로 나누기**, 용량 줄이기, 회전 | 없음 |
| PNG · JPG · BMP · GIF · TIFF · WebP · HEIC | PDF, PNG/JPG, **여러 이미지를 PDF 하나로 합치기**, 문자 인식(TXT), 회전 | 없음 |

- 한글이나 Office가 설치되어 있지 않으면 해당 메뉴는 나타나지 않습니다.
- 문서를 이미지로 바꾸면 **300dpi**로 저장합니다. 여러 쪽이면 `이름 (PNG)` 폴더 안에 `이름-01.png` 식으로 저장합니다.
- JPG는 품질 95로 저장하고, 투명한 부분은 흰색으로 채웁니다.
- 합치기 결과는 `첫파일이름 외 N개.pdf`로 저장하고, 파일 이름 순서(탐색기 순서)대로 합칩니다.
- 사진의 회전 정보(EXIF)를 반영하므로 휴대폰 사진이 옆으로 눕지 않습니다.
- WebP·HEIC는 Microsoft Store의 "WebP 이미지 확장"·"HEIF 이미지 확장"이 설치되어 있어야 읽을 수 있습니다.

## 압축·문자 인식·회전

Shift를 누르고 파일을 끌어놓거나 우클릭한 뒤 **PDF 도구** 또는 **이미지 도구**에서 선택하세요. 원본은 유지됩니다. 무설치판을 덮어쓴 뒤 새 우클릭 메뉴가 보이지 않으면 설정 창에서 **다시 등록**을 누르세요.

- **PDF 용량 줄이기**는 문서 구조와 이미지를 압축합니다. 이미지 화질이 낮아질 수 있습니다. 크기가 줄어들 때만 사본을 저장합니다.
- **문자 인식 → TXT**는 이미지 속 글자를 Windows OCR로 PC에서 읽어 UTF-8 텍스트로 저장합니다. 설치된 인식 언어 중 한국어, 영어 순으로 우선합니다. 한글이 인식되지 않으면 Windows 언어 옵션에서 한국어 OCR 설치 여부를 확인하세요. 중요한 숫자와 이름은 원본과 대조하세요.
- **오른쪽 90° / 왼쪽 90° / 180° 회전**은 PDF의 모든 쪽 또는 이미지에 적용합니다. JPG는 JPG로 다시 인코딩하고 다른 이미지는 PNG로 저장합니다. 여러 쪽 TIFF는 쪽별로 저장하며 GIF는 첫 장만 처리합니다.
- 전자서명한 PDF를 수정하면 서명 검증에 영향을 줄 수 있으므로 서명 원본을 보관하세요.

## 설치

[Releases](../../releases)에서 둘 중 하나를 받습니다.

| | 설치형 `FileConverter-Setup-x.y.z.exe` | 무설치형 `FileConverter-Portable-x.y.z.zip` |
|---|---|---|
| 설치 | 실행하면 끝. 관리자 권한이 필요 없습니다. | 압축을 원하는 폴더에 풉니다. |
| 메뉴·끌기 등록 | 설치할 때 자동으로 등록되고, 끌기 감지 프로그램이 윈도우 시작 시 자동 실행됩니다. | `FileConverter.exe`를 실행해 **[설정 → 탐색기 메뉴 등록]**을 누릅니다. 같은 동작을 합니다. |
| 제거 | 윈도우 [설정 → 앱]에서 제거하면 메뉴와 자동 실행도 함께 지워집니다. | 프로그램에서 **[설정 → 메뉴 해제]**를 누른 뒤 폴더를 지웁니다. |

- Windows 10 (2004) 이상, 64비트에서 동작합니다. .NET을 따로 설치할 필요는 없습니다.
- 무설치형 폴더를 다른 곳으로 옮겼다면 프로그램을 다시 실행해 **[설정 → 이 위치로 다시 등록]**을 누르세요.
- 서명하지 않은 프로그램이라 처음 실행할 때 "Windows의 PC 보호" 창이 뜰 수 있습니다. **[추가 정보] → [실행]**을 누르면 됩니다.

## 자동 실행과 자동 업데이트

`FileConverter.exe`를 실행해 오른쪽 위 설정 버튼을 누르거나, 알림 영역(시계 옆) 아이콘을 오른쪽 클릭하면 나오는 메뉴에서 바꿀 수 있습니다.

| 설정 | 기본값 | 설명 |
|---|---|---|
| 윈도우 시작 시 자동 실행 | 켜짐 | Shift+끌어다 놓기 변환은 이 프로그램이 실행 중일 때만 동작합니다. 끄면 다음 로그인부터 자동으로 켜지지 않습니다. |
| 새 버전 자동 확인 | 켜짐 | 시작 1분 뒤와 12시간마다 GitHub에서 새 버전을 확인하고, 있으면 안내 창을 띄웁니다. |

- 안내 창에서 **[지금 업데이트]**를 누르면 새 버전을 내려받아 바로 바꿉니다. 설치형은 새 설치 파일이 조용히 실행되고, 무설치형은 같은 폴더의 파일이 교체됩니다.
- 내려받은 파일은 릴리스에 함께 올린 `SHA256SUMS.txt`와 대조해서, 값이 다르면 설치하지 않습니다.
- 설정 창의 **[지금 업데이트 확인]**이나 알림 영역 메뉴의 **[업데이트 확인]**으로 바로 확인할 수도 있습니다.
- 설정은 `HKEY_CURRENT_USER\Software\FileConverter`에 저장되어 업데이트 후에도 유지되고, 프로그램을 제거하면 함께 지워집니다.

## 한글 파일을 변환할 때 "접근 허용" 창이 뜨면

한글은 다른 프로그램이 문서를 열 때마다 보안 확인 창을 띄웁니다. 한컴이 제공하는 **보안 승인 모듈**을 등록하면 이 창이 뜨지 않습니다.

1. [한컴 개발자 센터](https://developer.hancom.com/)에서 "한/글 오토메이션 보안승인모듈"(`FilePathCheckerModuleExample.dll`)을 내려받아 원하는 폴더에 둡니다.
2. 레지스트리 편집기(`regedit`)에서 `HKEY_CURRENT_USER\Software\HNC\HwpAutomation\Modules` 키를 만듭니다.
3. 그 안에 문자열 값을 추가합니다. 이름은 `FilePathCheckerModule`, 값은 DLL의 전체 경로로 넣습니다.

파일 변환기는 이 키에 등록된 모듈을 자동으로 찾아 사용합니다. 등록하지 않아도 창에서 [접근 허용]을 누르면 변환은 됩니다.

## 명령줄 사용

```
FileConverter.exe run pdf "C:\문서\보고서.hwp" "C:\문서\발표.pptx"
FileConverter.exe run merge-pdf "a.pdf" "b.pdf"
FileConverter.exe run compress-pdf "보고서.pdf"
FileConverter.exe run ocr "안내문.png"
FileConverter.exe run rotate-right "사진.jpg" "신청서.pdf"
FileConverter.exe run rotate-left "사진.png"
FileConverter.exe run rotate-180 "신청서.pdf"
```

`run` 다음에 올 수 있는 이름은 `pdf` `hwp` `hwpx` `docx` `xlsx` `pptx` `png` `jpg` `merge-pdf` `split-pdf` `images-pdf`입니다.
창 없이 변환하고, 결과를 `OK 경로` 또는 `ERROR 내용` 형식으로 출력합니다. 하나라도 실패하면 종료 코드가 1입니다.

## 직접 빌드하기

필요한 것: [.NET 10 SDK](https://dotnet.microsoft.com/download), (설치 파일을 만들 때만) [Inno Setup 6](https://jrsoftware.org/isinfo.php)

```powershell
.\build\fetch-qpdf.ps1                                        # PDF 합치기·나누기용 QPDF 받기
dotnet publish src\FileConverter -c Release -o dist\portable  # 무설치형 (dist\portable)
iscc /DAppVersion=1.0.0 installer\FileConverter.iss           # 설치형 (dist\FileConverter-Setup-1.0.0.exe)
```

## 배포 (GitHub Releases)

`v1.2.3` 형식의 태그를 올리면 GitHub Actions(`.github/workflows/release.yml`)가 설치형과 무설치형을 빌드해 Release에 올립니다.

```
git tag v1.0.0
git push origin v1.0.0
```

## 구조

| 파일 | 하는 일 |
|---|---|
| `Verbs.cs` | 확장자별 변환 메뉴 목록 |
| `ShellMenu.cs` | Shift+우클릭 메뉴 등록·해제 (HKCU, `Extended`) |
| `Agent/AgentHost.cs` | Shift+끌기용 상주 프로그램 (트레이 아이콘, 윈도우 시작 시 자동 실행) |
| `Agent/MouseHook.cs` | 전역 마우스 훅으로 탐색기의 Shift+끌기 감지 |
| `Agent/DropOverlay.cs` | 커서를 따라다니며 파일을 대신 받는 작은 창 (원본 이동 방지) |
| `Agent/DropLocator.cs` | 놓은 지점이 어느 폴더인지 판별 (탐색기 탭·폴더 아이콘·바탕화면) |
| `Agent/ConvertMenu.cs` | 놓은 자리에 펼쳐지는 변환 형식 메뉴 |
| `Updater.cs` · `UpdateWindow.cs` | GitHub Releases 새 버전 확인·체크섬 검증·설치 |
| `Settings.cs` | 자동 실행·자동 업데이트 설정 (HKCU) |
| `SingleInstance.cs` | 여러 파일을 선택했을 때 따로 실행된 프로세스들의 경로를 하나로 모음 |
| `Converter.cs` · `ConversionJob.cs` | 변환 명령을 실제 작업으로 연결 |
| `OfficeHost.cs` | 한글·Word·Excel·PowerPoint COM 자동화 |
| `PdfTools.cs` | PDF→이미지 (Windows 내장 PDF 엔진), 이미지→PDF (PDFsharp) |
| `Qpdf.cs` | PDF 합치기·나누기 (QPDF) |
| `ImageTools.cs` | 이미지 읽기·쓰기 (Windows 이미지 엔진 WIC) |

## 문제 해결

- **끌어도 "⇄ 놓으면 변환" 표시가 안 나와요** → 알림 영역(시계 옆)에 파일 변환기 아이콘이 있는지 확인하세요. 없으면 프로그램을 실행해 [다시 등록]을 누르세요.
- **원인을 자세히 보고 싶어요** → 환경 변수 `FILECONVERTER_TRACE=1`을 설정한 뒤 `FileConverter.exe agent`를 실행하면 `%TEMP%\FileConverter-agent.log`에 끌기 감지 과정이 기록됩니다.
