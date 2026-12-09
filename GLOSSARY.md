# GLOSSARY.md — agentview 용어·식별자 표 (v0.8, 2026-11-17, PM 소유)

같은 대상을 문서마다 다르게 부르면 기획과 다르게 구현된다(사용자 지적, GAME_DESIGN R13-42). 이 표가 **정식 명칭**을 정하고,
GAME_DESIGN·SPEC·TECH_SPEC·ART_SPEC·코드·데이터 파일은 여기 있는 이름만 쓴다. 새 개념이 생기면 **먼저 이 표에 행을 추가**한 뒤 다른 문서에 쓴다.

규칙
- **한글 표기**는 문서 본문용, **영문 명칭**은 UI 업계 관례(Avatar·Badge·Tooltip·Label·Card·Ring 등)를 따른다.
- **식별자**는 데이터 파일·JSON 키·훅 메타는 `snake_case`, C# 형식·멤버는 `PascalCase`(CODING_GUIDE). 표에는 데이터 키를 적고 C# 이름은 TECH_SPEC이 대응시킨다.
- 상태·플래그 식별자는 TECH_SPEC `UnitState`·배지 표와 같아야 한다(어긋나면 이 표를 고치지 말고 TECH를 고친다 — 식별자의 원천은 이 표).
- 임시 이름(사용자 메모·대화에서 쓴 말)은 "임시·구 명칭" 열에 남겨 검색이 되게 한다.

## 1. 표시 모드와 창

