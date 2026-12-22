## 2. 기존 코드 구조 분석 → 참고 자료 구조 분석 (Reference Structure Analysis)

기존 코드가 없으므로 앱이 읽거나 쓰는 외부 구조 4종을 분석한다. 모든 항목은 아래 "근거" 열의 자료를 실제로
읽은 결과다. 트랜스크립트는 필드명·타입·열거값·숫자만 확인했고 메시지·도구 입출력 본문은 열람·인용하지 않았다.
7회차부터는 1~6회차에 구현된 코드(커밋 773a2c4, 이후 무변경)가 있으므로, 1단계가 기대거나 바꾸는 현행 코드를 2.6에 따로 대조한다(7회차 SPEC F13).

### 2.1 읽은 근거 자료 목록

| # | 자료 | 읽은 방식 | 확인한 것 |
|---|---|---|---|
| S1 | `scratchpad/jsonl_schema.json` | Read 전체 | 트랜스크립트 2개의 레코드 type 분포, type별 키, usage 키, stop_reason, content 블록 종류, subagents 경로 |
| S2 | `C:\Users\SSAFY\.claude\projects\C--Users-SSAFY-Desktop-borry-agentview-agentview\45526821-….jsonl` | Grep `-o`(필드명·숫자·열거값만) | message.id 반복, usage 반복, stop_reason, system subtype, toolDenialKind 값, interruptedMessageId 존재 |
| S3 | 같은 세션의 `subagents\agent-a156d7fb8f2775287.jsonl` | Grep `-o` | `agentId`, `isSidechain:true`, `entrypoint:"cli"`, `userType:"external"` |
| S4 | `C:\Users\SSAFY\.claude\settings.json` | Grep(최상위 키 이름만) | 최상위 키 `model`·`statusLine`·`enabledPlugins`·`extraKnownMarketplaces`·`modelSettings`·`remote`·`tui`·`theme`. `hooks` 키 없음 |
| S5 | `scratchpad/pokepet_dump.json` | Grep + Read(모듈 `pokepet.local_sessions` 106627~106952, `pokepet.monitor` 106954~107074, `pokepet.tokens` 130383~130695, `pokepet.pet` 110798~110917, `pokepet.game` 92711, 창 플래그·락 파일 위치) | 상태 추정 규칙, 토큰 집계 방식, 창 플래그, 단일 인스턴스, local.json 용도, 턴 경험치 상한 |
| S6 | `RUN_LOG.md` 194행 | Read | 훅 공식 문서 조사 요약(이벤트, 필드, 발화 조건, 미확인 항목) |
| S7 | `scratchpad/techspec_input.md` | Read | 범위, 확정 기술 방향, 훅 필드 목록 |
| S8 | `scratchpad/credits_draft.md` | Read | 크레딧·비공식 고지 문구(권리자 5그룹) |
| S9 | `SPEC.md` 1~689행(5회차), 6회차 변경 행(86~94, 167~172, 190, 390, 399, 467, 474~494, 503~528, 555, 566~579, 628~646) 재열람, `PLANNING.md` 1~64·91~120행 | Read/Grep | 범위·수용 기준·위임 목록 |
| S10 | `docs/design/GAME_DESIGN.md` v1.2 전체(§0 R1~R12, §0b, §2·§2b, §3~§8, §9) | Read | 표시 모드 3종, 제어 표면 L0~L3, 응답 창, 우클릭 메뉴, 세션 칸 정렬, 알림 상한, 상태 동일성, 완수 연출(7회차 R2~R9) |
| S11 | `SPEC.md` 10회차 — 머리 단락·용어, §2 상태 열, F1·F13~F17·F20~F24, 부록 위임 목록(9회차 추가 위임), §4 미확정 1~5 | Read | 1단계 수용 기준(7회차 SPEC F1·F13·F14·F15·F16·F22) |
| S12 | `docs/design/ART_SPEC.md` v0.4 — §0 D1~D6, §1, §2, §3, §5, §6, §7, §9, §10 | Read | 리그 캔버스·발 앵커·방향, 포즈표, 띠 배율 0.5·높이 96, 렌더 1안·2안, 위임 목록(7회차 ART D3·D5) |
| S13 | `docs/reference/techspec_revision_7_candidates.md` #1~#12, `RUN_LOG.md` 2026-11-09 결정 ㊹·㊺·M15 항목, 2026-11-10 R1~R11 항목, 2026-11-11 항목 4건 | Read | 실측 결과·M 항목 신설 근거(7회차 #1~#12) |
| S14 | `src/**`(아래 2.6 표의 파일), `src/AgentView.Data/Default/{ui,poses,hook_mapping,furniture}.json`, `tests/**`의 TA 번호 참조 | Read/Grep | 현행 시그니처·상수·테스트가 참조하는 TA 번호(7회차 SPEC F13) |
| S15 | `docs/tech/hooks_official_2026-11-12.md` §1~§8(PM이 공식 문서에서 옮긴 사실 — 이 문서는 웹을 보지 않았다) | Read 전체 | L2 결정 JSON·무결정 폴백·timeout, L2b `answers` 경로, SessionEnd reason 5종·1.5초, SubagentStart `agent_type`·내부 에이전트 빈 `agent_type`, Stop `background_tasks`·인터럽트 미발화·StopFailure, SessionStart `session_title`(7회차-3 훅 확인) |
| S16 | `docs/design/GLOSSARY.md` v0.2, `docs/design/GAME_DESIGN.md` v1.3 §0 R13-37~49·§2 표·§2b·§6·§7b·§9-20~24, `SPEC.md` 12회차(용어·F1·F2·F8·F13~F16·F20~F22·F24·부록·§4), `docs/design/ART_SPEC.md` §3a·§5·§6·§7·§9-14·§9-15, `RUN_LOG.md` 2026-11-12 8항목 | Read | 세션 카드·하위 트리·세 층·앱 이상·풍선 폐지의 요구와 이름(7회차-3 SPEC F13) |
| S17 | `src/AgentView.App/{TrayIcon,TrayNotices,App.xaml,SettingsWindow.xaml}.cs`·`SettingsWindow.xaml`, `src/AgentView.Core/Types/{UnitState,BandModel,SaveSettings,DataIssue,LoadStatus,HookEvent,ChangeKind}.cs`, `src/AgentView.Core/Sessions/SessionTracker.cs:280~380`, `src/AgentView.Hook/{Program,HookRecord}.cs`, `src/AgentView.Installer/HookInstaller.cs:48~60`, `src/AgentView.Save/SaveScheduler.cs:27~96` | Read/Grep | 3단계 2.6 추가 행·6.1 C22~C28의 근거(7회차-3 SPEC F13) |

