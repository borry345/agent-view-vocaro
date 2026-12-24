# agentview

캐릭터가 바탕화면을 돌아다니는 Windows 앱입니다. 창 위를 걷고, 끌어서 던지거나 쓰다듬거나 말을 걸 수 있고, 캐릭터끼리 하이파이브하고 이모티콘으로 이야기합니다.
Claude Code 훅을 설치하면 세션마다 캐릭터가 붙어, 일하는 중·질문·허락 요청을 몸짓과 화면 오른쪽 카드 띠로 알려 줍니다.
지금 판(v0.1.0)은 훅을 설치해야 캐릭터가 나옵니다.
비공식·비영리 팬 제작물이며, 공식 일러스트·로고·음성은 쓰지 않습니다(크레딧은 앱의 설정 → 정보 탭).

## 실행

- 배포 폴더의 `agentview.exe`를 실행합니다. 첫 실행에서 온보딩이 열리고, **동의 버튼을 눌러야만** `~/.claude/settings.json`에
  관찰 전용 훅(`--av-hook agentview-v1` 표지)을 추가합니다. 그 전에는 settings.json을 바꾸지 않습니다.
- 앱은 한 번에 하나만 실행됩니다. 이미 실행 중이면 두 번째 실행은 기존 띠를 앞으로 불러오고 끝납니다.
- 종료는 트레이 아이콘 메뉴의 "종료"로 합니다(띠·창을 닫아도 앱은 트레이에 남습니다).

## 앱을 지우기 전에 — 훅 제거

- 앱 폴더를 지우기 **전에** 설정 → 훅 → "훅 제거"를 누르세요. 앱이 추가한 항목만 지우고 다른 훅은 그대로 둡니다.
- 창 없이 제거만 하려면: `agentview.exe --uninstall-hooks`
- 이미 앱을 지웠다면 `~/.claude/settings.json`을 열어 `--av-hook agentview-v1`이 들어 있는 항목을 지우세요.
- 설치·제거 때 settings.json 옆에 `settings.json.agentview.bak` 백업이 1개 생깁니다. 이 파일에는 settings.json 내용(환경 변수·
  토큰 같은 비밀값이 있을 수 있음)이 그대로 들어 있으니 공유하지 마세요.
- 설치·제거 때 settings.json의 내용(키·값과 그 순서)은 보존되지만, 줄 배치 서식은 정리될 수 있습니다. 예를 들어 한 줄로 쓴
  배열·객체가 여러 줄로 펼쳐질 수 있고, 훅을 제거한 뒤에도 그 서식은 원래대로 되돌리지 않습니다. 가장 최근 설치·제거
  직전의 settings.json은 `settings.json.agentview.bak`에 남아 있습니다(설치·제거 때마다 덮어씀).

## 데이터 덮어쓰기

