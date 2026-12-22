## 5c. 소유권 맵·인터페이스 계약 초안 (Ownership Map & Contract Draft)

(4회차: 스택 전환 — 이 절 전면 치환.) 이 절이 5절과 다르면 이 절이 이긴다. 파일마다 소유자 1명. 저장소 루트에 `AgentView.sln`.
**파일명 = 그 파일의 주 형식 이름**(CODING_GUIDE §2.2), 파일 1개에 공개 형식 1개. 구현자 이름 충돌은 접두사 대신 **네임스페이스**로
막는다(C# 관례).

**솔루션 구조와 참조 그래프**(PM 제안을 기준으로 조정 — 아래 "조정 근거"):

```
AgentView.sln
Directory.Build.props        공통: Nullable=enable, TreatWarningsAsErrors=true, LangVersion=12, ImplicitUsings=disable,
                             EnforceCodeStyleInBuild=true(.editorconfig 네이밍 규칙을 빌드에서 강제)
Directory.Packages.props     중앙 패키지 버전(5b 표의 패키지만 — 승인 게이트를 한 파일에서 보게 함)
.editorconfig                CODING_GUIDE §2.2 네이밍(_camel private 필드, const PascalCase, I 접두 인터페이스, Async 접미)
src/AgentView.Core/          net8.0          참조 없음, 패키지 없음
src/AgentView.Data/          net8.0          → Core            패키지 JsonSchema.Net
src/AgentView.Ingest/        net8.0          → Core
src/AgentView.Save/          net8.0          → Core, Data
src/AgentView.Installer/     net8.0          → Core, Save
src/AgentView.Hook/          net8.0, WinExe(M17), PublishAot   참조 0, 패키지 0
src/AgentView.App/           net8.0-windows, UseWPF, UseWindowsForms, WinExe → Core, Data, Ingest, Save, Installer
tests/AgentView.TestKit/     net8.0 클래스 라이브러리(공용 가짜 객체·JsonTreeAssert) → Core, Save(6회차 #1 — 가짜 IFileMover가 Save 인터페이스 구현)
tests/AgentView.{Base,Ingest,Sessions,Game}.Tests/   net8.0 xUnit(Sessions.Tests → Core, Data, TestKit — 기본 데이터 로드, 6회차 #33)
tests/AgentView.Ingest.Tests/AppendBench/   M1 보조 exe(sln 미등록, Ingest.Tests가 ReferenceOutputAssembly=false로 빌드만 시킴, 6회차 #3)
tests/AgentView.App.Tests/   net8.0-windows xUnit → Core, App, TestKit(6회차 #36, csproj 대조)
tests/AgentView.Integration.Tests/  net8.0-windows xUnit(실측 하네스 포함)
```

테스트 프로젝트(`tests/**`)의 참조는 위 그래프가 **제한하지 않는다** — 그래프 규칙과 `PolicyTests`의 대조 대상은 `src/**/*.csproj`뿐이며, 테스트 프로젝트는 필요한
`src` 프로젝트를 참조할 수 있다(예: Game.Tests·Sessions.Tests → Data)(6회차 #2·#33). App csproj는 `NoWarn WFAC010`을 둔다 — WinForms 분석기가 WPF 앱에도
`SetHighDpiMode`를 요구하지만 DPI 인식은 `app.manifest`(PerMonitorV2, F13)가 정하므로 이 규칙·이 프로젝트만 억제하고 사유를 csproj 주석으로 남긴다(6회차 #36).
Core csproj의 `InternalsVisibleTo`는 `AgentView.Base.Tests`·`AgentView.Game.Tests`다(`Engine.State`·`PendingDeltaCount` internal, 6회차 #34).

조정 근거: ① **공유 타입·계약 인터페이스는 전부 Core**에 둔다 — Engine(Core)이 `GameData`·`SaveModel`·`HookEvent`를 받아야 하는데
Core는 아무것도 참조하지 않으므로 타입을 Data·Save·Ingest에 두면 순환 참조가 된다. Data·Save·Ingest는 Core 타입을 채우거나 읽는
구현만 가진다. ② **`Paths`는 Core**(`Core.Io.Paths`) — 쓰는 API(`Environment.GetEnvironmentVariable`·`GetFolderPath`·`Path`)가 BCL
`net8.0`이고 WPF 비의존이며, Ingest·Save·Installer·App이 모두 Core를 참조하므로 한 곳에서 닿는다. ③ **Save는 별도 프로젝트** —
스키마 검증(Data의 JsonSchema.Net)과 원자적 쓰기·공용 서식기(Installer도 사용)를 갖고 있어, Core에 합치면 Core가 패키지 의존을
갖게 되고 "Core는 참조·패키지 0"이라는 단순한 정적 규칙이 깨진다. ④ **Installer는 별도 프로젝트** — 자식 프로세스 실행(자가 시험)과
사용자 설정 파일 쓰기를 수집(읽기 전용) 프로젝트와 분리해 "Ingest는 파일 읽기만" 규칙을 정적으로 확인하기 쉽게 한다. ⑤ R17
`BodyLayout`·R20 `Bubbles`는 I5 소유이지만 순수 로직이라 Core에 둔다(TA13-1). ⑥ 수집 작업자(`IngestWorker`)는 BCL만 쓰므로 App이
아니라 Ingest에 둔다. ⑦ 자동 시작(`Registry`)은 Windows 전용 API라 App에 두되 소유자는 3회차대로 I1. → 6회차: App csproj가 있어야 컴파일되므로 I5가 작성했고 소유자를 **I5**로 옮긴다(6회차 #36).

**소유 파일**:

| 구현자 | 네임스페이스(접두사 역할) | 로거 카테고리 | 소유 파일 |
|---|---|---|---|
| I1 기반 | `AgentView.Core.{Types,Contracts,Time,Io,Names,Text,Errors,Logging,Numerics}`(Numerics 5회차 E), `AgentView.Data`, `AgentView.Save` | `Base` | `AgentView.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `src/AgentView.Core/AgentView.Core.csproj`, `src/AgentView.Core/Types/*.cs`(**공유 타입 전부** — 아래), `src/AgentView.Core/Contracts/{IEventSource,ITranscriptSource,ISaveFlusher}.cs`, `src/AgentView.Core/Time/{Clocks,SystemClock,IClockSource,TickDelta}.cs`, `src/AgentView.Core/Io/Paths.cs`, `src/AgentView.Core/Names/DisplayNames.cs`, `src/AgentView.Core/Text/CodePointComparer.cs`, `src/AgentView.Core/Errors/AvIOException.cs`, `src/AgentView.Core/Logging/{AppLog,LogLevel}.cs`(1MB×3 회전, 패키지 없이 자체 구현, `IClockSource` 주입 — 5회차 #5), `src/AgentView.Core/Numerics/SaturatingMath.cs`(5회차 E), `src/AgentView.Data/**`(`AgentView.Data.csproj`, `GameDataLoader.cs`, `CrossValidator.cs`, `SchemaValidator.cs`, `Default/*.json` 17개, `Schemas/*.schema.json` — 세이브 스키마 포함), `src/AgentView.Save/**`(`AgentView.Save.csproj`, `SaveStore.cs`, `SaveMigrations.cs`, `SaveScheduler.cs`, `AtomicFile.cs`, `IFileMover.cs`, `FileMover.cs`(5회차 #7), `JsonTextFormatter.cs`), (`src/AgentView.App/AutoStart.cs`는 6회차 #36에 I5로 이전), `tests/AgentView.TestKit/**`, `tests/AgentView.Base.Tests/**`(정적 검사 `PolicyTests.cs` 포함) |
| I2 훅·수집 | `AgentView.Ingest`, `AgentView.Installer`, `AgentView.Hook` | `Ingest` | `src/AgentView.Ingest/**`(`AgentView.Ingest.csproj`, `LineReader.cs`, `EventReader.cs`, `EventRecordParser.cs`, `TranscriptScanner.cs`, `TranscriptExtractor.cs`, `SeenIds.cs`, `IngestWorker.cs`, `IFileProbe.cs`, `FileProbe.cs`), `src/AgentView.Installer/**`(`AgentView.Installer.csproj`, `HookInstaller.cs`, `HookStatus.cs`(R11, 5회차 #7), `InstallState.cs`, `InstallResult.cs`, `RunMode.cs`), `src/AgentView.Hook/**`(`AgentView.Hook.csproj` — AOT·WinExe·`AssemblyName=agentview-hook` publish 설정 포함, `Program.cs`, `AppendWriter.cs`, `HookRecord.cs`, `HookJsonContext.cs`, `NativeMethods.cs`), `tests/AgentView.Ingest.Tests/**`(트랜스크립트 픽스처는 합성 데이터만, `HookRecordContractTests.cs` 포함, M1 보조 exe `AppendBench/` 포함 — sln 미등록, 6회차 #3) |
| I3 세션·배정 | `AgentView.Core.Sessions`, `AgentView.Core.Assign`, `AgentView.Core.Catchup` | `Sess` | `src/AgentView.Core/Sessions/SessionTracker.cs`, `src/AgentView.Core/Assign/{Assigner,FolderKeys,UnitIds}.cs`, `src/AgentView.Core/Catchup/CatchupRunner.cs`, `tests/AgentView.Sessions.Tests/**` |
| I4 게임 규칙 | `AgentView.Core.Game` | `Game` | `src/AgentView.Core/Game/{Economy,Roster,CharacterSim,Chronicle,ChronicleRules,Chatter,Engine,GameState,SubtitleQueue}.cs`(`GameState`는 5회차 #7에 Types에서 이동), `tests/AgentView.Game.Tests/**`. `Engine`이 `CatchupRunner.Run` 호출을 소유하고 `IEventSource`·`ITranscriptSource`·`ISaveFlusher`는 생성자로 받는다(I5 App이 넘김, 5회차 #1) |
| I5 UI | `AgentView.App`, `AgentView.Core.Layout` | `Ui` | `src/AgentView.Core/Layout/{BodyLayout,Bubbles}.cs`, `src/AgentView.App/**`(`AutoStart.cs` 포함 — 6회차 #36에 I1에서 이전. `AgentView.App.csproj`, `app.manifest`(PerMonitorV2), `App.xaml`·`App.xaml.cs`(진입·`ShutdownMode=OnExplicitShutdown`), `SingleInstance.cs`, `BandWindow.xaml(.cs)`, `SpriteSheets.cs`, `UnitMenu.xaml(.cs)`, `ShopWindow.xaml(.cs)`, `Dialogs/*.xaml(.cs)`, `OnboardingWindow.xaml(.cs)`, `InstallGuideWindow.xaml(.cs)`, `TrayIcon.cs`, `SettingsWindow.xaml(.cs)`, `Win32/NativeMethods.cs`(`WS_EX_TOOLWINDOW`·`SetWindowPos`·히트 테스트 2안), `Assets/**`(플레이스홀더 포함, 콘텐츠로 출력 `assets\`에 복사)), `publish.ps1`(앱·훅 publish를 차례로 실행해 4.F16 배치로 모음), `README.md`(훅 제거 안내 포함), `tests/AgentView.App.Tests/**` |
| team-lead | — | — | `tests/AgentView.Integration.Tests/**`(엔드투엔드 시나리오·실측 하네스 M1~M23(6회차 #43), TA14-5), 통합 시 공유 타입 변경 승인 |

XAML `x:Name`·리소스 키는 App 프로젝트 안에서만 쓰이고 소유자가 I5 하나라 접두사를 두지 않는다. 테스트 클래스 이름은
`<대상 클래스>Tests`(예 `SessionTrackerTests`), 테스트 네임스페이스는 테스트 프로젝트 이름과 같다.

**공유 계약**:
- 데이터 모양(2회차 N14로 소유자 변경, 4회차: 스택 전환): 공유 타입은 **모두 I1 소유**의 `src/AgentView.Core/Types/`에 형식당 파일
  1개로 둔다. 내용 — 수집: `HookEvent`·`TokenDelta`·`SignalKind`·`TranscriptSignal`·`ScanBatch`·`IngestBatch`·`FileCursor`·`FileStat`·
  `EventCursor`·`SeenIdEntry`·`TranscriptState`(5회차 #7) / 세션: `ApplyMode`·`ChangeKind`·`SessionChange`·`SessionView`·`UnitState`·`UnitStateView`·`Assignment`·
  `AssignableChar`·`AssignOrigin`·`Release`·`SessionLink`·`Favorite` / 게임: `BandModel`·`CharacterView`·`FurnitureView`·`ClosedSessionView`(6회차 #26·#36)·`BodyPlacement`·`Command`·`TxResult`·
  `Reaction`·`ReactionKind`·`MoodBand`·`ChronicleType`·`ChatLine`·`CatchupReport`·`SlotRef`·`RosterEntry` / 데이터:
  `GameData`와 그 하위 설정 record(`TimingConfig`·`UiConfig`·`DormGrade`·`MoodBands`·`TokenWeights` 등)·`DataIssue` / 세이브: `SaveModel`·
  `LoadStatus`·`LoadResult`. 불변 데이터는 `sealed record`, 시각은 `long` ms, 선택 값은 nullable. JSON 키 이름은 세이브·데이터 파일의
  snake_case를 `[JsonPropertyName]` 또는 `JsonNamingPolicy.SnakeCaseLower`(.NET 8 제공으로 알고 있음 — M19)로 맞춘다. 다른 구현자가
  필드를 바꿔야 하면 I1(통합 단계에서는 team-lead)에게 요청한다. **I1이 `Types/`와 `Contracts/`를 가장 먼저 내놓는다.**
  구현에서 늘어난 필드(코드 대조, 6회차 #26·#36): `BandModel`은 기존 10개 인자 뒤에 **맨 뒤 선택 인자** 8개(`Characters`·`Furniture`·`Items`·`Subtitles`·`Chat`·
  `LastReaction`·`LastReactionCharId`·`GameDay = 1`)와 `RecentlyClosed`·`RecruitCandidates`를 더했다. `CharacterView(string CharId, string DisplayName, string SkinId,
  double Mood, MoodBand MoodBand, double Affection, int Stage, bool AffectionMax, double Xp)`, `FurnitureView(string Iid, string DefId, SlotRef? Placed, string? OwnerChar,
  bool IsDefault)`, `ClosedSessionView(string Sid, string? CharId, string? Cwd, long ClosedAtMs)`. `SessionView.DisplayState`·`SessionChange.PrevState`·
  `Release.RegularCwdKey`(`Release(string Sid, string? CharId, int AssignSeq, long Ts, string? RegularCwdKey = null)` — 진짜 캐릭터이고 cwd 키가 있을 때만 채움)도
  맨 뒤 선택 인자다(기존 호출 호환).
- 공유 규칙 단일 소유: 5a 표의 "단일 소유 함수"만 그 규칙을 구현한다. 특히 코드 포인트 계수·비교(R7·R17)는
  `CodePointComparer`, JSON 텍스트 쓰기(세이브·install_state·settings.json)는 `JsonTextFormatter`, 원자적 쓰기는 `AtomicFile`,
  시각 읽기는 `SystemClock` 하나, 재화 포화 산술은 `SaturatingMath` 하나다(5회차 E).
- 오류 규칙: 코어 메서드는 사용자 행동 실패를 예외가 아니라 `TxResult(Ok: false, ReasonKey: ...)`로 돌려준다. `ReasonKey`는
  `strings.ko.json`의 키. 파일 I/O 오류는 `AgentView.Core.Errors.AvIOException`(I1 소유, `IOException` 파생 아님 — 내부 예외로 원인
  보관)으로 감싸 올린다. 훅 exe는 예외를 절대 밖으로 내보내지 않는다(최상위 `catch (Exception)`, 종료 코드 0).
  예외(6회차 #23, PM 결정 ②): **연대기 파일 I/O 실패**(`Chronicle`의 추가 쓰기·끝 개행 보장·시작 시 dedupe key 읽기)는 `AvIOException`으로 올리지 않고 경고 로그를 남긴 뒤 삼킨다 —
  연대기가 앱을 죽이면 안 된다는 CODING_GUIDE §4가 우선한다.
- 스레드 규칙: **트랜스크립트·이벤트 파일 읽기**는 I2의 `IngestWorker`만 하고, 결과는 `Channel<IngestBatch>`로 UI 스레드에 전달
  (F17). 데이터·세이브 로드(시작 시 1회), 세이브·연대기·settings.json 쓰기, 자가 시험은 UI 스레드에서 동기로 한다(O — 규칙 범위
  명시). I3·I4 객체는 UI 스레드 전용이며 잠금을 두지 않는다. 단일 인스턴스 파이프 서버 스레드는 `Dispatcher.BeginInvoke`로만 UI에
  닿는다. 예외 1건(5회차 #6): 시작·게이트 재개 따라잡기는 UI 스레드가 `EventReader`·`TranscriptScanner`를 직접 쓴다 — 작업자 시작 전이거나
  `IngestWorker.SetPaused(true)`(동기)가 반환된 뒤에만. UI 스레드는 작업자 쪽 커서·`SeenIds`를 읽지 않고 `IngestBatch`의 스냅샷만 세이브에 쓴다(F3 "적용된 커서").
- 배정 입력(2회차 N15): `Engine`(I4)이 `Roster`에서 고아를 뺀 `IReadOnlyList<AssignableChar>`를 만들어 `Assigner.SetAssignable`로
  넘긴다. **`src/AgentView.Core/Assign/*.cs`**는 `AgentView.Core.Game` 네임스페이스를 참조하지 않는다(같은 Core 어셈블리라 프로젝트 참조로는 막을 수 없으므로
  `PolicyTests`가 검사 — TA2-7). 범위는 `Assign` 폴더뿐이다 — 같은 I3 소유라도 `Catchup/CatchupRunner.cs`는 `GameState`를 통해
  `Economy`(재화·`CheckUpgrade`)·`Chronicle`을 호출해야 하므로 `AgentView.Core.Game`을 참조할 수 있고, `Sessions/`도 금지 대상이 아니다(5회차 #2).
- 시간 규칙: R6 — 코어는 `IClockSource`가 넘긴 값만 쓴다. 테스트는 가짜 시계 주입.
- 프라이버시 규칙: R12 — 트랜스크립트·훅 stdin 원본 JSON은 I2만 만진다(`TranscriptExtractor`·`Hook.Program`). 다른 구현자는 원본
  `JsonDocument`·`JsonElement`를 받지 않는다.
- 진입·시작 순서(`App.xaml.cs`의 `OnStartup`, I5): 단일 인스턴스(`SingleInstance`) → `Paths.Resolve` → `SystemClock` 생성·`AppLog.Init(logDir, clock)`
  → `GameDataLoader.Load` → `new SaveStore(clock, new FileMover()).Load` → (온보딩 미완료면 온보딩) → `new HookInstaller(clock).CheckStatus` 게이트
  → `EventReader`·`TranscriptScanner`·`SaveScheduler` 생성 → `new Engine(data, save, paths, eventReader, transcriptScanner, saveScheduler, Random.Shared)`
  → `Engine.Startup`(따라잡기) → 같은 `EventReader`·`TranscriptScanner`로 `IngestWorker` 생성·`Start` + UI 소비 루프 시작 → 띠 표시 →
  `DispatcherTimer` 1초로 `Engine.Tick`(5회차 #1·#5 — App(I5)은 Ingest·Save 구현체를 Core 계약 인터페이스로 넘기기만 하고, 따라잡기 호출은
  Engine(I4)이 소유한다). 게이트 닫힘·재개 순서는 F17 "일시정지·재개 규칙". 종료: `Application.SessionEnding`/트레이 "종료" →
  `IngestWorker.Stop` → `SaveScheduler.FlushNow` → `NotifyIcon.Dispose`(트레이 잔상 방지) → `Application.Shutdown`.
- **참조 그래프 규칙**(3회차 "금지 import"의 대체): Core·Data·Ingest·Save·Installer는 TFM `net8.0`이라 WPF·WinForms를 참조할 수
  없고(구조 강제), App만 `net8.0-windows`다. Core는 프로젝트·패키지 참조 0. Hook은 프로젝트·패키지 참조 0(BCL만). 패키지는
  `Directory.Packages.props`에 있는 것(5b 표)만.
- **정적 검사 보조**(선택: xUnit 테스트, 근거 — `dotnet test` 한 번으로 빌드·테스트와 같은 경로에서 돌고 PowerShell 버전 차이·실행
  정책에 영향받지 않으며 별도 도구가 없다. Roslyn 분석기 패키지 `Microsoft.CodeAnalysis.BannedApiAnalyzers`는 의미 수준 검사가
  가능하지만 패키지 추가라 1차에서는 쓰지 않는다): `tests/AgentView.Base.Tests/PolicyTests.cs`(I1)가 저장소 루트를 찾아 ① 모든
  `src/**/*.csproj`의 TFM·`UseWPF`·`UseWindowsForms`·`ProjectReference`·`PackageReference`를 위 그래프와 대조 ② `src/**/*.cs`(`bin`·
  `obj` 제외)에서 `System.Net` 참조·네트워크 형식, 사운드 API, 허용 파일 밖 시각 호출(R6), `.credentials`·`.env` 문자열 리터럴,
  `src/AgentView.Core/Assign/*.cs`의 `AgentView.Core.Game` 참조(5회차 #2 — I3 전체가 아니라 `Assign` 폴더만), `Chatter.cs`의 `CharacterSim` 참조를 텍스트 검사(주석 제거 후 정규식)한다. 텍스트 검사라
  우회(별칭 등)를 완전히 막지는 못하므로 리뷰와 함께 쓴다.

**테스트 규칙**(6회차 신설):
- **외부 exe 실행 테스트의 개인 사본**(6회차 #27): 훅 exe 같은 외부 실행 파일을 띄우는 테스트는 공유 빌드 출력(`src/AgentView.Hook/bin/...`)을 그대로 실행하지 않고,
  실행마다 고유한 개인 사본(`private-exe/<guid>`)을 만들어 그 사본을 실행한다. 근거: 다른 세션의 솔루션 빌드가 테스트 도중 공유 bin의 exe·dll을 다시 써서
  자식 프로세스가 실패한 사고(RUN_LOG 2026-11-09, 원인 A). 현재 구현은 `tests/AgentView.Ingest.Tests/ExeCopies.cs`, `tests/AgentView.Integration.Tests/HookExe.cs`.
- **tester 산출물 위치**(6회차 #41): tester가 만드는 테스트는 대상 테스트 프로젝트의 `tests/<프로젝트>/Tester/` 아래 **새 파일**로 두며, 기능별 영구 회귀 자산으로
  유지한다.
- **개행 변환 절차**(6회차 #41): 모든 텍스트 파일은 CRLF다. sonnet tester가 새 파일을 LF로 쓴 사례가 있으므로, tester 지시서에 "쓴 뒤 바이트 모드로 CRLF 변환·검증"을
  작업 단계로 명시하고, 그래도 LF로 남으면 PM이 내용 무변경으로 바이트 단위 CRLF 변환을 한 뒤 체크포인트에 넣는다.

**권장 디스패치 순서**: ① I1(`.sln`·`Directory.Build.props`·`Directory.Packages.props`·`.editorconfig`·Core `Types/`·`Contracts/`·
`Time/`·`Io/Paths`·`Errors`·`Logging`·Data 골격과 기본 데이터·스키마·Save·TestKit·`PolicyTests`) ② I2와 I3를 병렬(둘 다 I1의
`Types/`·`Contracts/`만 필요. 단 I3의 `CatchupRunner`는 I4의 `GameState`·`Economy`·`Chronicle` 공개 시그니처가 필요하므로 I3는
`Sessions/`·`Assign/`을 먼저 하고 `CatchupRunner`는 ③의 시그니처 공개 뒤에 마친다 — 5회차 #2·#7) ③ I4(I3의 `Assigner` 공개 시그니처 필요, 구현 완료는 불필요.
`GameState`·`Economy`·`Chronicle` 공개 시그니처를 먼저 내놓는다) ④ I5(전 계약 고정 후, 단 `BandWindow`
그리기·플레이스홀더 스프라이트·`SingleInstance`·트레이 골격은 ①과 병렬 가능) ⑤ team-lead 통합 테스트·실측(M1~M23(6회차 #43), 첫 관문은 M2·
M14·M17). .NET 8 SDK(8.0.427)는 설치돼 있다(5b, 5회차 SDK).

**PM 조치 필요**(이 문서 소유자가 고칠 수 없는 파일):
- `.gitignore`에 .NET 항목 추가: `bin/`, `obj/`, `*.user`, `.vs/`, `TestResults/`, (publish 출력 폴더를 저장소 안에 둔다면) `publish/`.
- `.claude/settings.json` 승인 게이트에 `dotnet add package`·`dotnet restore`(새 패키지 복원)·`dotnet publish`가 포함되는지 확인
  (5b "패키지 추가 = 승인 게이트"의 기술적 강제).
- `RUN_LOG.md`의 2026-11-09 항목은 JsonSchema.Net을 "(Corvus)"로 적었으나, 이 문서가 고른 것은 json-everything 프로젝트의
  `JsonSchema.Net`이고 Corvus.JsonSchema는 다른 라이브러리다(기록 정정 필요 여부는 PM 판단).

### 5c-7. 7회차 소유권 재편 — 1차분(구현 ① 요약 띠 재설계)

이 소절이 위 6회차 표와 다르면 이 소절이 이긴다(파일·소유권 배치에 한함). 2단계(숙소 창·룰 팩·리그 App 부분·데이터 파일·개발 도구) 소유는 2단계에서 확정(7회차 SPEC F13·F22).

**구현 순서**(GAME_DESIGN §8, 7회차 R3): ① 요약 띠 재설계(세션 칸(= 세션 카드 — 3단계 개명, 5단계 범위는 5c-7d)(7회차-5 검토 정보)·정렬·고정 위치·L1·응답 창 1차 구성) → ② 숙소 창 → ③ 룰 팩(F24)·F15는 ①②에 걸쳐 그때그때 →
④ [1.5차] 바탕화면. L2·L2b는 M24 결과에 따라 ①에 합류하거나 1.5차로 간다. **①②가 공유하는 것**(세션 칸 뷰모델(→ `SessionCard`·`MenuTarget`)·정렬·응답 창·파이프·L1·~~**리그 플레이어 Core 시그니처**~~(3단계에 ②로 이동))(7회차-5 검토 정보)은
① 안에서 먼저 고정한다.

**구현자 명명(확정(7회차 PM P9))**: 기존 I1~I5를 **영역 그대로 재개**하고(같은 네임스페이스·파일 소유를 이어 받으므로 소유 표가 덜 바뀐다), 리그 플레이어 Core만
신설 **I6 리그**에 준다(①에서 시그니처·플레이스홀더 경로, 본문은 ②에서 — 2단계 지시와 같은 구현자가 이어 간다). 대안 = ① 전체를 새 I6 하나에 몰기(파일 수가 적으면 빠르지만
Hook·Ingest·Core.Sessions·App에 걸쳐 6회차 소유와 겹친다 — 비추천).

**① 소유 파일**(제안 명명 기준):

| 구현자 | 네임스페이스 | ① 소유 파일(신규 또는 개정) |
|---|---|---|
| I1 기반 | `AgentView.Core.Types`, `AgentView.Data`, `AgentView.Save` | `Core/Types/`의 `HookEvent.cs`(HostPid)·`ScanBatch.cs`(AskContents)·`AskContent.cs`·`AskQuestion.cs`·`ChangeKind.cs`(TurnCompleted)·`UnitStateView.cs`·`SessionView.cs`·`BandModel.cs`(Effects·AskContents·SessionTokens)·`CellEffect.cs`·`SaveSettings.cs`·`DormWindowSettings.cs`·`BandLayoutConfig.cs`·`UiConfig.cs`·`TimingConfig.cs`, `Data/Default/{ui,timing,hook_mapping}.json`·해당 스키마·`save.schema.json`(v2), `Data/CrossValidator.cs`(R13 추가), `Save/SaveMigrations.cs`(v1→v2), `tests/AgentView.Base.Tests/**` 추가분 |
| I2 훅·수집 | `AgentView.Hook`, `AgentView.Ingest`, `AgentView.Installer` | `Hook/{Program,HookRecord,HostPidProbe,InputSummary,DecisionClient,DecidePipeName,NativeMethods}.cs`, `Ingest/{EventRecordParser,TranscriptExtractor,TranscriptScanner}.cs`, `Installer/HookInstaller.cs`(결정 그룹·상태 검사), `tests/AgentView.Ingest.Tests/**` 추가분(TA1-18·TA1-19·TA15-5·TA16-8·TA16-10·TA22-6) |
| I3 세션 | `AgentView.Core.Sessions` | `Core/Sessions/SessionTracker.cs`(TurnCompleted·StateSinceTs·PendingTool·HostPid·`ask_open_hook`), `tests/AgentView.Sessions.Tests/**` 추가분(TA1-20·TA1-22·TA13-13) |
| I4 게임 | `AgentView.Core.Game` | `Core/Game/Engine.cs`(Effects·AskContents·SessionTokens), `tests/AgentView.Game.Tests/**` 추가분(TA1-21 일부) |
| I5 UI | `AgentView.App`, `AgentView.Core.Layout`, `AgentView.Core.Control` | `Core/Layout/{SessionCells,CellOrder,BandPlacement}.cs`(`SessionCell`·`BandCells`·`CellEffect`·`BandLayoutConfig` 형식은 I1 `Types/`), `Core/Control/{MenuModel,ResponseModel,DecisionBook,PendingDecision,MenuSpec,ResponseView}.cs`, `App/{BandWindow.xaml(.cs),BandRenderer.cs,IBodyRenderer.cs,PlaceholderBodyRenderer.cs,SessionMenu.xaml(.cs),ResponseWindow.xaml(.cs),TerminalJump.cs,DecisionPipeServer.cs,TrayNotices.cs,IDormWindowHost.cs,App.xaml.cs,SettingsWindow.xaml(.cs)}`, `App/Win32/NativeMethods.cs`, 폐기 파일 정리(`BandMetrics.cs`·`BandScene.cs`·`PixelFont.cs`·`UnitMenu.xaml(.cs)`·`UnitMenuModel.cs`·`Core/Layout/BodyLayout.cs` — 참조 0 확인 뒤), `tests/AgentView.App.Tests/**` 추가분 |
| I6 리그(신설 제안) | `AgentView.Core.Rig` | `Core/Rig/{RigPlayer,PoseSourceResolver,SlotDraw,RigModel,Matrix2x3}.cs` — ①에서는 시그니처와 빈 구현(예외 없이 빈 목록)만, 본문은 2단계 |
| team-lead | — | `tests/AgentView.Integration.Tests/**`(TA15-4 디스크 부재 검사, TA22-8 계약, M24·M25 하네스) |

**① 인터페이스 계약**(I1이 `Types/`를 먼저 낸다 — 6회차 원칙 그대로):
- `SessionCell(string Sid, string? Aid, int UnitNumber, string? CharId, bool IsNull, UnitState State, long StateSinceMs, string? FolderLabel, int? HostPid, bool Calling, CellEffect? Effect,
  long? DecisionDeadlineMs = null)`, `BandCells(IReadOnlyList<SessionCell> Visible, int OverflowCount, int CallingCount, long Balance)`,
  `CellEffect(string Kind, long StartMs, long UntilMs, long BaseStateSinceMs)`(Kind = `"complete"`), `BandLayoutConfig(double Height, double CellWidth, double RigScale,
  string RigPlayback, int LowFps, double SnapDistance)` — 전부 I1 `Types/`(5.2 표의 Core.Layout 형식 중 공유되는 것).
- `PendingDecision`·`Decision`·`DecisionReply`·파이프 메시지 JSON 모양(F22) — 앱(`DecisionPipeServer`)과 훅(`DecisionClient`)이 따로 구현하므로 메시지 모양의 동일성은 Integration의
  왕복 테스트(가짜 서버·가짜 클라이언트 교차)가 확인한다.
- 오류 규칙(6회차 그대로): 훅은 예외를 밖으로 내지 않는다(결정 모드 포함). 파이프 서버·L1은 실패를 `JumpResult`·`DecisionReply.None`·로그 1줄로 바꾸고 예외를 UI로 올리지 않는다.
- 스레드 규칙 추가: `DecisionPipeServer`의 수락 루프는 백그라운드, `DecisionBook`·`ResponseWindow`·`SessionMenu`는 UI 스레드 전용(`Dispatcher.BeginInvoke`로만 넘어감).
- 정적 검사 추가(`PolicyTests`, I1): `src/AgentView.Core/Control/*.cs`·`Core/Layout/*.cs`에 `AgentView.Core.Game` 참조 없음(Engine ↔ Control 분리), `src/AgentView.App/**`에
  `PixelFont` 참조 없음(① 완료 시점, TA13-18).

**5a 공유 규칙 단일 소유자(① 추가분)**: 정렬 키 R21 = `CellOrder`(I5), 입력 요약 R22 = `Hook.InputSummary`(I2), 머문 시간 R23 = `SessionTracker`(I3), `{master}` 치환 R24 =
`Core.Text.TokenExpander`(I1 — `Core.Text` 소유 그대로, 본문은 2단계 F24), 리그 평가 R25·포즈 출처 R26 = I6, `host_pid` 선택 R27 = `Hook.HostPidProbe`(I2), 알림 상한 R28 = `App.TrayNotices`(I5).

**권장 디스패치 순서(①)**: ⓐ I1(`Types/` 추가분·데이터 키·스키마·`SaveMigrations` v2) → ⓑ 병렬: I2(훅 v2·`host_pid`·파서·AskUserQuestion 추출 — 결정 모드는 M24 통과 뒤),
I3(`SessionTracker` 추가분), I6(리그 시그니처) → ⓒ I4(Engine 추가분) → ⓓ I5(띠·메뉴·응답 창·L1 — `PlaceholderBodyRenderer`로 그림 0장 진행; `SessionCells`·`CellOrder`·`MenuModel`·
`ResponseModel`은 ⓐ 직후 병렬 가능) → ⓔ team-lead(TA15-4·M25 하네스, M24는 PM의 공식 문서 확인 뒤).

**시작 순서 개정**(7회차 #8, 7회차 SPEC F22): 6회차 "진입·시작 순서"에 다음을 반영한다 — 온보딩 완료 경로는 `InstallHooks`가 받은 SelfTest 결과를 `StartRuntime(onboardingNow, knownStatus)`로
넘겨 **SelfTest를 1회만** 한다(결정 ㉔·㊹, `App.xaml.cs:483`, 일반 시작 경로 무변경). 그 뒤 순서: `new Engine(...)` → (온보딩이면 `CompleteOnboarding`) → `BandWindow` 생성 →
게이트 OK면 `Engine.Startup` → `StartWorker` → **[L2 켬] `DecisionPipeServer.Start`** → 띠 표시. 게이트 닫힘·종료 때는 `DecisionPipeServer.Stop`을 `IngestWorker.Stop` 앞에 둔다
(대기 중인 결정 훅이 바로 `none`을 받고 끝나게 — 프롬프트가 N초를 다 기다리지 않음).

### 5c-7b. 7회차 소유권 — 2단계분(구현 ② 숙소 창 · ③ 룰 팩)

5c-7과 같은 규칙(이 소절이 6회차 표보다 우선, 파일·소유권 배치에 한함). 구현자 명명은 확정안(7회차 PM P9)을 따른다. 행동 AI를 맡을 구현자는 6.4 P20.

| 구현자 | 네임스페이스 | ②·③ 소유 파일 |
|---|---|---|
| I1 기반 | `AgentView.Core.Types`, `AgentView.Core.Text`, `AgentView.Data`, `AgentView.Save` | `Types/`의 숙소·리그·룰 팩 공유 형식(`DormLayout`·`DormGeometry`·`PlacementRequest`·`InteractionPoint`·`FurnitureDef`(v2)·`SetDef`·`BehaviorConfig`·`RigModel`·`RigAnimation`·`SlotDraw`·`Matrix2x3`·`RulePackSet`·`RuleContext` 등), `Core/Text/{TokenExpander,RulePackEngine}.cs`, `Data/{RigLoader,RulePackLoader,CrossValidator,GameDataLoader}.cs`, `Data/Default/{dorm,furniture,sets,behavior,poses,ui,timing,characters,chatter,chronicle,strings.ko}.json`·`packs/*.json`(기계 변환 결과), `Data/Schemas/*`(rig·sheet·rulepack 2종 포함), `Save/SaveMigrations.cs`·`save.schema.json`(R18 v2), `tests/AgentView.Base.Tests/{AssetLintTests,RulePackStructureTests}.cs`, `tools/PackCheck/**` |
| I4 게임 | `AgentView.Core.Game`, `AgentView.Core.Dorm`(행동 제외) | `Core/Game/{Economy,Engine,CharacterSim,Chatter,Chronicle}.cs`(배치·안락도·환산·룰 팩 호출 지점), `Core/Dorm/{Projection,DepthOrder,Placement,Comfort}.cs`, `tests/AgentView.Game.Tests/**` 추가분 |
| I6 리그 | `AgentView.Core.Rig` | `Core/Rig/{RigPlayer,PoseSourceResolver,RigCatalog,...}.cs` 본문, `tools/RigImport/**`, `tools/RigBake/**` |
| (P20) 행동 | `AgentView.Core.Dorm.Behavior` | `Core/Dorm/{PathFinder,DeskAssigner}.cs`, `Core/Dorm/Behavior/*.cs`, 테스트 |
| I5 UI | `AgentView.App` | `App/{DormWindow.xaml(.cs),DormRenderer.cs,RigBodyRenderer.cs,SurfaceCache.cs,OverrideSheets.cs,PlacementMode.cs,ShopWindow.xaml(.cs),SettingsWindow.xaml(.cs),UiText.cs}`, `SpriteSheets.cs`·`SpriteSheet.cs`·`ArtImage.cs` 정리, `Assets/**`(플레이스홀더 리그 `characters/_rig/rig.json` 초안 포함 — I6이 내용, I5가 배치), `assets/CREDITS.md` |
| team-lead | — | 통합 테스트(TA21-6·TA24-5), M8 ②·M16 ②·M26 하네스 |

**② 인터페이스 계약**: 기하·정렬·배치·안락도 함수(5.2)의 시그니처와 `DormLayout`(세이브 → 레이아웃 변환은 I4 `Engine`), `SlotDraw`·`RigCatalog`(I6 → I5), `BodyIntent`(행동 → 렌더: 위치·방향·포즈 키·
상호작용 점 id) — 렌더는 행동 상태를 바꾸지 않는다. 정적 검사 추가: `src/AgentView.Core/Dorm/**`·`Core/Rig/**`에 WPF 형식 없음(Core는 원래 `net8.0`이라 구조적으로 보장), `Core/Dorm/Behavior/**`는
`UnitState`를 읽기만(리뷰).

**권장 디스패치 순서(②③)**: ⓐ I1(형식·데이터 v2·스키마·기계 변환·`RigLoader`·`RulePackLoader`) → ⓑ 병렬: I4(기하·배치·안락도), I6(리그 본문·임포터), 행동(P20) → ⓒ I5(숙소 창·배치 모드·리그 렌더러 —
그림 0장으로 진행) → ⓓ team-lead(lint·통합·M8 ②) → ⓔ I6 `RigBake`(2안 전환이 필요할 때만). 룰 팩(③)은 ⓐ의 I1 작업과 I4 호출 지점 교체로 ①②와 병행 가능하다(7회차 R3).

**② 6단계 추가 — 정면 뷰·뒤집기·벽 격자·끌어서 옮기기**(7회차-6 R13-67·68·69 — 위 ② 표에 더함, 파일 소유 규칙 그대로):
- **I1**: `Types/`의 `DormGeometry`(기본값 ART D7)·`PlacementRequest`(바닥 `(x, z, flipped)`, 벽 `(col, row)` — `Wall` 형식 삭제)·`InteractionPoint`(`dir` = `left`|`right`)·`FurnitureDef`(v2 `sprite.flippable`, `rotatable` 없음)·`DropInput`·`DropResult`·`DropKind`·`SurfaceFace`(`Wallpaper`·`Floor`)·`BodyIntent`(`Dir` 2값·`carried`), `Data/Default/{dorm,furniture,poses,ui,timing}.json`의 6단계 키(F20 6단계 행 — `geometry`·`door.col`·`start_layout`·`flippable`·`carried`·`drag.threshold`·`drag_linger_sec`), 스키마(`sprite.dirs`·`flip`·`door.wall` 거부, `sheet.json` `dirs` 키 `right`·`left`), `Save/SaveMigrations.cs` 단계 `[3]` v3 → v4(F14 6단계).
- **I4**: `Core/Dorm/{Projection,DepthOrder,Placement}.cs`의 정면 뷰 개정(R29·R30·R31·R54 — `FlipPoint`), `Core/Game/Economy.cs`의 `Flip`·`ApplySurface(SurfaceFace)`(`Rotate` 없음).
- **I7**: `Core/Dorm/Behavior/DropResolver.cs`(신규 — R53), `BehaviorPlanner`의 `BeginCarry`·`EndCarry`·방향 2값·앞 변 호출 자리·문 앞 1칸.
- **I5**: ~~`Core/Control/DragGesture.cs`(신규 — R52, ①의 `Core.Control` 소유를 이어 받음)~~(6단계 후속: ①에서 이미 만듦 — ②는 재사용(7회차-6 R13-72)), `App/DormWindow.xaml(.cs)`(누름·캡처·놓기 입력·배치 모드 차단)·`DormRenderer.cs`(뒷벽·벽 격자·레이어·뒤집힌 가구 반전·집힌 캐릭터 순서·히트 테스트용 몸 사각형)·`PlacementMode.cs`(뒤집기 토글·벽 칸 하이라이트 `cell_ok`/`cell_bad`).
- **I6**: 파츠 경로 `right`/`_left`, `sheet.json` `dirs.right`, `carried` 공용 애니메이션 키(그림 0장 — 색 사각형 리그), `AssetLintTests` L1·L3·L4·L6·L7·L8·L9·L10 6단계 판(I1 소유 파일 — 내용은 I6이 제안, 5c-7b 표 그대로 I1이 씀).
- **② 계약 추가**: `DropInput`·`DropResult`(I1 `Types/`, I5 → I7), `BehaviorPlanner.BeginCarry/EndCarry`(I7 → I5), `DragGesture.Exceeds`(I5 — [1.5차] 바탕화면 창도 같은 함수). 정적 검사: `src/**`에 `RotatePoint`·`Economy.Rotate`·`SubagentFlyout`·`ReactionPopup` 0건(TA7-11·TA13-46·TA13-48).

### 5c-7c. 7회차 소유권 — 3단계분(세션 카드·하위 트리·앱 이상 통지·휴직)

5c-7·5c-7b와 같은 규칙(이 소절이 앞 표보다 우선, 파일·소유권 배치에 한함). 구현자 명명은 P9·P20 확정안(I1~I5 재개, I6 리그, I7 행동)(7회차-3 P20). **3단계로 ①에서 I6의 일이 없어졌다** — 띠가 리그를 쓰지 않으므로
5c-7의 "I6 ①: 시그니처와 빈 구현"은 ②로 옮긴다(7회차-3 R13-37).

| 구현자 | 3단계 소유(신규·개정) | 맡는 기능 |
|---|---|---|
| I1 기반 | `Core/Types/`: `SessionCard`·`CardKind`·`BandCards`·`HudModel`·`SubagentRow`·`RowDot`·`PortraitRef`·`CardEffect`(구 `CellEffect`)·`CardContext`·`BarScope`·`LabelSource`·`TrayBadge`·`ExitCause`·`AgentExit`·`ParseFault`·`DoneSubagentView`·`AppIssue`·`AppIssueKind`·`IssueAction`·`BadgesConfig`·`TuckedSave`·`MenuTarget`·`MenuSurface`, `HookEvent`·`UnitStateView`·`SessionView`·`ClosedSessionView`·`SessionChange`·`IngestBatch`·`ScanBatch`·`TranscriptSignal`·`SignalKind`·`SaveSettings`·`SaveModel`(맨 뒤 선택 인자 추가분). `Data/Default/badges.json`(신규)·`ui`·`timing`·`hook_mapping`·`strings.ko` 개정과 스키마, `Data/{PortraitPaths,CrossValidator,GameDataLoader}.cs`, `Save/{SaveMigrations,SaveScheduler}.cs`·`save.schema.json`(v3), `Base.Tests/PolicyTests.cs`(TA13-26) | 세션 카드·앱 이상·휴직의 형식과 데이터·세이브 |
| I2 훅·수집 | `Hook/{Program,HookRecord,AgentPidProbe}.cs`, `Ingest/{EventRecordParser,TranscriptExtractor,AgentWatch,IProcessProbe,ProcessProbe,IngestWorker}.cs`, `Installer/HookInstaller.cs`(10그룹·~~`--agent-depth`~~ — 4단계 폐기, `AgentPidProbe.cs`도 폐기(아래 4단계 행)(7회차-4 R13-50)) | F1 수집(14키·금지 필드·`agent_pid` 감시·현재 도구·파싱 실패) — TA1-28·TA15-7·TA15-8·TA16-12 |
| I2 훅·수집(4단계 개정 — 이 행이 위 행보다 우선)(7회차-4 R13-50) | `Hook/{Program,HookRecord,AncestorProbe,NativeMethods}.cs`(`AgentPidProbe.cs`는 만들지 않음), `Ingest/{EventRecordParser,TranscriptExtractor,TranscriptScanner,AgentPidSelector,AgentWatch,IProcessProbe,ProcessProbe,IngestWorker}.cs`, `Installer/HookInstaller.cs`(10그룹, `--agent-depth` 없음) | 조상 사슬 수집·지속 조상 규칙·감시, `TranscriptStart` — TA1-29·TA1-30·TA1-33·TA15-9 |
| I3 세션(4단계 추가)(7회차-4 R13-51) | `Core/Sessions/{SessionTracker,HookSilenceMonitor}.cs` | 대기 중 소멸 퇴근·소멸 퇴근 뒤 재출근 ts 조건·완료 없는 턴 마감, 세션 악수·활동 대조 — TA1-26(개정)·TA1-31·TA1-32·TA16-15·TA16-16 |
| I5 UI(4단계 추가)(7회차-4 R13-52) | `Core/Issues/AppIssueBook.cs`(종류·조치 추가), `App/{App.xaml.cs,SettingsWindow.xaml(.cs)}`(설치 점검 시점·`HookSilent` 반영·정보 탭 안내 줄·`OpenSettings`) | TA13-35·TA16-14 |
| I4 게임(4단계 Engine 쪽 일 — 5단계 보충)(7회차-5 검토 T12) | `Core/Game/Engine.cs` | `HookSilenceMonitor` 인스턴스 소유(생성자에서 `new HookSilenceMonitor(data.Timing)`) · 입력 배선(`Ingest` 라이브 묶음의 이벤트·`Scan`·`EventPolled`, `Startup`·`GateReopened` 따라잡기 묶음, `Tick` → `HookSilenceMonitor.Tick`, `GateClosed` → `HookSilenceMonitor.GateClosed`) · 설치 시각 전달 `Engine.SetHookInstalledAt(long?)`(App이 `install_state.installed_at_ms`를 읽어 시작·설치·재설치 직후 호출 — Engine은 Installer 비참조) · `Snapshot().HookSilence`. 시그니처는 5.2 "Engine(7회차-5 추가)" 행. App 쪽 반영(`AppIssueBook`)은 I5 — TA16-15·TA16-16(Engine 경유 부분) |
| I3 세션 | `Core/Sessions/SessionTracker.cs` | 빈 `agent_type` 필터·`meta_only`·Stop 보류·`subagent_wait`·`error`·unplugged·완료 행·`CurrentTool` — TA1-23~TA1-27, TA13-24(추적 부분) |
| I4 게임 | `Core/Game/{Engine,CharacterSim}.cs` | 휴직(배정 목록·동결·퇴근 보너스 제외·`CommandKinds.OnLeave`), `Ingest` 새 목록 전달, `Snapshot` 추가 필드 — TA2-9·TA8-4 |
| I5 UI | `Core/Layout/{SessionCards,CardOrder,BadgeResolver,LabelResolver,TuckState,TooltipModel}.cs`, `Core/Control/MenuModel.cs`(3단계 개정), `Core/Issues/AppIssueBook.cs`, `App/{BandWindow.xaml(.cs),BandRenderer.cs,AvatarRenderer.cs,SubagentFlyout.xaml(.cs),SessionTooltip.xaml(.cs),TrayIcon.cs,TrayNotices.cs,App.xaml.cs,SettingsWindow.xaml(.cs),Dialogs/ExitConfirmDialog.xaml(.cs),UiKeys.cs}` (1단계 `SessionCells.cs`·`CellOrder.cs`는 만들지 않음, `IBodyRenderer`·`PlaceholderBodyRenderer`는 ②의 숙소 창용으로 이동)(6단계: `SubagentFlyout.xaml(.cs)`는 만들지 않음 — 하위 트리는 `BandRenderer`의 흐름 안 패널, `Core/Layout/BandStack.cs` 추가(7회차-6 R13-65)) | 세션 카드 그리기·하위 트리·툴팁·조작·HUD·접기·트레이 배지·앱 이상 통지·설정 창·종료 확인 — TA13-19~TA13-34(추적 부분 제외)·TA22-9·TA22-11·TA16-13 |
| I7 행동 | `Core/Dorm/Behavior/*.cs` | 숙소 창 휴직 캐릭터 `rest` 고정(F21 3단계 — ②에서) |
| team-lead | `tests/AgentView.Integration.Tests/**` | 운영체제 알림 0건 통합 검사(TA13-28 통합 부분)·TA15-7·TA15-8 바이트 검색·M27 하네스 |

**[7회차-5 개정 — 아래 문단은 3단계 기준이라 `AgentPidProbe`(4단계 폐기) 등이 남아 있다. ① 묶음의 범위·순서·읽을 파일은 5c-7d가 이긴다(7회차-5 검토 b11)]** **① 첫 디스패치 묶음(구현 1순위 = 요약 띠 = 세션 카드, GAME_DESIGN §8 ①)**(7회차-3 R13-37): ⓐ **I1**(위 형식·`badges.json`·데이터 키·세이브 v3·`SaveScheduler`) → ⓑ 병렬: **I2**(훅 14키·`AgentPidProbe`·`AgentWatch`·파서·현재 도구·10그룹),
**I3**(`SessionTracker` 3단계분), **I5-코어**(`Core/Layout` 6개·`MenuModel`·`AppIssueBook` — 순수 함수라 ⓐ 직후 시작 가능) → ⓒ **I4**(Engine·휴직) → ⓓ **I5-App**(띠 카드·플라이아웃·툴팁·트레이·앱 이상 배선·설정 창·종료 확인, 그림 0장 — 초상·배지
플레이스홀더) → ⓔ **team-lead**(통합·운영체제 알림 0건·바이트 검색). 1단계 ①의 나머지(`host_pid`·L1·응답 창 1차 구성·`TurnCompleted`·`StateSinceTs`)는 같은 묶음에 그대로 포함되고, 결정 모드(L2·L2b)는 M24 지연 실측 뒤 별도 묶음이다.
②(숙소 창)의 I6·I7과 숙소 창 HUD 앱 경고 아이콘은 이 묶음 밖이다.

**3단계 공유 계약 추가**: `SessionCard`·`BandCards`·`HudModel`·`CardContext`·`BadgesConfig`·`AppIssue` 모양(I1 `Types/`)을 I3·I5가 함께 쓴다. `TuckState`·`AppIssueBook`은 UI 스레드 전용이며 `Engine`이 참조하지 않는다(정적 검사: `src/AgentView.Core/Game/**`에
`AgentView.Core.Layout`·`AgentView.Core.Issues` 참조 0 — `PolicyTests` 추가). `AgentWatch`는 작업자 스레드 전용. 5a 단일 소유자 추가분 = R37·R38·R40·R41 → I5, R39·R44·R45 → I3, R42 → I2(훅·감시)·I3(판정), R43 → I5, R28 개정 → I5. (4단계: R42 → I2(수집 `AncestorProbe`·선택 `AgentPidSelector`·감시)·I3(판정), R46 → I3(`HookSilenceMonitor`), `HookSilent` 반영 → I5. 계약 추가 = `AncestorRef`·`TranscriptStart`·`HookSilenceView`(I1 `Types/`), `ct_ms` 변환식(Hook·Ingest 중복 — TA1-29). ①의 ⓑ에서 I2는 `AgentPidProbe` 대신 `AncestorProbe`·`AgentPidSelector`를 만든다(7회차-4 R13-50))

### 5c-7d. 7회차 5단계 — ① 묶음 닫기와 구현자별 읽을 파일 표 (7회차-5 검토 b11)

이 소절이 5c-7·5c-7c의 ① 묶음 문장보다 우선한다(범위·순서·읽기 범위에 한함, 파일 소유는 앞 표 그대로 + 아래 추가). **7회차 6단계에 다시 확인했다**(세로 띠·띠 메뉴 축소·반응 표시 폐기 — 아래 "6단계" 표시 항목: 포함·제외 목록의 6단계 줄, ④(6단계), "다른 묶음 의존 점검 — 6단계 재확인", `BandLayoutConfig` 6단계 모양, "6단계 소유 추가·삭제(①)", "① 읽을 파일 표 — 6단계 갱신". 같은 항목에서 5단계 문장과 다르면 6단계가 이긴다)(7회차-6 R13-65). 이 절이 5절(5.1~5.4)과 다르면 이 절이 이긴다. 목적: ①을 **다른 묶음의 미구현 클래스·데이터에 기대지 않는 닫힌 묶음**으로 만들고, tester 기준선을 정한다.

**① 묶음 — 포함**(기능 단위, 근거 절):
- 세션 카드: 구성원(R37 — 세션·퇴근·휴식·온보딩 예외)·카드 상태·정렬(R21)·배지(R40, `badges.json`)·라벨(R41 — 널 카드 포함, R13-59)·아바타(초상·`default` 폴백·플레이스홀더·널 틴트 `null_character.tint` — b5)·툴팁(머문 시간 항상 — b4, 현재 도구 R48)·"+N"(좌클릭 무동작·상태별 수 툴팁)·HUD(잔액·호출 수·앱 경고·접힌 수·잠금) — F13
- 하위 트리: 행·완료 행·재등장(b9)·턴 마감 비움·~~플라이아웃(재배치 때 닫힘 — b15)~~ 흐름 안 패널(6단계 — 카드 아래로 펼쳐 아래 카드를 밀어 내림, 펼침은 재배치 뒤에도 유지)(7회차-6 R13-65) — F13·R39
- **세로 띠(6단계)**: 위→아래 쌓기·넘침 = 작업 영역 높이·HUD 블록 맨 아래·창 높이 변화(~~위 변 고정 — P37 [기본값]~~ 후속: **아래 변 고정**, P37 확정)·기본 위치 ~~오른쪽 가장자리·좌우 스냅·띠 쪽에 따른~~ 오른쪽 아래·오른쪽 가장자리 전용·항상 카드 왼쪽의 툴팁·응답 창 자리(`BandStack`·`BandPlacement` — R55) — F13 6단계(후속)·F22 6단계(7회차-6 R13-65·71)
- **띠 집어넣기(6단계 후속)**: 끌기 축 판정(`DragGesture`(R52 — ①로 앞당김)·`BandStow`(R56))·집어넣기·꺼내기·위아래 이동·잠금(이동만 막음)·손잡이 창(`StowHandleWindow`, 경고 표시)·"보이는 상태" 취급(R28 배지·1회성 안내 보류·게이트 닫힘 때 손잡이 표시)·세이브 `band_stowed`·`band_pos.bottom`(v3) — F13 6단계 후속·F14(7회차-6 R13-72)
- **빼꼼 알림(6단계 후속)**: `PeekModel`(R57 — 대상·나머지 수·주기)·`PeekWindow`(포커스 안 가져감·좌클릭 응답 창·끌어서 꺼내기)·주기 타이머·전체 화면 건너뜀(P42 확정)(7회차-6 검토)·데이터 키 `peek_*` — F13 6단계 후속(7회차-6 R13-73)
- 호출 강조와 호출 대상 요청(R47 — 좌클릭·"응답…" = 가장 오래 기다린 요청)(R13-57)
- 접기·자동 펼침(R38 5단계 — 키·수명·승계·휴식 배정 펼침·`sessions_only` 제외)(R13-62)
- 띠 표시 범위 `bar_scope`·온보딩 예외 카드(세이브 이행 T9 포함)
- 앱 이상 통지 4종(`AppIssueBook`·HUD 앱 경고·트레이 아이콘 배지·트레이 "문제 N건 보기"·정보 탭 문제 목록(최근 발생 순)·저장 재시도·종료 확인) — F13
- 세 단계 확인: 설치 점검(경계 R49 — 미설치 vs 깨짐)·세션 악수·활동 대조(R46 5단계 — 대체 상한 T2·sid별 기억 b13)·설치 전 세션 안내(띠 옆 1회성 `strings` + 정보 탭 한 줄, 띠 숨김 중 보류) — F16·F13
- 지속 조상 규칙·플러그 뽑힘·대기 중 소멸 퇴근·앱이 꺼진 사이 죽은 세션(b12)·SessionEnd 수집 생략(b14) — F1 4·5단계, R42
- 훅 이벤트가 있는 세션만 열기(F1 5단계)·Stop 보류 b7·`error`·완료 없는 턴 마감·`TurnCompleted`(b6 한 규칙)
- 남은 시간 게이지: `SessionCard.DecisionDeadlineMs`·`DeadlineGauge`(R50)·배지 둘레 렌더·타이머 규칙. **L2 자체(결정 파이프·`DecisionBook`)는 ①에 없다** → ①의 실제 화면에서는 게이지가 항상 없고(SPEC "L2가 꺼져 있으면 없음"과 같은 결과) 검사는 가짜 마감을 넣은 단위 시험(TA13-38)
- 응답 창 1차 구성: `ResponseModel(MenuTarget, aid, …)`(T5)·머리글(요청자 포함)·"?" 본문(`AskContent`)·"!" 본문(`PendingTool`)·"터미널로"·"직접 답하기"·`Handled`/`OffDuty` — `L2Available = false` 구성(F22). L1 `TerminalJump`
- 통합 메뉴 ~~5단계(즐겨찾기 = 캐릭터 묶음, `tuck` 별도 묶음 — R13-58)~~ **6단계**(띠 = 머리글 / 응답… / 터미널로 / 숙소 창에서 보기 / 잠시 치우기, 지목 행동·애정·즐겨찾기 없음 — `MenuModel`의 `Surface == Dorm` 구성도 같은 파일이라 ①에서 함께 구현·단위 시험(TA22-14)하되 숙소 창이 부르는 것은 ②)(7회차-6 R13-66). 현행 띠 반응 경로(`UnitMenu`·띠 좌클릭 말 걸기·`NoteReaction`·`_reactionArmed`)의 **제거**(F13 6단계, 6.1 C43)
- 설정 창: 일반 탭(`bar_scope`·`label_source`·툴팁), **훅 탭 = 설정 창 훅 항목**(T8), 정보 탭(문제 목록·로그 폴더·설치 전 세션 줄), `OpenSettings(SettingsTab)`
- 엔진: `Effects`·`AskContents`·`SessionTokens`·`OnLeave`(휴직 규칙 — 배정 제외·동결 범위 R13-56·퇴근 보너스 평소대로(P33 확정))·`HookSilence`·`SetHookInstalledAt` — I4
- 데이터: `badges.json`(신규), `ui.json` v2 `band.*`(+ `band.gauge_*`; 6단계: `band.card_width`·`band.card_height`·`band.row_height`·`band.hud_row_height` — `band.height`·`band.cell_width` 대체(F20 6단계)), `timing.json` v2의 ① 키(`off_duty_card_min`·`save.retry_sec`·`handshake_wait_sec`·`activity_match_sec`·`complete_effect_sec`·`response_window_sec`·`sync_timeout_sec`), `hook_mapping.json` v2(`meta_only`·`turn_end_error`), `characters.json` v2(`null_character.tint` 필수, 행 `tint`는 선택 키), `strings.ko.json` 3~5단계 키, 스키마·`CrossValidator`(R13 5단계)·`PortraitPaths` — I1
- 세이브: `CurrentVersion = 3` — v1 → v2 **설정 부분** + v2 → v3(+ `onboarding_idle_card` 주입)(6.4 P35 확정 — PM) — I1
- 정적 검사(`PolicyTests`): 5c-7·5c-7c 추가분 + `RulePackEngine`·`Subtitles` 띠 비참조(TA13-39·TA13-40)

**① 묶음 — 제외**(어디로):
- 숙소 창 본체 — `DormWindow`·렌더·배치 모드·행동 AI·리그 플레이어·숙소 창 HUD(앱 경고 아이콘 포함)·연대기 자막 표시와 `ChronicleFeed`·자막 대기열 이동(F6·F7·F11 5단계·F21) → ② (I1·I4·I5·I6·I7)
- 룰 팩 엔진과 그것을 쓰는 안내 — `RulePackEngine`·`TokenExpander` 본문·`packs/*`·`UiText`·끌기 안내(`drag_band`)·첫 재화 툴팁·꾸미기 강조·첫 충원 자막·온보딩 3줄 전환(F24·F16 5단계 ②) → ③. ①에서는 이 안내들이 **나오지 않는 것이 정상**이고 온보딩 3줄은 현행 `strings`
- 결정 모드(L2·L2b) — 결정 훅 모드·`DecisionClient`·`DecidePipeName`·`InputSummary`·`DecisionPipeServer`·`DecisionBook`·결정 그룹 설치·L2 토글(훅 탭 ⑤)·`ask_open_hook`·파이프 메시지(b8) → M24 지연 실측 뒤 별도 묶음
- 세이브 가구·`dorm.surfaces` 이행(v3 → v4)(6.4 P35 확정) → ②
- 데이터 이상의 `RigLoader`·`RulePackLoader` 발생 지점(F13 앱 이상 표 `DataFile` 행) → ②③ — ①의 `DataFile` 건은 `GameDataLoader` 결과만
- [1.5차] F23 바탕화면
- (6단계) 정면 뷰 기하·뒤집기·벽 격자·세이브 v3 → v4·**끌어서 옮기기**(`DragGesture`·`DropResolver`·`carried`) — 전부 ② (R13-67·68·69). `MenuModel`의 `Surface == Dorm` 구성(지목 행동 묶음)은 ①에서 코드·단위 시험까지만 하고 그것을 여는 화면은 ②(7회차-6 R13-66)
- (6단계) 반응 표시(`ReactionPopupModel`·`ReactionPopup`·`ReactionPopupView`·`ReactionPopupConfig`·`reaction_popup.*` 키) — **폐기**(어느 묶음에도 없음)(7회차-6 R13-66)

**①에서 숙소 창에 닿는 조작은 뼈대 호출까지만**(tester 기준선)(6단계 재확인 — 범위 그대로: 뼈대 호출은 **카드 더블클릭 → `Open()`**과 **띠 메뉴 "숙소 창에서 보기" → `Focus(charId, now)`** 둘뿐이다. "숙소 창에서 보기"는 진짜 캐릭터의 세션 카드·휴식 카드 메뉴에 있고 널 카드에는 없다(F22 6단계). 띠 메뉴에서 지목 행동이 빠져 ①에서 숙소 창을 부르는 다른 경로는 생기지 않았다(7회차-6 R13-66)): ① `IDormWindowHost`의 ① 구현은 **호출 기록만 남기는 빈 구현**(`NullDormWindowHost`, I5)이다. 카드 더블클릭 → `Open()` 1회, 메뉴 "숙소 창에서 보기" → `Focus(charId, now)` 1회 — 창은 뜨지 않는 것이 정상 ② 휴직/복직은 메뉴 항목이 `Surface == Dorm`에서만 있으므로 ①의 띠 메뉴에는 없고, `CommandKinds.OnLeave`·동결은 Engine 단위 시험(TA2-9·TA8-4·TA8-5)으로만 확인한다 ③ 연대기 자막은 ①에서 어디에도 보이지 않는 것이 정상이며(띠에서 제거, 숙소 창은 ②) 연대기 로그 파일 기록은 종전대로 ~~④ 지목 행동(메뉴의 말 걸기·간식 등)은 Engine 효과(척도·애정·재화)만 확인한다 — 띠에는 말풍선이 없어 반응 대사가 화면에 나오지 않는다(현행 `dialogue.*` 문자열 키는 ③까지 그대로).~~ **④(6단계 — 이 문장이 아래 5단계 후속 ④를 대체)**: ①의 띠에는 지목 행동 경로가 **없다**(R13-66 — 띠 메뉴 = 머리글 / 응답… / 터미널로 / 숙소 창에서 보기 / 잠시 치우기, 좌클릭 = 응답 창만). 그래서 반응 표시도, 그 대사 원천(`line` 함수·`dialogue.json` `LineKey`)도 ①에 필요 없다. Engine의 지목 행동 명령(`talk`·`snack`·`pet`·`gift`·`cheer`·`rename`)과 `Snapshot().LastReaction`은 ②의 숙소 창용으로 남고 ①에서는 **Engine 단위 시험으로만** 확인한다(tester 기준선: ①의 화면 조작으로 들어오는 지목 행동 `Command` = 0건 — TA13-48). `dialogue.json`·`dialogue.*` 키는 지우지 않는다(삭제는 ③ F24 기계 변환 — 종전대로). 현행 띠 반응 경로(`UnitMenu`·띠 좌클릭 말 걸기·`NoteReaction`·`_reactionArmed`·`BandScene` 반응 그리기 호출)는 ①이 지운다(6.1 C43)(7회차-6 R13-66). [7회차-6 폐기 — 아래 5단계 후속 ④ 전체(P36·반응 표시·① 대사 원천), 대체 = 이 6단계 ④] ~~④ (5단계 후속 — SPEC 대조에서 공백을 찾아 6.4 P36으로 올렸고 확정됨)~~ SPEC F9는 지목 행동마다 **반응이 표시되어야** 한다고 적는다("반응 포즈는 플레이스홀더 여부와 관계없이 표시되어야 한다" — `docs/spec/F09-affection.md:113`, 거부·배부름 "반응만 표시"(`:58`·`:101`), 말 걸기 반응 = 포즈 + 말풍선(`:48`, 숙소 창·바탕화면 문장)). SPEC F13에는 띠 메뉴에서 한 지목 행동의 반응을 띠에서 어떻게 보이는지 문장이 없고(F13은 띠에 포즈·말풍선이 없고 배지만 있다고만 함), 띠의 상태 배지는 상태·플래그 전용이라 반응을 실을 자리가 없다. 그래서 띠 메뉴의 지목 행동 반응 표시 방법은 정해지지 않은 상태다. **6.4 P36 확정(사용자, R13-64) — 카드 옆 반응 표시는 ① 포함**(F13 5단계 "반응 표시", 5a R51, TA13-41~43). **① 대사 원천**(코드 확인으로 정함): 현행 반응 대사 경로가 ①에서 그대로 살아 있으므로 그것을 쓴다 — `Engine.Command` → `Reaction(Kind, LineKey, PoseKey)`(`Core/Types/Reaction.cs:4`)가 `dialogue.json`(`Data/Default/dialogue.json:5~21`, 로더 `GameDataLoader.cs:151`, 교차 검증 `CrossValidator.cs:43·424~428`)의 `line_key`를 고르고, 그 키의 문장이 `strings.ko.json:52~`의 `dialogue.*`에 있으며, 현행 띠가 이미 `text.Get(reaction.LineKey)`로 그린다(`App/BandScene.cs:104`, 무장·만료 `BandWindow.xaml.cs:108~123`, 스냅숏 `Engine.cs:366~367·492~493`). ①은 `dialogue.json`·`dialogue.*` 키를 지우지 않는다(삭제는 ③ F24 기계 변환). 선택 경로(`dialogue.json`에서 `LineKey`를 고름)는 그대로 쓰되, **①의 `line` 함수 = 키를 그대로 돌려주는 함수(플레이스홀더 — `key => key`)**다 — 대사 자리에는 `LineKey` 문자열(예: `dialogue.snack.full`)이 보이고 `strings`의 `dialogue.*` 한국어 문장은 보이지 않는다(PM 결정: GAME_DESIGN §0-31 변수명식 플레이스홀더·SPEC F13 "1차는 플레이스홀더"가 원문, `strings`의 문장은 그 이전의 잔재)(7회차-5 R13-64). ③에서 `line` 함수만 룰 팩(`RulePackEngine.Expand`)으로 바꾼다 — **① → ③ 의존 없음**. 숙소 창 몸의 반응 포즈는 ②(뼈대 호출 불필요 — 숙소 창이 `Snapshot().LastReaction`을 직접 읽음).

**다른 묶음 의존 점검**(① → ②③·결정 모드): 3단계 판정(검토 B)의 5곳은 모두 닫혔다 — 응답 창 입력(T5 → `MenuTarget`+aid), 설치 전 세션 안내(T7 → `strings`), 널 틴트 데이터(b5 → ① I1), 4단계 Engine 쪽 일·설정 창 훅 항목(T12·T8 → 위 I4 행·F16 5단계), 빈 묶음 규칙(T1). 그 밖에 이번에 찾은 의존: ⓐ 세이브 v1 → v2의 가구 이행이 `dorm.json` v2 `start_layout`·`Placement.Validate`(②)에 기댐 → **6.4 P35 확정(PM)으로 0** ⓑ 끌기 안내 등 룰 팩 안내 → ① 범위 밖으로 뺌(0) ⓒ `ui.json`·`timing.json`·`characters.json` v2의 ② 키 → 선택 키로 두고 ②에서 채움(0). **남은 의존 = 0.** (5단계 후속 — P35 전제 코드 확인, 6.1 C41: ① 동안 가구가 v1 모양(`SlotRef`)이어도 깨지는 코드는 없다 — `Economy.Place`·`Unplace`·`GiftFurniture`(`Core/Game/Economy.cs:325~424`), `Engine.cs:264~265·305~306`, 상점 보관함(`App/ShopWindow.xaml.cs:116~163`), 기본 가구 교차 검증(`Data/CrossValidator.cs:286`)이 모두 v1 `SlotRef`를 쓰고 ①은 이들을 바꾸지 않는다. 다만 ⓓ 5c-7의 ① "폐기 파일 정리(참조 0 확인 뒤)" 대상 중 `BandScene`·`BandMetrics`·`PixelFont`·`BodyLayout`은 띠 밖에서도 참조된다 — `ShopWindow.xaml.cs:119`(`BandScene.GradeOf` — 슬롯 수), `OnboardingWindow.xaml.cs:65~69`(온보딩 방 미리보기 = `BandScene.Build`·`BandMetrics`·v1 기본 가구), `App.xaml.cs:567~568`(`DebugOpen`의 `BodyLayout.PlaceBodies`), `SpriteSheets.cs:122~123·355~359`(`BandMetrics`·`PixelFont`). 그래서 ①에서 이 네 파일은 **삭제하지 않고 남긴다**(띠만 참조를 끊음 — 참조 0 조건이 성립하지 않으므로 5c-7의 규칙대로 삭제 보류). 온보딩 방 미리보기·상점 슬롯 표시는 ①에서 현행 그대로이며 삭제·교체는 ②(숙소 창·배치 모드가 대체할 때))

**다른 묶음 의존 점검 — 6단계 재확인**(7회차-6 R13-65·66): 6단계 변경이 ①에 새 의존을 만드는지 다시 봤다. ⓔ 세로 띠(`BandStack`·`BandPlacement`·흐름 안 트리) — Core 순수 함수 + `BandWindow`·`BandRenderer`만이고 ②③의 클래스·데이터를 쓰지 않는다(0). ⓕ 띠 메뉴 축소 — 지목 행동이 빠져 ①이 기대던 것이 오히려 줄었다: 5단계 후속의 반응 표시(대사 `line` 함수·`dialogue.json` 경로·`reaction_popup.*` 키)가 통째로 없어졌다(0). `MenuModel`의 `Surface == Dorm` 구성은 ① 코드 안의 순수 함수라 ②를 기다리지 않는다(0). ⓖ 정면 뷰·뒤집기·벽 격자·끌기 — 전부 ②이고 ① 코드는 숙소 창 기하를 부르지 않는다(띠는 방을 그리지 않음 — GAME_DESIGN §0-67 "요약 띠 묶음(①)에는 영향이 없다"). 세이브는 ①이 v3에서 멈추고 가구 모양을 v1로 두므로(P35) 정면 뷰 모양 변경(v4)이 ①에 닿지 않는다(0). ⓗ 데이터 키 이름 변경(`band.card_*`)은 ① I1 안의 일이다(0). ⓘ 6.4 P37·P38·P39는 확정됐다(P37 사용자 — 아래 변 고정, P38·P39 PM — 제안대로; P37만 ①, P38·P39는 ②)(7회차-6 검토). **남은 의존 = 0**(6단계 기준).
**6단계 후속 재확인**(7회차-6 R13-71·72·73): ⓙ 아래 변 고정·오른쪽 전용 — `BandPlacement`(①)만 바뀜(0). ⓚ 띠 집어넣기 — 숙소 창 끌기와 공유하는 `DragGesture`·`drag.threshold`를 **①로 앞당겨** 만들므로 ①이 ②를 기다리지 않는다(②가 ①의 것을 재사용 — 방향이 ① → ② 아님)(0). 손잡이 창·세이브 v3 필드는 ① 안(0). ⓛ 빼꼼 알림 — 입력은 ①의 `SessionCard`(+`CallSinceMs`)·R47·`LabelResolver`·초상 경로이고 응답 창은 ①의 `ResponseWindow`, 전체 화면 판정 식은 F23(1.5차) 문서의 식을 **①이 먼저 구현**(작은 Win32 함수 — 1.5차는 그것을 재사용)한다(0). ⓜ 6.4 P40·P41은 확정(PM, 제안대로 — 후속 2)(7회차-6 R13-72)이고 둘 다 ① 안의 일이다. **남은 의존 = 0**(6단계 후속 기준).

**권장 디스패치 순서(①, 5단계)**: ⓐ **I1**(형식 — `SessionCard`(+`CallAid`)·`BandCards`(+`OverflowStates`)·`MenuTarget`·`HookSilenceView`·`AncestorRef`·`TranscriptStart`·`ChronicleText`(②용이지만 형식만)·`IngestBatch`(+`EventPolled`) 등 / 데이터·스키마 / 세이브 v3) → ⓑ 병렬 **I2**(훅·수집·설치 점검 경계 R49), **I3**(`SessionTracker` 3~5단계분·`HookSilenceMonitor`), **I5-코어**(`Core/Layout`·`Core/Control`(`MenuModel`·`ResponseModel`·`DeadlineGauge`)·`Core/Issues`) → ⓒ **I4**(Engine·`CharacterSim`) → ⓓ **I5-App**(띠·플라이아웃·툴팁·트레이·응답 창·설정 창 3탭·`NullDormWindowHost`) → ⓔ **team-lead**(통합·운영체제 알림 0건·바이트 검색·M27 하네스). `BandLayoutConfig`의 ① 모양 = `BandLayoutConfig(double Height, double CardWidth, double AvatarSize, double BadgeSize, double OffDutyAlpha, double SnapDistance, double GaugeWidth, string GaugeColor)`(키 `band.height`·`band.cell_width`·`band.avatar_size`·`band.badge_size`·`band.off_duty_alpha`·`band.snap_distance`·`band.gauge_width`·`band.gauge_color` — 5c-7의 `RigScale`·`RigPlayback`·`LowFps` 인자는 3단계 키 삭제로 없음). **(6단계 후속 — 이 모양이 위 5단계 모양을 대체하는 유일한 ① 모양)** `BandLayoutConfig(double CardWidth, double CardHeight, double RowHeight, double HudRowHeight, double AvatarSize, double BadgeSize, double OffDutyAlpha, double GaugeWidth, string GaugeColor)`(키 `band.card_width`·`band.card_height`·`band.row_height`·`band.hud_row_height`·`band.avatar_size`·`band.badge_size`·`band.off_duty_alpha`·`band.gauge_width`·`band.gauge_color` — 오른쪽 가장자리 전용이라 스냅이 없어 `SnapDistance`·`band.snap_distance`는 없다(F20 6단계 후속 3), 손잡이·빼꼼 알림 키는 별도 — 5.2 6단계 행). 디스패치 순서는 위와 같다 — ⓐ I1이 이 모양·`CardContext`/`BandCards` 맨 뒤 인자(`AvailableHeight`·`ExpandedSids`·`Stack`·`Members`)·`SessionCard.CallSinceMs`·`BandStackResult`·`StowAction`·`BandStowInput`·`PeekView`·`PeekConfig`·`PeekClock`를 먼저 내고, ⓑ I5-코어에 `BandStack`·`BandPlacement`(`Place`·`DefaultBottom`)·`BandStow`·`PeekModel`·`DragGesture`·`MenuModel`(6단계)이 더해진다(7회차-6 R13-65·71·72·73)(7회차-6 검토).

**5단계 소유 추가**: I1 `Core/Types/{MenuTarget,ChronicleText}.cs`·`SessionCard`·`BandCards`·`IngestBatch` 맨 뒤 인자, `Save/SaveMigrations.cs`(T9·P35). I2 `Ingest/{AgentWatch,IProcessProbe,ProcessProbe,IngestWorker}.cs`(b12·T1), `Hook/Program.cs`(b14), `Installer/HookInstaller.cs`(R49 `IsBroken`). I3 `Core/Sessions/{SessionTracker,HookSilenceMonitor}.cs`(F1 5단계·b7·b9·T2·b13). I4 `Core/Game/{Engine,CharacterSim}.cs`(T12·R13-56). I5 `Core/Control/DeadlineGauge.cs`(신규), ~~`Core/Layout/ReactionPopupModel.cs`(신규 — R51)·`App/ReactionPopup.xaml(.cs)`(신규)(7회차-5 R13-64), I1 `Core/Types/{ReactionPopupView,ReactionPopupConfig}.cs`·`ui.json`/`timing.json` 반응 표시 키~~(7회차-6 폐기 — R13-66, 만들지 않음), `Core/Layout/{SessionCards,TuckState,LabelResolver,TooltipModel}.cs`·`Core/Control/{MenuModel,ResponseModel}.cs`(개정), `App/NullDormWindowHost.cs`(신규 — ① 뼈대), `App/{BandRenderer,SubagentFlyout,SettingsWindow,ResponseWindow,App.xaml}.cs` 개정. 5a 단일 소유자 추가분 = R47·R50 → I5(`SessionCards`·`DeadlineGauge`), R48 → I3, R49 → I2(7회차-5 검토 b11), ~~R51 → I5(`ReactionPopupModel`)(7회차-5 R13-64)~~(R51 폐기 — 7회차-6 R13-66).

**6단계 소유 추가·삭제(①)**(7회차-6 R13-65·66): I1 `Core/Types/BandStackResult.cs`(신규 — `BandSide`는 후속에서 폐기, 만들지 않음)·`BandLayoutConfig`(6단계 후속 모양)·`CardContext`·`BandCards`(맨 뒤 인자), `Data/Default/{ui,strings.ko}.json`(`band.card_*`·`band.row_height`·`band.hud_row_height`, `ui.menu.talk` 없음)·스키마. I5 `Core/Layout/BandStack.cs`(신규 — R55)·`BandPlacement.cs`(내용은 아래 후속 줄 — `Place`·`DefaultBottom`)·`SessionCards.cs`·`Core/Control/MenuModel.cs`(6단계 구성), `App/{BandWindow.xaml(.cs),BandRenderer.cs,SessionTooltip.xaml(.cs),ResponseWindow.xaml(.cs),App.xaml.cs}` 개정(세로 쌓기·흐름 안 트리·HUD 블록·항상 카드 왼쪽·`NoteReaction` 삭제)(7회차-6 검토), **삭제 대상** `App/UnitMenu.xaml(.cs)`·`UnitMenuModel.cs`(5c-7 폐기 파일 목록 그대로 — 띠 우클릭은 `SessionMenu`로 바뀐다(`BandWindow.xaml.cs:433`). 띠 밖 참조가 하나 남는다: `App.xaml.cs:586` 개발용 `DebugOpen("menu")` — 그 분기를 `SessionMenu`로 바꾸거나 지운 뒤 참조 0을 확인하고 삭제한다(5c-7 "참조 0 확인 뒤" 규칙), 6.1 C43). **만들지 않음**: `App/SubagentFlyout.xaml(.cs)`, `Core/Layout/ReactionPopupModel.cs`, `App/ReactionPopup.xaml(.cs)`, `Core/Types/{ReactionPopupView,ReactionPopupConfig}.cs`. 5a 단일 소유자 추가분 = R55 → I5(`BandStack`·`BandPlacement`). R52(`DragGesture`)는 I5 소유이고 ①에서 만든다(아래 후속 줄).
**6단계 후속 소유 추가(①)**(7회차-6 R13-71·72·73 — `DragGesture`는 ①에서 만든다): I1 `Core/Types/{StowAction,BandStowInput,PeekView,PeekConfig,PeekClock}.cs`(신규)·`SaveSettings`(`BandStowed`, `BandPos` = `{ScreenName, Bottom}`)·`SessionCard`(+`CallSinceMs`)·`BandCards`(+`Members`), `Data/Default/{ui,timing}.json`(`band.handle_*`·`band.stow_anim_ms`·`peek.*`·`peek_period_sec`(15)·`peek_show_sec`·**`drag.threshold`**)·스키마·`CrossValidator`(`peek_show_sec < peek_period_sec`), `Save/SaveMigrations.cs`(v2 → v3 `band_pos` 버림·`band_stowed`). I5 `Core/Control/DragGesture.cs`(①로 앞당김), `Core/Layout/{BandStow,PeekModel}.cs`(신규 — R56·R57)·`BandPlacement.cs`(`Place`·`DefaultBottom`만 — 1단계 `Snap`도 띠에서 쓰지 않음)·`SessionCards.cs`, `App/{StowHandleWindow,PeekWindow}.xaml(.cs)`(신규)·`BandWindow`·`App.xaml.cs`·`TrayNotices.cs`(집어넣음 = 보임)·`Win32/NativeMethods.cs`(`WS_EX_NOACTIVATE`, 전체 화면 판정용 `DwmGetWindowAttribute`·`MonitorFromWindow`). 5a 단일 소유자 추가분 = R56·R57 → I5.

**구현자별 읽을 파일 표 — ① 묶음**(PM이 구현 디스패치 프롬프트의 "읽기 범위" 블록에 행을 그대로 붙인다). **공통 필수(모든 구현자, 전부)**: `docs/design/GLOSSARY.md`, `docs/spec/00-common.md`, `docs/tech/README.md`, `docs/tech/00-header.md`(1KB — 표기 규칙이라 더함), `docs/tech/5a-shared-rules.md`, `docs/tech/5c-ownership-contracts.md`. 합계 약 135KB(KB는 분할 시점 색인 값 + 이번 증가 추정 — 정확한 크기는 PM이 확인). `RUN_LOG.md`·`docs/design/GAME_DESIGN.md` 전체는 주지 않는다. "계약만" = 시그니처·형식·표·TA 목록만 읽고 서술 문단은 건너뛴다. 각 tech 파일 안에서는 **가장 늦은 단계 블록(5단계 → 4단계 → 3단계)이 이긴다** — 폐기 표시(취소선·`[… 폐기 …]`)는 읽지 않아도 된다.

| 구현자 | 전부 읽기 | 계약만 | 전부 읽기량(공통 제외, 약 KB) |
|---|---|---|---|
| I1 기반 | `docs/tech/04-F14-save.md`, `docs/tech/04-F20-data.md`, `docs/tech/5.3-data-save.md`, `docs/spec/F14-save.md`, `docs/spec/F20-data.md` | `docs/tech/5.1-hook-ingest.md`(데이터 모양 코드 블록), `docs/tech/5.2-core.md`(형식이 나오는 행), `docs/tech/04-F13-summary-bar.md`(명칭 대응표·앱 이상 표), `docs/tech/04-F22-control-surface.md`(메뉴·응답 창 형식), `docs/tech/04-F01-session-detect.md`(v2 14키·플래그 C# 대응) | 55 |
| I2 훅·수집·설치 | `docs/tech/04-F01-session-detect.md`, `docs/tech/5.1-hook-ingest.md`, `docs/tech/04-F15-privacy.md`, `docs/tech/04-F16-onboarding-hooks.md`(머리~"훅 무응답과 세 단계 확인" ①까지 + 3단계 "설치 그룹 10개" + 5단계 경계 — 정보 탭·온보딩 화면 문단 제외), `docs/spec/F01-session-detect.md`, `docs/spec/F15-privacy.md` | `docs/tech/5.2-core.md`(`HookSilenceMonitor`·`SessionTracker` 행), `docs/spec/F16-onboarding-hooks.md`(설치·점검 문단) | 145 |
| I3 세션 | `docs/tech/04-F01-session-detect.md`, `docs/tech/5.2-core.md`, `docs/tech/04-F16-onboarding-hooks.md`("7회차 4단계 — 훅 무응답과 세 단계 확인" 블록과 그 TA), `docs/spec/F01-session-detect.md` | `docs/tech/5.1-hook-ingest.md`(데이터 모양·`AgentWatch`·`TranscriptScanner` 행), `docs/tech/04-F13-summary-bar.md`(하위 트리·현재 도구), `docs/spec/F16-onboarding-hooks.md`(②③ 문장) | 115 |
| I4 게임 | `docs/tech/5.2-core.md`, `docs/tech/04-F02-mapping.md`, `docs/tech/04-F08-mood.md`, `docs/tech/04-F09-affection.md`, `docs/tech/04-F12-skill-xp.md`, `docs/spec/F02-mapping.md`, `docs/spec/F08-mood.md`, `docs/spec/F09-affection.md`, `docs/spec/F12-skill-xp.md` | `docs/tech/04-F01-session-detect.md`(4단계 퇴근 블록·R1 표·**5단계 "세션 발견" 경계 문장**(R13-63 — 카드 없는 세션 토큰 미반영, 경계 = 그 sid의 첫 훅 이벤트 ts, 5a R5 5단계)(7회차-6 검토)), `docs/tech/04-F13-summary-bar.md`(카드 구성원·완수 연출·`BandModel` 필드), `docs/tech/04-F16-onboarding-hooks.md`(세 단계 확인의 Engine 연결), `docs/tech/04-F11-chronicle.md`(5단계 — ①에서는 바꾸지 않음을 확인만) | 90 |
| I5-코어(Layout·Control·Issues) | `docs/tech/04-F13-summary-bar.md`, `docs/tech/04-F22-control-surface.md`, `docs/spec/F13-summary-bar.md`, `docs/spec/F22-control-surface.md` | `docs/tech/5.2-core.md`(Layout·Control·Issues 행), `docs/tech/5.1-hook-ingest.md`(데이터 모양), `docs/tech/04-F16-onboarding-hooks.md`(앱 이상 조치·정보 탭), `docs/tech/04-F14-save.md`(`tucked`) | 125 |
| I5-App(띠·창·트레이·설정) | `docs/tech/04-F13-summary-bar.md`, `docs/tech/04-F22-control-surface.md`, `docs/tech/04-F17-idle-perf.md`, `docs/tech/04-F16-onboarding-hooks.md`(정보 탭·설정 창 3단계·5단계 훅 항목·설치 점검 ①·설치 전 세션 안내·1회성 안내), `docs/spec/F13-summary-bar.md`, `docs/spec/F16-onboarding-hooks.md`, `docs/spec/F22-control-surface.md`, `docs/spec/F17-idle-perf.md` | `docs/tech/5.2-core.md`, `docs/tech/04-F14-save.md`(설정 필드), `docs/tech/04-F20-data.md`(`ui.json`·`strings` 키), `docs/tech/02.6-code-baseline.md`(3·4·5단계 표 — 고칠 현행 위치) | 165 |
| team-lead | `docs/tech/06.2-measurements.md`(M24·M25·M27·M28 행), `docs/tech/04-F15-privacy.md`(TA) | 각 기능 파일의 TA 목록, `docs/tech/5.4-wiring.md` | 50 |

**① 읽을 파일 표 — 6단계 갱신**(7회차-6 R13-65·66 — 위 표에 더하고 바꾸는 것만. 파일 이름은 그대로라 대부분 "같은 파일의 6단계 블록을 반드시 읽음"이다):
- **공통 필수**: 그대로. 단 `docs/tech/5a-shared-rules.md`에서 R51은 폐기(읽지 않음), R55(세로 띠)가 새로 생겼다. `docs/design/GLOSSARY.md`는 v0.7(세로 띠·`reaction_popup` 폐기)을 준다.
- **I1**: 계약만 열에 `docs/tech/5.2-core.md`의 6단계 행(`BandStack`·`SessionCards`(6단계)·`BandPlacement`(6단계 후속) — 형식 `BandStackResult`·`BandLayoutConfig` 6단계 후속 모양)(7회차-6 검토), `docs/tech/04-F20-data.md`의 6단계 행(`band.card_*` — 이미 전부 읽기)을 더한다. `ReactionPopupView`·`ReactionPopupConfig`·`reaction_popup.*`는 만들지 않는다.
- **I2·I3**: 변화 없음(6단계는 수집·세션 판정을 바꾸지 않는다).
- **I4**: 변화 없음 — 지목 행동 명령·`LastReaction`은 그대로 두고 띠에서 부르는 곳이 없어질 뿐이다(`docs/tech/04-F09-affection.md` 6단계 두 줄을 확인만).
- **I5-코어**: 전부 읽기 그대로(`docs/tech/04-F13-summary-bar.md`·`docs/tech/04-F22-control-surface.md`의 **6단계 블록이 이김**). 계약만 열에 `docs/tech/5.2-core.md`의 `BandStack`·`BandPlacement`·`MenuModel` 6단계 행을 더한다. `docs/spec/F09-affection.md` 112행(띠 메뉴에 지목 행동 없음)은 `docs/spec/F22`와 같은 내용이라 더하지 않는다.
- **I5-App**: 전부 읽기 그대로(F13·F22 6단계 블록 포함). 계약만 열의 `docs/tech/02.6-code-baseline.md`에 **6단계 표**(지울 띠 반응 경로·현행 기본 위치·창 크기 호출)를 더한다. `docs/tech/06.2-measurements.md`의 M7(6단계 비고)·M29 행을 계약만으로 더한다(창 높이 변화를 `SetWindowPos` 한 번으로 하는 이유).
- **team-lead**: 전부 읽기에 `docs/tech/06.2-measurements.md`의 **M29** 행을 더한다(① 뒤 사용자 환경 실측). 정적 검사 TA13-46·TA13-48(`SubagentFlyout`·`NoteReaction`·`_reactionArmed` 0건)의 통합 확인.
- 전부 읽기량(공통 제외) 증가 추정: I5-코어·I5-App 각 +10KB(F13·F22 6단계 블록), team-lead +3KB, 나머지 0 — 추정치(PM 확인).
- **6단계 후속 갱신**(7회차-6 R13-71·72·73): 공통 필수의 `docs/design/GLOSSARY.md`는 v0.8(`bar_stow`·`stow_handle`·`peek_alert`·`rename`), 5a에 R56·R57. **I1**: 전부 읽기에 `docs/tech/04-F14-save.md` "6단계 후속"·TA14-12, 계약만 열에 5.2의 `BandStow`·`PeekModel`·`BandPlacement`(후속) 행. **I5-코어**: F13 "6단계 후속" 블록(전부 읽기 파일 안 — 이 블록이 6단계 블록을 이김), 계약만 열에 5.2 후속 행. **I5-App**: 같은 블록 + `docs/tech/06.2-measurements.md`의 M29 ⑤⑥·M31 행(계약만), F23의 "전체 화면 감지" 한 줄(계약만 — ①이 먼저 구현). **team-lead**: 전부 읽기에 M31 행(① 뒤 사용자 환경 실측). I2·I3·I4는 변화 없음. 증가 추정: I5 두 행 각 +12KB, I1 +3KB — 추정치.

**구현자별 읽을 파일 표 — ②·③ 묶음**(같은 공통 필수 + 아래):

| 구현자 | 전부 읽기 | 계약만 | 전부 읽기량(공통 제외, 약 KB) |
|---|---|---|---|
| I1 기반 | `docs/tech/04-F20-data.md`, `docs/tech/04-F14-save.md`(v3 → v4 — 6.4 P35), `docs/tech/04-F24-rule-pack.md`, `docs/spec/F20-data.md`, `docs/spec/F24-rule-pack.md`, `docs/spec/F14-save.md` | `docs/tech/04-F21-dorm-window.md`(리그·시트 형식), `docs/tech/04-F06-dorm.md`·`04-F07-decorate.md`(데이터 모양), `docs/design/ART_SPEC.md` §5·§6(경로·형식 절만) | 70 |
| I4 게임·숙소 기하 | `docs/tech/04-F06-dorm.md`, `docs/tech/04-F07-decorate.md`, `docs/tech/04-F03-tokens-currency.md`, `docs/tech/04-F11-chronicle.md`, `docs/spec/F06-dorm.md`, `docs/spec/F07-decorate.md`, `docs/spec/F03-tokens-currency.md`, `docs/spec/F11-chronicle.md` | `docs/tech/5.2-core.md`(Dorm·Engine 행), `docs/tech/04-F24-rule-pack.md`(호출 지점), `docs/tech/04-F21-dorm-window.md`(Engine이 내는 것) | 60 |
| I5 UI(숙소 창) | `docs/tech/04-F21-dorm-window.md`, `docs/tech/04-F06-dorm.md`, `docs/tech/04-F07-decorate.md`, `docs/tech/04-F11-chronicle.md`, `docs/spec/F21-dorm-window.md`, `docs/spec/F06-dorm.md`, `docs/spec/F07-decorate.md`, `docs/spec/F11-chronicle.md` | `docs/tech/04-F24-rule-pack.md`(`UiText`), `docs/tech/04-F22-control-surface.md`(메뉴·응답 창 공유), `docs/tech/04-F13-summary-bar.md`(HUD 앱 경고 모양), `docs/design/ART_SPEC.md` §2·§5 | 75 |
| I6 리그 | `docs/tech/04-F21-dorm-window.md`(리그 플레이어·포즈 출처·시트·도구 절), `docs/spec/F21-dorm-window.md` | `docs/tech/5.2-core.md`(Rig 행), `docs/design/ART_SPEC.md` §3·§6·§10 | 40 |
| I7 행동 | `docs/tech/04-F21-dorm-window.md`(행동·배치·휴직 행동 절), `docs/tech/04-F06-dorm.md`, `docs/spec/F21-dorm-window.md`, `docs/spec/F06-dorm.md` | `docs/tech/5.2-core.md`(Dorm 행) | 45 |
| team-lead | `docs/tech/06.2-measurements.md`(M8·M16·M26 행) | 각 기능 파일의 TA 목록 | 40 |

(5a는 공통 필수로 이미 전부 읽으므로 위 표에 다시 적지 않는다. ③ 룰 팩만 따로 디스패치하면 I1 행의 `04-F24`·`docs/spec/F24`와 I5 행의 `UiText`만 쓴다.)

**②·③ 읽을 파일 표 — 6단계 갱신**(7회차-6 R13-67·68·69 — 정면 뷰·뒤집기·벽 격자·끌기. 각 tech 파일의 **6단계 블록이 2단계 문장을 이긴다**):
- **I1**: 전부 읽기 그대로(`docs/tech/04-F14-save.md`의 6단계 "v3 → v4 이행"·TA14-11, `docs/tech/04-F20-data.md` 6단계 행). 계약만 열의 `docs/design/ART_SPEC.md`를 **§0 D7 표·§2·§4a·§6·§7**로 넓힌다(기하 기본값·`sprite` 객체·`sheet.json` `dirs`·lint). `docs/tech/04-F06-dorm.md`·`04-F07-decorate.md`는 6단계 블록을 전부 읽는다(데이터 모양이 그 블록에 있음).
- **I4 게임·숙소 기하**: 전부 읽기 그대로(F6·F7 6단계 블록 포함). 계약만 열에 `docs/design/ART_SPEC.md` §0 D7·§2·§4a를 더한다. 5a R29·R30·R31·R54가 단일 소유 규칙이다.
- **I5 UI(숙소 창)**: 전부 읽기에 F21의 6단계 블록과 **"끌어서 옮기기"** 절, `docs/spec/F09-affection.md`(16회차 17·21행 — 끌기는 지목 행동 아님)를 더한다. 계약만 열의 `docs/design/ART_SPEC.md`를 §2·§3a·§3c·§4d·§5·§6으로 넓히고 `docs/tech/04-F22-control-surface.md`의 6단계 메뉴 구성(숙소 창은 `Surface == Dorm`), `docs/tech/06.2-measurements.md` M30 행을 더한다. 5a R52(`DragGesture` 소유).
- **I6 리그**: 전부 읽기 그대로(F21 리그 절 + 6단계 블록의 "캐릭터 방향"·lint 6단계). 계약만 열의 `docs/design/ART_SPEC.md`를 §3a·§3c·§6·§7·§10 끝 "v0.5(6단계) 추가"로.
- **I7 행동**: 전부 읽기에 F21 6단계 블록("캐릭터 방향"·"호출 위치·문·널")과 **"끌어서 옮기기"** 절을 더한다. 5a R53(`DropResolver` 소유)·R36·R54. 6.4 P38·P39는 확정(PM, 제안대로) 내용으로 구현한다(7회차-6 검토).
- **team-lead**: 전부 읽기에 `docs/tech/06.2-measurements.md` **M30** 행을 더한다.
- 전부 읽기량 증가 추정: I5(숙소 창)·I7 각 +12KB(F21 6단계 블록·끌기 절), I1·I4 +5KB, I6 +3KB — 추정치(PM 확인).

---

