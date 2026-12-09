### F16. 온보딩·훅 설치

**훅 명령과 런타임 의존**(PM 질문 답, 4회차: 스택 전환): 배포본은 `dotnet publish`로 실행 파일 2개를 만든다 — `agentview.exe`
(WPF GUI, `src/AgentView.App`, `AssemblyName=agentview`)와 `agentview-hook.exe`(`src/AgentView.Hook`, `AssemblyName=agentview-hook`,
BCL만 쓰는 훅 작성기 — 패키지 0·프로젝트 참조 0). 훅 명령은 `agentview-hook.exe`의 절대 경로를 부르므로 **.NET SDK·런타임
설치에 의존하지 않는다**(NativeAOT 1안은 네이티브 exe, 2안은 자체 포함). 개발 실행(`RunMode.Dev`)에서는 저장소 빌드 출력
`"<repo>/src/AgentView.Hook/bin/Debug/net8.0/agentview-hook.exe"`(프레임워크 의존 apphost — 이 PC의 .NET 8 런타임으로 실행)를
같은 형식으로 부른다(설치기가 실행 모드를 보고 선택).
위 개발 경로는 예시다(5회차 #14): `PublishAot`와 csproj의 `RuntimeIdentifier` 고정이 함께 있으면 개발 출력 경로가
`bin/Debug/net8.0/win-x64/`로 바뀔 수 있으므로, `BuildCommand`(Dev)와 테스트 보조는 이 경로를 상수로 두지 않는다 — 개발 실행은
`dotnet build --output <고정 폴더>`로 훅 exe 출력 위치를 명시하고 그 폴더를 설정값(예: 환경 변수 또는 `Paths`의 Dev 분기)으로 받는다.
구현 확정(6회차 #14·#36): 그 설정값은 환경 변수 `AGENTVIEW_HOOK_DIR`(`HookInstaller.DevHookDirVariable`)이다 — Dev 훅 경로 = `AGENTVIEW_HOOK_DIR`, 없으면
Release와 같은 `<BaseDirectory>/hook/`. 실행 모드는 **`AGENTVIEW_HOOK_DIR`이 있으면 `RunMode.Dev`**로 정한다. 개발 실행용 스위치 `AGENTVIEW_DISABLE_AUTOSTART=1`은
자동 시작 레지스트리 접근을 모두 무동작으로 만든다(F18 자동 시작).
**배포 형태**(2회차 N19, 4회차: 스택 전환):
- 훅 exe 1안 = **NativeAOT**(`PublishAot=true`, `-r win-x64`): 단일 네이티브 exe, JIT·압축 해제 없음. 시작 시간 목표 < 50ms(M14).
  AOT 친화를 위해 리플렉션 기반 `JsonSerializer`를 쓰지 않고 `System.Text.Json` 소스 생성기(`JsonSerializerContext`)로 R10 레코드를
  쓰며, P/Invoke는 `LibraryImport` 소스 생성기로 선언한다(`AllowUnsafeBlocks=true` 필요). `InvariantGlobalization=true`로 ICU 의존을
  뺀다(훅은 문화권 처리가 필요 없음). 2안(AOT 도구 체인을 쓸 수 없을 때, 5b) = 자체 포함 단일 파일 + 트리밍(`SelfContained=true`,
  `PublishSingleFile=true`, `PublishTrimmed=true`) — JIT 비용이 있어 시작 시간은 M14에서 같이 잰다.
- 훅 exe 서브시스템: `OutputType=WinExe`를 1안으로 한다(콘솔 서브시스템 exe는 Claude Code가 띄울 때 콘솔 창이 깜빡일 수 있음 —
  3회차의 `--noconsole`에 해당). GUI 서브시스템 프로세스가 부모가 넘긴 stdin 파이프를 `Console.OpenStandardInput()`으로 읽을 수
  있는지는 확신이 없어 **M17**에서 확인하고, 안 되면 `OutputType=Exe`로 되돌린다(이때 깜빡임 여부는 M2).
- 앱 = `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`. 사용자 PC에 .NET 런타임이 없어도
  실행되도록 자체 포함을 1안으로 한다(3회차 "인터프리터 없이 동작"의 대응). WPF는 트리밍을 지원하지 않는 것으로 알고 있어
  `PublishTrimmed`는 켜지 않는다. 네이티브 라이브러리(WPF 그래픽 DLL 등)는 `IncludeNativeLibrariesForSelfExtract=false`로 exe 옆에
  두어 **시작 시 임시 폴더 압축 해제가 없게** 한다(2회차 N19가 onefile을 버린 이유 — 매 실행 압축 해제·백신 오탐 — 를 그대로 지킴).
  실제로 압축 해제가 없는지, 출력 파일 구성·크기·시작 시간은 M22.
- 설치 폴더 배치: `<설치 폴더>\agentview.exe`(+ 옆 네이티브 DLL·`assets\`), 훅 exe는 하위 폴더 `hook\agentview-hook.exe`. 3회차
  `packaging/*.spec` 2개는 각 `.csproj`의 publish 속성과 저장소 루트의 `publish.ps1`(두 publish를 차례로 실행해 위 배치로 모으는 스크립트,
  I5 소유 — 5c)로 대체한다.
  Git Bash에서 AOT publish를 돌리면 `ProgramFiles(x86)` 환경 변수가 없어 vcvarsall이 `vswhere.exe`를 찾지 못하고 실패(MSB3073)한다 — 도구 체인 부재가
  아니다. `publish.ps1`은 `PATH`에 Visual Studio Installer 폴더를 더하고 `ProgramFiles(x86)`을 보정한 뒤 publish한다(M14 선행 실측 결과, 6회차 #14).
- 훅 exe의 이벤트 디렉터리 계산과 앱 `Paths`는 **같은 원천**(`LOCALAPPDATA` 환경 변수, 없을 때만 `Environment.GetFolderPath(
  SpecialFolder.LocalApplicationData)`)을 쓴다 — 두 프로세스가 다른 폴더를 보지 않게 하기 위함이다.

**명령 형식**(2회차 N18: `--out` 제거):
```
"C:/…/hook/agentview-hook.exe" --av-hook agentview-v1 --event <이벤트명> [--kind idle_prompt]
```
경로는 슬래시로 쓰고 큰따옴표로 감싼다(cmd·bash 어느 쪽으로 실행돼도 같은 의미가 되도록, M2). `--av-hook
agentview-v1`이 **앱 소유 표지**다. 이벤트 디렉터리는 명령행에 넣지 않고 훅 exe가 `%LOCALAPPDATA%` 환경 변수를 직접 읽어
`%LOCALAPPDATA%\agentview\events`로 정한다 — 비ASCII 사용자 이름의 프로필 경로를 settings.json 명령 문자열과 셸 인용에 실을
필요가 없게 하기 위함이다(M2에 비ASCII 경로 실측 포함). 명령에 남는 경로는 설치 폴더 하나뿐이고, 설치 폴더에 비ASCII가 있으면
설치기가 경고한다.

**설치 항목**(F1 매핑표의 이벤트, 8그룹):

| 이벤트 | matcher | 인자 |
|---|---|---|
| PermissionRequest | 없음(전체) | `--event PermissionRequest` |
| PostToolUse | 없음 | `--event PostToolUse` |
| PostToolUseFailure | 없음 | `--event PostToolUseFailure` |
| Stop | 없음 | `--event Stop` |
| SessionEnd | 없음 | `--event SessionEnd` |
| SubagentStart | 없음 | `--event SubagentStart` |
| SubagentStop | 없음 | `--event SubagentStop` |
| Notification | `idle_prompt` | `--event Notification --kind idle_prompt` |
| **SessionStart**(3단계 추가 — `session_title`·`agent_pid` 원천, 상태 무변경 `meta_only`)(7회차-3 훅 확인) | 없음 | `--event SessionStart` |
| **StopFailure**(3단계 추가 — `error` 원천, 6.4 P22)(7회차-3 SPEC F1) | 없음 | `--event StopFailure` |

각 훅 객체: `{"type":"command","command":…,"async":true,"timeout":10}`. (3단계: 관찰 그룹은 **10그룹**. ~~명령에 `--agent-depth <d>`를 더한다 — R42·6.4 P21, 값이 바뀌면 명령 문자열이 달라져 `Partial` → 재설치 안내(결정 그룹 `--wait-sec`와 같은 방식).~~ 아래 본문의 "8그룹"은 10그룹으로 읽는다 — 7회차-3 훅 확인)
(4단계: `--agent-depth` 인자는 폐기 — 깊이 규칙이 지속 조상 규칙으로 바뀌어 훅이 고를 값이 없다. 명령 형식은 6회차 그대로(`--av-hook agentview-v1 --event <이벤트명> [--kind …]`)이고, 3단계 설계대로 설치한 적이 없으므로(구현 전) 명령 문자열 전환에 따른 재설치 안내도 없다(7회차-4 R13-50))

**병합 절차**(위임 답, `AgentView.Installer.HookInstaller`, 4회차: 스택 전환):
1. 동의 버튼을 누르기 전에는 settings.json을 쓰지 않는다(읽기만).
2. 읽기: 바이트로 읽어 UTF-8 BOM 유무를 기록하고 UTF-8로 해석. `JsonNode.Parse`(기본 옵션 — 주석·후행 쉼표 불허)로 파싱해
   `JsonObject` 트리(키 순서 보존)로 다룬다. JSON이 아니면(주석 포함 등) 설치 중단·안내, 파일 무변경.
   같은 객체 안 **중복 키**가 있으면 .NET 8 `JsonObject`가 예외를 내는 것으로 알려져 있어(M19 ①) 이 경우도 "JSON이 아님"과 같이 설치를
   중단하고 파일을 바꾸지 않는다(안전한 쪽, TA16-7)(5회차 #12).
3. 백업(2회차 N20): settings.json **옆에 1개** `settings.json.agentview.bak`(설치·재설치·제거 때마다 덮어씀). 설치 성공을
   확인한 뒤에도 지우지 않고 유지하며, 완료 화면에 "백업 파일 위치와, 이 파일에는 settings.json의 내용(환경 변수·토큰 같은
   시크릿이 들어 있을 수 있음)이 그대로 들어 있으니 공유하지 말라"는 고지를 띄운다. 앱 데이터 폴더로 복사하지 않는다(시크릿이
   담길 수 있는 사본을 늘리지 않기 위함).
4. `hooks`가 없으면 `{}`로 만든다. 이벤트별 배열에서 **표지가 있는 훅 객체를 먼저 모두 제거**(재설치·경로 변경 대응),
   빈 그룹 제거, 그 뒤 위 8그룹을 배열 끝에 추가. 다른 키·다른 훅 객체는 순서까지 보존.
5. 쓰기 직전에 파일 `mtime_ns`를 다시 확인해 읽은 뒤 바뀌었으면 1부터 재시도(최대 3회). 쓰기는 `AtomicFile.Write`(F14와 같은
   tmp + `Flush(true)` + `File.Move(overwrite)` + 재시도), 원본의 개행(CRLF/LF)·들여쓰기 문자열(공백 n칸 또는 탭)·BOM 유무를 감지해
   유지(4회차: 스택 전환). **직렬화는 내장 `Utf8JsonWriter`가 아니라 공용 `JsonTextFormatter`(5c)로 한다** — .NET 8의
   `WriteIndented`는 들여쓰기 폭을 바꾸는 옵션이 없는 것으로 알고 있고(M19), 기본 인코더는 비ASCII·`+`·`<` 등을 `\uXXXX`로
   이스케이프해 사용자가 쓴 문자열의 겉모양을 바꾸기 때문이다. 서식기는 들여쓰기 문자열·개행을 인자로 받고, 문자열은 `"`·`\`·
   제어 문자만 이스케이프하며, 파싱된 숫자는 원문 텍스트(`JsonElement.GetRawText()`)를 그대로 쓴다.
   구현 확정(6회차 #14): settings.json이 **없을 때 새로 만드는 파일**은 개행 LF·들여쓰기 공백 2칸·BOM 없음이고 백업은 만들지 않는다(원본이 없으므로).
   원본이 **한 줄 파일**이면 한 줄 형식을 유지한다. `install_state.json`의 `hook_cmd_path`는 명령 형식과 같이 **슬래시** 경로로 기록한다.
   보존 범위(6회차 #46, PM 결정 ㉓ — 원문 그대로 보존 대체): 설치는 settings.json을 **원문 보존 편집이 아니라 서식기로 다시 쓴다** — 트리(키·순서)·값 텍스트·
   개행 종류·들여쓰기 폭·BOM·끝 개행은 보존하고, 서식(사용자가 손으로 쓴 한 줄 배열·객체 같은 줄 배치)은 서식기 배치로 **정규화**되며 제거 뒤에도 정규화된 채
   남는다. 수용하며, 사용자 고지는 README(I5 소유)에 둔다. — **완료**(I5 후속 2차: README 고지 3줄, RUN_LOG 2026-11-09 결정 ㊹ 항목)(7회차 #8).
6. `install_state.json`(`%APPDATA%\agentview\`)에 `{marker, hook_cmd_path, events, installed_at_ms}` 기록. `installed_at_ms`는
   생성자로 주입된 `IClockSource.WallMs()`에서 얻는다(5회차 #5).
7. 자가 시험: `agentview-hook.exe`를 합성 stdin(`{"hook_event_name":"AgentviewSelfTest","session_id":"selftest"}`)으로
   직접 실행해 3초 안에 이벤트 파일에 해당 줄이 생기는지 확인. 앱은 `selftest` 세션을 무시한다. 실행은 `Process.Start(new
   ProcessStartInfo { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true })`로 하고 stdin에 UTF-8 바이트를
   쓴 뒤 닫는다(4회차: 스택 전환). 이 경로는 Claude Code의 실제 실행 방식과 다를 수 있으므로 자가 시험 성공이 M2·M17을 대신하지 않는다.

**제거**: 4단계의 "표지 객체 제거"만 수행. 그 결과 `hooks`가 비면 `hooks` 키도 제거. `install_state.json` 삭제.

**설치 상태의 원천**(O): "훅 설치 상태"는 `install_state.json`이 소유한다. 세이브의 `hook` 필드는 화면 표시용 사본이며, 둘이
다르면 `install_state.json`과 settings.json 검사 결과를 따른다.

**경로 변경 감지와 재설치**(2회차 N19): 시작 시 `install_state.hook_cmd_path`와 현재 `HookInstaller.BuildCommand(...)`(5회차 #3)가 만드는 경로를 비교한다.
다르면(앱 폴더 이동·업데이트) `HookStatus = EXE_MISSING` 또는 `PARTIAL`로 안내 화면을 띄우고, 사용자가 동의 버튼을 누르면 표지
항목을 지우고 새 경로로 다시 추가한다(동의 없이 자동 수정하지 않음).

**앱 삭제와 훅 잔존**(2회차 N19): 앱 폴더만 지우면 settings.json의 훅 항목이 남아 Claude Code가 매 이벤트마다 없는 실행 파일을
부르게 된다(세션은 막히지 않지만 훅 오류가 표시될 수 있음, M2). 대응: ① 설정 화면 "훅 제거" 버튼 ② `agentview.exe
--uninstall-hooks` 명령행(창 없이 제거만 수행 — 단일 인스턴스 확인 **전에** 처리하므로 앱이 실행 중이어도 동작, 6회차 #36) ③ 1차는 설치 프로그램 없이 zip 배포이므로 README·정보 창에 "앱을 지우기 전에
설정 → 훅 제거를 누르세요, 이미 지웠다면 settings.json에서 `--av-hook agentview-v1`이 들어 있는 항목을 지우세요" 안내를 둔다.

**훅 미작동 판정**(위임 답): `HookStatus`(R11) 판정 함수 하나가 다음을 순서대로 검사한다 —
① settings.json 읽기 가능 ② `disableAllHooks`가 true가 아님(M12) ③ 8그룹이 모두 표지와 함께 존재
④ 명령의 실행 파일 경로가 존재 ⑤ 이벤트 디렉터리 쓰기 가능 ⑥ 마지막 자가 시험 성공(시작 시 1회 재실행).
settings.json은 `mtime_ns`가 바뀔 때만 다시 파싱한다. 판정 세부 구현(6회차 #11): `install_state.json`이 없으면 `NotInstalled`, `install_state.hook_cmd_path`가
현재 `BuildCommand` 경로와 다르면(앱 이동·업데이트) `ExeMissing`, ⑤ 이벤트 디렉터리 쓰기 가능 여부는 `FileOptions.DeleteOnClose` 임시 파일을 만들어 확인, settings.json
재파싱 캐시 키는 `(mtime, 길이)`다. ~~실행 중 "트랜스크립트 활동은 있는데 훅 이벤트가 없는" 경우는
기본적으로 경고 로그만 남긴다 — 훅 설치 전에 시작된 세션은 훅을 발화하지 않을 수 있기 때문이다(C7, M5).~~ (4단계: 대체 = 아래 "훅 무응답과 세 단계 확인" — 설치 전 세션은 그 블록의 "설치 전 세션 안내"로(7회차-4 R13-52))
~~**훅은 설치됐으나 미발화로 보일 때의 사용자 안내**(O): 설치 시각 이후에 시작된 세션(트랜스크립트 첫 레코드 ts > 설치 시각)에서 트랜스크립트 활동이 5분 이상 이어지는데 그 sid의 훅 이벤트가 0건이면, 게이트는 닫지 않고 설정 화면 경고를 띄운다.~~
(4단계: 이 단락은 아래 "훅 무응답(`hook_silent`)과 세 단계 확인"으로 대체됐다 — "5분 0건 대기"가 세션 악수·활동 대조로, 설정 화면 경고가 앱 이상 장부의 `HookSilent` 건으로 바뀐다. 바로 위 "실행 중 … 경고 로그만 남긴다" 문장도 같은 블록으로 대체(7회차-4 R13-52))

**7회차 4단계 — 훅 무응답(`hook_silent`)과 세 단계 확인**(GAME_DESIGN R13-52, SPEC 13회차 F16·F13·F20·F24, 6.4 P24 확정)(7회차-4 R13-52):
앱은 세션에 신호를 보낼 수 없으므로 세션이 스스로 내는 훅 이벤트를 ack로 본다. ①은 "설치가 깨짐", ②③은 "설치는 멀쩡한데 훅이 안 불림"이고 요약 키·조치가 다르다(F13 "앱 이상 통지" 4단계 행). 세 단계 모두 운영체제 알림 0건.
- **① 설치 점검**(`install_check` — GLOSSARY v0.4)(7회차-4 R13-52)(소유 = App, 판정 함수는 기존 `HookInstaller.CheckStatus`·`SelfTest` 그대로 — 새 판정 로직 없음): 시점 = ⓐ 앱 시작(`App.xaml.cs:487` 현행 `SelfTestAndCheck`) ⓑ 훅 설치·재설치 직후(`:244` 현행) ⓒ **설정 변경** — settings.json의 `(mtime, 길이)`가 바뀐 것을 기존 주기 검사(`HookStatusSec`)가 처음 본 회차와 앱 설정의 L2 토글 직후에
  `SelfTestAndCheck`(현행은 이 두 경우 자가 시험을 다시 돌리지 않는다 — 2.6 4단계 표). 결과가 `Ok`가 아니면 `AppIssueBook.Raise(HookSilent, "ui.issue.hook_silent_install", [])`, `Ok`면 그 건 `Resolve`.
  (5단계 — **훅 미설치와 깨짐의 경계**(GAME_DESIGN §0-62 2026-11-17 보충, 5a R49 — 정식 명칭 `hook_not_installed` ↔ `NotInstalled`, `hook_broken` ↔ `IsBroken`, GLOSSARY v0.6)(7회차-5 R13-62): `Raise` 조건을 "`Ok`가 아님"에서 **`HookInstaller.IsBroken(status)`**로 좁힌다. `CheckStatus`의 판정 순서를 ① settings.json 읽기(없음 = 표지 0개로 봄, 읽기 실패 = `install_state.json`이 있으면 `SettingsUnreadable`(깨짐), 없으면 `NotInstalled` [6.4 P34 확정(PM)]) ② **표지(`--av-hook agentview-v1`) 훅 항목 수 = 0이면 `NotInstalled`** — `install_state.json`이 있어도(앱이 예전에 설치했더라도 사용자가 지운 것) ③ `disableAllHooks` → `Disabled` ④ `install_state.json` 없음 → `Partial`(표지 항목은 있는데 설치 기록이 없음 — 재설치로 고쳐짐) ⑤ 10그룹·명령 경로·이벤트 폴더·자가 시험(현행 순서)로 바꾼다. 현행 6회차 #11의 "`install_state.json`이 없으면 `NotInstalled`"는 ②④로 대체 — 설치 기록 유무만으로 미설치·깨짐을 가르지 않는다. 게이트(설치 안내 화면)는 `NotInstalled`·깨짐 모두에서 닫히고(SPEC F16 "훅 미설치 또는 설치 점검 실패"), 깨짐일 때만 안내 화면에 원인 한 줄(`HookStatus`별 `strings` 키 — 현행 `ui.hook_status.*`)과 트레이 아이콘 배지 `Warning`이 더해진다(R28 — 띠가 아니라 안내 화면이 떠 있어도 "띠가 보이지 않음"으로 친다). 세션 악수·활동 대조 실패는 게이트를 닫지 않는다(띠 유지)(7회차-5 검토 b3)) **게이트(설치 안내 화면)는 현행대로 닫힌다** — SPEC F1·F16의 "훅이 작동하지 않으면 설치 안내 화면" 문장이 그대로이므로,
  `hook_silent`(설치 점검) 건은 안내 화면과 **함께** 생기고(띠가 숨어 있어도 트레이 "문제 N건 보기"·정보 탭에 보임) 따로 대체하지 않는다(6.4 P30, 6.1 C31). settings.json 외부 편집의 감지 지연은 기존 주기 검사 간격 그대로다(파일 감시자를 새로 두지 않음).
- **② 세션 악수**(`session_handshake`, 소유 = `Core.Sessions.HookSilenceMonitor` — 5a R46):
  - **시작 조건(무장)**: `TranscriptScanner`가 **저장 커서 없이 offset 0부터** 읽은 **메인** 트랜스크립트 파일(하위 에이전트 파일 제외)에서 ts가 있는 레코드를 처음 읽은 폴링 — `ScanBatch`의 맨 뒤 선택 인자 `IReadOnlyList<TranscriptStart>? Starts`(`TranscriptStart(string Sid, long FirstRecordTs)`)로 낸다.
    온보딩 기준선(`BaselineAll`)과 세이브 커서가 있는 파일은 첫 줄을 읽지 않으므로 무장하지 않는다. 기한 = **관측 시각**(그 폴링의 `nowMs`) + `timing.handshake_wait_sec`. 기한을 레코드 ts가 아니라 관측 시각에서 재는 이유: 파일 머리에 옛 ts가 복사된 경우(아래 `fork`·`resume`)에 기한이 처음부터 지나 있는 오탐을 막기 위함이다.
  - **설치 전 세션 제외**: `FirstRecordTs < install_state.installed_at_ms`이면 무장하지 않고 **설치 전 세션 안내**(아래)로 보낸다. 헤드리스(`ScanBatch.Headless == true`) 세션도 무장하지 않는다(`-p`의 SessionStart 발화는 미확인 — M3·M28).
  - **판정**: 기한이 지난 뒤의 **첫 이벤트 폴링 직후**(절전 복귀 직후처럼 이벤트를 아직 못 읽은 상태로 판정하지 않기 위함)에 그 sid의 SessionStart가 없고(재생 구간 포함 — SessionStart는 첫 트랜스크립트 줄보다 **먼저** 오는 것이 보통이므로 기한 전 어느 시각이든 인정) 다른 훅 이벤트도 없으면 실패.
    (5단계: 이벤트 폴링이 묶음으로 오지 않는 경우의 **대체 상한** — `Tick`에서 `now ≥ 기한 + 2 × poll.events_sec`이면 판정(5a R46, 7회차-5 검토 T2). 무장 **전에** 그 sid의 SessionStart·훅 이벤트를 이미 봤으면 무장하지 않는다(sid별 기억 — 7회차-5 검토 b13))
    SessionStart 없이 다른 훅 이벤트만 있으면 실패로 올리지 않는다 — SPEC F16의 자동 해결 규칙("그 세션의 훅 이벤트가 오면 해결")에 따라 즉시 해결될 건이기 때문이다. 실패 = `HookSilenceView`에 `Handshake` 항목 → App이 `Raise(HookSilent, "ui.issue.hook_silent_handshake", [])`.
  - **`source` 값별 처리**(훅은 `source`를 읽지 않는다 — F1 3단계 금지 목록 유지): `startup`·`clear` = 새 sid·새 파일 → 무장, SessionStart가 ack. `compact` = 같은 sid·같은 파일 → 무장 없음(SessionStart는 `meta_only`로만). `resume`·`fork` = 같은 파일에 이어 쓰면 커서가 있어 무장 없음,
    새 파일이면 무장하되 파일 머리에 옛 레코드가 복사돼 `FirstRecordTs`가 설치 시각보다 이르면 설치 전 세션 안내로 빠진다(오탐 대신 안내 — 그 안내도 훅 이벤트가 오면 사라짐). 어느 쪽인지(새 파일인지, 머리 레코드의 ts가 원래 값인지)는 M28 ④.
- **③ 활동 대조**(`activity_match` — GLOSSARY v0.4)(7회차-4 R13-52)(소유 = `HookSilenceMonitor` — 5a R46):
  - **대상 세션**: ② 무장된 세션 또는 이번 실행에서 훅 이벤트를 한 건이라도 본 세션(설치 전 세션·헤드리스 제외). 출처를 모르는 세션(기준선·세이브 커서로 중간부터 읽었고 훅 이벤트가 0건)은 오탐을 피해 대상이 아니다 — 설치 전 세션 안내로 간다.
  - **대응 규칙**: 트랜스크립트 `ToolClose`(3단계 신호 — `tool_result`의 `tool_use_id`가 열린 `ToolOpen`과 짝지어진 것) 1건마다, 같은 (sid, aid, ts)에 `Denied`·`Interrupted` 신호가 없으면(거부·인터럽트된 도구는 PostToolUse가 오지 않을 수 있어 제외) "대응 대기"로 등록한다.
    기한 = 관측 시각 + `timing.activity_match_sec`. 기한 안에 그 sid의 훅 이벤트(종류 무관 — PostToolUse·PostToolUseFailure·PermissionRequest·Stop 등) 중 **ts ≥ 짝 `ToolOpen`의 레코드 ts**인 것이 하나라도 있으면 대응됨. 도구별로 PostToolUse를 1:1로 짝짓지 않는 이유: `tool_use_id`가 훅에 없고(F1 짝짓기 문단), 묻고 싶은 것은 "이 세션에서 훅이 불리는가"이기 때문이다.
  - **판정**: 기한이 지난 뒤의 첫 이벤트 폴링 직후 대응되지 않은 항목이 있으면 실패 → `Activity` 항목 → `Raise(HookSilent, "ui.issue.hook_silent_activity", [])`. (5단계: 악수와 같은 `Tick` 대체 상한(T2). 대기 등록 때 그 sid의 마지막 훅 이벤트 ts가 이미 `≥ 짝 ToolOpen ts`면 등록하지 않는다 — 이벤트가 트랜스크립트보다 먼저 소비된 경우(b13)(7회차-5 검토 T2·b13))
  - **트랜스크립트가 훅보다 늦게 쓰이는 점**(S15 §6 "`transcript_path` — 비동기 기록이라 메모리보다 늦을 수 있음")을 근거로 한 오탐 조건과 처리: ⓐ `tool_use`만 보이고 `tool_result`가 아직 없는 긴 도구(오래 도는 Bash·하위 에이전트) — 열린 도구는 세지 않으므로 오탐 없음 ⓑ `tool_result`가 PostToolUse보다 늦게 보이는 것은 정상 순서라 대응을 돕는다
    ⓒ 훅 exe 기동이 느림(M14 선행 실측 중앙값 ≈405ms)·이벤트 폴링 간격 — `activity_match_sec`가 이것보다 커야 한다(R13 교차 검증 "> 감지 폴링 주기") ⓓ 절전·게이트 닫힘 — 판정을 "기한 뒤 첫 이벤트 폴링 직후"로 미루고, 게이트가 닫힌 동안은 대기 항목을 버린다(커서가 멈추므로)
    ⓔ 비동기 훅 1건 유실 — 그 세션의 다른 훅 이벤트가 없으면 실패로 올라갔다가 다음 훅 이벤트에 자동 해결된다(깜빡임 가능 — M28 ⑤에서 빈도 확인) ⓕ 설정의 거부 규칙으로 프롬프트 없이 막힌 도구 — `toolDenialKind` 키가 있으면 ⓐ의 제외로 걸러진다(키가 없는 형태가 있으면 M28 ⑤).
- **자동 해결**(R46): `Handshake`·`Activity` 항목은 ⓐ 실패한 sid의 훅 이벤트(`selftest` 제외)가 도착하거나 ⓑ 실패 뒤 처음 관측된 새 세션의 세션 악수가 성공하면 사라지고, App은 해당 요약 키의 건을 `Resolve`한다. 설치 점검 건은 ① 재점검 `Ok`~~ 또는 아무 세션의 훅 이벤트 도착~~으로만 해결(5단계: 그 건이 있는 동안은 게이트가 닫혀 이벤트를 읽지 않으므로 훅 이벤트 경로는 성립하지 않는다. 악수·대조 건의 "훅 이벤트 도착"은 게이트가 열린 동안의 이벤트 폴링에서 그 sid의 이벤트를 소비한 시점(7회차-5 검토 b1)).
- **설치 전 세션 안내**(SPEC F16 "다시 시작해야 보여요"): 위에서 제외된 세션 중 트랜스크립트 활동이 있고 훅 이벤트가 0건인 sid가 하나라도 있으면 `HookSilenceView.PreInstallHint = true`. 표시 위치는 ~~6.4 P29 제안 기준 = **정보 탭 문제 목록 위의 안내 한 줄**~~ (4단계 후속: 6.4 P29 확정(R13-54) — 두 곳(7회차-4 R13-54))
  ⓐ **요약 띠 옆 1회성 안내**: `PreInstallHint`가 처음 참이 되는 순간 띠 옆에 한 번 보인다. 기존 1회성 힌트와 같은 경로 — 문구는 ~~룰 팩 `guide` 팩의 심볼 `hint.pre_install_session`(F16 "1회성 안내의 데이터 위치"와 같은 방식, 문장은 플레이스홀더)~~ **`strings` 키 `ui.hint.pre_install_session`**(앱 상태 안내는 UI 고정 문구 — 룰 팩은 캐릭터 발화용, SPEC F24 15회차·GAME_DESIGN §0-62, 문장은 플레이스홀더. ① 묶음이 ③ 룰 팩 엔진에 기대지 않게 됨)(7회차-5 검토 T7). 띠가 숨겨졌거나 설치 안내 화면이면 보류했다가 띠가 보일 때(F13 5단계 "1회성 안내의 보류")(7회차-5 R13-62). 표시 여부는 세이브 `settings.hints_shown`에 hint id `pre_install_session`으로 기록(닫거나 한 번 보이면 다시 안 뜸 — 재시작 뒤에도). 이런 세션은 훅을 모르므로 띠에 카드가 없을 수 있어 카드에 붙이지 않는다.
  ⓑ **정보 탭 문제 목록 위의 안내 한 줄**(`strings` `ui.issue.pre_install_hint`) — `PreInstallHint`가 참인 동안.
  둘 다 앱 이상이 아니므로 건수·경고 아이콘·트레이 배지에 넣지 않는다. ⓑ는 그 sid들에 훅 이벤트가 오거나 퇴근하면 사라진다(ⓐ는 이미 한 번 보였으면 다시 나오지 않음). 로그 1줄(sid 없이 "설치 전 세션 n개").
- TA16-14(7회차-4 R13-52): 합성 `settings.json`에 `disableAllHooks: true` → `CheckStatus = Disabled`, 게이트 닫힘 + `HookSilent`(`hook_silent_install`) 1건, 조치 "훅 다시 설치". 값을 지워 다음 주기 검사가 `Ok` → 그 건 해결됨·게이트 열림. 가짜 훅 exe가 자가 시험에서 줄을 쓰지 않으면 설정 변경 회차에 같은 건이 생긴다.
- TA16-15(7회차-4 R13-52): 가짜 파일시스템에 새 메인 트랜스크립트(첫 레코드 ts > `installed_at_ms`)를 만들고 SessionStart 없이 `handshake_wait_sec`를 넘긴 뒤 이벤트 폴링 1회 → `hook_silent_handshake` 1건. SessionStart(ts가 첫 레코드보다 이른 것 포함)가 기한 안에 있으면 0건.
  `FirstRecordTs < installed_at_ms`면 0건이고 `PreInstallHint = true`. 기준선 커서가 있는 파일·하위 에이전트 파일·헤드리스 세션은 무장하지 않는다. 미해결 상태에서 그 sid의 `PostToolUse`가 오면 해결됨.
- TA16-16(7회차-4 R13-52): 무장된 세션에 `ToolOpen`·`ToolClose`(같은 Ref)만 있고 훅 이벤트가 `activity_match_sec` 동안 없으면 `hook_silent_activity` 1건. `ToolOpen`만 있으면(열린 도구) 0건. `ToolClose`와 같은 ts에 `Denied`·`Interrupted`가 있으면 0건. 기한 안에 같은 sid의 `PermissionRequest`(ts ≥ `ToolOpen` ts)가 있으면 0건.
  기한을 넘긴 뒤 이벤트 폴링 전에는 판정하지 않는다(가짜 시계로 기한 경과 + 폴링 없음 → 0건).
- TA16-17(7회차-4 R13-54): `PreInstallHint`가 참이 되면 띠 옆 1회성 안내(~~룰 팩 심볼 `hint.pre_install_session`~~ `strings` `ui.hint.pre_install_session` — 7회차-5 검토 T7) 1회와 정보 탭 안내 줄이 보이고, HUD 경고 건수·`TrayBadge`는 바뀌지 않는다. 안내를 닫으면 `hints_shown`에 `pre_install_session`이 들어가고 재시작·다른 설치 전 세션 감지 뒤에도 띠 옆 안내는 다시 나오지 않는다(정보 탭 줄은 `PreInstallHint` 동안 계속 — TA16-11 확장).

**온보딩 화면**(3쪽): ① 미쿠 + 방 미리보기 + 설명 3줄(`strings` 키 `onboarding.line1~3`) ② 훅 설치(동의 버튼,
진행 표시, 실패 시 사유와 재시도, 성공 전 "다음" 비활성, "이미 열린 Claude Code 세션은 다시 시작해야 정확히
보입니다" 안내) ③ 비공식·비영리 고지와 크레딧(`credits.json`). 완료 시: 기준선 기록(F3 — 트랜스크립트 커서 +
`event_cursor`를 이벤트 파일 끝으로, 2회차 K3) → 그 전 이벤트를 "상태만" 모드로 재생해 열린 세션 식별 → 세이브 생성 →
연대기 `join`(미쿠) → 열린 세션 배정(`cut_at_ms = 지금`) → 띠 표시.
Engine 쪽 진입점은 `Engine.CompleteOnboarding(long now)`이다 — `first_run_ms`·`onboarded` 설정, 명단 첫 캐릭터(미쿠) 추가, 기본 가구 배치, 연대기 `join`, 배정
가능 명단 갱신을 하고 이미 온보딩된 세이브에서는 아무것도 하지 않는다. 기준선 커서는 App·Ingest 쪽이 만든다(6회차 #9·#24). 온보딩 완료 때 App은 `SeenIds`를
`firstRunMs = now`로 다시 만든다(6회차 #36).

**크레딧 데이터**: `credits.json` = `{"schema_version":1, "notice":{"ko":…, "en":…}, "groups":[{"id":"crypton",
"characters":["miku","rin","len","luka","kaito","meiko"], "text":…}, {"id":"neru",…}, {"id":"teto",…}, {"id":"una",…},
{"id":"adachi_rei",…}], "footer":…}`. 문구는 `credits_draft.md`를 그대로 옮긴다(일본어 원문 포함, 번역·축약 금지).
로더는 풀의 모든 캐릭터가 어떤 그룹에 속하는지 검증한다.

**7회차 — 동기 훅 예외·L2 토글·1회성 안내**(SPEC 9회차 F16, GAME_DESIGN §2b·§7b):
- **동기 훅 설치 형태**(7회차 SPEC F16) [M24 조건부]: 관찰용 8그룹은 그대로 두고, L2가 켜져 있을 때만 **결정 그룹**을 더한다 — ① `PermissionRequest`(matcher 없음)
  ② [L2b 경로가 M24로 확인될 때만] `PreToolUse`(matcher `AskUserQuestion`). 훅 객체는 `{"type":"command","command":<결정 모드 명령>,"timeout":<sync_timeout_sec>}`이고
  `"async"` 키를 **쓰지 않는다**(동기). 명령 = `"<hook exe>" --av-hook agentview-v1 --decide <permission|ask> --wait-sec <N> --summary-len <R22 길이>`(표지는 관찰 그룹과 같아
  제거·재설치 절차가 그대로 적용된다). 한 이벤트에 관찰 훅(비동기 — 이벤트 줄 기록)과 결정 훅(동기 — 파이프 왕복·결정 출력)이 **둘 다** 걸린다 — 관찰 경로를 바꾸지 않아
  M24 실패·L2 끄기 때 되돌릴 것이 결정 그룹 하나뿐이다. ~~같은 이벤트에서 Claude Code가 두 훅을 어떤 순서·병렬로 돌리는지는 M24 관찰 항목이다.~~ 같은 이벤트의 여러 훅은 **병렬** 실행된다(확인됨 — S15 §1 "여러 훅은 병렬"). 관찰 줄과 결정 훅의 상대 시각만 M24 관찰로 남는다(7회차-5 검토 정보).
- **N과 timeout**(7회차 #12d): `N = timing.response_window_sec` [기본값 30](SPEC F20·GAME_DESIGN §2b), `sync_timeout_sec`은 데이터 키로 두되 기본값은 M24에서 정한다(후보 #12d의
  "훅 timeout 기본 60초"는 Claude Code 기본값에 대한 PM 기억 — 미검증). 데이터 로더 교차 검증(R13)에 **`N < sync_timeout_sec`**를 더하고, 파이프 연결·왕복 여유는 M24 실측값으로
  `N + 여유 ≤ sync_timeout_sec`로 강화한다. 결정 훅은 `--wait-sec` 인자로 N을 받으므로 데이터의 N이 바뀌면 설치된 명령 문자열이 달라지고, 훅 상태 검사(아래)가 재설치 안내를 띄운다.
- **훅 상태 검사 확장**(7회차 SPEC F16): `CheckStatus` ③ "8그룹 존재"는 그대로, L2가 켜져 있으면 결정 그룹 존재와 명령 문자열 일치(`--wait-sec`·`--summary-len` 포함)도 본다.
  결정 그룹이 없거나 다르면 `Partial`(게이트를 닫는다 — 동기 훅이 틀린 채 남으면 프롬프트 지연이 생기므로). L2가 꺼져 있는데 결정 그룹이 남아 있어도 `Partial`.
- **L2 토글**(7회차 SPEC F16): 설정 화면 체크박스 `settings.l2_enabled`. 켜기·끄기는 둘 다 settings.json 쓰기이므로 6회차 병합 절차(동의 버튼·백업·mtime 재확인·원자적 쓰기)를
  그대로 밟는다 — 끄면 결정 그룹을 지워 관찰 전용(`async: true`·exit 0·JSON 없음)만 남는다. 앱이 꺼져 있을 때 결정 훅은 파이프 연결에 실패하고 **즉시 결정 없이 exit 0**
  (stdout 없음)이므로 터미널 프롬프트가 정상으로 뜬다(5.1). 기본값(켜짐/꺼짐)은 SPEC §4 미확정 2 — 6.4 P5(M24 뒤).
- **온보딩 3줄·1회성 안내의 데이터 위치**(7회차 SPEC F16, 7회차 R8·R10): 설명 3줄과 툴팁("끌어서 옮길 수 있어요"·"숙소 창에서 쓸 수 있어요")·"꾸미기" 강조·첫 충원 자막은
  룰 팩(F24)의 심볼로 둔다 — 이 문서는 **심볼 id만** 정하고 문장은 쓰지 않는다: 팩 `guide`, 심볼 `onboarding.line1`·`onboarding.line2`·`onboarding.line3`·`hint.drag_band`·
  `hint.first_currency`·`hint.decorate`·`hint.first_recruit`, 후보 id는 `any_onboarding_line1_a` 꼴(`<char|any>_<context>_<variant>` — SPEC F24). 팩 파일 형식·현행
  `strings.ko.json`의 `onboarding.line1~3` 키 이전은 2단계 F24에서 확정. 1회성 표시 여부는 세이브 `settings.hints_shown`(F14 v2)에 hint id로 기록한다. 첫 1분 툴팁의 기산점은
  온보딩 완료 뒤 띠가 처음 보인 시각이다.
  (5단계: ① **hint id = 접두사 없는 snake_case** — 심볼 `hint.drag_band` → 기록 id `drag_band`, 같은 식으로 `first_currency`·`decorate`·`first_recruit`, 그리고 `onboarding_idle_card`·`pre_install_session`. 룰 팩 심볼 id는 그대로 `hint.*`(이름공간이 다름). v2 미구현이라 저장된 `hint.` id가 없어 이행 불필요(7회차-5 검토 b10) ② **① 묶음에서의 처리**: 위 끌기 안내·첫 재화 툴팁·꾸미기 강조·첫 충원 자막과 온보딩 3줄의 룰 팩 전환은 **① 범위 밖**(③ 룰 팩 엔진과 함께)이다. ①은 이 안내들을 띄우지 않고(임시 `strings` 폴백을 만들지 않는다 — SPEC F24 15회차가 "끌기 안내 등 기존 온보딩 안내의 원천은 룰 팩 그대로"라 한 키를 ①에서 따로 만들면 ③에서 지울 키가 생긴다), 온보딩 3줄은 현행 `strings.ko.json` `onboarding.line1~3` 그대로 둔다. ① tester 기준선: 끌기 안내 툴팁 없음이 정상(7회차-5 검토 T7·b11))

**7회차 3단계 — 정보 탭·온보딩 예외·L2 기본값·설치 그룹**(SPEC 12회차 F16)(7회차-3 SPEC F16):
- **정보 탭**(`info_tab` — 현행 `SettingsWindow.xaml:31` `AboutTab`을 이 이름으로 부른다): 위에서 아래로 크레딧·비공식 고지(현행 `CreditsPanel`) / 데이터 덮어쓰기 안내(현행) / **문제 목록**(`issue_list` — 현행 `DataIssuesPanel`의 문자열 줄을 F13 "앱 이상 통지"의
  행(종류·발생 시각·요약·조치 버튼·해결됨)으로 교체) / **"로그 폴더 열기"** 버튼 / 훅 제거 안내(현행). 탭 이름 문구와 항목 문구는 `strings`(F24). 앱 경고 아이콘·트레이 "문제 N건 보기"는 이 탭을 열고 문제 목록으로 스크롤한다.
- **설정 창 일반 탭 개정**(7회차-3 R13-48·49): `OverlayBox`(`SettingsWindow.xaml:14`)를 지우고 **띠 표시 범위**(`bar_scope` 2값 라디오) · **라벨 내용**(`label_source` 2값) · **세션 툴팁**(체크) 셋을 둔다. 배율 콤보(`ScaleBox`, 정수 띠 배율)는 1단계에서 이미 폐기 대상(P12 —
  띠 배율 설정 없음, 숙소 창 배율은 숙소 창 HUD)이다. 잠시 치우기·휴직은 설정 창에 두지 않는다(R13-49 "설정 화면 항목은 층 1 하나뿐").
- **설정 창 훅 항목**(5단계 — SPEC F16 14회차 "앱 설정 창의 훅 항목(훅 상태·확인 방법 안내 문구)", 부록 15회차 위임 "앱 설정 창 훅 항목의 내용")(7회차-5 검토 T8): 새 탭을 만들지 않고 현행 **훅 탭**(`SettingsWindow.xaml:20` `HooksTab`)을 이 항목으로 쓴다. 위에서 아래로 ① **설치 점검 상태 줄**(현행 `HookStatusText` — `HookStatus`별 문구 `ui.hook_status.*` 현행 키 8개, `strings.ko.json:174~181`) ② **훅 응답 상태 줄**(신규 `HookSilenceText` — `AppIssueBook`의 미해결 `HookSilent` 악수·대조 건이 없으면 `ui.settings.hook_silent_none`, 있으면 `ui.settings.hook_silent_open`(`{n}` = 건수). 세션 정보 없음 — R12) ③ **확인 방법 안내**(신규 `HookGuideText` — `ui.settings.hook_check_guide`: Claude Code에서 훅 목록을 확인하는 방법(`/hooks`)·프로젝트 설정의 훅 전체 끄기 가능성(M28 ⑥)을 알리는 플레이스홀더 문장, 경로·설정 내용은 읽지 않음) ④ 현행 제거·재설치 버튼·결과 줄·제거 안내 ⑤ [L2 묶음] `settings.l2_enabled` 체크박스(결정 모드 묶음에서 추가 — ①에는 없음). 문구는 모두 `strings`(F24). 도착 경로 = `App.OpenSettings(SettingsTab.Hooks)`(F13 앱 이상 통지 5단계) — 조치 `IssueAction.OpenSettings`의 도착지가 이 탭이다. 탭이 열려 있는 동안 ②는 `AppIssueBook.Version`이 바뀔 때 다시 쓴다.
- **온보딩 예외 카드**: F13 "카드 구성원" ④(`hints_shown`의 `onboarding_idle_card`). 온보딩 설명 3줄의 표시 위치는 현행 온보딩 창 그대로다.
- **L2 기본값**(6.4 P5 — 보류, 1차 가정): `settings.l2_enabled` 기본 **꺼짐**. 온보딩 동의 버튼은 관찰 10그룹만 설치한다(결정 그룹은 설정 창에서 켤 때만 — 별도 동의 단계). M24 지연 실측이 끝나 PM이 정하면 기본값 한 줄만 바뀐다.
- **설치 그룹 10개**: 위 표(SessionStart·StopFailure 추가). 6회차 `HookStatus` ③은 "10그룹이 모두 표지와 함께 존재"로 읽는다 — 기존 8그룹 설치본은 `Partial`이 되어 재설치 안내가 뜬다(동의 후 재설치 — 자동 수정 없음, N19 원칙). 이 전환은 1회성이며 업데이트 직후 안내 화면이 한 번 뜨는 것을 수용한다.
- TA16-12(7회차-3 SPEC F16): 8그룹 설치본(픽스처)에서 `CheckStatus` = `Partial`, 재설치 뒤 10그룹·`Ok`. `Install`을 두 번 해도 10그룹 하나씩(TA16-2 확장). `SessionStart`·`StopFailure` 항목도 `"async": true`.
- TA16-13(7회차-3 SPEC F16): 정보 탭에 문제 목록·"로그 폴더 열기"가 있고, 설정 창 일반 탭에 오버레이 체크박스가 없으며 `bar_scope`·`label_source`·툴팁 항목이 있다. 잠시 치우기·휴직 항목은 설정 창에 없다.

TA(2회차 N1)
- TA16-1(병합 라운드트립): 임의의 기존 훅·키(합성 픽스처 10종: hooks 없음, 같은 이벤트에 타 훅 있음, CRLF, 들여쓰기 4칸, BOM
  등)에 대해 `Install` → `Uninstall` 결과가 원본과 의미상 같고(두 파일을 `JsonNode.Parse`한 트리의 재귀 비교 — 테스트 유틸
  `JsonTreeAssert`, 4회차: 스택 전환) 개행·들여쓰기 폭·BOM 유무도 같다. 바이트 동일은 요구하지 않는다 — 트리·값은 보존, 줄 배치 서식은 정규화(6회차 #46).
- TA16-2: `HookInstaller.Install`을 두 번 실행해도 앱 항목은 8그룹 하나씩만 있다(중복 0)(5회차 #3).
- TA16-3: 주석이 든(JSON이 아닌) settings.json에서 `HookInstaller.Install`은 `InstallResult.Ok == false`이고 파일 바이트 무변경, 백업도 만들지 않는다(5회차 #3).
- TA16-4: 동의 버튼 전에는 settings.json의 mtime이 바뀌지 않는다. 설치 성공 후 `settings.json.agentview.bak`이 1개 있다.
- TA16-5: `install_state.hook_cmd_path`가 현재 경로와 다르면 `HookInstaller.CheckStatus`가 `HookStatus.Ok`를 돌려주지 않는다(5회차 #3).
- TA16-6(4회차 #3 신규): 한글·이모지 문자열 값, `1.0`·`1e3`·큰 정수(2^63 초과) 숫자, `<`·`+`·`&`가 든 문자열을 가진 settings.json
  픽스처에서 `Install` 뒤 앱 항목이 아닌 부분의 텍스트가 원본과 같다(비ASCII가 `\uXXXX`로 바뀌지 않고 숫자 표기가 바뀌지 않음 —
  `JsonTextFormatter` 검증).
- TA16-7(5회차 #12 신규): 같은 객체 안에 중복 키가 있는 settings.json 픽스처에서 `HookInstaller.Install`은 예외를 밖으로 내지 않고
  `InstallResult.Ok == false`를 돌려주며, settings.json 바이트 무변경·백업 미생성이다.
- TA16-8(7회차 SPEC F16) [M24 조건부]: L2 켬으로 `Install` → 관찰 8그룹(비동기) + 결정 그룹(`async` 키 없음, `timeout` = `sync_timeout_sec`, 명령에 `--decide`·`--wait-sec N`)이
  있다. L2 끔으로 다시 `Install` → 결정 그룹만 사라지고 관찰 8그룹은 바이트 수준으로 같다. `Uninstall`은 둘 다 지운다(표지 기준). TA16-1 라운드트립은 L2 켬 상태에서도 성립한다.
- TA16-9(7회차 SPEC F16): 사용자 `timing.json`이 `response_window_sec ≥ sync_timeout_sec`이면 교차 검증 실패로 그 파일이 버려진다(R13).
- TA16-10(7회차 SPEC F16): 결정 훅 exe를 앱(파이프 서버) 없이 합성 stdin으로 실행하면 stdout 0바이트·exit 0이고, 걸린 시간이 파이프 연결 시도 상한을 넘지 않는다(상한 값은 M24).
- TA16-11(7회차 SPEC F16): `hints_shown`에 있는 hint id의 안내는 다시 표시되지 않는다. 온보딩 3줄·안내 문구는 `strings`가 아니라 룰 팩 심볼 id로 조회된다(2단계 F24와 함께 검사). (5단계: 기록 id는 접두사 없는 snake_case(`drag_band` 등)이고, 설치 전 세션 안내만 `strings`로 조회된다(TA16-17). 룰 팩 쪽 검사는 ③ 묶음(7회차-5 검토 b10·T7))
- TA16-18(7회차-5 R13-62): `CheckStatus` 경계 — 합성 settings.json에 표지 항목 0개 + `install_state.json` 있음 → `NotInstalled`, `IsBroken = false`, `hook_silent` 0건, 게이트 닫힘(설치 안내 화면). 표지 항목 1개만(그룹 일부 누락) → `Partial`, `IsBroken = true`, 설치 점검 건 1건. 표지 10그룹 + `disableAllHooks: true` → `Disabled`·깨짐, 표지 0개 + `disableAllHooks: true` → `NotInstalled`. 표지 10그룹 + `install_state.json` 없음 → `Partial`·깨짐. 깨짐 건은 다음 재점검 `Ok`에서만 해결(같은 동안 이벤트 파일에 줄을 써도 해결되지 않음 — b1).
- TA16-19(7회차-5 검토 T8): 미해결 `hook_silent_handshake` 건의 조치 "설정 열기" → 설정 창이 **훅 탭**으로 열리고 탭에 설치 점검 상태 줄·훅 응답 상태 줄(미해결 악수·대조 건 수)·확인 방법 안내(`strings` `ui.settings.hook_check_guide`)·제거·재설치 버튼이 있다. 건이 해결되면 응답 상태 줄이 "이상 없음" 문구 키로 바뀐다. 앱 경고 아이콘은 같은 창을 **정보 탭**으로 연다.

