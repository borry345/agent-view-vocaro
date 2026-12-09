### F1. 세션·에이전트 감지와 상태 판별

**원천과 역할 분담**:
- 1차 원천: 훅 이벤트 파일(`%LOCALAPPDATA%\agentview\events\events-YYYY-MM-DD.jsonl`, 형식은 R10).
- 보조 원천: 트랜스크립트. 쓰는 것은 (a) 토큰(F3) (b) AskUserQuestion의 결과 없는 tool_use → "?" (c) 새 활동
  (마지막 턴 종료 뒤의 새 assistant/user 레코드) (d) 턴 종료 보조 신호(`system.subtype=="turn_duration"`,
  `stop_reason=="end_turn"`, `interruptedMessageId` **키 존재**) (e) 거부 보조 신호(`toolDenialKind` **키 존재**)
  (f) 헤드리스 판별(`entrypoint` 열거값). (d)(e)는 SPEC F15 6회차에 따라 키가 있는지만 보고 값은 해석·저장하지
  않는다(2회차 K7).
- 훅 이벤트와 트랜스크립트 신호가 충돌하면 훅이 이긴다. 트랜스크립트 신호로만 상태를 바꾸는 경우는 R1의 표에
  "보조"로 표시된 칸뿐이다.

**내부 상태 식별자**(표시 명칭은 데이터 `strings`의 `state.<id>`): `working`, `asking`, `permission`,
`humming`, `bored`, `off_duty`. n호기는 `working`/`permission`/`off_duty`만 갖는다("!"는 n호기에도
붙는다는 SPEC F1 매핑을 따라 `permission`을 허용. 소멸은 `off_duty`).

**상태 머신**: 공유 규칙 R1(전이 표)이 단일 원천이고 `AgentView.Core.Sessions.SessionTracker`가 유일한 구현이다(4회차: 스택 전환).

**PermissionRequest↔PostToolUse 짝짓기**(위임 답): `tool_use_id`가 없으므로 호기 단위 키
`(session_id, agent_id 또는 "main")`마다 `tool_name → 대기 개수` 다중집합을 둔다. `PermissionRequest`는 해당
도구의 개수를 +1, 같은 키·같은 `tool_name`의 `PostToolUse`/`PostToolUseFailure`는 −1(0 미만 금지). 다중집합이
비어 있지 않으면 그 호기는 `permission`. 같은 도구의 병렬 호출은 어느 요청이 해제되는지 구분할 필요가 없다 —
개수가 0이 될 때까지 "!"가 유지되므로 화면 결과는 같다. 정리 규칙: 메인 `Stop` → 메인 다중집합 비움,
`SubagentStop` → 그 n호기 제거, `SessionEnd` → 세션 전체 제거, 트랜스크립트에서 `toolDenialKind` 키가 있는
레코드 → 해당 호기의 다중집합 비움(보조, SPEC F15 6회차 허용), 마지막 이벤트로부터 T 경과 → 퇴근(SPEC F1).