| 정식 명칭 | 영문 | 식별자 | 정의 | 임시·구 명칭 |
|---|---|---|---|---|
| 요약 띠 | Summary Bar | `summary_bar` | 항상 켜진 투명 **세로 띠**. 세션 카드를 위에서 아래로 쌓는 에이전트 현황판(R13-65 — 구 "가로 띠" 대체). 캐릭터와의 상호작용은 여기에 없다(R13-66) | 요약UI, 띠 UI, 띠 |
| 숙소 창 | Dorm Window | `dorm_window` | 정면 뷰 방 창(꾸미기·구경·캐릭터와의 상호작용 — R13-66·67) | 숙소, 방 |
| 정면 뷰 | Front View | `front_view` | 숙소 창의 시점. 뒷벽은 화면과 나란하고 바닥은 네모 격자(화면 위쪽 = 방 안쪽). 대각선 요소 없음(R13-67, ART D7) | ~~쿼터뷰~~(2026-11-17 폐기), 사이드 뷰 |
| 바탕화면 모드 | Desktop Mode | `desktop_mode` | [1.5차] 캐릭터가 바탕화면을 걸어다니는 표시 모드 | 바탕화면 내보내기 |
| 응답 창 | Reply Popup | `reply_popup` | "?"·"!" 상태에서 여는 작은 창(내용 + 버튼, F22) | 응답창, 리플라이 |
| 통합 메뉴 | Context Menu | `context_menu` | 우클릭 메뉴. 표시 모드마다 구성이 다르다 — 요약 띠: 머리글·응답…·터미널로·숙소 창에서 보기·잠시 치우기 / 숙소 창·바탕화면: 세션·지목 행동·캐릭터 세 묶음(R13-66, F22) | 우클릭 메뉴 |
| 설치 안내 화면 | Setup Screen | `setup_screen` | 훅 미설치(`hook_not_installed`) 또는 설치 깨짐(`hook_broken`)일 때 띠 대신 보이는 화면(F1·F16). 세션 악수·활동 대조 실패 때는 뜨지 않는다(R13-62) | 안내 화면 |
| 앱 경고 아이콘 | App Warning | `app_warning` | 앱 이상 4종(데이터 손상·세이브 복구·저장 실패·훅 무응답)이 미해결일 때 HUD에 보이는 ⚠ + 건수. 좌클릭 → 문제 목록(GAME_DESIGN R13-47) | 경고 배지 |
| 문제 목록 | Issue List | `issue_list` | 설정 창 정보 탭의 앱 이상 목록(종류·시각·요약·조치 버튼, 해결됨 표시) | — |
| 정보 탭 | Info Tab | `info_tab` | 설정 창의 탭 하나: 크레딧·비공식 고지·문제 목록·로그 폴더 열기. "정보 화면"·"정보 탭" 혼용 금지 → 정보 탭 | 정보 화면, About |
| 앱 이상 | App Issue | `app_issue` | 앱이 제 기능을 못 하는 사정 1건. 종류 4개: `data_file`(데이터 파일 손상) / `save_load`(세이브 복구·새로 시작) / `save_write`(저장 실패) / `hook_silent`(훅 무응답, R13-52). 문제 목록의 행 단위(R13-47) | 앱 오류, 이슈 |
| 훅 무응답 | Hook Silent | `hook_silent` | 앱 이상의 한 종류. 세 단계 확인(설치 점검 / 세션 악수 / 활동 대조) 중 하나가 실패. 자동 해결: 설치 점검 건 = 재점검 통과, 세션 악수·활동 대조 건 = 그 세션의 훅 이벤트 도착(R13-52·62) | 훅 미발화 |
| 설치 점검 | Install Check | `install_check` | 세 단계 확인의 ①. 시점 = 앱 시작, 훅 설치 직후, 주기 검사가 설정 변경을 본 회차(R13-62). 보는 것: 설정 파일의 앱 훅 항목, 훅 전체 끄기 여부, 훅 프로그램 자가 시험(R13-52). 결과는 통과 / `hook_not_installed` / `hook_broken` | 자가 시험 |
| 훅 미설치 | Hook Not Installed | `hook_not_installed` | 설정 파일에 앱 훅 항목이 하나도 없는 상태(첫 실행 동의 전, 또는 사용자가 지움 — 앱이 예전에 설치했더라도). 앱 이상이 아니다: 설치 안내 화면만, `hook_silent` 건 없음(R13-62) | 훅 끊김 |
| 설치 깨짐 | Hook Broken | `hook_broken` | 앱 훅 항목이 하나라도 있는데 설치 점검을 통과하지 못한 상태(항목 일부 누락, 훅 전체 끄기, 자가 시험 실패). 설치 안내 화면 + `hook_silent` 설치 점검 건(R13-55·62) | 끊김, 훅 끊김 |
| 1회성 안내 | One-time Hint | `hint`(표시 기록 = `hints_shown`) | 한 번만 보이는 짧은 안내. 표시 여부를 세이브에 기록한다. 앱 상태 안내(설치 전 세션 안내 등)의 문구는 `strings`, 띠가 안 보이는 동안 생긴 것은 띠가 다시 보일 때 보인다(R13-62) | 힌트, 토스트 |
| 세션 악수 | Session Handshake | `session_handshake` | 세션 기록 파일 첫 줄 관측 뒤 데이터 값 시간 안에 그 세션의 SessionStart 훅 이벤트(ack)가 오는지 보는 확인(R13-52) | ack 확인 |
| 활동 대조 | Activity Match | `activity_match` | 세 단계 확인의 ③. 세션 기록 파일의 도구 사용에 대응하는 훅 이벤트가 허용 시간 안에 있는지 보는 확인(R13-52) | — |
| 트레이 아이콘 배지 | Tray Badge | `tray_badge` | 띠를 숨긴 동안 트레이 아이콘 그림이 바뀌는 수동 표시(경고 > "!" > "?"). 팝업 아님 | 트레이 배지 |
| ~~트레이 풍선 알림~~ | ~~Tray Balloon~~ | — | **폐지(R13-46)**. Windows 시스템 알림(`ShowBalloonTip`)은 어떤 경우에도 쓰지 않는다 | 트레이 알림, 풍선 |

## 2. 세션 카드(요약 띠의 단위, R13)