### 2.2 트랜스크립트 JSONL 구조 (근거 S1·S2·S3)

**경로**(S1 `_subagent_files_example`, S7):
- 메인: `<CLAUDE_ROOT>\projects\<슬러그>\<sessionId>.jsonl`. 슬러그는 cwd의 `:`·`\`를 `-`로 바꾼 것으로 보인다
  (실제 폴더명 `C--Users-SSAFY-Desktop-borry-agentview-agentview`). 앱은 슬러그를 계산하지 않고
  `projects\*\<sessionId>.jsonl`로 찾는다(슬러그 규칙 변경에 둔감하게).
- 하위 에이전트: `<sessionId>\subagents\agent-<agentId>.jsonl`. 레코드마다 `agentId`(예 `"a156d7fb8f2775287"`)와
  `isSidechain: true`가 있다(S3). 부모 세션 ID는 디렉터리 이름에서 얻는다.

**레코드 type 분포**(S1, 큰 파일 3650줄 기준): `assistant` 547, `user` 328, `attachment` 594, `system` 170,
`queue-operation` 212, `api-request` 185, `api-request-blob` 286, `mode`·`permission-mode`·`atis-latch`·
`bridge-session` 각 150, `last-prompt` 151, `ai-title` 149, `custom-title`·`agent-name` 148,
`file-history-snapshot` 109, `tools-used` 12, `file-history-delta` 5, `api-request-shape` 4, `cost-state` 2.
앱이 쓰는 것은 `assistant`·`user`·`system` 3종뿐이고 나머지는 type만 보고 건너뛴다.

**앱이 읽는 필드(허용 메타, SPEC F15)**:

| 레코드 | 필드 | 타입·예시 | 용도 |
|---|---|---|---|
| 공통 | `type` | `"assistant"`/`"user"`/`"system"` | 분기 |
| 공통 | `sessionId` | UUID 문자열 | 세션 식별(파일명과 교차 확인) |
| 공통 | `timestamp` | ISO-8601 문자열(`Z` 접미, PokePet `_ts`가 `Z`→`+00:00` 치환 후 `fromisoformat`, S5) | 토큰의 턴 귀속, 활동 시각 |
| 공통 | `cwd` | 경로 문자열 | 폴더명 오버레이·단골 판정(훅 이벤트가 없을 때의 보조) |
| 공통 | `isSidechain`, `agentId` | bool, 문자열 | 하위 에이전트 판정 |
| assistant | `message.id` | `"msg_011CgJw3K2U1qenN6rvSMXoc"` 형식 | 토큰 중복 제거 키 |
| assistant | `message.stop_reason` | `"tool_use"`(355) / `"end_turn"`(189) | 턴 경계 보조 신호 |
| assistant | `message.usage.input_tokens` 등 4키 | 정수 | 토큰 총량 |
| assistant | `message.content[].type`, `.name`, `.id` | `"tool_use"`, `"AskUserQuestion"`, 문자열 | "?" 판정(입력 `input`은 읽지 않음) |
| user | `message.content[].type`, `.tool_use_id` | `"tool_result"`, 문자열 | "?" 해제(결과 유무만) |
| user | `toolDenialKind` | 키 존재 여부만(관찰된 값 `"user-reject"`는 해석·저장하지 않음) | 거부 보조 신호(SPEC F15 6회차 허용, 2회차 K7) |
| user | `interruptedMessageId` | 키 존재 여부만(값 미저장) | 인터럽트 보조 신호(SPEC F15 6회차 허용, 2회차 K7) |
| user/assistant | `entrypoint` | 열거값(관찰 `"cli"`) | 헤드리스 여부 판별만(SPEC F15 6회차 허용). 값은 런타임 세션 속성으로만 두고 세이브·로그에 쓰지 않는다 |
| system | `subtype` | `"turn_duration"`, `"away_summary"`, `"compact_boundary"`, `"informational"` 등 | `turn_duration` = 턴 종료 보조 신호(PokePet도 같은 기준, S5 local_sessions 독스트링) |

**확인된 구조 사실**:
1. **같은 message.id가 여러 줄에 걸친다.** S2 448~452행이 같은 `msg_011CgJw3…`이고 모두 `stop_reason:"tool_use"`.
   content 블록마다 한 줄씩 쓰이는 형태다. PokePet `tokens` 독스트링도 "같은 메시지가 여러 줄로 나뉘어 있으므로
   메시지 id당 한 번"이라고 적는다(S5 130419).
2. **한 줄에 usage 4키가 두 번 나온다.** S2 29행 등에서 4키가 키 순서만 다르게 두 번 나타난다. usage 키 목록에
   `iterations`가 있으므로(S1) 두 번째는 중첩 객체 안의 값으로 판단한다. **파서는 `message.usage` 최상위의 4개
   정수만 읽어야 하고**, 문자열 검색이나 재귀 탐색으로 합산하면 두 배가 된다(R3).
3. 이번 표본에서는 같은 id의 여러 줄 usage가 모두 같았다(S2 29~31, 51~52, 67~69행 등). 그래도 "최종 usage 기준"
   규칙(SPEC F3)을 지키도록 id별 최대값 갱신 방식으로 구현한다(R3, M9).
4. usage에는 4키 말고도 `cache_creation`(세부 객체), `server_tool_use`, `service_tier`, `speed`,
   `inference_geo`, `fallback_credit`, `output_tokens_details`, `iterations`가 있다(S1). 총량에는 넣지 않는다.
5. `cost-state` 레코드에 `modelUsage`·`totalCostUSD`가 있지만 세션당 1~2개뿐이고 갱신 시점이 불명확하다. 토큰
   원천으로 쓰지 않는다.
6. `system.subtype:"compact_boundary"`가 있다. 컴팩션이 파일을 다시 쓰지 않고 경계 레코드를 덧붙이는 형태로 보인다
   (추가 전용 가정, M10).
7. 메인 파일 `user` 레코드에 `entrypoint`·`sessionKind`·`promptSource`·`origin` 키가 있다(S1). 자동화 세션도
   같은 위치·형식으로 기록되므로 앱은 이 키로 세션을 거르지 않는다(SPEC F1 "자동화 세션 동일 취급").

### 2.3 훅 페이로드와 settings.json 구조 (근거 S4·S6·S7)

**이벤트별 stdin 필드**(S6·S7. 공식 문서 요약을 신뢰하며 직접 실행해 보지는 않았다):

| 이벤트 | 앱이 쓰는 필드 | 앱이 쓰지 않거나 저장하지 않는 필드 | 비고 |
|---|---|---|---|
| 공통 | `session_id`, `cwd`, `hook_event_name`, `permission_mode` | `transcript_path`(경로를 다시 계산함), 그 외 | |
| `PermissionRequest` | `tool_name`, `agent_id`(하위일 때) | `tool_input`(**본문, 저장 금지**) | 프롬프트 직전에 발화. `tool_use_id` 없음 |
| `PostToolUse` / `PostToolUseFailure` | `tool_name`, `agent_id` | `tool_input`, `tool_response` | |
| `Stop` | — | `background_tasks` | 인터럽트 때는 발화하지 않는다(S6) |
| `SessionEnd` | — | `reason`(clear/resume/logout/prompt_input_exit/other) | 상태 결과는 reason과 무관(SPEC F1) |
| `SubagentStart` / `SubagentStop` | `agent_id` | `agent_transcript_path` | 경로는 2.2 규칙으로 계산 |
| `Notification` | 종류(idle_prompt) | 메시지 본문 | stdin 필드명은 확인 안 됨(M4) → 종류는 명령행 인자로 받는다(4.F16) |

- 하위 에이전트 안의 도구 호출에도 같은 훅이 `agent_id`와 함께 발화한다(S6).
- 관찰 전용 훅은 exit 0, stdout 없음. exit 0/2가 아닌 실패는 세션을 막지 않는다. `"async": true`를 쓸 수 있다(S6).
- `Notification` permission_prompt는 약 6초 늦게 온다(S6). 앱은 permission_prompt를 쓰지 않는다(`PermissionRequest`가 1차).

**7회차 3단계 — 공식 문서로 확인된 것(S15)과 앱의 처리**(7회차-3 훅 확인). 아래 "확인됨"은 S15에 적힌 것만이고, 직접 실행해 본 것은 아니다:

| 이벤트·필드 | 확인됨(S15) | 앱의 처리(3단계) |
|---|---|---|
| 공통 입력 | `session_id`·`prompt_id`·`transcript_path`·`cwd`·`scratchpad_dir`·`permission_mode`·`effort`·`hook_event_name`, 서브에이전트 안이면 `agent_id`·`agent_type` | 기존 R10 필드 + `agent_type`(아래). `transcript_path`·`scratchpad_dir`·`effort`·`prompt_id`는 읽지 않는다 |
| `SessionStart` | `source` ∈ {`startup`,`resume`,`clear`,`compact`,`fork`}, 선택 `session_title` | **새로 설치**(F16). `session_title`만 메모리 원천으로 넘기고(F15) 상태는 바꾸지 않는다(`meta_only`, R1) |
| `SessionEnd` | `reason` 5종(`clear`·`resume`·`logout`·`prompt_input_exit`·`other`), 결정 제어 없음, **기본 timeout 1.5초** | reason은 읽지도 쓰지도 않는다(SPEC F1 (h)). 훅 exe는 파일 append만(파이프 왕복 금지 — F16 설계 제약) |
| `SubagentStart` | `agent_id` + **`agent_type`**(내장 `general-purpose`·`Explore`·`Plan`, 커스텀은 frontmatter `name`, 플러그인 `plugin:name`), 재개·팀 메시지마다 다시 발화 | `agent_type`을 R10 키로 기록. **빈 문자열이면 n호기를 만들지 않는다**(F1). 같은 aid 재발화는 기존 호기 유지(현행 `unit == null`일 때만 추가 — `SessionTracker.cs:356`) |
| `SubagentStop` | `agent_id`·`agent_type`·`stop_hook_active`·`agent_transcript_path`·`last_assistant_message`·`background_tasks`·`session_crons`. 내부 에이전트(프롬프트 제안·`/btw`)는 `agent_type` = 빈 문자열 | `agent_id`·`agent_type`만. 빈 `agent_type`이면 무시(F1). 본문·경로 필드는 **읽지 않는다**(F15) |
| `Stop` | `stop_hook_active`·`last_assistant_message`·**`background_tasks`**(`id`·`type`·`status`·`description`·`command`·`agent_type`…)·`session_crons`. **인터럽트로 멈춘 턴에는 오지 않는다** | `background_tasks[]`에서 `type == "subagent"`인 항목 **개수만** 세어 R10 키 `bg_subagents`로 기록(F1 `subagent_wait`). `description`·`command`·`agent_type`·`id`는 읽지 않는다(F15) |
| `StopFailure` | API 오류로 턴이 끝날 때 `Stop` 대신 온다 | **새로 설치**(F16). 턴 마감 + `error` 플래그(F1 — 6.4 P22) |
| `PermissionRequest` 동기 결정 | `hookSpecificOutput.decision.behavior` = `allow`/`deny`, 결정 없음·timeout = 대화상자(정상 폴백), `command` 훅 기본 timeout 600초, exit 2는 이 이벤트에서 무시 | F22 L2 출력 형식 확정(M24는 지연 실측만 남음) |
| `PreToolUse(AskUserQuestion)` 동기 결정 | `permissionDecision: "allow"` + `updatedInput{questions(원본), answers{질문 → label}}`, timeout이면 도구 호출을 막지 않음 | F22 L2b 출력 형식 확정 |
| `Notification` | `message`·`title`·`notification_type`; `permission_prompt`는 약 6초 뒤 | 현행 그대로(`idle_prompt`만, 종류는 명령행 인자) |
| 여러 훅 | 병렬 실행, 같은 핸들러가 여러 settings 파일에 있으면 1회 | 관찰 훅·결정 훅 병렬 — F16 "둘 다 걸린다" 설계와 맞음(M24 ① (e) 닫힘) |

**settings.json 구조**(S4): 이 PC의 `~/.claude/settings.json`에는 최상위 키 8개가 있고 `hooks` 키는 없다.
따라서 설치는 "키 생성" 경로와 "기존 hooks 병합" 경로를 모두 지원해야 한다. 훅 설정 형태(공식 문서 형식, S6):

```json
"hooks": {
  "<이벤트명>": [
    { "matcher": "<선택>", "hooks": [ { "type": "command", "command": "<명령>", "async": true, "timeout": 10 } ] }
  ]
}
```

### 2.4 PokePet 설계 (근거 S5 — 참고만 하며 코드는 가져오지 않는다)

| 관찰 | 근거 위치(덤프 행) | agentview에 반영 |
|---|---|---|
| 훅 없이 트랜스크립트로 상태를 추정: 턴 종료 = `turn_duration`/`end_turn`, 질문 툴 결과 없음 = 입력 대기, 빠른 툴의 결과 지연 = 승인 대기 추정 | 106678 (local_sessions 독스트링) | 앱은 훅을 1차 원천으로 쓰고, 트랜스크립트의 turn_duration/end_turn은 보조 신호로만 쓴다. "?"는 PokePet과 같은 기준 |
| 상수 `STALE_WORKING_SECONDS` 등과 값 1800·10800·900 | 106638~106699 | 일하는 중 상태가 무한히 남지 않게 정체 판정을 둔다(C1) |
| 토큰: assistant usage를 메시지 id당 한 번, 파일별 오프셋(`offset`)과 마지막 줄바꿈(`rfind`)까지만 소비 | 130419, 130583~130613 | R3 중복 기준과 R4 오프셋 규칙 |
| usage 4키 이름 `input_tokens`·`cache_read_input_tokens`·`cache_creation_input_tokens`·`output_tokens` | 130681~130684 | 2.2와 일치 |
| 백그라운드 스레드에서 수집 | 107037 | 수집은 전용 `Thread` 1개, 결과는 `System.Threading.Channels`로 UI(`Dispatcher`) 스레드에 전달, 게임 상태는 UI 스레드(4.F17, 5c)(4회차: 스택 전환) |
| 창 플래그 `FramelessWindowHint`·`Tool`·`WA_TranslucentBackground`·`WindowStaysOnTopHint` | 111213~111221(pet), 80607~80616, 106168~106178 | WPF 대응: `WindowStyle=None`·`AllowsTransparency=true`·`Background=Transparent`·`Topmost=true`·`ShowInTaskbar=false`·`ShowActivated=false`, Alt+Tab 숨김은 `WS_EX_TOOLWINDOW` P/Invoke(4.F13)(4회차: 스택 전환) |
| `QSystemTrayIcon` | 6428, 7038 | 트레이 = `System.Windows.Forms.NotifyIcon`(WPF 프로젝트에 `UseWindowsForms`)(4.F13)(4회차: 스택 전환) |
| 단일 인스턴스 `QLockFile` + `tryLock` + `"app.lock"` | 6419, 7499, 7572, 7603 | 단일 인스턴스 = 명명 `Mutex`(`Local\agentview-<SID 해시>`) + `System.IO.Pipes` 명명 파이프 "show"(4.F14)(4회차: 스택 전환) |
| 자동 시작: 시작프로그램 폴더에 스크립트 | 8364 | 1차는 HKCU Run 키를 쓴다(4.F18). 어느 쪽이든 가능 |
| `local.json`에 탭/세션 연결, 폴더 단골 저장 | 92711 (game 독스트링) | 세이브의 `session_links`·`folder_regulars`(4.F14) |
| 턴 경험치 상한 160(그쪽 식: 10 + 작업분×5) | 92711 | 우리 식은 log2라 수치는 따로 정한다(4.F12) |
| `CLAUDE_CONFIG_DIR` 환경 변수 참조 | 106681, 107046 | C10(PM 확정: 기본 `~/.claude`만, `Paths.Resolve`에 분기 자리만) |
| `NICKNAME_MAX` 상수 | 110828 | 개명 길이 상한은 데이터(R7) |

### 2.5 확정 입력(PM 결정 기록) (5회차 #8)

4회차까지는 PM 결정이 본문 곳곳에 흩어져 있었고 이 표가 없었다. 5회차에 PM이 정한 결정을 한곳에서 대조할 수 있게 이 표를 새로 둔다.
PM 결정 자체는 이 표가 기준이다. 본문이 이 표와 다르면 그것은 문서 결함이며 발견 즉시 본문을 이 표에 맞춰 고친다(모순을 남겨 두고
해석으로 넘기지 않는다). 5c↔5절의 우선순위 규칙(5c 첫 문단)은 파일·소유권 배치에 한한 별개 규칙이다(5회차 #15).

| 항목 | 결정 | 반영 위치 |
|---|---|---|
| 기술 스택 | C# 12 / .NET 8 LTS / WPF(사용자 결정 2026-11-09, 4회차) | 1절 |
| 훅 쓰기 방식 | PM 수락(5회차 #8): 1안 = P/Invoke 직접 호출(`CreateFileW(FILE_APPEND_DATA)` + `WriteFile` 1회), `SafeFileHandle`→`FileStream` 단일 Write와 `FileMode.Append`는 M1 비교군. 근거 추가(6회차 #18): M1 선행 실측(I2, 8프로세스×200줄×1000B)에서 1안과 `SafeFileHandle`→`FileStream`은 1,600줄 깨짐·누락·중복 0, **`FileMode.Append` 단일 Write는 697줄 누락**(덮어쓰기, 깨진 줄 0) — 1안 유지 | 5.1 `Hook.AppendWriter`, M1 |
| 따라잡기 소유 | Engine이 소유. `Engine` 생성자가 `IEventSource`·`ITranscriptSource`를 받고 App이 Ingest 구현체를 넘긴다(5회차 #1) | 5.2 `Engine`, 5c |
| 재화 형식 | `long` + 포화(PM 결정 5회차 E): `checked` 예외 대신 `long.MaxValue`에서 포화, 포화 시 경고 로그 1회 | F3, 5.2 `Economy`, 5a 아래 공유 산술 도우미 |
| 스키마 라이브러리 | `JsonSchema.Net` **8.0.5 고정**(라이선스 MIT, 9.x는 유지비 EULA라 올리지 않음 — PM 확인 2026-11-09, 5회차 M18) | F20, 5b 패키지 표, M18 |
| R1 시점·배치 | 소녀전선 1 숙소 기준 쿼터뷰, 격자 자유 배치(슬롯 폐기), 2D SD, 캐릭터↔가구 상호작용과 에이전트 상태 연동(사용자 2026-11-10)(7회차 R1). (6단계: 시점은 **정면 뷰 + 깊이 있는 바닥**(사용자 2026-11-17, GAME_DESIGN §0-67 — 쿼터뷰 대체), 격자 자유 배치·깊이 정렬·상호작용·상태 연동은 그대로(7회차-6 R13-67)) | F6·F7·F21(2단계 → 6단계) |
| R2 표시 모드 | 요약 띠(방 없음) / 숙소 창(트레이에서 열고 상주) / [1.5차] 바탕화면 내보내기(캐릭터마다 소형 창)(7회차 R2) | F13·F21·F23 |
| R3 우선순위 | 에이전트 뷰 > 덕질, 상태 동일성(보컬로이드 상태 = F1 판별의 함수), 요약 띠 항상 켜짐·플레이어가 정한 고정 위치(7회차 R3) | F1·F13 |
| R4 조작·제어 수준 | 좌클릭 = 말 걸기(전 모드), 우클릭 = 통합 메뉴, L1 점프 1차, L2 [M24 조건부], L3 2차 이후, F15 경계 확장은 L2가 M24 통과 시에만(7회차 R4) | F22·F15·M24 |
| R5 정체·잔여 | 호칭 "마스터"(`{master}`), 안락도 = 기분 + 환산 최대 +10%, 숙소 창 호출 위치 = 카메라 앞, 숙소 창 열려도 띠 유지, 배치 진입 = HUD "꾸미기", 특수 가구 창문·피아노(7회차 R5) | F21·F24(2단계) |
| R6 텍스트 데이터 | 룰 팩 JSON(심볼·가중 선택·재귀 확장·토큰 + `when` 화이트리스트 + id 패치 병합), 스크립트 언어 없음(7회차 R6) | F24(2단계) |
| R7 응답 창 | "?"·"!" 좌클릭 = 응답 창(머리글 5항목 · 본문 · 버튼 1탭), 내용 + 터미널로 = 1차, 허용·거부·선택지 = M24 조건부, "띠에는 상태만, 내용은 응답 창에만, 디스크에는 쓰지 않음"(7회차 R7) | F22·F15 |
| R8 온보딩 | 온보딩 ② = "부르면 눌러 답한다", 첫 1분 "끌어서 옮길 수 있어요" 툴팁 1회, 숙소 창 첫 안내는 음표 누적 시점(7회차 R8) | F16 |
| R9 완수 연출 | 일하는 중 → 콧노래 중 전이에 완수 포즈 + 아이콘 말풍선 1회, 상태는 늘지 않음(7회차 R9) | F1 턴 완료 사건, F13·F21 |
| R10 추상 의사소통 | 1차 = 아이콘 말풍선·포즈·연대기 한 줄, 문장은 플레이스홀더(`text` 생략 시 `id` 표시), 작문은 1차 뒤(7회차 R10) | F13·F24 |
| R11 회전 **[7회차-6 폐기(회전 부분) — R13-67, 대체 = 좌우 뒤집기(`flippable`, ART v0.5 §4a, 5a R54). ART_SPEC 신설은 유지]** | ~~바닥 가구 회전 1차부터 4방향~~, 에셋 명세 문서(ART_SPEC) 신설(7회차 R11) | F7(2단계 → 6단계) |
| R12 아트·런타임 | 2등신 SD 페인팅, 파츠 + 리그 JSON(강체, 메시·IK 없음, WPF `DrawingVisual`) + 포즈별 덮어쓰기 시트, WPF 유지, 배율 = 1x 원화 대비 임의 배율·부드러운 보간({0.5, 0.75, 1.0} 기본 0.75, 띠 높이 96에 리그 0.5배 — 값은 데이터)(7회차 R12, 7회차 ART D1~D6). (6단계: 띠는 초상 아바타·세로 띠라 "띠 높이 96"·리그 배율은 해당 없음 — 카드 칸 치수는 데이터 `band.*`(F20 6단계)(7회차-6 R13-65)) | F13·F21·F20, M8·M16 |
| R13-65~70(6단계) | 요약 띠 = 세로 띠(R13-65), 띠 메뉴에서 캐릭터 상호작용 제거(R13-66 — 반응 표시 R13-64 폐기), 숙소 창 = 정면 뷰 + 깊이 있는 바닥·캐릭터 방향 좌·우·가구 뒤집기(R13-67, ART v0.5 D7), 뒷벽 벽 격자(R13-68), 캐릭터 끌어서 옮기기(R13-69), 바탕화면 세부는 1.5차 착수 때(R13-70)(사용자 2026-11-17, R13-70은 PM 추천·사용자 확인 대기)(7회차-6 R13-65) | F13·F22(①), F6·F7·F9·F14·F20·F21(②), F23 |
| ART D3·§9-9 제작 도구 | DragonBones로 제작 + "DragonBones JSON 부분집합 → `rig.json`" 임포터(개발 도구), DragonBones 런타임 미사용(사용자 2026-11-11)(7회차 ART §9-9) | 2단계 개발 도구 |

