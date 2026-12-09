### F20. 콘텐츠 데이터화

**형식**(위임 답): **JSON**(UTF-8) + **JSON Schema(draft 2020-12)** 검증. 근거: 세이브가 JSON으로
정해져 있어 형식을 하나로 통일하고, BCL(`System.Text.Json`)로 읽을 수 있으며, 스키마를 파일로 함께 배포해 사용자도 같은
기준을 볼 수 있다. TOML(주석 가능)은 BCL에 읽기·쓰기가 없고, YAML은 의존성과 암묵 타입 변환 위험이 있다.

**스키마 검증 라이브러리**(4회차: 스택 전환): **JsonSchema.Net**(json-everything 프로젝트의 NuGet 패키지 `JsonSchema.Net`) 채택.
근거: ① `System.Text.Json`의 `JsonNode`/`JsonElement`를 그대로 입력으로 받아 앱의 JSON 처리 계열과 하나로 맞고(Newtonsoft.Json
추가 의존 없음) ② draft 2020-12를 1급으로 지원하는 것으로 알려져 있다. 대안 NJsonSchema는 역사적으로 Newtonsoft.Json 기반이고
draft 4~7 중심이라 2020-12 키워드(`$defs`, `prefixItems`, `unevaluatedProperties` 등) 지원이 이 앱에 충분한지 확신이 없어 2순위로
둔다. **버전·라이선스(PM 결정 5회차 M18)**: `Directory.Packages.props`에 `JsonSchema.Net` **8.0.5 고정**(2025-12-28, 라이선스 표기
MIT, net8.0 포함, 의존성 `JsonPointer.Net`). 9.x 바이너리는 json-everything "Open Source Maintenance Fee" EULA(연 매출 US$10,000 이상
수익 활동 사용자에게 월 유지비, 소스는 MIT)라 올리지 않는다(PM 확인 2026-11-09, nuget.org). 남은 확인은 **M18**에서 ① 8.0.5의
2020-12 키워드 동작 ② 첫 오류 경로(F20 알림) 출력 ③ 트리밍/AOT 경고 여부(App은 AOT가 아니므로 경고만 기록)로 좁힌다(5회차 M18). 패키지 추가는 승인 게이트(5b). 검증은
`AgentView.Data.SchemaValidator` 한 곳에서만 하며(Data·Save가 공용), 훅 exe(AOT)는 스키마 검증을 하지 않는다.