| 정식 명칭 | 영문 | 식별자 | 정의 | 임시·구 명칭 |
|---|---|---|---|---|
| 세션 카드 | Session Card | `session_card` | **세션 하나**(메인 = 1호기)를 나타내는 띠의 단위(아바타 + 배지 + 라벨 + [툴팁] + [링]). 하위 에이전트는 카드가 아니라 그 카드 아래 하위 트리의 행이다(R13-44) | 세션 칸, 칸, 보라색 박스 |
| 세션 아바타 | Session Avatar | `session_avatar` | 원형 캐릭터 초상(캐릭터×스킨 1장, 리그 아님) | 4번 원 내부, 캐릭터 UI, summary ui avatar |
| 상태 배지 | Status Badge | `status_badge` | 카드 왼쪽 위 아이콘. (상태, 플래그) → 아이콘은 배지 표(`badges.json`)가 정함 | 2번 상태 박스, state box |
| 세션 라벨 | Session Label | `session_label` | 카드 아래 글자 한 줄. 설정 `label_source`에 따라 세션 제목(`session_title`, 없으면 `sid` 앞 8자) 또는 폴더명(`folder_label`). 널 카드도 같은 규칙이며 "(미배정)" 글자는 툴팁·메뉴 머리글에(R13-59) | 세션명, 폴더명 라벨, 텍스트 오버레이 |
| 세션 툴팁 | Session Tooltip | `session_tooltip` | 설정으로 켜는 말풍선. 카드의 왼쪽(화면 안쪽)에 뜬다(R13-65·72). 머리글(라벨·폴더명) / 본문(도구 이름·상태) / 바닥글(하위 에이전트 수) | 1번 말풍선, quick chat bubble |
| ~~반응 표시~~ | ~~Reaction Popup~~ | — | **폐기(R13-66, 2026-11-17)**. 요약 띠에서 지목 행동을 하지 않게 되어 쓸 곳이 없다. 반응은 숙소 창·바탕화면의 반응 포즈와 대사 말풍선으로만 보인다 | 반응 표시, `reaction_popup` |
| 라벨 내용 설정 | Label Source | `label_source` | 설정 항목. 값 `title` / `folder`(구 값 이름 `session_name`은 §4의 식별자와 겹쳐 개명). 기본값은 데이터(F20). 텍스트 오버레이의 대체(R13-48) | — |
| ~~텍스트 오버레이~~ | ~~Text Overlay~~ | — | **폐지(R13-48)**. 카드 겉의 상태 글자·폴더명 오버레이는 없고, 상태는 배지·폴더명은 `label_source`·툴팁 머리글 | 글자 오버레이 |
| 토큰 링 | Token Ring | `token_ring` | [다음 MVP] 아바타 테두리의 사용량 게이지 | 3번 원 테두리, 토큰량 |
| 호출 강조 | Call Highlight | `call_highlight` | "?"·"!" 카드의 테두리 강조(`call_ring` 에셋) | 강조 테두리 |
| 넘침 표시 | Overflow Chip | `overflow_chip` | 화면(작업 영역) 높이를 넘는 카드 수를 "+N"으로 | +N 배지 |
| HUD 축약 | Bar HUD | `bar_hud` | 세로 띠 맨 아래의(R13-65·71 — 띠는 아래쪽이 고정) 음표 잔액·호출 수·잠금 토글·앱 경고 아이콘·접힌 수 표시 | HUD, 미니 HUD |
| 띠 집어넣기 | Bar Stow | `bar_stow` | 요약 띠를 오른쪽으로 끌어 화면 가장자리 안으로 넣는 조작과 그 상태. 가장자리에 손잡이만 남고, 끌거나 눌러 다시 꺼낸다. 트레이 "띠 숨기기"(완전 숨김)와 다르다(R13-72) | 띠 숨기기, 접기 |
| 손잡이 | Stow Handle | `stow_handle` | 집어넣은 띠가 가장자리에 남기는 얇은 표시. 꺼내는 자리이며 미해결 앱 경고가 있으면 작은 표시가 붙는다(R13-72) | 탭 |
| 빼꼼 알림 | Peek Alert | `peek_alert` | 띠를 집어넣은 동안 어떤 세션이 호출("?"·"!")하면 그 세션의 초상과 알림 말풍선이 가장자리에서 미끄러져 나오는 표시. 말풍선에 아이콘과 세션 라벨 전체를 보이고, 호출이 풀릴 때까지 15초(데이터 값) 주기로 나왔다 들어간다. 좌클릭 = 응답 창. 운영체제 알림이 아니다(R13-73) | 토스트, 팝업 알림 |
| 펼침 토글 | Tree Toggle | `tree_toggle` | 카드 아래 ▼. 하위 에이전트가 있을 때만 활성(R13-44) | 6번, details/summary |
| 하위 트리 | Subagent Tree | `subagent_tree` | 카드 아래로 펼쳐지는 하위 에이전트 목록(띠 안에 그리며 펼치면 띠가 길어지고 다른 카드가 밀린다 — R13-65) | 트리 구조, tasks 엿보기 |
| 트리 행 | Subagent Row | `subagent_row` | 하위 에이전트 1개 = 상태 점 + 행 라벨 | 6-1·6-2 |
| 상태 점 | Status Dot | `status_dot` | 트리 행의 작은 상태 표시(색 + 기호: `dot_working`·`dot_done`·`dot_calling`·`dot_error`) | 6-1 동그라미 |
| 행 라벨 | Row Label | `row_label` | "종류 이름 · 도구 이름 중"(`agent_type`·`tool_name`, R13-45). 종류 이름이 없으면 "하위 n" | 6-2 |
| 휴식 카드 | Idle Card | `idle_card` | 세션이 배정되지 않은 명단 캐릭터의 카드. `bar_scope = everyone`일 때만 보이고 정렬 맨 뒤(R13-43·49). 휴직 캐릭터는 제외. 배지 `badge_idle` | 휴식 칸 |
| 퇴근 카드 | Off-duty Card | `off_duty_card` | 세션이 퇴근한 뒤 데이터 값 N분 동안 반투명으로 남는 카드. 같은 세션이 다시 출근하면 즉시 지운다(R13-40·62) | 퇴근 오버레이 |
| 남은 시간 게이지 | Deadline Gauge | `deadline_gauge` | 응답 창 버튼이 유효한 남은 시간. 응답 창 안과 카드의 "!"·"?" 배지 둘레 두 곳에 렌더러가 그린다(R13-60). 토큰 링과 다른 자리 | 유효 고리, 남은 시간 고리 |
| 설치 전 세션 안내 | Pre-install Hint | `pre_install_hint` | 훅 설치 전에 켜 둔 세션이 감지되면 띠 옆에 한 번 보이는 안내 + 정보 탭 한 줄. 문구는 `strings`(R13-54·62) | — |
| 잠시 치우기 | Tuck Away | `tuck_away` | 카드 우클릭 항목. 세션 유무와 무관하게 그 카드를 접는다. 세션이 "?"·"!"가 되면 자동으로 펼침, 퇴근하면 해제(R13-49) | 숨기기 |
| 띠 표시 범위 | Bar Scope | `bar_scope` | 전역 설정. `sessions_only`(기본: 세션 카드만) / `everyone`(휴식 카드 포함). 세션 0개면 띠는 HUD만(R13-49) | 표시 모드 토글 |
| 접힌 수 표시 | Tucked Chip | `tucked_chip` | HUD 옆의 접힌 카드 수. 클릭 = 전부 펼침(R13-49) | 접힌 숫자 |
| 휴직 | On Leave | `on_leave` | 캐릭터 단위 토글(숙소 창 명단 우클릭 "휴직/복직"). 배정 풀 제외, 시간에 따른 척도 하락·애정 증가만 동결(지목 행동은 반영 — R13-56), 띠 미표시. 표시가 아니라 게임 규칙(R13-49) | 비활성화, 휴가 |
| 호출 대상 요청 | Call Target | `call_target` | 호출 중인 세션 카드의 좌클릭·통합 메뉴 "응답…"이 여는 요청 = 그 세션에서 가장 오래 기다린 요청(메인·하위 불문). 트리 행 좌클릭은 그 행의 요청(R13-57) | |
| 연대기 자막 | Chronicle Caption | `chronicle_caption` | 연대기 사건의 한 줄 표시. 숙소 창에만 나오고 요약 띠에는 없다. 숙소 창이 닫혀 있는 동안 생긴 것은 버린다(R13-61·62) | 띠 자막 |

