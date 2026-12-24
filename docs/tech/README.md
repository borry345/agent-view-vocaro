# 코드 구조

지금 코드가 어떻게 나뉘어 있고 어떤 순서로 도는지 적는다. 기능의 동작은 `docs/spec/`에 있다. 여기에는 코드만 읽어서는 한눈에 보이지 않는 것(전체 흐름, 스레드, 순서, 파일 형식, 그렇게 한 이유)을 둔다. 클래스 하나의 세부는 그 소스의 주석을 본다.

| 문서 | 내용 |
|---|---|
| `README.md` | 프로젝트 구성, 시작 순서, 스레드, 데이터 흐름 |
| `hook-contract.md` | 훅이 쓰는 이벤트 줄, 응답 창용 파이프, `settings.json` 설치 형식 |
| `transcript.md` | Claude Code 트랜스크립트에서 읽는 것과 읽은 위치 |
| `desktop-behavior.md` | 바탕화면 캐릭터가 동작을 고르는 구조, 새 동작을 넣을 때 고칠 곳 |
| `save-format.md` | `save.json`의 구성과 버전 올리기 |
| `measurements.md` | 실제로 잰 값 |
| `planned.md` | 아직 코드가 없는 기능(숙소 창, 가구 격자, 룰 팩)의 설계 |
| `ids.md` | 코드 주석이 인용하는 번호(R, TA 등)의 뜻 |
| `hooks_official_2026-11-12.md` | Claude Code 훅 공식 문서를 확인한 기록 |
| `transcript_jsonl_schema.json` | 트랜스크립트 한 줄의 스키마 |

## 프로젝트

```
AgentView.Hook       훅 exe. 다른 프로젝트를 참조하지 않는다.
AgentView.Core       규칙 전부. UI와 파일 형식 라이브러리를 참조하지 않는다.
AgentView.Data    →  Core            데이터 파일 읽기와 검증
AgentView.Ingest  →  Core            훅 이벤트 파일과 트랜스크립트 읽기
AgentView.Save    →  Core, Data      save.json 읽기·쓰기
AgentView.Installer → Core, Save     settings.json에 훅 넣기·빼기·점검
AgentView.App     →  위 전부         WPF 창, 트레이, 조립
```

- 대상은 .NET 8이다. `App`만 `net8.0-windows`(WPF)이고 나머지는 `net8.0`이라 WPF를 참조할 수 없다.
- 실행 파일 이름은 `agentview.exe`, 훅은 `agentview-hook.exe`다.
- 외부 라이브러리는 둘이다: `JsonSchema.Net`(`Data/SchemaValidator`만 부른다), `ChibiRig.Wpf`(바탕화면 캐릭터 리그, `packages/`의 파일을 쓴다).

### Core의 폴더

| 폴더 | 내용 |
|---|---|
| `Sessions` | 세션 상태 기계(`SessionTracker`), 훅 무응답 판정(`HookSilenceMonitor`) |
| `Assign` | 세션↔캐릭터 배정(`Assigner`) |
| `Game` | 조립자 `Engine`, 재화(`Economy`), 기분·애정·경험치(`CharacterSim`), 잡담(`Chatter`), 연대기(`Chronicle`) |
| `Catchup` | 꺼져 있던 동안 따라잡기(`CatchupRunner`) |
| `Layout` | 요약 띠의 카드 만들기와 배치(`SessionCards`, `CardOrder`, `BandStack` 등). 화면 없이 계산만 한다 |
| `Control` | 우클릭 메뉴와 응답 창의 내용(`MenuModel`, `ResponseModel`) |
| `Desktop` | 바탕화면 캐릭터의 행동과 물리(`ActorBrain`, `BodyPhysics`, `SurfaceMap`) |
| `Issues` | 문제 목록 장부(`AppIssueBook`) |
| `Time` | 시계 규칙(`Clocks`). OS 시각은 `SystemClock`만 읽는다 |
| `Io` | 경로 규칙(`Paths`) |
| `Names` | 캐릭터 표시 이름(`DisplayNames`) |
| `Numerics` | 넘치지 않는 정수 계산(`SaturatingMath`) |
| `Text` | 문자열 정렬 규칙(`CodePointComparer`) |
| `Logging`, `Errors` | 로그(`AppLog`), 파일 입출력 예외(`AvIOException`) |
| `Types` | 데이터 파일·세이브·화면 모델의 레코드 |
| `Contracts` | Core가 바깥에 요구하는 인터페이스(`IEventSource`, `ITranscriptSource`, `ISaveFlusher`) |

### App의 폴더