- 콘텐츠 데이터(캐릭터·이모티콘·가구·수치 등)를 바꾸려면 같은 이름의 파일을 `%APPDATA%\agentview\data\`에 두세요. 파일 단위로
  기본값을 대체하며, 검증에 실패한 파일은 무시되고 설정 → 정보 탭에 표시됩니다.
- 배포 폴더의 `data-reference\`는 **참고용 사본**입니다. 이 폴더의 파일을 고쳐도 앱에 반영되지 않습니다.

## 파일 위치

| 무엇 | 위치 |
|---|---|
| 세이브·백업·연대기·설치 상태 | `%APPDATA%\agentview\` |
| 훅 이벤트 파일 | `%LOCALAPPDATA%\agentview\events\` |
| 앱 로그 | `%LOCALAPPDATA%\agentview\logs\app.log` (세션 ID·개수만 기록, 경로·폴더명·세션 본문은 기록하지 않음) |

## 개발 실행

- 요구: .NET 8 SDK. 빌드: `dotnet build AgentView.sln`
- 테스트: `dotnet test AgentView.sln --no-build`. 통합 테스트는 `src/AgentView.Hook`의 Debug 빌드를 쓰므로, Release로 돌릴 때도 Debug 빌드를 먼저 한 번 합니다.
- 앱이 실행 중이면 Debug 빌드가 파일 잠금으로 실패합니다. 트레이에서 종료하거나 `-c Release`로 빌드합니다.
- 실행: `src\AgentView.App\bin\Debug\net8.0-windows\agentview.exe`
- 리그 캐릭터 라이브러리(chibi-rig)는 `packages/`의 파일을 씁니다(`nuget.config`).
- 바탕화면 캐릭터는 트레이 "바탕화면에 내보내기"로 켜고, 소리는 "효과음"으로 끕니다. 속도·크기는 `desktop.json`입니다.
- 빌드하면 훅 exe가 앱 폴더의 `hook\`에 복사됩니다. 다른 위치의 훅을 쓰려면 환경 변수 `AGENTVIEW_HOOK_DIR`를 지정합니다(그 폴더의 `agentview-hook.exe`를 훅 명령에 씀).
  예: `dotnet build src/AgentView.Hook --output <고정 폴더>` 후 `AGENTVIEW_HOOK_DIR=<고정 폴더>`로 앱 실행.
- 실제 프로필을 건드리지 않고 시험하려면 `APPDATA`·`LOCALAPPDATA`·`USERPROFILE`을 시험용 폴더로 바꿔 실행합니다.
  `AGENTVIEW_DISABLE_AUTOSTART=1`이면 자동 시작(레지스트리 HKCU Run) 읽기·쓰기를 하지 않습니다.
- Debug 빌드 전용 점검 스위치: `AGENTVIEW_DEBUG_OPEN=settings,about,shop,guide,onboarding`이면 시작 직후 그 창들을
  열고 로그에 `Debug open: opened <이름>.` 또는 예외를 남깁니다(Release 빌드에는 들어가지 않음, 훅 설치는 하지 않음).
- 배포 폴더 만들기: `powershell -NoProfile -File publish.ps1` → `publish\agentview\`
  (`agentview.exe` + 옆 DLL + `assets\` + `data-reference\` + `hook\agentview-hook.exe`).
- 릴리즈: `publish\agentview\`를 `.pdb` 빼고 압축해 GitHub Releases에 올립니다.

## 고칠 곳

| 바꿀 것 | 위치 |
|---|---|
| 캐릭터 동작 순서·호출 | `src/AgentView.Core/Desktop/ActorBrain.cs` |
| 쉬는 행동·캐릭터끼리의 행동과 반응 | `src/AgentView.Data/Default/behaviors.json` |
| 이모티콘과 쓰는 곳 | `src/AgentView.Data/Default/`의 `emotes.json`, `dialogue.json`(반응), `chatter.json`(잡담) |
| 던지기·낙하·착지 | `src/AgentView.Core/Desktop/BodyPhysics.cs` |
| 수치(크기·속도·동작 시간·던지기) | `src/AgentView.Data/Default/desktop.json` (+ `Schemas/desktop.schema.json`) |
| 바탕화면 캐릭터·우클릭 메뉴 | `src/AgentView.App/Desktop/DesktopStage.cs` |
| 요약 띠·세션 메뉴·응답 창 | `src/AgentView.App/Cards/` |
| 캐릭터 그림·리그 | `assets/characters/<id>/default/` |

## 문서

| 무엇 | 위치 |
|---|---|
| 작업 규칙, 검증 정책 | `CLAUDE.md`, `docs/verification_policy.md` |
| 기획, 용어, 에셋 기준 | `docs/design/` |
| 기능별 수용 기준 (F 번호) | `docs/spec/` |
| 코드 구조, 파일 형식, 측정값, 주석의 번호(R, TA) | `docs/tech/` |
| 임의로 정한 결정 | `docs/open_decisions.md` |
| 지금 상태와 이어서 할 일 | `docs/HANDOFF.md` |
| 남은 일 | `docs/backlog.md` |
| 한참 뒤에 다룰 예전 기획 (지금은 읽지 않음) | `docs/archive/` |