## 3. 에이전트 상태와 플래그(F1 — 상태는 6종 고정, 플래그는 4종, 배지는 파생. `calling`·`dwell_time`은 플래그가 아니라 파생 값)

| 정식 명칭 | 영문 | 식별자 | 정의 | 배지 아이콘(ART §5) |
|---|---|---|---|---|
| 일하는 중 | Working | `working` | 에이전트가 작업 중 | `badge_working`(…) |
| 질문 있어요 | Asking | `asking` | AskUserQuestion 대기 | `badge_asking`(?) |
| 허락해 주세요 | Permission | `permission` | PermissionRequest 대기 | `badge_permission`(!) |
| 콧노래 중 | Humming | `humming` | 턴 완료 후 1시간 이내 | `badge_humming`(♪) / 완료 효과 중 `badge_complete`(v) |
| 심심해요 | Bored | `bored` | 턴 완료 후 1시간 경과 | `badge_bored`(시계) |
| 퇴근 | Off Duty | `off_duty` | 세션 종료 또는 임계 경과. `exit_cause` 플래그를 가짐 | `badge_off_duty`(시계, 카드 반투명) / `badge_unplugged` |
| 하위 에이전트 대기(플래그) | Subagent Wait | `subagent_wait` | `working`인데 메인 도구 활동 없이 n호기만 활동 | `badge_subagent_wait` |
| 완료 효과(플래그) | Complete Effect | `complete_effect` | 턴 완료 직후 [기본값 n초] 동안 참(완수 연출 R9와 같은 창) | `badge_complete`(v) |
| 퇴근 원인(플래그) | Exit Cause | `exit_cause` ∈ {`normal`, `unplugged`} | `normal` = SessionEnd 도착, 임계 경과, 또는 콧노래·심심 중 에이전트 프로세스 소멸(R13-51) / `unplugged` = 일·질문·허락 중 SessionEnd 없이 프로세스 사라짐(`agent_pid` 생존 확인) | 플러그 뽑힘 = `badge_unplugged` |
| 해석 오류(플래그) | Error | `error` | 그 세션의 이벤트 파싱 실패·순서 모순(훅 전체 끊김은 설치 안내 화면) | `badge_error`(X) |
| 호출 중(파생 값) | Calling | `calling` | `asking` 또는 `permission`. 플래그가 아니라 상태에서 계산되는 값 | 호출 강조 |
| 머문 시간(파생 값) | Dwell Time | `dwell_time` | 현재 상태에 들어간 뒤 경과 시간. 플래그가 아니라 계산되는 값 | 툴팁·응답 창에 표시 |
| 턴 마감 | Turn Close | `turn_close` | 턴이 끝나는 모든 경우(정상 종료, API 오류 종료, 사용자 중단). 하위 트리를 비우는 시점(R13-62). `turn_completed`는 이 중 정상 종료에만 난다 | 턴 종료 |
| 턴 완료 사건 | Turn Completed | `turn_completed` | 정상 턴 종료(Stop 훅, 또는 훅 없는 폴백 경로의 턴 끝)로 일하는 중 → 콧노래 중이 될 때 1회(F1 9회차). **API 오류 종료(StopFailure)와 사용자 중단으로 끝난 턴은 콧노래 중으로 가되 이 사건을 내지 않는다**(SPEC 14회차, TECH P27) | 완수 연출의 트리거 |