| 폴더 | 내용 |
|---|---|
| (루트) | `App`(조립), 트레이, 설정·온보딩·설치 안내·상점 창, 소리 |
| `Cards` | 요약 띠 창과 카드 그리기, 응답 창, 빼꼼 알림, 상점 내용 |
| `Desktop` | 바탕화면 캐릭터 창(`ActorWindow`), 무대(`DesktopStage`), 리그·그림 몸 |
| `Win32` | 창 목록, 전체 화면 감지, 모니터 배율 |
| `Dialogs` | 알림 대화상자(`NoticeDialog`) |

`BandRenderer`, `BandScene`, `BandMetrics`, `SpriteSheets`, `Core/Layout/BodyLayout`은 예전 가로 띠(방 그림)의 코드다. 지금은 온보딩 첫 쪽의 방 미리보기와 상점 창이 쓴다.

## 디스크의 파일

| 위치 | 내용 |
|---|---|
| `%USERPROFILE%\.claude\settings.json` | Claude Code 설정. 훅 항목을 넣는다 |
| `%USERPROFILE%\.claude\projects\` | Claude Code 트랜스크립트. 읽기만 한다 |
| `%APPDATA%\agentview\save.json` | 세이브(백업 `save.bak.json`) |
| `%APPDATA%\agentview\data\` | 사용자가 덮어쓴 데이터 파일 |
| `%APPDATA%\agentview\chronicle.jsonl` | 연대기 |
| `%LOCALAPPDATA%\agentview\events\` | 훅이 쓰는 이벤트 파일(`events-YYYY-MM-DD.jsonl`) |
| `%LOCALAPPDATA%\agentview\logs\` | 앱 로그 |

경로는 `Core/Io/Paths`가 환경 변수 `APPDATA`, `LOCALAPPDATA`, `USERPROFILE`에서 만든다. 세 변수를 시험용 폴더로 바꾸면 실제 프로필을 건드리지 않는다(`README.md` "개발 실행"). `.claude` 폴더 위치를 바꾸는 `CLAUDE_CONFIG_DIR`은 지원하지 않는다.

## 데이터 흐름

```
Claude Code ──훅 실행──▶ agentview-hook.exe ──한 줄 추가──▶ events-날짜.jsonl ─┐
     │                         └──허락 요청 요약──▶ 파이프 ──▶ App(응답 창)     │
     └──────────────▶ 트랜스크립트(.jsonl) ───────────────────────────────────┤
                                                                              ▼
                                              IngestWorker(읽기 스레드) ──IngestBatch──▶ Engine(UI 스레드)
                                                                                          │
                                         save.json ◀── SaveScheduler ◀── 변경 표시 ────────┤
                                                                                          ▼
                                                              Snapshot() ──▶ 요약 띠, 바탕화면 캐릭터, 트레이