**이벤트 순서**: 훅은 `async`로 따로 실행되어 파일에 쓰는 순서가 발화 순서와 다를 수 있다(M6). 한 번의 폴링에서
읽은 이벤트 묶음을 `ts`(훅 작성기가 찍은 벽시계 ms)로 안정 정렬한 뒤 적용한다. 이미 적용한 이벤트보다 ts가 이른
이벤트가 다음 폴링에 오면 그대로 적용하되 세션의 "마지막 이벤트 시각"은 `max`로만 갱신한다.
**열린 질문**(6회차 #17): `SessionEnd`로 퇴근한 뒤 그보다 **이른 ts**의 늦은 이벤트가 오면 R1 표 문언대로(off_duty + 활동 → working) 세션이 다시
열린다. 표 문언은 그대로 두며, 이벤트 파일은 ts 순으로 쓰이는 경우가 대부분이라 실사용 빈도는 낮다고 본다(6회차 #17).

**Stop 뒤 활동 판정 유예**(2회차 K9): `humming`/`bored` → `working` 전이의 "활동"은 읽은 순서가 아니라 **ts 비교**로
판정한다. 활동 이벤트·신호의 `ts > hum_base + G`일 때만 인정하고, `G = timing.post_stop_grace_sec = 3`[기본값]. Stop보다
늦게 기록된 같은 턴의 PostToolUse(async 역전)나 Stop 직후 쓰인 트랜스크립트 레코드가 콧노래 중을 깨지 않게 하기 위함이다.
`ts ≤ hum_base + G`인 활동은 마지막 이벤트 시각만 갱신한다. G 값은 M6의 ts 역전 폭 실측으로 조정한다.

**같은 틱의 처리 순서**(2회차 K1): 작업자가 넘긴 한 묶음을 `Engine.Ingest`가 다음 순서로 처리한다 —
① 훅 이벤트(ts 정렬) → `SessionTracker`(열림·상태) ② 열림에 따른 `Assigner` 배정·`FillVacancies` ③ 트랜스크립트 신호(5회차 #3).
③ 직전(이벤트 뒤·신호 전)에 `Engine.Ingest`는 묶음의 `CwdSeen`·`Headless` 중 하나라도 비어 있지 않으면 `SessionTracker.ObserveScan(scan.CwdSeen, scan.Headless)`를
부르고, 배정된 sid는 `GameState.FillLinkCwd`로 링크의 빈 `cwd_key`를 채운다(6회차 #32·#35).
**트랜스크립트 `activity`로 새로 열린 세션도 ④ 델타 처리 전에 ②와 같은 규칙으로 배정한다**(3회차 #6). 하위 에이전트 파일만
먼저 보이고 부모 메인 파일·훅 이벤트가 아직 없으면, 그 하위 파일의 `activity`를 부모 sid의 활동으로 보아 부모 세션을 열고
배정한다 ④ 토큰 델타 → R5 판정 → `Economy`·턴 버킷. **아직 "열림"이 되지 않은 세션의 델타는 버리지 않고 세션별 보류 큐에
넣었다가** 그 세션이 열려 배정되는 순간 R5로 판정해 적용한다. 하위 에이전트 파일이 메인 파일보다 먼저 읽혀 부모 세션이 아직
없는 경우도 같은 보류 큐(부모 sid 기준)를 쓰며, 위 규칙으로 부모가 같은 묶음 안에서 열리므로 보통 보류 큐에 오래 남지 않는다.
보류 큐는 세션당 T 동안만 유지하고 그 뒤에도 열리지 않으면 버린다.

**세션 발견**: (1) 이벤트 파일에 처음 보는 `session_id`가 오면 즉시 `projects\*\<sid>.jsonl`을 찾아 감시 목록에
넣는다. (2) **3초마다 `projects\*` 하위 디렉터리(슬러그 폴더)와, 활성(열린) 세션의 `<sid>\subagents` 폴더만**(3회차 #13 —
퇴근한 세션·오래된 세션의 subagents 폴더는 stat하지 않고 30초 전체 탐색에 맡김) **mtime을 stat**하고, mtime이
바뀐 디렉터리만 `Directory.EnumerateFiles(dir, "*.jsonl")`로 나열해 새 `.jsonl`을 찾는다[기본값](2회차 K2, 4회차: 스택 전환 —
디렉터리 mtime은 `Directory.GetLastWriteTimeUtc`, 테스트용으로 `IFileProbe` 인터페이스 뒤에 둔다). NTFS에서 디렉터리 mtime은 항목이 생기거나
지워질 때 바뀌므로 새 세션 파일 생성을 3초 안에 잡는다(M13). (3) 30초마다 `projects` 트리 전체를 훑는 탐색은 보조
안전망으로 유지한다[기본값]. (4) `SubagentStart`가 오면 `<sid>\subagents\agent-<aid>.jsonl`을 감시 목록에 넣는다.
~~훅 이벤트 없이 트랜스크립트만 갱신된 세션(훅 설치 전에 시작된 세션, C7)도 감지해 `working`으로 표시한다(SPEC F1 첫
수용 기준).~~ (5단계 — SPEC F1 15회차 "감지·카드 표시는 훅 이벤트가 있는 세션만": 감시 목록 등재와 토큰·신호 읽기는 그대로 하되, **세션을 여는(`Opened`) 것은 그 sid의 훅 이벤트를 한 건이라도 본 뒤**다 — `SessionStart`(`meta_only`, 상태 무변경)도 "본 것"에 든다. 그래서 보통 세션(SessionStart가 첫 트랜스크립트 줄보다 먼저 옴)은 종전처럼 첫 활동에 열리고, 훅 설치 전 세션·세션 악수 실패 세션은 열리지 않아 카드·배정이 없다(설치 전 세션 안내·`hook_silent` 건으로만 — F16). 열리지 않은 sid의 델타는 기존 보류 큐에 T 동안 있다가 버려진다 — 그 세션의 토큰은 재화가 되지 않는다(6.4 P32 확정 — 사용자, R13-63: 재화·경험치·연대기·단골 어디에도 반영하지 않음). **경계 = "카드가 생긴 시각" = 그 sid의 첫 훅 이벤트 ts**(재생 포함, `selftest` 제외): 이보다 이른 ts의 델타는 라이브·보류 큐·따라잡기 어느 경로로도 지급하지 않는다 — 보류 큐에 있던 델타도 열릴 때 이 기준으로 걸러 소급하지 않는다(5a R5 5단계). 보통 세션은 SessionStart가 첫 assistant 메시지보다 먼저라 잃는 것이 없다. 이미 훅 이벤트가 있던(카드가 있던) 세션의 게이트 구간 따라잡기는 SPEC F3 기존 기준 그대로다 — 그 구간의 델타는 첫 훅 이벤트 ts보다 늦으므로 이 경계에 걸리지 않는다(7회차-5 R13-63) 하위 파일 경유로 부모를 여는 규칙(위 "같은 틱의 처리 순서")도 부모 sid가 이 조건을 만족할 때만(7회차-5 SPEC F1))

**cwd 고정**(2회차 N22): 세션의 cwd는 **처음 관측한 값**(훅 이벤트의 `cwd` 또는 트랜스크립트 첫 레코드의 `cwd` 중
먼저 온 것)으로 고정하고, 이후 다른 값이 와도 바꾸지 않는다(세션 중 `cd`로 오버레이·단골 키가 흔들리지 않게).

**훅 상태 게이트**: `HookStatus`(R11)가 `OK`가 아니면 `App`이 띠·시뮬레이션 틱·토큰 집계(이미 읽은 묶음의 적용은 제외 — F17 일시정지 규칙, 5회차 #16)를 멈추고
설치 안내 창만 보인다. 검사는 시작 시 1회 + 30초마다[기본값]. 판정 세부는 F16.
**안내 화면 구간 = 꺼짐 구간**(2회차 L1, SPEC F1·F3·F18 6회차): 게이트가 닫힌 시각 `gate_closed_at`을 세이브에 기록하고,
게이트가 닫힌 동안에는 이벤트·트랜스크립트 커서를 전진시키지 않는다. 다시 `OK`가 되면 `CatchupRunner.Run`(5회차 #3)을 앱 시작 때와
**같은 규칙**(F18 1~5단계)으로 한 번 실행한다 — 그 구간의 토큰은 널 캐릭터가 맡은 세션을 제외하고(저장된 널 목록에 없는
세션, SPEC 7회차 190·646행 괄호 "널 캐릭터가 맡은 세션 제외"와 일치 — 3회차 #5) 재화로,
경험치·단골 갱신 없음, 세션 상태는 마지막 이벤트 시각과 현재 벽시계로 재판정, 그 구간에 시작·종료된 세션이 있으면
`absence_summary` 1건. 시뮬레이션 시계도 그 구간 동안 멈춘다. 게이트가 닫히기 전에 배정돼 있던 세션은 재개 때 `origin="resumed"`
(F2 (마))로 같은 캐릭터를 유지하고 `cut_at = 재개 시각`이 된다(3회차 #1).

**헤드리스 `-p`**(위임 답): `Stop`·`Notification`이 오지 않을 수 있다(M3). 대비책은 이미 설계에 들어 있다 —
`Stop`이 없으면 트랜스크립트 턴 종료 신호 + idle_prompt 조합(R1 보조 칸)이나 정체 판정(C1)이 콧노래 중/퇴근을
대신한다. 실측 결과 `-p`에서 `Stop`이 발화하지 않는 것으로 확인되면, `-p` 세션(`entrypoint` 열거값으로 구분 — SPEC
F15 6회차가 "헤드리스 여부 판별용 열거값"으로 허용, 값은 세이브·로그에 쓰지 않음, M3)에
한해 트랜스크립트 턴 종료 단독으로 콧노래 중에 들어가도록 데이터 플래그 `hook_mapping.headless_turn_end_fallback`을
켠다[기본값 false].
구현 위치(6회차 #6·#12·#35): 헤드리스 여부는 수집 쪽이 `Headless = entrypoint != "cli"`(서수 비교)로 판정해 `ScanBatch.Headless`에 담는다 — 이 식은
M3로 실제 `entrypoint` 값이 확정되기 전까지의 **추측**이다. `SessionTracker.ObserveScan(cwdSeen, headless)`가 이 값을 런타임 세션 속성(`SessionView.Headless`)으로
받고, 폴백 플래그는 `HookMappingConfig.HeadlessTurnEndFallback`(생성자 `SessionTracker(HookMappingConfig, TimingConfig)`로 전달)에서 읽는다.
**Notification 종류**(6회차 #42): `idle_prompt`가 아닌 `Notification`(kind가 다르거나 없음)은 R1의 보조 칸에 쓰지 않고 **기본 활동**으로
취급한다(SPEC 침묵 — PM 결정 ㊴).

**퇴근 임계 T 기본값**(위임 답): **3시간**[기본값] (`timing.off_duty_threshold_min = 180`). 콧노래 1시간보다 길어야
한다는 제약은 데이터 로더의 교차 검증으로 강제한다(R13). 이벤트 파일 보존 기간(7일[기본값])은 T보다 길어야 한다
(재시작 시 재구성).

**7회차 추가 — `host_pid`, 턴 완료 사건, 상태 동일성**(SPEC 9회차 F1 (a)(b)(d)):
- **이벤트 스키마 v2**(7회차 SPEC F1, 7회차 #11): R10 레코드에 키 `host_pid`(정수 또는 JSON `null` = "없음")를 더하고 `v`를 2로 올린다. 키는 항상 쓴다(null도 —
  SPEC F1 "있거나 '없음'이 명시"). 파서(`EventRecordParser`)는 `v ∈ {1, 2}`를 수락하고 v1 줄은 `HostPid = null`로 읽는다 — 보존 기간(7일) 안의 v1 파일과
  섞여도 재생이 끊기지 않게 하기 위함이다. `HookRecordContractTests`의 키 집합 검사는 v2 키 ~~10개~~ **14개**(3단계 키 개정 — 아래)로 바꾼다(7회차-5 검토 정보).
- **`host_pid` 수집**(7회차 #11, 7회차 R4): 훅 exe가 `Hook.HostPidProbe.Find()`(5.1, 5a R27)로 자기 부모 사슬을 Toolhelp(`CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS)`
  + `Process32FirstW/NextW`의 `th32ParentProcessID`)로 거슬러 올라가며 **보이는 소유자 없는 최상위 창을 가진 가장 가까운 조상**의 PID를 고른다. 창 소유 판정은
  `EnumWindows` 1회 + `GetWindowThreadProcessId`(보이고 `GW_OWNER`가 없는 창만)로 PID 집합을 만든 뒤 사슬과 교차한다. 세션 셸(`GetShellWindow()`의 소유 PID,
  보통 탐색기)은 제외한다 — 이름 목록 없이 셸을 거르기 위함이다. 사슬에서 찾지 못하면 2안으로 `AttachConsole(ATTACH_PARENT_PROCESS)` → `GetConsoleWindow()` →
  `GetWindowThreadProcessId`의 PID(훅 exe는 WinExe라 자기 콘솔이 없다 — M17)를 쓴다. 둘 다 실패하거나 어떤 예외가 나도 `null`이다(훅은 절대 실패하지 않는다,
  5c 오류 규칙). 사슬 깊이 상한은 상수로 두되 값은 M25 실측 뒤 정한다. **이 선택 규칙이 Windows Terminal·VS Code 통합 터미널·conhost에서 실제로 어느 PID에
  닿는지는 지식으로 확인할 수 없어 M25다**(미확정 — 6.2).
- **런타임 보관**(7회차 SPEC F15): `SessionTracker`는 세션별로 **가장 최근의 non-null `host_pid`**를 보관해 `SessionView.HostPid`로 내보낸다(같은 sid가 다른 터미널에서
  `--resume`되면 최신 값이 이긴다). 세이브·연대기·로그에 쓰지 않는다 — 재시작 뒤에는 이벤트 파일 재생(TA1-8)이 다시 채운다. n호기(하위 에이전트) 이벤트의 값도 세션
  값으로 합친다(같은 터미널이므로).
- **턴 완료 사건**(7회차 SPEC F1, 7회차 R9): 기존 `ChangeKind.TurnEnd`는 의미를 바꾸지 않는다 — Engine이 턴 버킷 정산(F12)에 쓰고, 모든 Stop에서 발행된다
  (2.6 표). 새 `ChangeKind.TurnCompleted`를 신설해 `SessionTracker.EnterHumming`이 **직전 메인 상태가 `Working`이고 새 상태가 `Humming`일 때만** 1회 발행한다
  (permission·asking·humming에서 온 Stop, 퇴근 직전 정산, 따라잡기·상태만 재생에서는 발행하지 않음 — `ApplyMode.Live`만). 상태를 바꾸지 않는 사건이며 새 상태가
  아니다(SPEC F1 "상태 6종 고정"). Engine은 `TurnCompleted`를 `BandModel.Effects`(5.2)에 `complete` 연출 항목으로 넣고, 그 항목은 해당 호기의 상태 진입 시각이
  바뀌면(다른 상태로 전이) 즉시 무효가 된다. 메인이 humming이지만 working n호기가 있어 표시 상태(`DisplayState`)가 `Working`이면 연출을 보이지 않는다 — 표시 상태가
  humming일 때만 보인다(상태 동일성 우선 — 확정(7회차 PM P6)).
- **상태 동일성 원칙의 코드 위치**(7회차 R3, 7회차 SPEC F1): 호기의 상태는 `SessionTracker`가 유일하게 정하고(R1), 표시층은 `Engine.Snapshot()`의 `SessionView`·
  `UnitStateView`만 읽는다. 연출(완수·가구 상호작용·추상 대화·특수 이벤트)은 `BandModel.Effects`처럼 **상태와 분리된 목록**에만 있고 `UnitState`를 쓰는 코드는
  `SessionTracker` 밖에 없다(텍스트 정적 검사로는 완전히 막을 수 없어 리뷰 항목으로 두고, 동작은 TA1-21이 검사한다). 연출 항목은 "기준 상태 진입 시각"을 함께 가져, 표시 시점의 진입 시각과 다르면 버린다.
- **"?" 이중 출처**(7회차 #12c, 7회차 SPEC F1 (c)) [M24 조건부]: L2b가 켜지면 AskUserQuestion에 대한 동기 `PreToolUse` 훅이 이벤트 파일에 `ev = "PreToolUse"`,
  `tool = "AskUserQuestion"` 줄을 남긴다(5.1 결정 모드). `hook_mapping.json`에 이 이벤트의 동작 `ask_open_hook`을 더하고, `SessionTracker`는 그 호기의 열린 질문
  집합에 출처 표지 `"hook"`인 항목을 넣는다(상태 → asking, permission이면 유지 — R1 `ask_open` 행과 같은 규칙). 같은 호기에 트랜스크립트 `AskOpen`(Ref = tool_use id)이
  오면 **`"hook"` 항목을 그 Ref로 바꿔 끼우고**, 반대로 Ref 항목이 이미 열려 있으면 훅 항목은 더하지 않는다(어느 쪽이든 새 항목을 더하지 않으므로 `FirstWait`·상태 전이가 다시 생기지 않는다 — "하나의 상태 전이"). 해제는 트랜스크립트
  `AskClose`(Ref) 또는 같은 호기의 `PostToolUse`/`PostToolUseFailure(AskUserQuestion)`가 `"hook"` 항목과 그 Ref 항목을 함께 지운다. 훅이 먼저 오는 것이 보통이라
  우선은 훅이다(트랜스크립트는 확인·해제 원천). 이 순서 가정은 M24 실측 대상이다. (3단계: L2b 출력 경로 `updatedInput.answers`는 공식 문서로 확인됨 — 남은 것은 지연 실측과 이 순서 관찰)(7회차-3 훅 확인)

**7회차 3단계 — 플래그 4종과 훅 확인 반영**(SPEC 11·12회차 F1 (e)~(j), 부록 12회차 위임 4건 — 상태는 6종 그대로이고 아래는 모두 상태에 붙는 파생 값이다):
- **플래그의 C# 대응**(GLOSSARY §3 → 코드, 7회차-3 SPEC F1): `subagent_wait` → `SessionView.SubagentWait`(bool, 메인 카드 전용 — R45) / `error` → `SessionView.Error`·`UnitStateView.Error`(bool — R44) /
  `exit_cause` → `enum ExitCause { Normal, Unplugged }`, `SessionChange`(`Closed`)의 맨 뒤 선택 인자 `ExitCause? ExitCause`와 `ClosedSessionView`의 맨 뒤 선택 인자 `ExitCause ExitCause = Normal`(R42) /
  `complete_effect` → Engine의 `CardEffect(Kind: "complete")`가 살아 있는 동안(F13 — 1단계 `CellEffect`를 개명) / `calling` → `State is Asking or Permission` / `dwell_time` → `StateSinceTs`(R23) / `turn_completed` → `ChangeKind.TurnCompleted`. (5단계 읽기: 이 목록 가운데 **플래그는 4종**(`subagent_wait`·`error`·`exit_cause`·`complete_effect`)이고 `calling`·`dwell_time`은 상태에서 계산되는 **파생 값**, `turn_completed`는 **사건**이다 — GLOSSARY v0.5 §3. C# 대응은 같다(7회차-5 R13-62))
  추가 필드는 모두 기존 record의 **맨 뒤 선택 인자**다(6회차 호환 규칙). `UnitState`는 6값 그대로(2.6 대조 — GLOSSARY §3과 1:1).
- **이벤트 스키마 v2 키 개정**(7회차-3 SPEC F1, 7회차-3 훅 확인): v2는 아직 구현 전이므로 버전을 올리지 않고 v2 키 집합을 넓힌다 — R10 v1 9키 + `host_pid`(1단계) + **`agent_pid`**(int|null, R42) + **`agent_type`**(str|null — 훅 stdin 최상위
  `agent_type`, 서브에이전트 안 이벤트·SubagentStart/Stop에서만 값) + **`session_title`**(str|null — SessionStart만, 6.4 P23) + **`bg_subagents`**(int|null — Stop만, `background_tasks[]` 중 `type == "subagent"` 개수) = **14키**. 키는 항상 쓴다(null 포함).
  (4단계: 키 `agent_pid`는 **`ancestors`**(조상 사슬 — `[[pid, ct_ms], …]` 가까운 순, 수집 실패면 null, 5a R42)로 바뀐다. 훅은 `agent_pid`를 고르지 않고 앱이 두 이벤트의 사슬로 고르므로 이벤트 파일에 `agent_pid` 키는 없다. 키 수는 14 그대로 — 7회차-4 R13-50)
  파서는 v1 줄을 새 4키 = null로 읽는다. **`agent_type`의 null과 빈 문자열은 다르다**: null = v1 줄 또는 필드 없음(현행 동작 유지), `""` = 공식 문서가 말한 내부 에이전트(아래 필터 대상).
- **훅 exe가 읽지도 쓰지도 않는 필드**(SPEC F15 금지 목록, 7회차-3 SPEC F15): `last_assistant_message`·`agent_transcript_path`·`background_tasks[].description`·`background_tasks[].command`. 구현 규칙 = `JsonDocument`에서
  허용 키에만 `TryGetProperty`를 부르고, `background_tasks` 배열은 원소마다 `type` 속성 **하나만** 조회한다(`id`·`status`·`agent_type`·`description`·`command`·`server`·`tool`·`name` 미접근). 금지 필드의 문자열은
  어떤 변수·레코드에도 복사되지 않는다(`JsonDocument.Parse`가 버퍼 전체를 파싱하는 것은 피할 수 없으나, 그 문서는 `BuildRecord` 안에서 즉시 해제된다 — 현행 `Program.cs:70` `using`). `SessionEnd.reason`·`SessionStart.source`도 읽지 않는다.
- **n호기 생성 필터**(7회차-3 훅 확인): `agent_type == ""`인 `SubagentStart`·`SubagentStop`은 **무시**한다 — 호기 생성·제거·`LastSubTs`·`LastActivityTs` 갱신 모두 없음. 같은 원리로, 등록된 호기가 없는 aid의 도구 이벤트
  (`PermissionRequest` 제외)는 타이머를 갱신하지 않는다(현행 `HandleSubEvent`는 모든 aid로 `LastSubTs`를 늘린다 — 6.1 C22). `agent_type == null`(v1)은 현행대로 `unit_add`. 규칙은 `hook_mapping.json` 행이 아니라 `SessionTracker`의
  하위 이벤트 진입부 한 곳(R1 n호기 문단)에 둔다 — 이벤트명이 아니라 필드 값 조건이라 매핑표의 "이벤트 → 동작" 모양에 맞지 않기 때문이다.
- **`SessionStart`**(7회차-3 훅 확인): 새 동작 `meta_only` — 상태를 바꾸지 않고 "활동"으로도 세지 않는다(세션을 열지 않음, 콧노래 중을 깨지 않음, 타이머 무변경). 하는 일은 ① `session_title`이 non-null이면 sid별 런타임 표에 최신 값 저장(F15·5a R41)
  ② `agent_pid` 관측 1회(R42)뿐이다. `source == "compact"`처럼 세션 중간에 다시 와도 같다. 이유: 프롬프트 입력 전에 오는 사건이라 활동으로 보면 대기 중 세션이 "일하는 중"으로 보인다.
  (4단계: ②는 "조상 사슬 관측 1회(`AgentWatch.Observe`, R42)"로 읽는다. 하는 일 ③ = 세션 악수의 ack(5a R46 — `HookSilenceMonitor`가 그 sid의 SessionStart 도착을 기록). 훅은 여전히 `source`를 읽지 않는다 — 세션 악수는 `source` 값별 분기 없이 "새 트랜스크립트 파일" 기준으로 설계했다(F16 4단계)(7회차-4 R13-52))
- **`subagent_wait` 1차 원천**(SPEC 부록 12회차 위임 답, 7회차-3 훅 확인): **턴 마감 판정은 Stop의 `bg_subagents`가 1차, 플래그의 지속·해제는 SubagentStart/Stop 짝 추적**이다(5a R45). 메인 `Stop`에 `bg_subagents > 0`이면
  그 Stop을 **보류**(`DeferredStopTs = ts`)하고 상태는 `working` 그대로, `TurnEnd`·`TurnCompleted` 없음, `subagent_wait` 참. 보류 중 메인 활동(`ts > DeferredStopTs + G`)이 오면 보류를 버린다(턴 계속). 살아 있는 n호기가 0이 되면(마지막
  `SubagentStop`) 그 시각으로 보류된 Stop을 적용한다(`EnterHumming(hum_base = 그 시각)` → `TurnEnd` + `TurnCompleted`). ~~`bg_subagents`가 null(v1·필드 없음)이면 현행 규칙(Stop → humming, working n호기가 있으면 `DisplayState = Working`)이고
  이 경우의 `subagent_wait`은 짝 추적만으로 판정한다.~~ (5단계: **짝 추적상 살아 있는 n호기가 1개 이상이면 `bg_subagents`가 null·0이어도 같은 보류**를 한다 — SPEC F1 15회차 수용 기준 "배경 작업 수 정보가 없어도 … 턴 완료 사건 없음·일하는 중 그대로". 보류 조건 = `bg_subagents > 0` 또는 살아 있는 n호기 ≥ 1. 둘 다 아니면 종전대로 humming(7회차-5 검토 b7)) 두 원천의 관계 = Stop 필드는 **그 순간의 공식 진술**(턴이 끝난 것인가)이고 짝 추적은 **지속 상태**(누가 아직 일하는가)라 겹치지 않는다. Stop 필드가 0인데 짝 추적상 살아 있는 n호기가
  있으면 짝 추적을 믿고 ~~표시는 `Working` + `subagent_wait`(현행 `DisplayState` 규칙과 같음)로 둔다~~ (5단계: 위 보류로 처리 — 상태 working·`subagent_wait`·`TurnCompleted` 없음(7회차-5 검토 b7)) — 놓친 SubagentStop이 있으면 n호기 T 경과 제거(R1)가 안전망이다.
- **`exit_cause = unplugged`**(SPEC 부록 위임 답, 7회차-3 R13-40): 5a R42 — 훅 exe가 부모 사슬에서 `agent_pid`를 고르고(6.4 P21), 앱 `Ingest.AgentWatch`가 그 PID의 **생존을 핸들로 감시**한다. SessionEnd 없이 프로세스가 사라지고 그때 메인 상태가
  `working`·`asking`·`permission`이면 `G`(`timing.post_stop_grace_sec` — 비동기 SessionEnd 줄이 늦게 쓰일 여유, 같은 키 재사용) 뒤 `Closed(ExitCause = Unplugged)`. ~~humming·bored에서 사라지면 SPEC 문언대로 아무것도 하지 않고 퇴근 임계에 맡긴다(6.4 P25).~~
  (4단계: "훅 exe가 부모 사슬에서 `agent_pid`를 고르고"는 "훅 exe가 조상 사슬을 쓰고 앱 `AgentPidSelector`가 지속 조상 규칙으로 고르고"로 읽는다 — 아래 "7회차 4단계" 블록. humming·bored에서 사라지면 같은 `G` 뒤 `Closed(ExitCause = Normal, Ts = 감지 시각)` — 7회차-4 R13-51)
- **`error` 플래그**(SPEC 부록 위임 답 — StopFailure 추가·판정·해제, 7회차-3 SPEC F1): 5a R44. 원천 3가지 — ① **StopFailure 수신**(새 설치 그룹, 6.4 P22 — 4단계: 확정(사용자, R13-53). 상태는 working → humming(완료 없는 턴 마감 — 아래 4단계 블록)(7회차-4 P22)) ② **파싱 실패**: 그 sid의 트랜스크립트 파일에서 마지막 줄이 아닌 줄의 JSON 파싱 실패, 또는 이벤트 줄이
  JSON으로는 읽히고 `sid`도 읽히나 필수 키·형식이 틀린 경우(현행 `EventRecordParser`는 이때 `null`만 돌려준다 — sid를 함께 돌려주는 `ParseResult`로 바꾼다, 6.3 Q2의 답) ③ **순서 모순**: ⓐ `agent_type`이 비어 있지 않은 `SubagentStop`인데 그 세션이 열린 뒤
  같은 aid의 `SubagentStart`를 본 적이 없음 ⓑ SessionEnd로 퇴근한 세션에 그 SessionEnd보다 **이른 ts**의 이벤트가 나중에 도착(6회차 #17 사례 — R1 문언대로 재열림은 그대로 두고 플래그만 켠다). **해제**: 그 세션이 새 활동으로 `working`에 다시 들어갈 때
  (humming·bored·off_duty → working) 또는 퇴근할 때. 하위 호기의 `error`(트리 행 `dot_error`)는 그 aid의 트랜스크립트 파일 파싱 실패와 ⓐ에만 켜지고 그 호기가 제거되면 사라진다. 훅 **전체** 끊김은 플래그가 아니라 설치 안내 화면(R11) 그대로다.
- **인터럽트 턴 보완 판정**(SPEC F1 (i) 위임 답, 7회차-3 훅 확인): 새 규칙을 더하지 않는다 — 1차 = 현행 R1 보조 칸(트랜스크립트 `interrupted`(`interruptedMessageId` **키 존재**) **그리고** 이후 `Notification(idle_prompt)` → humming), 안전망 = 정체 퇴근(R1 마지막
  working 행, C1, 임계 T). ~~이 보조 전이도 working → humming이므로 SPEC F1 "턴 완료 사건은 그 전이에서 정확히 한 번"에 따라 `TurnCompleted`가 나간다(완료 "v"가 보임 — 6.1 C27).~~ (4단계: SPEC 13회차 F1 (i) "보완 판정으로 끝난 턴은 턴 완료 사건을 내지 않는다"에 따라
  이 보조 전이는 `TurnEnd`(턴 버킷 정산)만 내고 `TurnCompleted`는 내지 않는다 — 완수 연출·완료 배지 없음. 경로는 StopFailure와 같은 "완료 없는 턴 마감"(아래 4단계 블록, 6.4 P27 제안 기준, 6.1 C27 닫힘)(7회차-4 SPEC F1)) `interruptedMessageId`가 인터럽트 **순간**에 기록되는지 다음 입력 때 기록되는지는 확인되지 않았다 — M28.
- **SessionEnd 설계 제약**(7회차-3 훅 확인): 공식 기본 timeout 1.5초(S15 §3) — 훅 exe는 관찰 모드 전 이벤트에서 **파일 append 1회만** 하고 파이프 연결·네트워크·자식 프로세스 실행을 하지 않는다(결정 모드는 PermissionRequest·PreToolUse 전용이며 SessionEnd에 걸지 않는다).
  `agent_pid`·`host_pid` 수집은 Toolhelp 스냅숏 **1회**를 공유하고(R27·R42) 걸린 시간은 M14·M25에서 함께 잰다. (5단계: **SessionEnd에서는 스냅숏을 찍지 않는다** — `host_pid`·`ancestors` = null로 쓰고 append 1회만. 세션의 `host_pid`는 최신 non-null 값이 유지되고, 사슬 null 이벤트는 지속 조상 규칙에서 세지 않으므로 잃는 것이 없다(7회차-5 검토 b14)) 우리 관찰 훅은 `async: true`인데 공식 문서는 "async 훅은 timeout을 강제하지 않는다"고만 적어, **Claude Code가 끝날 때 비동기 SessionEnd 훅이 끝까지 실행되는지는 미확인**이다 — M27 ③(실패하면 정상 종료가 unplugged로 보일 수 있으나, R42가 humming·bored 종료에는 unplugged를 붙이지 않아 `/exit` 대부분은 안전하다).
  (4단계: "`agent_pid`·`host_pid` 수집"은 "조상 사슬·`host_pid` 수집"으로 읽는다 — 사슬은 같은 스냅숏에 조상마다 `OpenProcess` + `GetProcessTimes` + `CloseHandle`을 더한다(시간은 M27 ②). 대기 중 소멸이 정상 퇴근이 되면서(R13-51) humming·bored의 `/exit`는 SessionEnd 줄이 없어도 `Normal`로 닫힌다 — 남는 위험은 working 중 `/exit`·Ctrl+C에서 SessionEnd 줄이 빠지는 경우뿐(M27 ③)(7회차-4 R13-51))
- **런타임 보관**(7회차-3 SPEC F15): `agent_pid`·`agent_type`·`session_title`·`bg_subagents`는 `host_pid`와 같이 **런타임 세션·호기 속성으로만** 두고 세이브·연대기·로그에 쓰지 않는다. 재시작 뒤에는 이벤트 파일 재생이 다시 채운다(보존 7일).
  (4단계: `ancestors`도 같은 급 — 이벤트 파일과 `AgentWatch`의 sid별 직전 사슬 1개(메모리)에만 있다(7회차-4 SPEC F15))

**7회차 4단계 — 지속 조상 규칙·대기 중 소멸 퇴근·완료 없는 턴 마감**(GAME_DESIGN R13-50·51·53, SPEC 13회차 F1 (e)③·(i)·(j) — 상태는 6종 그대로)(7회차-4 R13-50):
- **훅: 조상 사슬 수집**(`Hook.AncestorProbe.Collect`, 5.1): `HostPidProbe`와 **같은 Toolhelp 스냅숏 1회**에서 자기 PID의 `th32ParentProcessID`를 따라 올라가며, 조상마다 `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` → `GetProcessTimes`의 생성 시각 → `CloseHandle`.
  기록 = `[pid, ct_ms]` 쌍의 **가까운 순 배열**(`[0]` = 훅의 부모). 훅 자신은 넣지 않는다(실행마다 새것). 프로세스 이름(`szExeFile`)·경로·명령줄은 읽지 않는다(R27과 같은 원칙, SPEC F15 13회차 금지 목록).
  - **생성 시각 단위**: `ct_ms` = `GetProcessTimes`의 생성 FILETIME(UTC, 100ns)을 Unix ms 정수로 `(ft − 116444736000000000) / 10000`(내림). 앱이 핸들에서 읽는 값과 **같은 변환**이어야 비교가 된다 — 5a R42에 단위를 적고, Hook은 참조 0 규칙이라 중복 구현 + 계약 테스트(TA1-29).
  - **연결 검증(고아·PID 재사용 방어)**: 부모의 `ct_ms`가 자식의 `ct_ms`보다 **늦으면**(부모가 먼저 죽고 그 PID가 재사용된 것) 거기서 멈춘다. 첫 연결은 훅 자신의 생성 시각(`GetProcessTimes(GetCurrentProcess())`)과 비교한다.
  - **권한 실패**: `OpenProcess`·`GetProcessTimes`가 실패한 조상은 `[pid, null]`로 넣고 **그 위로는 걷지 않는다** — 생성 시각이 없으면 다음 연결을 검증할 수 없기 때문이다. `null` 항목은 앱 비교에서 빠진다(R13-50 "번호·생성 시각이 모두 같은").
  - **멈춤**: ① 순환·PID 0·스냅숏에 없는 부모 ② 연결 검증 실패·권한 실패 ③ `host_pid`(R27이 같은 스냅숏에서 고른 값)에 닿으면 **그 항목까지 넣고** 멈춤 ④ 상한 개수 = R27의 사슬 깊이 상한 상수(값은 M25·M27 실측 뒤 — 3단계 관례대로 숫자를 정하지 않는다).
    상한이 있으므로 4KB 줄 절단(`Program.cs:130~151`, 문자열만 자름)이 이 배열을 건드릴 일이 없다. 어떤 실패든 `ancestors = null`(훅은 실패하지 않는다).
  - **비용**: 조상 1개마다 커널 호출 3회(`OpenProcess`·`GetProcessTimes`·`CloseHandle`)가 스냅숏 1회에 더해진다. NativeAOT 훅 실행 시간에 더해지는 몫은 M27 ②(M14 하네스).
- **앱: 지속 조상 규칙**(`Ingest.AgentPidSelector.Select`, 순수 — 5a R42): 입력 = 같은 sid의 **연속한 두 이벤트**(ts 순, `ancestors`가 null인 이벤트는 세지 않음)의 사슬 A(앞)·B(뒤)와 B 이벤트의 `host_pid`. B를 가까운 순으로 보며
  `ct_ms`가 null이 아니고 A에 `(pid, ct_ms)`가 **둘 다 같은** 항목이 있는 첫 항목 = `agent_pid` 후보. B에서 `host_pid`보다 **먼** 항목은 후보가 될 수 없다(`host_pid` 자신은 될 수 있음). 없으면 "미확인".
  - **연속 두 건인 이유**: 첫 건과 최신 건을 비교하면 `--resume`으로 다른 프로세스에서 이어진 세션에서 두 프로세스의 공통 조상(대화형 셸·터미널)이 나온다. 연속 두 건이면 프로세스가 바뀐 경계에서 한 번만 먼 조상이 나오고 다음 이벤트에서 새 에이전트로 바로잡힌다 — 그래서 **이벤트마다 다시 계산**하고 후보가 바뀌면 감시 대상을 바꾼다(앞 핸들은 닫음).
  - **`host_pid`를 빼지 않는 이유**: conhost 콘솔 창에서 창 소유 PID가 창의 첫 콘솔 클라이언트(셸 또는 claude 자신)로 보고될 수 있다(지식 — 미확인, M25). claude를 셸 없이 바로 띄운 창이면 `host_pid` = 에이전트이므로, 빼면 감지가 꺼진다. `host_pid`보다 먼 조상(탐색기 등)은 에이전트일 수 없어 뺀다. `host_pid`가 null이면 상한 개수만 적용된다.
  - **감시 시작**: 후보가 나오면 `IProcessProbe.Open(pid)`로 핸들을 열고 핸들의 생성 시각이 `ct_ms`와 **같을 때만** 감시한다. 이 일치 검사가 3단계의 "같은 PID 2회 관측"·"생성 시각 ≤ 첫 관측 ts" 두 규칙을 대체한다(PID가 재사용되면 생성 시각이 다르고, 핸들을 쥔 동안은 재사용되지 않는다). 열기 실패(권한·이미 종료)는 미확인 — 가짜 플러그 뽑힘을 내지 않는다(R13-50 "틀리면 감지 없음").
  - **재생 구간**: 시작·게이트 재개 따라잡기의 이벤트 사슬도 후보를 만든다 — 생성 시각 일치가 재사용을 거르므로 3단계의 "따라잡기 구간 이벤트로만 본 세션은 다음 라이브 이벤트부터 감시"를 푼다. ~~앱이 꺼진 동안 죽은 에이전트는 열기 실패로 미확인이 되고, 그 세션은 기존 따라잡기 규칙(임계 T)으로 닫힌다.~~
    (5단계 — **앱이 꺼진 사이 죽은 세션**(GAME_DESIGN §0-62, SPEC F1 15회차)(7회차-5 검토 b12): 재생 구간에서는 후보만 갱신하고 열지 않는다(재생 중간의 옛 프로세스를 열면 죽은 게 당연해 가짜 퇴근이 난다). 재생이 끝난 뒤 작업자의 첫 폴링(`AgentWatch.ProbeDeferred`)이 sid별 **마지막** 후보를 열어 ⓐ `NotFound`(프로세스 없음) 또는 ⓑ 열렸으나 생성 시각 ≠ `ct_ms`(PID 재사용)이면 **죽었다는 증거**로 `AgentExit(감지 시각 = 확인 시각)`을 낸다 → `ApplyAgentExits`가 `G` 대기 뒤 마지막 상태로 원인을 정한다: working·asking·permission이고 SessionEnd 없음 → `Closed(Unplugged)`, humming·bored → `Closed(Normal)`, 퇴근 Ts = 확인 시각(R13-40·51을 재시작 시점에 적용). ⓒ `Denied`(권한 거부)만 미확인 — 종전대로 임계 T. 이미 재생에서 SessionEnd·임계로 닫힌 sid의 보고는 무시(현행). 라이브에서도 감시 시작 때 ⓐⓑ면 같은 처리다)
- **규칙이 성립하지 않는 경우**(코드·Windows 프로세스 모델과 대조 — 문서는 가장 안전한 해석으로 적었고 PM에 보고, 6.2 M27 ⑤⑥):
  ① **훅용 셸이 상주하는 구조**(Claude Code가 훅 명령을 매번 새 셸이 아니라 오래 사는 셸 하나로 실행): 가장 가까운 지속 조상이 그 셸이 된다. 이름을 읽지 않는 한 사슬에는 셸과 에이전트를 구별할 정보가 없다. 감시 대상을 공통 조상 **집합**으로 넓혀도 풀리지 않는다 — "하나라도 죽으면"은 셸이 재시작될 때 가짜 퇴근을,
  "모두 죽으면"은 크래시 뒤 대화형 셸이 남는 흔한 경우에 감지를 끈다. 그래서 집합으로 넓히지 않고 가장 가까운 하나만 감시하며, **안전장치**로 감시 대상이 사라진 뒤 `G` 안에 그 sid의 훅 이벤트(ts > 감지 시각)가 한 건이라도 오면(살아 있는 에이전트만 훅을 부른다) 퇴근하지 않고 미확인으로 되돌린다.
  남는 위험 = 상주 셸이 에이전트보다 먼저 죽고 `G` 안에 이벤트가 없을 때의 가짜 퇴근. M27 ⑤가 상주 여부를 재고, 상주로 확인되면 6.4 P31로 다시 정한다.
  ② **보통 구조**(훅 ← 실행마다 새 셸 ← 에이전트 ← [npm `claude.cmd`의 `cmd.exe`] ← 대화형 셸 ← 터미널): 에이전트 위의 프로세스도 모두 지속 조상이지만 가장 가까운 것이 에이전트라 성립한다(PM 제안의 전제 "훅·임시 셸은 실행마다 새로 생긴다"가 맞을 때 — M27 ⑤).
  ③ **사슬이 끊김**: 고아 프로세스의 `th32ParentProcessID`는 죽은(또는 재사용된) PID를 가리킨다 — 연결 검증으로 멈춘다. `OpenProcess`가 막힌 조상에서도 멈춘다. 둘 다 그 위의 조상을 잃어 미확인으로 실패한다.
  ④ **에이전트가 관리자 권한(높은 무결성), 앱은 보통 권한**: 앱의 `OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION)`가 통하는지 지식으로 확정하지 못했다(M27 ⑥) — 막히면 미확인(안전).
  ⑤ **같은 프로세스가 sid를 바꿔 이어감**(`/clear`): 앞 sid는 SessionEnd로 닫히고 감시가 sid별이라 섞이지 않는다(3단계 그대로).
- **대기 중 소멸 = 즉시 정상 퇴근**(GAME_DESIGN R13-51, SPEC 13회차 F1 (e)③, 6.4 P25 확정)(7회차-4 R13-51): `AgentWatch.Poll`이 감시 대상 종료를 `AgentExit(Sid, Pid, DetectedAtMs)`로 내면 `SessionTracker.ApplyAgentExits`가 sid별 보류 표에 넣고, `Tick`에서 `G`(`timing.post_stop_grace_sec` 재사용 — 비동기 SessionEnd 줄이 늦게 쓰일 여유라는 같은 목적이라 새 키를 만들지 않음)가 지나도
  ⓐ SessionEnd가 없고 ⓑ 그 sid의 `ts > DetectedAtMs`인 다른 훅 이벤트도 없으면(위 ① 안전장치 — 감지보다 이른 ts의 줄은 죽기 전에 부른 훅이 늦게 쓴 것일 수 있어 세지 않는다) 메인 상태로 원인을 정한다 — working·asking·permission(Stop 보류·`subagent_wait` 중 포함) → `Closed(ExitCause = Unplugged)`, humming·bored → `Closed(ExitCause = Normal)`. 둘 다 `Ts = DetectedAtMs`(임계 퇴근의 `base + T` 관례와 달리 실제로 본 시각). `G` 안에 SessionEnd가 오면 SessionEnd 경로(`Normal`, Ts = SessionEnd ts).
  - **보너스·연대기**: `Engine.HandleClosed`(`Engine.cs:616~655`)는 원인을 보지 않는다 — 경험치 정산·`OffDutyBonus`·연대기 `SessionEnd`·배정 해제·퇴근 카드가 정상 퇴근과 같다. 플러그 배지는 `ExitCause = Unplugged`에만(R40).
  - **재출근**: 같은 sid의 훅 이벤트가 오면 기존 재개 경로(`EnsureOpen` → `Opened` → `Engine.HandleOpened` → `Assigner.OnOpened(LiveNew)` — SPEC F2 단골 우선, "세션 시작" 기록, 퇴근 보너스 재수령)와 같다(코드 경로 확인 — 2.6 4단계 표). 단 **프로세스 소멸로 닫힌 세션(원인 무관)은 `ts > 퇴근 Ts`인 활동만 재출근으로 인정**한다.
    현행 코드는 퇴근 세션을 ts와 무관하게 다시 연다(`SessionTracker.cs:191~193`·`:437~456`) — 에이전트가 이미 죽었으므로 그보다 이른 ts의 줄(비동기로 늦게 쓰인 훅 줄, 훅보다 늦게 쓰이는 트랜스크립트 줄 — S15 §6)은 잔여물이다. SessionEnd·임계 퇴근의 재열림 규칙(6회차 #17)은 바꾸지 않는다(6.1 C33).
  - **확인 안 된 세션**: 감시 대상이 없으므로 `AgentExit`이 없다 → 플러그 뽑힘·대기 중 소멸 퇴근 모두 없음(SPEC F1 수용 기준 13회차).
  - **버킷 정산**: 플러그 뽑힘·대기 중 소멸 퇴근도 남은 경험치 버킷을 정상 퇴근과 같은 조건으로 정산한다 — R1 SessionEnd 행의 조건(직전 working·humming·bored면 정산, asking·permission이면 폐기)을 그대로 따른다(`HandleClosed`가 원인을 보지 않음 — 위 "보너스·연대기")(7회차-5 R13-62 확인).
- **완료 없는 턴 마감**(StopFailure·인터럽트 보조 경로 공용 — 6.4 P27 제안 기준)(7회차-4 SPEC F1): `EnterHumming`(`SessionTracker.cs:404`)에 맨 뒤 인자 `bool completed = true`를 더한다. `false`면 `TurnEnd`(턴 버킷 정산 — `Engine.cs:568~578`, 이미 쓴 토큰의 정산이므로 Stop과 같게)와 humming 전이는 그대로이고
  **`TurnCompleted`는 내지 않는다** → 완수 연출·`complete_effect`·완료 배지 없음. `TurnCompleted`의 구독자는 완수 연출과 하위 트리 완료 행 비움(R39)뿐이고 보상·연대기·통계는 없다(2.6 4단계 표) — 그래서 완료 행은 이 턴 마감에서 함께 비운다(지난 턴의 "완료" 행이 다음 턴으로 넘어가지 않게).
  StopFailure는 여기에 `Error = true`(R44)를 더한다. `hook_mapping.json`의 StopFailure 행 동작 = `turn_end_error`(매핑표 동작 이름 — F20). 인터럽트 보조 경로(R1 `interrupted` + idle_prompt)는 `completed = false`만.

TA
- TA1-1(4회차: 스택 전환): `SessionTracker`는 `net8.0` TFM의 `AgentView.Core` 소속이라 WPF를 참조할 수 없으며(5c 참조 그래프),
  `(이벤트 목록, 트랜스크립트 신호 목록, nowMs)` 입력만으로 R1의 모든 전이를 xUnit 단위 테스트할 수 있어야 한다.
- TA1-2: 같은 도구 `Bash`에 대한 `PermissionRequest` 2건 뒤 `PostToolUse(Bash)` 1건이면 "!" 유지, 2건이면 해제.
- TA1-3: `agent_id="a1"`인 `PermissionRequest`는 메인이 아닌 a1 호기에만 `permission`을 만든다.
- TA1-4: `SessionEnd`(reason 값 무관, 저장도 하지 않음) 직후 틱에서 세션은 `off_duty`이고 n호기 0개.
- TA1-5: `Stop` ts=t0 이후 이벤트가 없으면 `t0+1h−1ms`까지 `humming`, `t0+1h`부터 `bored`, `t0+T`부터 `off_duty`.
  n호기 이벤트 ts=t1>t0가 있으면 기준 시각은 `max(t0, t1)`.
- TA1-6: 메인 `Stop` 뒤 n호기가 `working`이면 1호기 표시는 `working`, 세션은 퇴근하지 않는다.
- TA1-7: `Notification(idle_prompt)` 단독으로는 어떤 상태도 바뀌지 않는다(R1 보조 칸의 조건이 모두 맞을 때만).
- TA1-8(3회차 #3 정정): 앱 재시작 시 보존 기간의 이벤트 파일 전체를 재생해 각 세션의 상태·마지막 이벤트 시각·퇴근 오버레이
  경과를 재구성한다. 단 퇴근 오버레이 자체는 `BandModel.RecentlyClosed`(세이브 미보존) 기준이라 재시작 뒤에는 표시하지 않는다(결정 ㉒: `RecentlyClosed`는 라이브 Closed만, `off_duty_overlay_min` 보관, 세이브 미보존 — 6회차 #36·#37). **`event_cursor` 이전 구간은 "상태만" 모드**로 부수효과(경험치, 연대기, 보너스, 재화, 단골)가 0건이고,
  **이후 구간은 "따라잡기" 모드**로 F18 규칙에 따라 `session_end`·`absence_summary`·단골 갱신·재화(경험치·보너스 없음)가
  생긴다(F18의 2단계 재생).
- TA1-9: 훅 이벤트→상태 매핑과 상태 표시 명칭은 `hook_mapping.json`·`strings.ko.json`에서 읽는다. 코드에는 이벤트명
  문자열 비교가 `hook_mapping`을 해석하는 한 곳(`SessionTracker.cs`)에만 있다(4회차: 스택 전환).
- TA1-10: 설정 화면과 세이브 스키마에 세션 선택·제외 항목이 없다.
- TA1-11(2회차 K2): 새 슬러그 폴더 또는 기존 폴더에 새 `<sid>.jsonl`이 생기면, 훅 이벤트가 없어도 다음 3초 디렉터리
  stat 주기 안에 감시 목록에 오르고 `working`으로 표시된다(가짜 파일시스템으로 단위 테스트, 실제 지연은 M13). (5단계: "훅 이벤트가 없어도 … `working`으로 표시"는 폐기 — 감시 목록 등재까지만 이 TA이고, 표시는 TA1-34(7회차-5 SPEC F1))
- TA1-12(2회차 K9): Stop ts=s 뒤 `ts ≤ s+3초`인 PostToolUse가 늦게 기록돼도 `humming` 유지, `ts > s+3초`면 `working`.
- TA1-13(2회차 K1): 하위 에이전트 파일의 델타가 부모 세션 열림보다 먼저 들어와도 보류 큐를 거쳐 열림 직후 한 번만
  적용된다(누락·중복 0).
- TA1-14(2회차 L1): 게이트가 닫힌 구간에 쌓인 이벤트·토큰은 게이트가 다시 열릴 때 `CatchupRunner.Run`(5회차 #3)으로 처리되고, 그 구간
  세션의 턴에는 경험치가 붙지 않는다.
- TA1-15(2회차 K7): `toolDenialKind`·`interruptedMessageId`의 **값**이 파서 출력 record(4회차: 스택 전환)·세이브·로그 어디에도 없다
  (파서 단위 테스트에서 값 문자열을 임의로 바꿔도 출력이 같다).
- TA1-16(2회차 N22): 같은 세션에서 cwd가 다른 이벤트가 와도 오버레이 폴더명과 `cwd_key`는 첫 관측값을 유지한다.
- TA1-17(3회차 #6): 훅 이벤트 없이 하위 에이전트 파일만 먼저 나타난 묶음에서, 부모 sid가 그 묶음 안에서 열려 배정되고 하위
  파일의 델타가 같은 묶음의 ④에서 R5로 판정된다(보류 큐 잔류 0).
- TA1-18(7회차 SPEC F1): 훅 exe가 쓴 모든 줄에 키 `host_pid`가 있고 값은 정수 또는 `null`이다. `EventRecordParser`는 v1 줄(키 없음)과 v2 줄을 모두 읽고 v1은
  `HostPid == null`, `v`가 3 이상이면 `null`(깨진 줄)이다. `HookRecordContractTests`의 키 집합 = R10 v2의 ~~10개~~ **14개**(~~`agent_pid`~~ `ancestors`·`agent_type`·`session_title`·`bg_subagents` 추가 — v1 줄은 넷 다 null)(7회차-3 SPEC F1)(7회차-4 R13-50).
- TA1-19(7회차 SPEC F1): `HostPidProbe`의 선택 함수(사슬·창 소유 PID 집합·셸 PID를 인자로 받는 순수 함수)가 ① 창을 가진 조상이 둘 이상이면 가장 가까운 것 ② 셸 PID만
  창을 가지면 `null`(2안으로 넘어감) ③ 사슬에 순환·빈 사슬이면 `null`을 돌려준다. 실제 터미널에서 닿는 PID는 M25.
- TA1-20(7회차 SPEC F1, 7회차 R9): `Working`에서 Stop → `TurnEnd` 1건 + `TurnCompleted` 1건. `Permission`·`Asking`·`Humming`에서 Stop, ~~헤드리스 폴백,~~ `ApplyMode.State`·
  `Catchup` 재생에서는 `TurnEnd`만 있고 `TurnCompleted`는 0건. (5단계: **헤드리스 폴백**(`headless_turn_end_fallback` — 트랜스크립트 `turn_end` 단독)과 idle_prompt 보조 경로의 `turn_end`로 `Working` → humming이면 `TurnCompleted` 1건 — 정상 턴 종료. 0건인 예외는 StopFailure·`interrupted`뿐(TA1-27·TA1-32, 5a R1 5단계 — 7회차-5 검토 b6)) `TurnCompleted` 전후 `View()`의 상태는 `TurnEnd`만 있을 때와 같다.
- TA1-21(7회차 R3): `complete` 연출 항목이 살아 있는 동안 같은 호기에 `PermissionRequest`가 오면 다음 `Snapshot()`의 그 호기 표시 상태는 `Permission`이고 연출 항목은
  무효다. 메인 humming + working n호기(표시 `Working`)에서는 연출 항목이 표시되지 않는다.
- TA1-22(7회차 #12c) [M24 조건부]: 같은 호기에 훅 `PreToolUse(AskUserQuestion)` 뒤 트랜스크립트 `AskOpen`이 와도 `State` 변경 1건·`FirstWait` 1건이고, `AskClose`
  하나로 asking이 풀린다. 순서가 반대여도 결과가 같다.
- TA1-23(7회차-3 훅 확인): `agent_type == ""`인 `SubagentStart`·`SubagentStop`과 그 aid의 도구 이벤트는 호기 수·`LastSubTs`·`LastActivityTs`·상태를 바꾸지 않는다. `agent_type == null`(v1 줄)의 `SubagentStart`는 현행대로 n호기를 만든다.
- TA1-24(7회차-3 훅 확인): `SessionStart`(`session_title` 있음) 단독으로는 세션이 열리지 않고 `Opened`·`State` 변경이 0건이며, humming 세션에 와도 humming 그대로다. 같은 sid의 다음 활동으로 열린 뒤 `SessionTitle`이 그 값이다.
- TA1-25(7회차-3 훅 확인): working 메인에 `Stop(bg_subagents = 1)` → 상태 working·`SubagentWait = true`·`TurnEnd`·`TurnCompleted` 0건. 그 뒤 마지막 `SubagentStop`(ts = s) → humming(`hum_base = s`)·`TurnEnd` 1·`TurnCompleted` 1. 보류 중 메인
  `PostToolUse`(ts > 보류 + G)가 먼저 오면 보류가 버려지고 다음 Stop까지 working.
- TA1-26(7회차-3 R13-40 → 4단계 개정): 가짜 `IProcessProbe`로 working 세션의 `agent_pid` 프로세스를 끝내면 `G` 뒤 `Closed(ExitCause = Unplugged)` 1건. G 안에 SessionEnd 줄이 오면 `Closed(Normal)`. ~~humming 세션에서 끝내면 변화 없음(6.4 P25). 같은 sid에서 `agent_pid`가
  두 번 이상 같은 값으로 오기 전에는 감시하지 않는다. 프로세스 생성 시각이 그 PID를 처음 실은 이벤트 ts보다 늦으면(재사용) 감시하지 않는다.~~ (4단계: humming·bored 세션에서 끝내면 `G` 뒤 `Closed(Normal, Ts = 감지 시각)` 1건이고 플러그 배지가 없다. 사슬이 하나뿐인 세션(이벤트 1건)은 감시하지 않는다.
  가짜 프로브의 생성 시각이 이벤트의 `ct_ms`와 다르면(재사용) 감시하지 않는다. `G` 안에 ts > 감지 시각인 같은 sid의 `PostToolUse`가 오면 퇴근 0건이고 미확인으로 돌아간다 — 7회차-4 R13-51)
- TA1-27(7회차-3 SPEC F1): `StopFailure` → `Error = true`(그 세션만, 다른 세션 무영향, 상태 6종 중 하나 유지 — ~~6.4 P22 제안 기준~~ 6.4 P22 확정(7회차-4 P22) humming). 다음 새 활동으로 working에 들어가면 `Error = false`. 트랜스크립트 중간 줄 파싱 실패·
  시작을 본 적 없는 aid의 `SubagentStop`(`agent_type` 있음)도 같은 플래그를 켠다. (4단계: working에서 StopFailure → `TurnEnd` 1건·`TurnCompleted` 0건, 완료 행 0개, `CardEffect` 없음 — 6.4 P27 제안 기준(7회차-4 SPEC F1))
- TA1-29(7회차-4 R13-50): `AgentPidSelector.Select` — A = `[[30,t3],[20,t2],[10,t1]]`, B = `[[31,t4],[20,t2],[10,t1]]`(`host_pid` = 10) → 20. B가 `[[31,t4],[20,null]]`(권한 실패로 멈춤)이면 미확인. A = `[[30,t3],[10,t1]]`, B = `[[31,t4],[10,t1]]`(`host_pid` = 10)이면 10(`host_pid` 자신은 후보 가능). `host_pid` = 20이고 공통이 10뿐이면 미확인(`host_pid`보다 먼 항목 제외). A와 B에서 PID는 같고 `ct_ms`만 다르면 그 항목은 공통이 아니다.
  계약: 훅의 FILETIME → ms 변환과 `ProcessProbe`의 변환이 같은 FILETIME에 같은 정수를 낸다(Hook·Ingest 중복 구현 대조).
- TA1-30(7회차-4 R13-50): `AncestorProbe`의 선택 함수(스냅숏 표·생성 시각 표·자기 PID·`host_pid`를 인자로 받는 순수 함수) — 부모 생성 시각이 자식보다 늦으면 그 앞에서 멈춘다, 생성 시각을 못 얻은 조상은 `[pid, null]`로 넣고 멈춘다, `host_pid`는 넣고 멈춘다, 순환이면 멈춘다, 상한 개수를 넘지 않는다. 결과 JSON에 이름·경로 문자열이 없다.
- TA1-31(7회차-4 R13-51): 프로세스 소멸로 `Closed(Normal)` 된 세션에 `ts < 퇴근 Ts`인 트랜스크립트 `Activity`·훅 `PostToolUse`가 늦게 들어오면 `Opened` 0건. `ts > 퇴근 Ts`인 훅 이벤트가 오면 `Opened` 1건 → `Engine`에서 배정 1회·연대기 "세션 시작" 1건·다음 퇴근 때 퇴근 보너스 다시 지급. SessionEnd로 닫힌 세션의 재열림은 현행과 같다(6회차 #17).
- TA1-32(7회차-4 SPEC F1): 인터럽트 보조 경로(트랜스크립트 `Interrupted` → idle_prompt) → humming, `TurnEnd` 1건·`TurnCompleted` 0건·완료 행 0개·`CardEffect` 없음. TA1-20의 `Working`에서 Stop은 그대로 `TurnCompleted` 1건.
- TA1-33(7회차-4 R13-50): 같은 sid가 다른 프로세스에서 `--resume`된 이벤트 순서(P1 사슬 2건 → P2 사슬 2건)에서 감시 대상은 P1 → (경계 1건: 공통 조상) → P2로 바뀌고, 바뀔 때 앞 핸들이 닫힌다(가짜 `IProcessProbe`의 열기·닫기 기록).
- TA1-28(7회차-3 SPEC F15): 합성 stdin의 `last_assistant_message`·`agent_transcript_path`·`background_tasks[].description`·`background_tasks[].command`·`reason`에 표식을 넣어도 이벤트 줄에 표식이 없고, `bg_subagents`는 `type == "subagent"` 개수와 같다
  (`type`이 `shell`·`monitor`인 원소는 세지 않음). TA15-3의 확장.
- TA1-34(7회차-5 SPEC F1): 훅 이벤트가 한 건도 없는 sid의 트랜스크립트 `Activity`·델타만 있는 묶음 → `Opened` 0건·배정 0건·재화 0, T 뒤 보류 큐에서 버려짐. 같은 sid에 `SessionStart`(meta_only)가 먼저 와 있으면 첫 `Activity`에서 `Opened` 1건(종전과 같음). 하위 파일만 보이는 경우도 부모 sid가 훅 이벤트를 가졌을 때만 열린다.
- TA1-35(7회차-5 검토 b7): working 메인 + 살아 있는 n호기 1개(짝 추적)에서 `Stop(bg_subagents = null)` → working·`SubagentWait = true`·`TurnCompleted` 0건, `Stop(bg_subagents = 0)`도 같다. 그 n호기의 `SubagentStop`(ts = s) → humming(`hum_base = s`)·`TurnCompleted` 1건. n호기가 없으면 `Stop(null)` → humming(종전).
- TA1-36(7회차-5 검토 b9): `SubagentStart(a1)` → `SubagentStop(a1)`(완료 행) → `SubagentStart(a1)` → `View()`의 살아 있는 호기에 a1이 있고 `DoneSubagents`에 없으며 호기 번호가 처음과 같다.
- TA1-37(7회차-5 검토 b12): 이벤트 파일만으로 재시작(재생 끝 상태: 세션 A working, B humming, C working) + 가짜 `IProcessProbe`가 A = `NotFound`, B = 생성 시각 불일치, C = `Denied` → 첫 폴링 뒤 `G` 지나 A `Closed(Unplugged, Ts = 확인 시각)`, B `Closed(Normal)`, C는 열린 채. 재생 중간 후보(`--resume` 전 P1)는 열기 시도 0회(가짜 프로브 기록).
- TA1-39(7회차-5 R13-63): 훅 이벤트 없는 sid S의 델타 3건(ts = 1·2·3분) 뒤 S의 첫 훅 이벤트(ts = 4분)와 델타(ts = 5분) → S가 열리고 배정되며 재화·경험치에는 5분 델타만 들어간다(1~3분 델타 0 — 보류 큐에 있었어도). 연대기 "세션 시작"은 4분 열림의 1건, 단골 표는 그 세션 퇴근 때만. 훅 이벤트가 끝내 없으면 재화·경험치·연대기·단골 모두 0. 이미 열려 있던 세션의 게이트 구간 따라잡기 재화는 TA1-14 그대로.
- TA1-38(7회차-5 검토 b14): 합성 SessionEnd stdin으로 훅 exe 실행 → 이벤트 줄의 `host_pid`·`ancestors`가 null이다(수집 여부를 정하는 `Program`의 분기는 이벤트명만 보는 순수 함수로 두어 SessionEnd → 수집 안 함을 단위 시험). 그 뒤 세션의 `SessionView.HostPid`는 직전 non-null 값.