## 4. 세션·캐릭터

| 정식 명칭 | 영문 | 식별자 | 정의 | 임시·구 명칭 |
|---|---|---|---|---|
| 세션 | Session | `session`, `sid` | Claude Code 세션 1개(메인 에이전트) | — |
| 하위 에이전트 | Subagent | `subagent`, `aid` | 세션 안에서 띄운 에이전트 | 서브에이전트 |
| 호기 | Unit | `unit` | 세션/하위 에이전트에 대응하는 몸. 메인 = 1호기, 하위 = n호기 | 몸 |
| 캐릭터 | Character | `char_id` | 보컬로이드 한 종(애정·배정 단위) | — |
| 스킨 | Skin | `skin_id` | 같은 캐릭터의 외형 바리에이션(파츠 묶음 + 초상) | 의상 |
| 개명 | Rename | `rename` | **캐릭터의 표시 이름(별명)**을 바꾸는 지목 행동(숙소 창·바탕화면 통합 메뉴). 그림·대사·정체성은 그대로이고 1~12자(데이터 값). 세션 라벨(세션 제목·폴더명)과는 무관하다(F9 ③) | 이름 바꾸기(세션 이름으로 오해하기 쉬움) |
| 널 캐릭터 | Null Character | `null_char` | 명단을 넘은 초과 세션이 맡는 회색 틴트 캐릭터 | 회색 실루엣 |
| 세션 제목 | Session Title | `session_title` | SessionStart 훅이 주는 세션 제목(선택 필드). 세션 라벨의 원천이며 없으면 `sid` 앞 8자. 이벤트 파일 + 앱 메모리에만(P23). 구 식별자 `session_name`은 폐기 | 세션명, 닉네임 |
| 폴더명 | Folder Label | `folder_label` | cwd 마지막 경로 요소 | 작업 환경 위치 |
| 터미널 호스트 PID | Host PID | `host_pid` | 세션이 도는 터미널 창 프로세스(L1 점프용) | — |
| 에이전트 PID | Agent PID | `agent_pid` | 에이전트(Claude Code) 프로세스 번호. **이벤트 파일에 쓰지 않는 앱 런타임 값** — 앱이 `ancestors`에서 지속 조상 규칙으로 고른다. 플러그 뽑힘·대기 중 소멸 퇴근 판정용(R13-40·50·51) | — |
| 조상 사슬 | Ancestor Chain | `ancestors` | 훅이 이벤트마다 기록하는 자기 조상 프로세스의 (번호, 생성 시각) 목록. 정수만, 이름·경로·명령줄 없음(R13-50) | 부모 사슬 |