```

- 한 묶음을 적용하는 순서는 훅 이벤트(시각순) → 배정 → 트랜스크립트 신호 → 토큰이다. 읽은 위치는 같은 호출 안에서 세이브로 옮긴다(`transcript.md`).
- 훅은 세션에 무슨 일이 있었는지(이벤트 이름, 세션 ID, 도구 이름 등)만 이벤트 파일에 쓴다. 상태는 여기서 판정한다(F1).
- 트랜스크립트에서는 토큰 사용량과 활동 시각을 읽는다. 재화와 경험치가 여기서 나온다(F3, F12).
- 화면은 `Engine.Snapshot()`이 주는 모델만 그리고, 조작은 `Engine.Command()`로만 보낸다. 버튼을 누를 수 있는지는 `Engine.Preview()`가 답한다. 게임 규칙은 Core에만 있다.

## 시작 순서

`App.OnStartup`이 이 순서로 조립한다.

1. 단일 인스턴스 확인. 이미 실행 중이면 그쪽에 "보이기"를 보내고 끝난다.
2. 경로, 시계, 로그.
3. 데이터 파일 읽기와 검증(F20).
4. 세이브 읽기(F14). 새 시작이면 온보딩(F16).
5. 훅 점검(자가 시험 뒤 상태 확인). 정상이 아니면 설치 안내 창을 띄우고 아래 단계 중 읽기는 멈춘 채로 둔다.
6. 읽기 원천(`EventReader`, `TranscriptScanner`)과 `SaveScheduler`를 만들고 `Engine`을 만든다.
7. 따라잡기(`Engine.Startup`, F18).
8. `IngestWorker`를 시작하고 UI 쪽 소비 루프를 돌린다. 읽기 스레드는 따라잡기가 끝난 뒤에 만든다.
9. 요약 띠를 띄우고 1초 타이머를 돌린다.

창을 닫아도 앱은 끝나지 않는다(`ShutdownMode = OnExplicitShutdown`). 트레이의 "종료"로 끝낸다.

명령줄: `--uninstall-hooks`는 훅만 지우고 끝난다. `--preview-cards`는 세이브와 훅을 건드리지 않고 가짜 세션으로 띠를 보여 준다(디자인 확인용, Debug 빌드에만 있다).

## 스레드

- **UI 스레드**: `Engine`과 그 아래 전부(`SessionTracker`, `Assigner`, `Economy`, `CharacterSim`…), 세이브 쓰기 요청, 훅 설치. 잠금을 쓰지 않는다. 이 클래스들을 다른 스레드에서 부르면 안 된다.
- **읽기 스레드**(`IngestWorker`): 이벤트 파일과 트랜스크립트를 주기마다 읽어 `IngestBatch`로 묶고 채널(생산자 1, 소비자 1)로 UI 스레드에 넘긴다. 에이전트 프로세스 생존 확인(`AgentWatch`)도 여기서 한다.
- **파이프 수신**(`AskListener`): 스레드 풀에서 훅이 보낸 허락 요청 요약을 받는다.
- **바탕화면 무대**(`DesktopStage`): UI 스레드의 자체 타이머로 캐릭터를 움직인다. 주기는 `desktop.json`이다.

읽기 원천(`EventReader`, `TranscriptScanner`, `AgentWatch`)은 한 번에 한 스레드만 쓴다. UI 스레드가 직접 쓰는 것은 따라잡기 때뿐이고, 그때는 읽기 스레드가 아직 없거나 `SetPaused(true)`로 멈춰 있어야 한다. `SetPaused(true)`는 진행 중인 읽기가 끝날 때까지 기다렸다가 돌아온다.

- 설치 안내로 읽기를 멈출 때: `SetPaused(true)` → `Engine.GateClosed`.
- 다시 열 때: 멈춘 채로 `Engine.GateReopened`(따라잡기) → `SetPaused(false)`.
- 끝낼 때: 읽기 스레드 정지 → 세이브 즉시 쓰기 → 트레이 아이콘 정리.

## 한 곳에만 두는 것

같은 규칙을 두 곳에 구현하지 않는다. 주요한 것은 아래와 같고 전체 표는 `ids.md`의 R 번호다.

| 무엇 | 어디 |
|---|---|
| 세션 상태 바꾸기, 호기 번호 | `Core/Sessions/SessionTracker` |
| 재화 바꾸기 | `Core/Game/Economy` |
| OS 시각 읽기 | `Core/Time/SystemClock`(나머지는 `IClockSource`를 받는다) |
| 경로 | `Core/Io/Paths` |
| 트랜스크립트 줄 해석 | `Ingest/TranscriptExtractor` |
| 파일 바꿔치기, JSON 서식 | `Save/AtomicFile`, `Save/JsonTextFormatter` |
| 훅 명령 문자열 | `Installer/HookInstaller.BuildCommand` |
| 스키마 검증 | `Data/SchemaValidator` |

설정(`settings`), 훅 표시 정보(`hook`), 잠시 치운 카드(`tucked`), 온보딩을 마칠 때의 읽은 위치(`ingest`)는 게임 규칙이 아니라서 `App`이 세이브를 직접 바꾸고 저장을 요청한다. 그 밖의 변경은 `Engine.Command`를 거친다.

## 테스트

| 프로젝트 | 대상 |
|---|---|
| `Base.Tests` | 데이터 파일과 스키마, 경로, 시계, 로그, 세이브(읽기·쓰기·버전 올리기), 정적 검사(`PolicyTests`) |
| `Sessions.Tests` | 세션 상태 기계, 배정, 따라잡기, 훅 무응답 판정 |
| `Game.Tests` | 재화, 캐릭터, 잡담, 연대기, `Engine` |
| `Ingest.Tests` | 이벤트 파일과 트랜스크립트 읽기, 훅 줄 형식, 훅 설치 |
| `Band.Tests` | 요약 띠의 카드와 배치, 메뉴, 응답 창 내용, 문제 목록, 바탕화면 캐릭터의 행동과 물리 |
| `App.Tests` | 창을 띄우지 않고 확인할 수 있는 App 코드(카드 그리기, 그림 읽기, 단일 인스턴스 등) |
| `Integration.Tests` | 훅 exe 실행, 설치, 첫 실행과 재시작, 세이브 왕복, .NET 동작 확인 |
| `TestKit` | 가짜 시계, 가짜 파일 이동, 임시 폴더, JSON 비교 |

- 모의 라이브러리를 쓰지 않는다. `Core/Contracts`의 인터페이스에 손으로 만든 가짜를 꽂는다.
- `PolicyTests`는 소스 글자를 검사해 구조 규칙을 지킨다: 네트워크 API 금지(`System.IO.Pipes`만 허용), OS 시각 직접 읽기 금지, 훅 프로젝트의 참조 0개, Core 폴더 사이의 참조 방향 등.
- 외부 exe를 실행하는 테스트는 실행마다 exe를 따로 복사해 쓴다. 다른 빌드가 같은 출력 폴더를 다시 쓰면 실행이 실패하기 때문이다.
