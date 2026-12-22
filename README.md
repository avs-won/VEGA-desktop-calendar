# VEGA Desktop Calendar

Windows 11 바탕화면에서 쓰는 무료 월간 달력입니다. 날짜를 더블 클릭해 일정을 적고, 다가오는 약속은 상단의 D-DAY로 확인하세요. 계정이나 인터넷 연결 없이 사용할 수 있습니다.

**[Windows 11 x64 설치 파일 다운로드 · v0.2.8-preview](https://github.com/avs-won/VEGA-desktop-calendar/releases/download/v0.2.8-preview/VEGA-Setup-0.2.8-preview.exe)**

[SHA-256 확인 파일](https://github.com/avs-won/VEGA-desktop-calendar/releases/download/v0.2.8-preview/VEGA-Setup-0.2.8-preview.exe.sha256) · [릴리스 노트](https://github.com/avs-won/VEGA-desktop-calendar/releases/tag/v0.2.8-preview)

**개발자 문의** · VEGA 설치·사용 문의, 오류 제보, 기능 제안은 원 개발자 avs-won에게 이메일로 보내주세요. [avs_contact@proton.me](mailto:avs_contact@proton.me)

![VEGA 월간 달력. 디자인 리뷰와 독서 모임이 날짜별로 표시되고, 상단에는 주말 여행까지 남은 이틀이 보입니다.](docs/images/calendar-preview.png)

*예시 일정으로 촬영한 화면입니다. 처음 설치하면 개인 일정이 비어 있는 달력으로 시작합니다.*

## 설치

1. 위의 **Windows 11 x64 설치 파일 다운로드**를 눌러 설치 파일을 받습니다.
2. `VEGA-Setup-0.2.8-preview.exe`를 실행합니다. 현재 프리뷰 설치 파일은 서명되지 않아 Windows가 게시자를 확인할 수 없다는 안내를 표시할 수 있습니다.
3. 설치 후 시작 메뉴에서 **VEGA**를 엽니다. 현재 Windows 사용자 계정에 설치되며 관리자 권한이나 별도의 .NET 설치가 필요하지 않습니다.

## 달력 사용하기

- **일정과 D-DAY** · 날짜를 더블 클릭해 제목과 색상을 정하세요. D-DAY를 켜면 가장 가까운 일정이 상단에 표시됩니다. 완료한 일정에는 취소선이 생깁니다.
- **바탕화면 모드** · 설정 → 위젯에서 켜세요. 달력 본문을 한 번 클릭하면 뒤의 바탕화면을 조작하고, 두 번 클릭하면 해당 날짜를 편집합니다. 알림 영역의 VEGA 메뉴에서도 조작 모드로 돌아갈 수 있습니다.
- **화면 꾸미기** · 라이트·다크 테마, 투명도, 글꼴과 날짜별 배경색을 바꿀 수 있습니다. 대한민국 공휴일과 기념일은 오프라인으로 표시합니다.
- **실수로 삭제한 일정** · 삭제 직후에는 실행 취소를 누르세요. 이후에도 30일 동안 설정 → 데이터에서 복구할 수 있습니다.

### 단축키

| 동작 | 기본값 | 작동 범위 |
| --- | --- | --- |
| 새 일정 | `Ctrl+N` | VEGA 창 |
| 오늘로 이동 | `Ctrl+T` | VEGA 창 |
| 설정 열기·닫기 | `Ctrl+,` | VEGA 창 |
| 조작 모드로 복귀 | `Ctrl+Alt+V` | 다른 앱을 사용하는 중에도 가능 |

**설정 → 위젯 → 단축키**에서 원하는 조합을 입력하고 **단축키 적용**을 누르세요. 예를 들어 새 일정을 `Ctrl+Shift+N`으로 바꿀 수 있습니다. **기본값 불러오기**를 누른 뒤 적용하면 위 조합으로 돌아갑니다.

## 내 일정과 백업

| 항목 | 기본 저장 위치 |
| --- | --- |
| 일정 DB와 설정 | `%LocalAppData%\HaruCalendar` |
| 수동 백업 | Windows 문서 폴더의 `VEGA Backups` |
| 자동 백업 | `%LocalAppData%\HaruCalendar\Backups\Automatic` |

백업 ZIP에는 일정과 설정이 들어갑니다. 상단 백업 버튼으로 사본을 만들고 설정 → 데이터에서 복원할 수 있습니다. 자동 백업은 기본 하루 주기로 최근 14개를 보관합니다. 앱 제거 시 일정 보존이 기본값입니다.

## 소스에서 실행하기

Windows에 .NET 10 SDK를 설치한 뒤 프로젝트 루트에서 실행하세요.

```powershell
dotnet restore .\HaruCalendar.slnx --configfile .\NuGet.Config
dotnet run --project .\src\HaruCalendar\HaruCalendar.csproj --no-restore
```

설치 파일을 만들려면 Windows에서 Inno Setup 7.1 호환 컴파일러로 아래 스크립트를 실행하세요. 공식 프리뷰 빌드에는 Inno Setup 비상업용 에디션을 사용합니다. 자체 설치 프로그램을 빌드할 때는 사용하는 컴파일러의 라이선스가 적용됩니다.

```powershell
.\installer\build-installer.ps1 -InnoCompiler 'C:\경로\InnoSetup\ISCC.exe'
```

스크립트는 `artifacts\github-release\v0.2.8-preview\`에 설치 파일과 SHA-256 확인 파일을 생성합니다. [초기 기획 및 구현 기록](docs/development-notes.md) · [성능 측정](PERFORMANCE.md)

## 라이선스

VEGA는 무료로 설치하고 사용할 수 있습니다. 소스 수정, 재배포, 상업적 이용도 허용하며, 복사본에는 저작권 표시와 라이선스 문구를 포함해야 합니다. [MIT 라이선스](LICENSE) · [포함된 외부 소프트웨어의 고지](THIRD-PARTY-NOTICES.txt)