## 5. 표현·에셋

| 정식 명칭 | 영문 | 식별자 | 정의 |
|---|---|---|---|
| 리그 | Rig | `rig.json` | 공용 본·슬롯 정의와 키프레임 애니메이션(메시·IK 없음, ART D3) |
| 파츠 | Part | `parts/<slot>.png` | 슬롯에 붙는 그림 1장 |
| 덮어쓰기 시트 | Override Sheet | `overrides/sheet.png` | 포즈별 프레임 스프라이트(선택, 128px 격자) |
| 초상화 | Portrait | `portrait.png` | 세션 아바타용 캐릭터×스킨 1장(ART §5) |
| 포즈 키 | Pose Key | `poses.json` | stand·walk·work… 17종(`carried` 포함 — ART v0.5). 방향은 좌·우 2종 |
| 벽 격자 | Wall Grid | `wall_cell` | 숙소 뒷벽의 벽 장식 칸. 열은 바닥 칸과 폭이 같고 세로로 맞으며 행은 기본 3줄(데이터 값). 벽 장식은 n열 × m행을 차지하고 겹칠 수 없다(R13-68, ART §2b) |
| 뒤집기 | Flip | `flippable` | 가구의 좌우 뒤집기(배치 모드 토글). 회전은 없다(R13-67, ART §4a) — 구 "회전 토글"·`rotatable`을 대체 |
| 끌어서 옮기기 | Drag and Drop | `drag_carry` | 숙소 창·바탕화면의 캐릭터를 눌러 끌어 다른 자리에 놓는 조작. 지목 행동이 아니다(애정·척도 무변화, R13-69) |
| 집힌 포즈 | Carried Pose | `carried` | 끌려 가는 동안의 포즈(1차 필수, ART §3c) |
| 말풍선 | Speech Bubble | `bubble_*` | 숙소 창·바탕화면의 상태 말풍선(띠에서는 상태 배지가 대신함) |

## 6. 게임 시스템(기존 SPEC 용어 단락과 동일, 참조용)

음표(재화) `currency` / 안락도 `comfort` / 룰 팩 `rule_pack` / `{master}` 호칭 토큰 / 심심함 척도 `boredom` / 격자 타일 `tile` / 벽 격자 `wall_cell` / 세트 `set` / 완수 연출 `complete_effect`(§3과 같은 식별자).

## 열림

- ~~상태 식별자 6종 대조~~ → 닫힘(TECH 7회차 3단계: 코드 `UnitState` 6값과 1:1 일치 확인). `exit_cause`·`subagent_wait`·`error`는 신설.
- ~~`session_name`~~ → 닫힘(R13-48): 원천 `session_title`, 없으면 `sid` 앞 8자. 플레이어 작명 기능은 1차 없음.