**기본 데이터 배포 방식**(4회차: 스택 전환): 기본 데이터 17개와 스키마(`*.schema.json`, 세이브 스키마 포함)는 `AgentView.Data`
어셈블리의 **포함 리소스**(`<EmbeddedResource>`)로 넣고 `Assembly.GetManifestResourceStream`으로 읽는다. 근거: 단일 파일 배포에서
출력 폴더 콘텐츠 파일은 exe 옆에 흩어져 사용자가 실수로 고치거나 지울 수 있고, "기본 파일이 실패하면 배포 결함"(아래) 규칙은 기본
파일이 바뀌지 않는다는 전제를 둔다. 사용자가 같은 기준을 볼 수 있도록 같은 파일을 출력 폴더 `data-reference\`에 콘텐츠로도
복사해 배포하되(`CopyToPublishDirectory`), 앱은 이 사본을 읽지 않는다(새 UI 없음 — 범위 유지). 사용자 덮어쓰기 규칙은 불변.
README와 정보 창에 "데이터 덮어쓰기 위치는 `%APPDATA%\agentview\data`이며 `data-reference\` 사본은 참고용(수정해도 반영 안 됨)" 한 줄을
둔다(5회차 #9).

**파일 목록**(`src/AgentView.Data/Default/`, 포함 리소스, 각 파일 최상위 `schema_version`, 4회차: 경로만 변경):

| 파일 | 내용 |
|---|---|
| `characters.json` | 캐릭터 풀, 스킨, 널 캐릭터 |
| `strings.ko.json` | 모든 표시 문자열(상태 명칭, 재화 이름, 온보딩 3줄, UI 라벨, "(미배정)", "외 N건"). UI 문구는 `ui.*` 키(띠·트레이·메뉴·공통·온보딩·설치 안내·훅 상태·설정·상점·오류 — F13·F16 문구, 약 80개; 코드 대조 시 `ui.*` 91키 = 기존 `ui.sort.*` 3 + 6회차분 88)로 둔다(6회차 #36) |
| `dialogue.json` | 지목 행동·상태별 대사 키(단계·척도 구간 조건) |
| `chatter.json` | 추상 대화 줄과 간격 |
| `chronicle.json` | 연대기 템플릿, 자막 표시 시간·대기열 상한, 회전 크기 |
| `economy.json` | 환산표, 충원 계단, 간식 비용(50[기본값]) |
| `dorm.json` | 숙소 등급표 |
| `furniture.json` | 가구 행, 기본 가구(침대·책상) |
| `items.json` | 간식류 물건(바게트·가라아게·파 등), 캐릭터×물건 예외(빈 배열) |
| `mood.json` | 척도 수치(F8 표) |
| `affection.json` | 단계·성장 수치 |
| `interactions.json` | 연속 규칙·쿨다운·선물 한도·개명 길이 |
| `timing.json` | 게임 하루 12h, 콧노래 60분, 퇴근 임계 180분, 퇴근 오버레이 10분(3단계 = 퇴근 카드 `off_duty_card_min` — 7회차-5 검토 정보), 공백 180초, Stop 뒤 유예 3초(`post_stop_grace_sec`, 턴 마감 대기와 같은 키 — 3회차 #11), 폴링 주기(감지 3종 2~5초 검증), 이벤트 보존 7일, 메시지 id 중복 창 7일, 세이브 디바운스 10초 |
| `hook_mapping.json` | 훅 이벤트→상태 매핑(R1의 데이터 부분) |
| `poses.json` | 상태·행동→포즈 키, 대체 사슬 |
| `ui.json` | 정렬 기준 목록(`favorite_affection`, `join_order`, `name`), 기본 배율, 오버레이 기본값(3단계 삭제 — 대체 `band.label_source_default`, 7회차-5 검토 정보), 상태→말풍선 `bubble` 표(2회차 N12) |
| `credits.json` | 크레딧·비공식 고지 |

- **사용자 덮어쓰기**: `%APPDATA%\agentview\data\<같은 파일명>`이 있으면 그 파일 전체가 기본 파일을 대체한다(키 단위
  병합 아님 — 규칙이 단순하고 예측 가능).
- **검증 실패 처리**(위임 답, 2회차 N13): 사용자 파일이 스키마 검증에 실패하면 그 파일만 무시하고 기본 파일을 쓴다.
  **교차 검증(R13)이 실패하면, 실패에 관련된 파일 중 사용자 덮어쓰기 파일을 버리고 내장 기본으로 바꾼 뒤 교차 검증을 다시
  돌린다**(관련 사용자 파일이 모두 내장으로 돌아갈 때까지 반복. 내장끼리는 통과가 보장되어야 함). 어느 경우든 ~~트레이 알림 +
  정보 창에~~ "적용 안 된 사용자 데이터: 파일명·첫 오류 경로(교차 검증이면 충돌한 상대 파일명)"를 표시한다(조용히 동작하지
  않음). [7회차-5 폐기 — "트레이 알림 + 정보 창"은 R13-46(풍선 폐지)·R13-47로 사라짐, 대체 = 앱 이상 `DataFile` 건 1건(F13 "앱 이상 통지" 표 — 요약 인자는 파일 이름, HUD 앱 경고 아이콘·트레이 아이콘 배지) + 설정 창 **정보 탭**의 문제 목록 행(7회차-5 검토 T4)] 기본 파일이 실패하면(배포 결함) 오류 창 후 종료.
- 교차 검증(R13): 포즈 키 존재, 크레딧 그룹 포함, 콧노래 < T < 이벤트 보존, 구간 연속성, 등급 상한 비감소 등.
- 사용자 데이터 파일의 `schema_version`은 스키마에서 `minimum 1`만 검사한다 — 현재 버전보다 큰 값(예: 2)도 그대로 적용된다(PM 결정 ㊱, 현상 유지).
  **열린 질문**(6회차 #42): 현재 버전을 초과하는 사용자 파일을 거부(내장 기본 + `DataIssue`)할지.
- 알려진 제한(6회차 #48, PM 결정 ㉕): 기본 데이터 파일(포함 리소스)이 깨져 strings를 읽지 못하면 `App.xaml.cs`의 시작 오류 MessageBox에 **키 문자열이 그대로
  표시**된다. 포함 리소스라 사실상 도달하지 않으며 한국어 하드코딩 금지가 우선이라 의도적으로 수용한다(고치지 않음).
- 문자열 키: 다른 데이터 파일은 표시 문자열 대신 `*_key`를 가진다. 키가 `strings`에 없으면 검증 실패.

TA(2회차 N1)
- TA20-1: 사용자 `mood.json`이 스키마에 맞지 않으면 내장 `mood.json`이 쓰이고 `DataIssue` 1건(파일명 포함)이 생긴다.
- TA20-2: 사용자 `timing.json`이 콧노래 240분(> T 180분)으로 교차 검증에 실패하면 사용자 `timing.json`이 버려지고 내장으로
  재검증 통과, 알림에 `timing.json` 표시.
- TA20-3: 내장 데이터 전체가 스키마·교차 검증을 통과한다(CI 테스트).
- TA20-4: 사용자 `characters.json`에서 캐릭터 1명을 지우고 재시작하면 풀 크기가 9가 되고, 세이브의 그 캐릭터는 고아로 보존된다.
- TA20-5(5회차 E·#13 신규): 사용자 `economy.json`의 `conversion.tokens_per_unit = 0` 또는 `conversion.weights.output_tokens = 1001`이면
  스키마 검증 실패로 그 파일이 버려지고 내장 `economy.json`이 쓰이며 `DataIssue` 1건이 생긴다(경계값 1·10,000,000·0·1000은 통과).
- 7회차(1단계분, 7회차 SPEC F20)(6단계: `band.height`·`band.cell_width`는 아래 6단계 행의 `band.card_height`·`band.card_width`로 읽는다(7회차-6 R13-65). `band.snap_distance`는 폐기(7회차-6 검토)): 1단계가 더하는 데이터 키 — `ui.json`의 `band.height`[기본값 96]·`band.rig_scale`[기본값 0.5](7회차 ART D5)·`band.cell_width`·`band.snap_distance`·
  `band.rig_playback`(`"static"`|`"low_fps"`)·`band.low_fps`[기본값 6](ART §9-14 예시값), `timing.json`의 `response_window_sec`[기본값 30](SPEC F20)·`sync_timeout_sec`·
  `complete_effect_sec`·`notify_cooldown_sec`·`dorm_highlight_sec`, `hook_mapping.json`의 `ask_open_hook` 동작 행 [M24 조건부]·`sync.summary_max`[기본값 80](7회차 #12b).
  기본값이 비어 있는 키는 데이터만 값을 소유하고 이 문서는 키만 둔다(7회차 PM P2). `ui.json`의 `scales`·`default_scale`(정수 띠 배율)은 숙소 창 배율 집합 {0.5, 0.75, 1.0}·기본 0.75로 바뀌며
  키 모양은 2단계 F21에서 확정(7회차 ART D5). 데이터 파일 목록·스키마 버전 전체는 2단계에서 확정.
- **7회차 2단계 — 새 데이터 파일 목록과 스키마 버전**(7회차 SPEC F20): 포함 리소스(`Data/Default/`, 사용자 덮어쓰기 대상)와 에셋 데이터(`assets\`, exe 옆)를 나눈다.

  | 파일 | 버전 | 내용 | 비고 |
  |---|---|---|---|
  | `dorm.json` | 1 → **2** | 등급표 `{grade, char_cap, size, door, upgrade_cost, upgrade_duration_min}`, `geometry`, `start_layout`, `ample_ratio`·`cramped_ratio` | F6 |
  | `furniture.json` | 1 → **2** | 부위 5종 행(F7 스키마), `comfort.{dup_factors, cap, bonus_max}`(기분 보정 계수는 `mood.json` 그대로), 간식은 `items.json` 그대로 | F7. `comfort_cap`은 `comfort.cap`으로 이동 |
  | `sets.json` | **1(신규)** | 세트 멤버·보너스, `partial.{threshold, ratio}` | F7 |
  | `behavior.json` | **1(신규)** | 상태 → 모드 표(band·dorm·desktop 열), 자유 행동 후보·가중치·최근 사용 회피(10분·0.3)·애정 단계별 선호, `transition_delay_sec`(2)·`walk_tiles_per_sec`·`ai_tick_ms`·`near_radius_tiles`·`desktop.*` | F21·F23 — "바탕화면 모드 행동 후보표"(SPEC F20)가 이 파일의 `desktop` 열 |
  | `poses.json` | 1 → **2** | 필수 8·선택 8·대체 사슬·`states/actions/reactions` 재매핑 | F21 |
  | `ui.json` | 1 → **2** | `band.*`(1단계), `dorm.{scales, default_scale, fps, render_mode, hud_*}`, 정렬 목록·말풍선 표 유지, `scales`·`default_scale`(정수) 삭제 | F13·F21 |
  | `timing.json` | 1 → **2** | 1단계 키 + `time_of_day` 경계표 | F13·F21·F22 |
  | `characters.json` | 1 → **2** | 행에 `tint: {hair, outfit}`, `null_character.tint`(회색) — `sprite_dir` 유지 | F4·F21. SPEC F20 "널 캐릭터 틴트 색" |
  | `hook_mapping.json` | 1 → **2** | `ask_open_hook` 행·`sync.summary_max`(1단계) | F1·F22 |
  | `chatter.json` | 1 → **2** | `interval_sec` + `lines: [{kind, icon, symbol}]` | F10·F24 |
  | `chronicle.json` | 1 → **2** | `subtitle`·`rotate_bytes`·`dedupe_tail_lines`(템플릿은 팩으로) | F11·F24 |
  | `dialogue.json` | (삭제) | 팩 `dialogue`로 기계 변환 | F24 |
  | `packs/{dialogue,chatter,chronicle,guide,furniture_events}.json` | **2(신규, 룰 팩 형식 버전)** | 룰 팩 | F24. [1.5차] `packs/desktop.json` |
  | `strings.ko.json` | 1 유지 | UI 고정 문구 + `player.title`, `dialogue.*`·`chatter.*`·`chronicle.*` 문장 키 삭제 | F24 |
  | `assets/characters/_rig/rig.json`·`<char>/rig_overrides.json`·`overrides/sheet.json` | rig 1·sheet 2 | 에셋 데이터(포함 리소스 아님, 사용자 덮어쓰기 = 파일 교체) | F21. 스키마는 `Data/Schemas/` |

  기존 데이터 파일의 `schema_version` 상향은 내장 파일과 스키마를 함께 바꾸며, **사용자 폴더의 v1 파일은 스키마 실패 → 내장 + `DataIssue`**(6회차 규칙 그대로 — 자동 변환하지 않음). 교차 검증(R13) 추가:
  `start_layout` 배치 규칙·넉넉함(F6), 등급 W·D 비감소·문 열 범위, `sets.members`가 `furniture.json`에 존재, 포즈 키 존재(`points[].pose`·`behavior` 표의 포즈가 `poses.json`에 있음), `chatter.lines[].symbol`이 팩에 존재,
  `ai_tick_ms ≤ transition_delay_sec × 1000`(F21)(7회차 SPEC F20).

**7회차 3단계 — 데이터 변경**(SPEC 11·12회차 F20, GAME_DESIGN R13-37~49)(7회차-3 SPEC F20). 기본값 열이 비어 있는 키는 문서에 근거 수치가 없어 **데이터만 값을 소유**한다(7회차 PM P2 관례):

| 파일 | 변경 | 키·모양 | 기본값 |
|---|---|---|---|
| `badges.json` | **신규**(schema 1, 포함 리소스) | `{"schema_version":1, "rules":[{"when":{"kind"?: "session"\|"idle", "state"?: <F1 6종>, "error"?: bool, "exit_cause"?: "normal"\|"unplugged", "subagent_wait"?: bool, "complete_effect"?: bool}, "icon": <키>, "placeholder": <짧은 글자>}], "dots": {"working","done","calling","error": <키>}}` — 위에서부터 첫 일치(5a R40), 빠진 조건 = 무관, 마지막 규칙은 조건 없는 기본 | 규칙 11행: TA13-22 표의 순서. 아이콘 키는 ART §5 상태 배지 ~~9종 + 콧노래·휴식 2종(6.4 P26)~~ 11종(콧노래 `badge_humming`·휴식 `badge_idle` 포함 — 6.4 P26 확정, 3단계 임시 키 `hum`·`zzz`는 쓰지 않음)(7회차-4 P26), 점 4종 `dot_working`·`dot_done`·`dot_calling`·`dot_error`(GLOSSARY §2) |
| `ui.json` | v2 키 개정 | `band.avatar_size`, `band.badge_size`, `band.off_duty_alpha`, `band.bar_scope_default`(`sessions_only`\|`everyone`), `band.label_source_default`(~~`session_name`~~ `title`\|`folder` — 7회차-4 P23), `band.tooltip_default`(bool). **삭제**: `band.rig_scale`·`band.rig_playback`·`band.low_fps`(띠 리그 없음), `overlay_default`(R13-48) | `avatar_size` 70(R13-37·ART §5), `bar_scope_default` `sessions_only`·`label_source_default` ~~`session_name`~~ `title`(GAME_DESIGN R13-48·49 PM 가정, GLOSSARY v0.3 값 이름)(7회차-4 P23), 나머지는 데이터 |
| `timing.json` | v2 키 개정 | `off_duty_card_min`(구 `off_duty_overlay_min` 개명 — SPEC F20), **삭제** `notify_cooldown_sec`(R13-46 — SPEC F20 901 "데이터에 없어야") | `off_duty_card_min` 10(SPEC F13 689) |
| `timing.json` `save` | 키 추가 | `save.retry_sec`(저장 실패 재시도 간격) | 데이터 |
| `characters.json` | v2(2단계) 그대로 | 초상 경로는 규칙(아래)이라 키를 두지 않음, 널 틴트 = `null_character.tint` | — |
| `hook_mapping.json` | v2 키 추가 | 동작 `meta_only`(SessionStart), StopFailure 행(6.4 P22) — 4단계: 그 행의 동작 `turn_end_error`(완료 없는 턴 마감 + `error`, F1 4단계·6.4 P27 제안 기준)(7회차-4 P22) | — |
| `timing.json` | 4단계 키 추가(7회차-4 R13-52) | `handshake_wait_sec`(세션 악수 대기 시간), `activity_match_sec`(활동 대조 허용 시간) — SPEC F20 13회차의 두 항목. 교차 검증(R13): 둘 다 > 이벤트 감지 폴링 주기 | 값은 데이터만 소유 — 문서에 근거 수치가 없어 6.4 P28(7회차 PM P2 관례) |
| `strings.ko.json` | 키 추가·삭제(F24) | 추가: `ui.issue.*`(종류별 요약·조치 ~~3~~ **5**(폴더 열기·다시 시도·기본값으로 복구·훅 다시 설치·설정 열기 — 4단계 R13-52, 7회차-5 검토 T8)·해결됨·로그 폴더 열기·"문제 N건 보기"), `ui.exit.save_failed_confirm`·버튼 2, `ui.band.tool_running`("`{tool}` 실행 중" 꼴)·`ui.band.subagent_wait`·`ui.band.row_label`·`ui.band.row_fallback`("하위 `{n}`"), `ui.band.idle`("휴식"), 메뉴 `ui.menu.tuck_away`·`ui.menu.on_leave`·`ui.menu.return_from_leave`·~~`ui.menu.talk`~~(6단계: 만들지 않음 — 7회차-6 R13-66), 설정 `ui.settings.bar_scope*`·`ui.settings.label_source*`·`ui.settings.tooltip`. 삭제: `ui.tray.notice`·`ui.tray.save_failed`·`ui.settings.overlay` | 문구는 플레이스홀더(R10) |
| `strings.ko.json` | 5단계 키 추가(7회차-5 검토 T7·T8, SPEC F13·F16) | `ui.hint.pre_install_session`(띠 옆 1회성 안내 — 룰 팩 아님), `ui.settings.hook_silent_none`·`ui.settings.hook_silent_open`(`{n}`)·`ui.settings.hook_check_guide`(설정 창 훅 탭), `ui.band.overflow_line`(`{state}`·`{n}` — "+N" 툴팁), 응답 창 요청자는 기존 `ui.band.row_fallback` 재사용. 4단계 키 `ui.issue.hook_silent_install`·`_handshake`·`_activity`·`ui.issue.pre_install_hint`와 조치 2개(`ui.issue.action.reinstall_hooks`·`ui.issue.action.open_settings` 꼴)도 이 파일 | 문구는 플레이스홀더(R10) |
| `ui.json` | 5단계 키 추가(7회차-5 R13-60) | `band.gauge_width`·`band.gauge_color`(남은 시간 게이지 선) | 데이터만 소유(7회차 PM P2 관례) |
| `ui.json`·`timing.json` | ~~5단계 키 추가 — 반응 표시(7회차-5 R13-64)~~ **[7회차-6 폐기 — R13-66, 대체 = 없음: `reaction_popup.icons`·`reaction_popup_sec`과 그 교차 검증은 만들지 않는다]** | `ui.json` `reaction_popup.icons`(`ReactionKind` 7값 → 말풍선 아이콘 키, ART §5 "반응 표시" — 새 그림 없음), `timing.json` `reaction_popup_sec`(표시 시간). 교차 검증(R13): `icons`에 7값 모두 존재 | 값은 데이터만 소유(7회차 PM P2 관례 — 현행 코드는 연대기 자막 표시 시간을 빌려 쓰나(`BandWindow.xaml.cs:115`) 반응 표시는 전용 키) |
| `characters.json` | 5단계 — ① 범위 명시(7회차-5 검토 b5) | v2의 `null_character.tint`는 **① I1이 넣는다**(필수 키). 행별 `tint`는 v2 스키마에서 선택 키로 두고 값은 ②에서 채운다(스키마 버전을 두 번 올리지 않음). 같은 방식으로 `ui.json` v2의 `dorm.*`·`timing.json` v2의 `time_of_day`·`dorm_highlight_sec`도 ②에서 채우는 선택 키 | — |
| `ui.json` | 6단계 — 세로 띠(① I1)(7회차-6 R13-65) | `band.card_width`(구 `band.cell_width` — 이름만), `band.card_height`(구 `band.height` — 뜻이 "가로 띠 전체 높이"에서 "카드 한 장의 세로 칸"으로 바뀌어 이름을 바꿈), 추가 `band.row_height`(트리 행), `band.hud_row_height`(HUD 한 줄). ~~`band.snap_distance`는 그대로(좌·우 변에만 씀)~~ **`band.snap_distance` 폐기**(후속 3 확인 — 띠는 오른쪽 가장자리 전용이라 x가 늘 고정되고 위아래 이동은 아래 변 clamp만 해 스냅할 변이 없다. "가장자리로 되돌아가는 거리" 같은 다른 쓰임도 설계에 없다. 키·`BandLayoutConfig.SnapDistance`를 만들지 않는다)(7회차-6 검토) | 값은 데이터만 소유(7회차 PM P2 관례 — ART v0.5에 띠 치수 표가 없고, 종전 `band.height` [기본값 96]은 가로 띠 높이라 카드 칸 값으로 옮겨 쓰지 않는다) |
| `strings.ko.json` | 6단계(① I1)(7회차-6 R13-66) | `ui.menu.talk`는 만들지 않는다(어떤 메뉴에도 말 걸기 항목이 없음 — F22 6단계). 띠 메뉴의 휴식 머리글은 기존 `ui.band.idle` 재사용 | — |
| `ui.json`·`timing.json` | 6단계 후속 — 띠 집어넣기·빼꼼 알림(① I1)(7회차-6 R13-72·73) | `ui.json`: `band.handle_width`·`band.handle_height`(손잡이 DIU), `band.stow_anim_ms`(집어넣기·꺼내기 슬라이드), `peek.slide_ms`(빼꼼 알림 슬라이드), `peek.max_bubble_width`(라벨이 길면 줄바꿈하는 폭 — 자르지 않음). `timing.json`: `peek_period_sec`(주기), `peek_show_sec`(나와 있는 시간) — SPEC F20 16회차 후속 27행 "빼꼼 알림의 주기와 나와 있는 시간". 교차 검증(R13): `0 < peek_show_sec < peek_period_sec`, 나머지 > 0. **`ui.json` `drag.threshold`는 ① I1로 앞당긴다**(띠 끌기 축 판정이 숙소 창과 같은 키를 씀 — 5a R52·R56) | `peek_period_sec` **15**(GAME_DESIGN §0-73 사용자 보충 "주기 기본 15초"), 나머지는 데이터만 소유(7회차 PM P2 관례) |
| `ui.json`·`timing.json` | 6단계 — 끌어서 옮기기(② I1)(7회차-6 R13-69)(후속: `drag.threshold`는 위 행대로 ①에서 생김) | `ui.json` `drag.threshold`(클릭/끌기 판정 거리, DIU — 숙소 창·[1.5차] 바탕화면 공용, 5a R52), `timing.json` `drag_linger_sec`(일하는 중·호출 중 캐릭터가 놓인 자리에 머무는 시간, 5a R53) — SPEC F20 16회차 두 항목. 교차 검증(R13): 둘 다 > 0 | 값은 데이터만 소유(7회차 PM P2 관례 — 문서에 근거 수치 없음) |
| `dorm.json` | v2 6단계(② I1)(7회차-6 R13-67·68) | `geometry` 기본값 `{tile: [96, 48], wall_height: 192, wall_row_px: 64}`(ART v0.5 D7 표 — 2단계 128×64 대체), `grades[].door = {col}`(뒷벽 1개·1열 × 3행, `wall` 삭제), `start_layout = {floor: [{def_id, x, z, flipped}], wall: [{def_id, col, row}], wallpaper: <def_id>, floor_surface: <def_id>}`. 교차 검증(R13): `door.col` < 1등급 W, 모든 등급 `door.col` 같음(P15), `start_layout` 배치 규칙·넉넉함 | ART D7(치수는 PM 제안·데이터 기본값 — ART §9-16 재확인) |
| `furniture.json` | v2 6단계(② I1)(7회차-6 R13-67) | 행의 `rotatable` 삭제, `sprite = {file, height, flippable, overlay}`(+ 표면 `variants`) — `sprite.dirs`·`sprite.flip`이 있으면 스키마 실패(ART §7), `points[].dir` ∈ {`left`, `right`}, 벽 장식 `cells` = 뒷벽 n열 × m행. 현행 id(`desk_basic`·`bed_basic`·`desk_wood`·`sofa`·`beanbag`·`plant`)는 유지(ART §4b) | `flippable` 기본값은 ART §4b 분량표("뒤집기 ○/×" — ART §9-17 재검토) |
| `poses.json` | v2 6단계(② I1)(7회차-6 ART v0.5) | `required`에 `carried` 추가(9), 대체 사슬 `carried → stand`, 방향 표기는 좌·우만 | ART §3c |
| `sheet.json`(에셋) | v2 6단계(7회차-6 ART v0.5) | `dirs` 키 = `right`·`left`만(`sw`·`nw`·`ne`·`se` 거부), v1 `row` → `dirs.right` | ART §6 |

- **초상 경로 규칙**(SPEC F20 "캐릭터×스킨 초상 1장"): 코드 규칙 `assets/characters/<char_id>/<skin_id>/portrait.png` → `default` 스킨 → 플레이스홀더(F13 "세션 아바타"). 경로 문자열은 `Data.PortraitPaths.For(charId, skinId)` 한 곳에서 만든다(ART §5·§6 경로와 같음).
- **교차 검증(R13) 추가**: `badges.json`의 아이콘 키가 `assets/ui/`에 없으면 **오류가 아니라** 플레이스홀더(그림 0장 진행 — ART §6), `when.state`는 F1 6종만, 마지막 규칙은 조건이 비어 있어야 함, `dots` 4키 모두 존재. `ui.band.*_default` 값이 각 열거값 안.
- TA20-6(7회차-3 SPEC F20): 사용자 `badges.json`에서 permission 행의 `icon`을 바꾸고 재시작하면 코드 수정 없이 "!" 카드 배지가 바뀐다. 마지막 행에 조건이 있으면 교차 검증 실패 → 내장 + `DataFile` 앱 이상 1건.
- TA20-7(7회차-3 SPEC F20): 내장 `timing.json`에 `notify_cooldown_sec` 키가 없고 스키마가 그 키를 거부한다. `bar_scope_default`·`label_source_default`·`save.retry_sec`·`off_duty_card_min`이 데이터에 있다.
- TA20-8(7회차-5 검토 T3·b5): 사용자 `timing.json`의 `handshake_wait_sec` 또는 `activity_match_sec`가 `poll.events_sec` 이하이면 교차 검증 실패 → 그 파일은 내장으로 + `DataFile` 건 1건. `ui.json`에 `band.rig_scale`이 없어도 교차 검증이 통과한다(R13에서 삭제). 사용자 `characters.json`에서 `null_character.tint`를 빼면 스키마 실패 → 내장 + `DataFile` 1건이고 널 아바타는 내장 틴트로 그려진다.

