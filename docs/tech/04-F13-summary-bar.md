### F13. 요약 띠(구 띠 UI)

**7회차 요약 띠 재설계**(SPEC 9·10회차 F13, GAME_DESIGN §2·§2b — 구현 1순위 ①). 아래 6회차 본문 중 **유지**는 창 형태(투명·항상 위·작업 표시줄 숨김·
`WS_EX_TOOLWINDOW`·`ShowActivated=false`·`ShutdownMode`), 클릭 통과(M7), 트레이(메뉴·숨김·복귀), 말풍선 표(R20), 퇴근 오버레이 판정, 사운드 금지다. 방·슬롯
레이아웃, 크기 공식, 정수 배율·최근접 확대, `BodyLayout` 구역 배정, 표시 순서(O), 6아이콘 우클릭 메뉴, 스프라이트 규격은 각 항목 앞에 폐기 표시를 달았다(7회차 SPEC F13).

**7회차 3단계 — 세션 카드 모델**(SPEC 11·12회차 F13, GAME_DESIGN R13-37~49 — 구현 1순위 ①의 본문. 아래 1단계 "세션 칸 모델"과 다르면 이 블록이 이긴다)(7회차-3 R13-37):

*명칭 대응표*(GLOSSARY v0.2 → C#. 1단계 이름은 구현 전이므로 새 이름으로 바꿔 짓고, 문서의 1단계 문장에 남은 옛 이름은 이 표로 읽는다)(7회차-3 R13-42):

| GLOSSARY | C# | 1단계 이름 |
|---|---|---|
| 세션 카드 `session_card`, 휴식 카드 `idle_card` | `sealed record SessionCard(CardKind Kind, string? Sid, string? CharId, bool IsNull, UnitState? State, long StateSinceMs, string BadgeKey, string Label, string? FolderLabel, int? HostPid, bool Calling, bool Translucent, CardEffect? Effect, IReadOnlyList<SubagentRow> Rows, PortraitRef Portrait, long? DecisionDeadlineMs = null, string? CallAid = null)`(5단계: `DecisionDeadlineMs` = 남은 시간 게이지 R50의 마감 시각 — 1단계 `SessionCell.DecisionDeadlineMs`가 옮겨 온 것, `CallAid` = 호출 대상 요청 R47(7회차-5 R13-57·60)), `enum CardKind { Session, Idle }` | `SessionCell` |
| (카드 목록 생성) | `Core.Layout.SessionCards.Build(BandModel, long nowMs, BandLayoutConfig, CardContext) -> BandCards`, `BandCards(IReadOnlyList<SessionCard> Visible, int OverflowCount, HudModel Hud, IReadOnlyList<KeyValuePair<string, int>>? OverflowStates = null)`(5단계 — "+N" 툴팁, 7회차-5 SPEC F13) | `SessionCells.Build`, `BandCells` |
| 남은 시간 게이지 `deadline_gauge` | `SessionCard.DecisionDeadlineMs` + `Core.Control.DeadlineGauge.Fraction`(5a R50) → App `BandRenderer`(배지 둘레)·`ResponseWindow`(창 안)(7회차-5 R13-60) | 남은 시간 고리 |
| 설치 전 세션 안내 `pre_install_hint` | `HookSilenceView.PreInstallHint` → 띠 옆 1회성 안내(`strings` `ui.hint.pre_install_session`, 기록 id `pre_install_session`) + 정보 탭 한 줄(`ui.issue.pre_install_hint`)(7회차-5 검토 T7) | — |
| 훅 미설치 `hook_not_installed`(GLOSSARY v0.6) | `HookStatus.NotInstalled`(5a R49) — C# 이름 유지(7회차-5 R13-62) | — |
| 설치 깨짐 `hook_broken`(GLOSSARY v0.6) | `HookInstaller.IsBroken(status) == true` = `HookStatus` ∈ {`SettingsUnreadable`, `Disabled`, `Partial`, `ExeMissing`, `EventsDirUnwritable`, `SelftestFailed`}(5a R49)(7회차-5 R13-62) | "설치했는데 깨짐" |
| 1회성 안내 `hint`(표시 기록 `hints_shown`)(GLOSSARY v0.6) | 기록 id 문자열(접두사 없는 snake_case — 5a R18 v3 5단계), 띠 옆 표시 = App `BandWindow`의 1회성 안내 경로(보류 집합 포함)(7회차-5 R13-62) | 1회성 힌트 |
| 호출 대상 요청 `call_target`(GLOSSARY v0.6) | `SessionCard.CallAid`(5a R47)(7회차-5 R13-57) | — |
| 연대기 자막 `chronicle_caption`(GLOSSARY v0.6) | `ChronicleText`(피드) → `SubtitleQueue`(숙소 창 소유 인스턴스)(F11 5단계)(7회차-5 R13-61) | 자막 |
| ~~반응 표시 `reaction_popup`(GLOSSARY v0.6)~~ **[7회차-6 폐기 — R13-66(GLOSSARY v0.7 폐기 행), 대체 = 없음(반응은 숙소 창·바탕화면 몸의 반응 포즈·말풍선만 — F9·F21)]** | ~~`Core.Layout.ReactionPopupModel.Build` → `ReactionPopupView` → App `ReactionPopup`(WPF `Popup`)(5a R51)(7회차-5 R13-64)~~ 만들지 않는다(7회차-6 R13-66) | 반응 말풍선 |
| ~~띠 쪽(세로 띠가 화면 왼쪽·오른쪽 중 어디에 있는가 — GLOSSARY 항목 아님, 내부 값)~~ **[7회차-6 폐기 — R13-72 오른쪽 가장자리만, 대체 = 없음(항상 오른쪽)]** | ~~`enum BandSide { Left, Right }` ← `Core.Layout.BandPlacement.SideOf`(5a R55)(7회차-6 R13-65)~~ 만들지 않는다 | — |
| 띠 집어넣기 `bar_stow`·손잡이 `stow_handle`(GLOSSARY v0.8) | `SaveSettings.BandStowed`(세이브 `settings.band_stowed`), `Core.Layout.BandStow.Decide`(5a R56) → App `BandWindow`(슬라이드)·`StowHandleWindow`(손잡이 창)(7회차-6 R13-72) | 접기(≠ `tuck_away`) |
| 빼꼼 알림 `peek_alert`(GLOSSARY v0.8) | `Core.Layout.PeekModel.Build` → `PeekView`(5a R57) → App `PeekWindow`(7회차-6 R13-73) | 토스트 |
| 개명 `rename`(GLOSSARY v0.8 — 캐릭터 표시 이름을 바꾸는 지목 행동, 세션 라벨과 무관) | `CommandKinds.Rename` → `CharacterSim.Rename`(R7 `DisplayNames.Validate`) → `CharacterView.DisplayName`, 입력 창 `Dialogs/RenameDialog`. 세션 라벨(`LabelResolver`, R41)은 이 값을 쓰지 않는다(휴식 카드 라벨·명단 이름만 표시 이름)(7회차-6 R13-66) | 이름 바꾸기 |
| (세로 띠 쌓기·넘침 계산) | `Core.Layout.BandStack.Arrange` → `BandStackResult`(5a R55, 5.2)(7회차-6 R13-65) | "+N" 폭 식 |
| 턴 마감 `turn_close`(GLOSSARY v0.6) | `SessionTracker.EnterHumming(…, completed)` 1회 = `ChangeKind.TurnEnd`(정상 종료면 `completed = true` → `TurnCompleted`도) — StopFailure·인터럽트는 `completed = false`(F1 4단계, R39)(7회차-5 R13-62) | 턴 종료 |
| 카드 정렬 | `Core.Layout.CardOrder : IComparer<SessionCard>`(5a R21) | `CellOrder` |
| 완수 효과 `complete_effect` | `CardEffect(string Kind, long StartMs, long UntilMs, long BaseStateSinceMs)` | `CellEffect` |
| 세션 아바타 `session_avatar` / 초상화 `portrait.png` | `PortraitRef(string? CharId, string SkinId, bool GrayTint)` → App `AvatarRenderer` | (몸 렌더러 `IBodyRenderer` — 띠에서는 폐기) |
| 상태 배지 `status_badge` | `SessionCard.BadgeKey`(= `badges.json`의 아이콘 키) ← `Core.Layout.BadgeResolver.Resolve`(5a R40) | 말풍선(R20) |
| 세션 라벨 `session_label`, 라벨 내용 설정 `label_source` | `SessionCard.Label` ← `Core.Layout.LabelResolver`(5a R41), `enum LabelSource { Title, Folder }` ↔ `title`/`folder`(GLOSSARY v0.3 — 구 `SessionName`/`session_name`, 6.4 P23 확정)(7회차-4 P23) | 오버레이 |
| 세션 툴팁 `session_tooltip` | `Core.Layout.TooltipModel.Build(SessionCard, BandModel, long nowMs) -> TooltipView`, App `SessionTooltip`(WPF `Popup` — ~~6단계: 띠 쪽의 반대편에 뜸, `BandSide`~~(7회차-6 R13-65) 후속: 항상 카드 왼쪽, `BandSide` 없음(7회차-6 검토)) | — |
| 하위 트리 `subagent_tree`·트리 행 `subagent_row`·상태 점 `status_dot`·행 라벨 `row_label`·펼침 토글 `tree_toggle` | `SubagentRow(string Aid, int UnitNumber, RowDot Dot, string Label, bool Calling)`, `enum RowDot { Working, Done, Calling, Error }` ↔ `dot_working`/`dot_done`/`dot_calling`/`dot_error`, ~~App `SubagentFlyout`~~ → 띠 창 안 흐름 패널(`BandRenderer`가 카드 아래에 그림 — 별도 창·`Popup` 없음)(7회차-6 R13-65) | n호기 칸 |
| 호출 강조 `call_highlight` | `SessionCard.Calling` → `call_ring` 테두리 | 호출 칸 강조 |
| 넘침 표시 `overflow_chip` | `BandCards.OverflowCount` | "+N" |
| HUD 축약 `bar_hud`·앱 경고 아이콘 `app_warning`·접힌 수 표시 `tucked_chip` | `HudModel(long Balance, int CallingCount, int WarningCount, int TuckedCount, bool Locked)` | HUD 축약 |
| 잠시 치우기 `tuck_away` | `Core.Layout.TuckState`(5a R38) | — |
| 띠 표시 범위 `bar_scope` | `enum BarScope { SessionsOnly, Everyone }` ↔ `sessions_only`/`everyone` | 6.4 P1 |
| 휴직 `on_leave` | `SaveModel.OnLeave`(캐릭터 id 집합), `CommandKinds.OnLeave` | — |
| 트레이 아이콘 배지 `tray_badge` | `enum TrayBadge { None, Asking, Permission, Warning }` ← `TrayNotices.Badge`(5a R28) | 트레이 배지 |
| 토큰 링 `token_ring` | (1차 필드 없음 — 렌더러가 아바타 둘레에 링 자리 여백만 둔다, SPEC F13 674) | — |

- **카드 구성원**(5a R37, 7회차-3 R13-49): ① **세션 카드** = 열린 세션마다 1장(메인 호기 기준 — n호기는 카드가 아니라 트리 행, R13-44), 널 세션 포함. ② **퇴근 카드** = `BandModel.RecentlyClosed`(라이브 `Closed`만, 기존 규칙)의
  세션마다 1장, `Translucent = true`, `timing.off_duty_card_min` [기본값 10](SPEC F13 689 — 1단계 키 `off_duty_overlay_min`의 개명) 동안. 같은 sid가 다시 열리면 즉시 제거(기존 `RecentlyClosed` 규칙 — 플러그 카드 포함, R13-40 — 카드 두 장 방지, 7회차-5 R13-62 확인). ③ **휴식 카드** =
  `bar_scope == Everyone`일 때만, 명단에서 고아·`on_leave`가 아니고 세션 카드·퇴근 카드가 없는 캐릭터마다 1장(`State = null`, `BadgeKey` = 휴식). ④ **온보딩 예외** = 온보딩을 마친 뒤 `settings.hints_shown`에 `onboarding_idle_card`가 없는 동안 미쿠(명단 첫 캐릭터)의
  휴식 카드 1장을 `bar_scope`와 무관하게 보이고, 첫 `Opened`(어느 세션이든)에서 그 id를 기록해 끝낸다(SPEC F16 808 — 재시작해도 첫 세션 전이면 유지). ⑤ **휴직 캐릭터**: 휴식 카드가 없다. 단 휴직 전에 맡은 세션이 진행 중이면 그 **세션 카드는 남는다**
  (SPEC F2 225 "세션 카드도 유지" — F13 661 "카드가 없어야 한다"보다 구체적인 문장을 따름, 6.1 C25). ⑥ 위가 모두 0장이면 띠는 HUD만의 최소 폭(SPEC F13 660). 접힌 카드(R38)는 구성원이지만 `Visible`에서 빠지고 `Hud.TuckedCount`로 센다.
- **카드 상태·정렬**(5a R21 개정·R40, 7회차-3 SPEC F13): 카드의 `State` = 메인 `DisplayState ?? MainState`를 기본으로 하되 **그 세션의 어느 호기든 `permission`이면 `Permission`**, 아니면 메인이 `asking`이면 `Asking`(하위 "!"가 메인 카드를 "!"로 —
  SPEC F13 673). `Calling = State is Asking or Permission`. 정렬 = `permission → asking → working → humming → bored → off_duty → 휴식`, 같은 순위 안에서 진짜 → 널, 머문 시간 긴 순(`StateSinceMs` 오름차순), sid 서수(휴식 카드는 합류 순).
  "+N"은 정렬 끝에서부터 흡수되므로 휴식 카드가 가장 먼저 들어간다(SPEC F13 695). `StateSinceMs`는 카드 `State`가 하위 호출로 바뀌었으면 그 호기의 `StateSinceTs`다.
- **세션 아바타**(7회차-3 R13-37, ART §5): 경로 `assets/characters/<char>/<skin>/portrait.png`(skin = 명단의 `skin_id`) → 없으면 같은 캐릭터 `default` 스킨 초상 → 없으면 플레이스홀더(색 원 + 이니셜, 색은 현행 `SpriteSheets.ColorFor` 해시 — ART §5
  "플레이스홀더 = 색 원 + 이니셜"). **널 캐릭터** = `assets/characters/_base/default/portrait.png`를 `characters.json` `null_character.tint`(회색)로 틴트, 없으면 회색 원. 휴식 카드도 같은 초상. (5단계: `null_character.tint`는 **① I1 범위**다 — `characters.json` v2 스키마에서 이 키는 필수이고 내장 파일이 값을 가진다(사용자 파일에 빠지면 스키마 실패 → 내장 + `DataFile` 건). 따라서 "틴트 값 없음"은 실행 중 생기지 않으며 코드에 회색 상수를 두지 않는다. 초상 그림이 없을 때의 "회색 원"은 이 틴트 색으로 칠한 원이다(7회차-5 검토 b5)) 원형 클립 = `DrawingContext.PushClip(EllipseGeometry)`,
  크기 = `ui.json` `band.avatar_size` [기본값 70](GAME_DESIGN R13-37 "약 70×70", ART §5 "띠에서 약 70 DIU"), 테두리는 렌더러가 그린다. 이미지는 (캐릭터, 스킨)마다 한 번 디코드해 캐시한다(`BitmapImage.DecodePixelWidth` = 크기 × DPI 배율). **띠는 리그를 재생하지
  않는다** — `RigPlayer`·`IBodyRenderer`는 띠에서 쓰지 않는다(ART §3a·§9-14, 6.4 P3 폐기).
- **상태 배지**(5a R40, 7회차-3 R13-40): `BadgeResolver.Resolve(CardBadgeInput)`가 `badges.json`(F20)의 규칙 목록을 **위에서부터** 보고 처음 맞는 행의 아이콘 키를 고른다(우선순위 = 행 순서). 아이콘 그림은 `assets/ui/<key>.png`, 없으면 그 행의
  `placeholder` 글자("!"·"?"·"X" 등)를 작은 원에 WPF 텍스트로 그린다(플레이스홀더 — ART §5 아이콘이 생기면 그림). 카드 왼쪽 위, 크기 `band.badge_size`(값은 데이터만 소유 — 7회차 PM P2 관례). 퇴근 카드의 반투명 알파는 `band.off_duty_alpha`(같은 관례).
- **세션 라벨**(5a R41, 7회차-3 R13-48): `settings.label_source == title`(4단계 개명 — 구 값 `session_name`, GLOSSARY v0.3)(7회차-4 P23) → `SessionTitle`(SessionStart `session_title`, 런타임 — F15) 없으면 sid 앞 8자 / `folder` → `FolderLabel`(R8, 세션 첫 관측 cwd) 없으면 sid 앞 8자. ~~**널 캐릭터는 설정과 무관하게
  `strings` `null.name`("(미배정)")**~~ (5단계: **널 카드도 같은 `label_source` 규칙** — 널 세션이 둘 이상일 때 겉으로 구별하기 위함. "(미배정)"(`null.name`)은 세션 툴팁 머리글과 통합 메뉴 머리글에만 쓴다(7회차-5 R13-59)). 휴식 카드 = 캐릭터 표시 이름(개명 반영 — 세션이 없으므로 세션명·폴더명이 없다). 한 줄, 넘치면 WPF `TextTrimming=CharacterEllipsis`(데이터 길이 규칙 없음). 카드 겉의 글자는 이것뿐이다(상태 글자·머문 시간 없음 — SPEC F13 702).
- **세션 툴팁**(7회차-3 R13-39): 설정 `settings.tooltip`(bool, 기본값 `ui.json` `band.tooltip_default` — 값은 데이터, SPEC F20). 켜져 있을 때 카드에 마우스가 머물면 카드 **왼쪽**(6단계: 띠가 오른쪽이면 왼쪽·왼쪽이면 오른쪽 — 아래 6단계 "띠 쪽")(7회차-6 R13-65)에 `Popup`(틀 = ART §5 `tooltip_frame` 9-슬라이스, 없으면 단색 둥근 사각형).
  머리글 = 라벨 · 폴더명, 본문 = 메인이 working이고 **현재 도구 이름**이 있으면 "`<도구>` 실행 중"(문구 `strings` 키, 도구 이름만) / `SubagentWait`면 "하위 에이전트 응답 대기" / 그 외 상태 표시 명칭(`strings` `state.<id>`) + 머문 시간, 바닥글 = "일하는 중/전체"(트리 행 기준, 0이면 비움).
  (5단계: **머문 시간은 본문의 세 경우 모두에 붙는다**(항상 표시 — SPEC F13 툴팁 수용 기준, 7회차-5 검토 b4). 널 카드의 머리글은 "(미배정)"(`null.name`) · 라벨 · 폴더명(7회차-5 R13-59). 현재 도구 이름의 규칙은 5a R48)
  **현재 도구 이름의 원천**: 훅에는 도구 시작 이벤트가 없으므로(관찰 훅에 PreToolUse 없음) 트랜스크립트 `assistant` 레코드의 `tool_use` 블록 `name`(F15 허용 메타 "툴 이름" — 현행 파서가 이미 읽는 필드, 2.2 표)으로 "열린 도구"를 추적하고 같은 `id`의 `tool_result`로 닫는다.
  `TranscriptSignal`에 `SignalKind.ToolOpen`·`ToolClose`와 맨 뒤 선택 인자 `string? ToolName = null`을 더하고 `UnitStateView`에 `string? CurrentTool = null`을 더한다(가장 최근에 열려 아직 닫히지 않은 도구, 없으면 null — 그때 본문은 상태명). 입력·명령어·파일명은 툴팁 어디에도 없다(SPEC F13 669).
- **하위 트리**(5a R39, 7회차-3 R13-44·45): 행 = 살아 있는 n호기 + **완료 행**(`SubagentStop` 뒤에도 메인 `TurnCompleted`까지 남김). `SessionTracker`가 세션별 완료 목록을 런타임으로 갖고(`SessionView`의 맨 뒤 선택 인자 `IReadOnlyList<DoneSubagentView>? DoneSubagents`),
  `TurnCompleted`·세션 퇴근 때 비운다. 숙소 창의 n호기 몸은 종전대로 `UnitRemoved`에 바로 사라진다. 상태 점 = 호출(`permission`) > 오류(`Error`) > 일하는 중 > 완료. 행 라벨 = "`agent_type` · `CurrentTool` 중"(문구 `strings` 키), `agent_type`이 null·빈 값이면
  "하위 n"(n = 호기 번호), 도구가 없으면(완료 행 포함) 종류 이름만. **펼침 토글**은 행이 1개 이상일 때만 활성, 기본 접힘, 자동 펼침 없음. ~~펼침은 띠 창이 아니라 카드 아래(띠가 작업 영역 아래 절반이면 위)로 여는 별도 `Popup`(`SubagentFlyout`)이라 띠 높이가
  변하지 않는다.~~ [7회차-6 폐기 — R13-65, 대체 = 아래 6단계 "하위 트리 = 흐름 안 패널"(카드 아래로 펼쳐 아래 카드를 밀어 내리고 띠 창 높이가 는다)] 행이 0이 되면 플라이아웃을 닫는다. (5단계: 완료 행 비움 = 턴 마감 — `TurnCompleted`가 없는 마감(StopFailure·인터럽트)도 포함(R39). 같은 aid의 `SubagentStart` 재등장 = 완료 행 → 살아 있는 행(7회차-5 검토 b9). **띠 재배치**(`DpiChanged`·`DisplaySettingsChanged`·위치 복원 clamp) 때 열린 플라이아웃은 닫는다 — 앵커를 다시 계산하지 않는다(7회차-5 검토 b15) — 6단계: 플라이아웃이 없어져 이 규칙은 대상이 없다. 펼침은 재배치 뒤에도 유지(7회차-6 R13-65)) **접힘 상태는 저장하지 않는다**(SPEC F14 735 위임 답 — 기본이 접힘이고 재시작 뒤 같은 하위 에이전트가 남아 있을 가능성이 낮다. 런타임 sid 집합).
- **조작**(7회차-3 R13-38): 카드 좌클릭 = `Calling`이면 응답 창(F22), 그 외(널·휴식·퇴근 포함) **무동작**. 더블클릭 = 숙소 창(`IDormWindowHost.Open`). 좌클릭이 응답 창을 여는 카드에서만 더블클릭과의 구분이 필요하므로, `Calling` 카드에 한해 1단계의
  `GetDoubleClickTime` 지연 확정을 쓰고 그 밖의 카드는 지연 없이 두 번째 클릭만 기다린다. 우클릭 = 통합 메뉴(F22, `MenuContext.Surface = Band` — ~~말 걸기 포함~~ 6단계: 머리글 / 응답… / 터미널로 / 숙소 창에서 보기 / 잠시 치우기뿐, 지목 행동 없음(7회차-6 R13-66)). 트리 행 좌클릭 = 그 행이 `Calling`이면 그 호기의 응답 창, 아니면 무동작 / 우클릭 = 메뉴 없이 그 세션 `host_pid`로 L1.
  (5단계: `Calling` 카드의 좌클릭·메뉴 "응답…"이 여는 요청 = `SessionCard.CallAid`(5a R47 — 메인·하위 불문 그 세션에서 가장 오래 기다린 요청). `ResponseModel.Build(MenuTarget.From(card), card.CallAid, …)`이고 응답 창 머리글에 요청자(하위면 종류 이름, 없으면 "하위 n")가 보인다(7회차-5 R13-57). **①에서 숙소 창에 닿는 조작은 뼈대 호출까지만**: 더블클릭 → `IDormWindowHost.Open()`, "숙소 창에서 보기" → `IDormWindowHost.Focus(charId, now)` — ①의 구현은 호출 기록만 남기는 빈 구현이고 창은 ②(tester 기준선: ①에서는 호출 1회만 확인)(7회차-5 검토 b11))
  ~~카드·행 위 끌기는 막고 빈 곳 끌기만 띠 이동(1단계 규칙).~~(6단계 후속: 카드·행 위에서도 판정 거리를 넘으면 끌기 — 축으로 집어넣기·이동을 가름(위 "6단계 후속" 블록)(7회차-6 R13-72))
- **HUD 축약**(7회차-3 R13-47·49)(6단계: 배치는 띠 맨 아래의 세로 블록 — 아래 6단계 "HUD 세로 배치"가 이 문장의 좌우 순서를 대체, 항목·동작은 그대로(7회차-6 R13-65)): 오른쪽 끝에서 왼쪽으로 `[잠금]` `[호출 수]` `[음표 잔액]` `[⚠ N]`(앱 경고 — 미해결 0이면 없음, SPEC F13 678 "재화 잔액 왼쪽") 그리고 HUD 바로 옆 `[접힌 수]`(0이면 없음). 앱 경고 좌클릭 = 설정 창 정보 탭의 문제 목록
  (`App.OpenSettings(about: true)` + 목록으로 스크롤), 접힌 수 좌클릭 = `TuckState.Clear()`(전부 펼침). 아이콘은 ART §5 `warning`·`currency`·`lock`. 세션 0개 + 카드 0장이면 이 HUD만 남는다.
  (5단계: "HUD만"은 `sessions_only`이고 퇴근 카드·온보딩 예외 카드도 없을 때뿐이다 — R37 구성원이 0장일 때와 같은 말(7회차-5 R13-62). **"+N" 넘침 표시**: 좌클릭은 1차 **무동작**, 마우스를 올리면 WPF `ToolTip`에 숨은 카드의 상태별 수를 한 줄씩(`BandCards.OverflowStates` — R21 순, 상태 이름은 `strings` `state.<id>`, 휴식은 `ui.band.idle`, 수 0인 상태는 생략) 보인다. 형식 문자열은 `ui.band.overflow_line`(`{state}`·`{n}`)(7회차-5 SPEC F13))
- **잠시 치우기·자동 펼침**(5a R38, 7회차-3 R13-49): 키 = 진짜 캐릭터면 `char_id`, 널 카드면 `sid`. 통합 메뉴 "잠시 치우기" → `TuckState.Tuck(key)`. 자동 펼침은 **하나** — 그 키의 카드 `Calling`이 거짓 → 참으로 바뀐 스냅샷에서 해제. 그 세션이 퇴근(`Closed`)하면 해제
  (`everyone`이면 해제된 채 퇴근 카드 → 휴식 카드로 보임 — PM 보충 ⑧). ~~휴식 카드를 접은 캐릭터가 세션을 받아도 자동 펼침이 아니다(R13-49 "자동 복귀 조건은 하나").~~ (5단계 — R13-62로 뒤집힘: 접힘은 그 카드의 **현재 세션 동안만**이라 접힌 휴식 카드에 세션이 배정되면 펼치고, 접힌 널 카드가 진짜 캐릭터로 교체되면 키를 `sid` → `char_id`로 옮겨 접힘을 이어받는다. `sessions_only`로 바꿔 구성원에서 빠진 접힌 휴식 카드는 접힌 수에 세지 않는다 — 5a R38 5단계(7회차-5 R13-62)) 접힌 집합은 세이브 `tucked`(F14 v3)에 두고 바뀔 때 `MarkDirty`. 접어도 상태 판별·토큰 집계는 그대로다
  (`TuckState`는 표시층 — `SessionCards.Build`의 입력일 뿐).
- **알림**(7회차-3 R13-46): 운영체제 알림은 **0건**이다. 띠를 숨긴 동안에는 트레이 아이콘 그림만 바뀐다(`TrayBadge`, 5a R28 — 경고 > "!" > "?"). 트레이 아이콘 클릭 = 띠 복귀(현행 `ShowBandFromTray`). 띠가 보이는 동안 배지는 `None`(HUD·카드가 알린다).
  소리 없음(기존). 완수 연출·하위 "!"·앱 이상 어느 것도 풍선을 띄우지 않는다.
- **완수 연출**(7회차-3 R13-40): 띠에서는 포즈가 아니라 배지다 — `CardEffect("complete")`가 살아 있는 동안 R40이 `badge_complete`("v")를 고르고 `timing.complete_effect_sec` 뒤 콧노래 배지로 돌아간다. 상태가 바뀌면 효과는 즉시 무효(1단계 규칙 그대로).
- **텍스트 오버레이 폐기**(7회차-3 R13-48): 1단계·6회차의 "몸 아래 폴더명 · 상태명" 오버레이와 설정 `settings.overlay`·`ui.overlay_default`는 없앤다(세이브 v3 이행에서 키 삭제 — F14). 대체 = 세션 라벨(`label_source`) + 상태 배지 + 툴팁 머리글.
- **애니메이션 타이머**(7회차-3 R13-37): 띠에는 재생할 리그가 없으므로 전역 `DispatcherTimer`는 **[M24 지연 실측 대기 — 형식은 공식 문서로 확인됨]** 응답 창 남은 시간 고리(`DecisionDeadlineMs`)가 보이는 동안만 돈다. 그 밖에는 상태 변경·완수 효과 만료 시각·
  1분 경계(툴팁이 열려 있을 때 머문 시간)·창 이동 때만 다시 그린다(TA17-3 유지).
  (5단계: 타이머가 도는 조건 = **보이는 카드 중 `DecisionDeadlineMs != null`인 것이 하나라도 있거나 `Live` 응답 창이 열려 있을 때**만, 주기 1초. 마지막 게이지가 시간이 다 되어(`now ≥ DecisionDeadlineMs` → 다음 `Build`에서 null) 사라지면 멈춘다(7회차-5 R13-60))
- **남은 시간 게이지**(GLOSSARY `deadline_gauge`, 5a R50)(7회차-5 R13-60): `BandRenderer`가 상태 배지 원 둘레에 `DeadlineGauge.Fraction`만큼의 호를 **코드로** 그린다(그림 파일 없음, 아바타 테두리의 토큰 링 자리와 겹치지 않게 배지 원 바로 바깥 — 선 굵기·색은 `ui.json` 새 키 `band.gauge_width`·`band.gauge_color`, 값은 데이터만 소유(7회차 PM P2 관례, F20 5단계 행)). 값이 null이면 그리지 않고 배지만 남는다(시간이 다 됨 = 터미널에서 답해야 하는 상태). L2가 꺼져 있으면 대기 요청이 없어 항상 null. 응답 창 안의 게이지는 F22. **① 묶음에서는 L2(결정 파이프·`DecisionBook`)가 없으므로 실제 화면에서는 늘 없음** — ①의 검사는 `CardContext.DecisionDeadlines`에 가짜 마감을 넣은 단위 시험(TA13-38)으로 한다.
- **연대기 자막 없음**(7회차-5 R13-61): 요약 띠는 연대기 한 줄 자막도, 그 자리도 갖지 않는다 — 현행 `BandScene.cs:130`의 캡션(`model.Subtitles`·`model.Chat`)은 ①의 띠 재작성으로 사라지고 대체하지 않는다(2.6 5단계 행). 자막은 숙소 창에만(F11·F21 5단계).
- **1회성 안내의 보류**(7회차-5 R13-62): 띠 옆 1회성 안내(①에서는 설치 전 세션 안내 하나 — `ui.hint.pre_install_session`)는 **띠가 보일 때만** 띄운다. 띠가 숨겨졌거나 설치 안내 화면인 동안 조건이 생기면 App 런타임 보류 집합(세이브 안 함)에 넣었다가 띠가 다시 보이는 순간 띄우고, 실제로 띄운 때 `hints_shown`에 id를 기록한다(재시작하면 조건으로 다시 판단). 끌기 안내(`drag_band`) 등 룰 팩 심볼을 쓰는 안내는 ① 범위 밖(F16 5단계).
- **[7회차-6 폐기 — R13-66(띠 메뉴에서 지목 행동 제거)으로 GAME_DESIGN §0-64·6.4 P36·5a R51이 폐기됨, 대체 = 없음(띠에는 반응 표시가 없고 반응은 숙소 창·바탕화면 몸의 반응 포즈·말풍선만 — F9·F21). 아래 하위 항목(모델·뜨는 조건·바꿔 끼움·뷰·겹칠 때·클릭·사라짐·타이머·몸 포즈)과 TA13-41~43은 전부 쓰지 않는다. 현행 `_reactionArmed` 경로의 처리는 아래 6단계 블록]**
  **반응 표시**(GLOSSARY `reaction_popup`, GAME_DESIGN §0-64, 6.4 P36 확정 — 5a R51)(7회차-5 R13-64): 세션 카드(진짜 캐릭터 카드·휴식 카드 — 널 카드에는 지목 행동이 없음)의 통합 메뉴에서 지목 행동(`talk`·`snack`·`pet`·`gift`·`cheer`)을 고르면 **그 카드 옆에** 작은 표시가 잠깐 떴다 사라진다. 상태 배지·완수 효과와 무관한 별도 표시이고, R13-37의 "띠에는 포즈·말풍선이 없다"(상태 표시)는 그대로다.
  - **모델**: `Core.Layout.ReactionPopupModel.Build(Reaction reaction, string charId, long nowMs, ReactionPopupConfig cfg, Func<string, string> line) -> ReactionPopupView` — `ReactionPopupView(string CharId, string IconKey, string Line, long UntilMs)`, `ReactionPopupConfig(IReadOnlyDictionary<ReactionKind, string> Icons, int DisplaySec)`. 아이콘 = `cfg.Icons[reaction.Kind]`(데이터 `ui.json` `reaction_popup.icons` — 말풍선 아이콘 키 재사용, ART §5 "반응 표시" 행), 대사 자리 한 줄 = `line(reaction.LineKey)`, `UntilMs = nowMs + DisplaySec × 1000`(`timing.reaction_popup_sec`). 대사 원천은 호출자가 넘기는 `line` 함수라 ③에서 룰 팩으로 바뀌어도 모델은 그대로다 — **①의 `line` 함수 = 키를 그대로 돌려주는 함수(플레이스홀더)**라 대사 자리에는 `LineKey` 문자열이 보인다(`strings`의 `dialogue.*` 문장을 쓰지 않음, 5c-7d ④)(7회차-5 R13-64).
  - **뜨는 조건(사용자 행동 결과에만)**: App이 띠 메뉴에서 지목 행동 `Engine.Command`를 보내고 결과가 `Ok`일 때만, 그 직후 `Snapshot().LastReaction`·`LastReactionCharId`로 `Build`한다(현행 `BandWindow.xaml.cs:108~116`의 `_reactionArmed` 경로를 이 모델로 바꾼다 — 명령을 보낸 쪽만 무장). 숙소 창·잡담·연대기·상태 전이로는 뜨지 않는다(스스로 뜨는 알림이 아님 — 알림 규칙·트레이 배지와 무관).
  - **카드당 하나·바꿔 끼움**: App `BandWindow`가 `CharId → ReactionPopupView` 표 하나를 갖고, 같은 캐릭터의 새 반응은 이전 것을 즉시 바꾼다(남은 시간도 새로 시작). 다른 카드의 표시는 각자 유지.
  - **뷰·위치**: WPF `Popup` 1개/카드(`ReactionPopup` — 틀 = ART §5 `bubble_frame.png` 9-슬라이스, 없으면 단색 둥근 사각형, 왼쪽에 아이콘(없으면 `placeholder` 글자), 오른쪽에 대사 한 줄 WPF 텍스트 `TextTrimming=CharacterEllipsis`). 위치 = 카드 사각형 **바깥** — 띠가 작업 영역 아래 절반이면 카드 위, 위 절반이면 카드 아래(응답 창과 같은 기준), 카드 가운데에 수평 정렬, 작업 영역 안으로 clamp. 카드 사각형 밖에 두므로 그 카드의 초상·상태 배지·호출 강조·남은 시간 게이지를 가리지 않는다.
  - **겹칠 때의 우선**: ① 같은 카드의 `SubagentFlyout`이 열려 있으면(같은 쪽으로 열림) 반응 표시를 플라이아웃 바깥 끝에 붙인다 — 플라이아웃이 우선 자리 ② 세션 툴팁은 카드 **왼쪽**이라 겹치지 않는다 ③ 응답 창(같은 쪽)이 같은 카드에 열리면 반응 표시를 닫는다(응답 창 우선 — 호출 응답이 더 급함).
  - **클릭을 가로채지 않음**: 내용에 `IsHitTestVisible = false`, `Popup`에 `AllowsTransparency = true`·`Placement = Absolute`, 포커스를 받지 않음(`Focusable = false`). 이 설정으로 그 아래 창(다른 카드·바탕화면)에 클릭이 넘어가는지는 M7(클릭 통과)과 같은 방식으로 실측(6.2 M7 5단계 비고). 누를 것이 없다.
  - **사라짐**: `UntilMs` 도달, 띠 숨김(트레이 "띠 숨기기"·설치 안내 화면), 그 카드가 `Visible`에서 빠짐(퇴근 카드 제거·접기·"+N" 흡수·휴식 카드가 세션 카드로 바뀌어도 같은 `CharId`면 유지), 띠 재배치(b15와 같은 이벤트 — 닫음).
  - **타이머**: 표시마다 1회성 `DispatcherTimer`(만료 시각에 1번 깨어 닫음)이며, 전역 애니메이션 타이머를 돌리지 않는다 — 위 "애니메이션 타이머" 조건(게이지·`Live` 응답 창)에 반응 표시는 들어가지 않는다(움직임 없는 정적 표시, F17 유휴 CPU).
  - **숙소 창 몸의 반응 포즈**: 숙소 창이 열려 있으면 창이 같은 `Snapshot().LastReaction`을 읽어 평소 반응 포즈를 한다(F21 — ②의 몫). ①에서는 숙소 창이 없으므로 할 일이 없다(별도 뼈대 호출도 필요 없음).

**7회차 6단계 — 세로 띠·띠 메뉴 축소·반응 표시 폐기**(GAME_DESIGN §0-65·66, SPEC 16회차 F13·F22, GLOSSARY v0.7 `summary_bar` — 이 블록이 위 3~5단계 블록과 아래 1단계 문장보다 우선한다)(7회차-6 R13-65):
- **세로 띠 배치**(7회차-6 R13-65): 띠 창 = 폭 고정 × 높이 가변. 폭 = 카드 한 장의 폭 `band.card_width`. 위에서 아래로 `Visible` 카드를 R21 정렬 순(맨 위 = 1순위)으로 쌓고, 펼친 카드는 그 바로 아래에 하위 트리 행을 흐름 안에 그려 그 아래 카드들을 밀어 내리며, 맨 아래에 HUD 블록을 둔다. 카드 한 장의 세로 칸 `band.card_height`, 트리 행 하나 `band.row_height`, HUD 한 줄 `band.hud_row_height` — 값은 데이터만 소유한다(7회차 PM P2 관례 — ART v0.5에 띠 치수 표가 없다). 좌표·넘침은 Core 순수 함수 `Core.Layout.BandStack.Arrange`(5a R55, 5.2) 한 곳이 계산하고, `SessionCards.Build`(넘침 수 — 결과를 `BandCards.Stack`으로 싣는다)와 `BandRenderer`(그리기·히트 테스트)가 같은 결과를 쓴다.
- **넘침 = 작업 영역 높이**(7회차-6 R13-65, SPEC F13 16회차): 가용 높이 `H_avail` = 띠가 놓인 모니터 작업 영역 높이(DIU — App이 `CardContext.AvailableHeight`로 넘김). `H_avail` − HUD 블록 높이 안에 R21 순으로 카드(펼친 카드는 트리 행 포함)를 앞에서부터 담고, 다음 카드가 통째로 들어가지 않으면 거기서 끊어 남은 수 N을 "+N"으로 보인다(HUD 블록 맨 위 줄 — SPEC "띠의 맨 아래(HUD 자리)"). "+N" 줄이 생기면 HUD 블록이 한 줄 늘므로 한 번 더 담는다(최대 2회). 펼친 트리 때문에 넘치면 그 카드도 통째로 "+N"으로 간다(카드를 반만 보이지 않음 — 정렬 순이 곧 표시 우선순위, `everyone`의 휴식 카드가 먼저 흡수되는 규칙 그대로). 1단계 "+N" 폭 식 `floor((띠 최대 폭 − HUD 폭) / 칸 폭)`은 폐기.
- **[7회차-6 폐기(위 변 고정 부분) — 6.4 P37 확정(사용자, 제안과 다르게: R13-71 아래 변 고정), 대체 = 아래 "6단계 후속" 블록 "아래 변 고정"]** **창 높이 변화와 위치**(7회차-6 R13-65, 6.4 P37 [기본값]): 창 높이 = 보이는 카드 칸 + 펼친 트리 행 + HUD 블록. 높이가 바뀌면(카드 증감·펼침·접힘·HUD 줄 증감) **위 변을 고정**하고 아래로 늘거나 준다. 아래 변이 작업 영역 밖으로 나가면 표시 위치만 위로 올려 작업 영역 안에 넣는다(clamp — 저장된 `band_pos`는 바꾸지 않음, 1단계 재배치 clamp와 같은 방식). 크기와 위치는 `SetWindowPos`(물리 px) **한 번**으로 바꾼다(WPF `Height`와 위치를 따로 바꾸면 중간 상태가 그려질 수 있음 — 깜빡임은 M29 ③).
- **[7회차-6 폐기 — R13-71(기본 = 오른쪽 아래)·R13-72(오른쪽 가장자리에만 붙음, 좌우 스냅 폐지), 대체 = 아래 "6단계 후속" 블록]** **기본 위치·스냅**(7회차-6 R13-65, SPEC F13 51행): 저장된 위치가 없으면 **주 모니터 작업 영역의 오른쪽 가장자리**(띠 오른쪽 변 = 작업 영역 오른쪽 변), 세로는 작업 영역 위 변에 맞춤(6.4 P37 [기본값]). 현행 기본 위치는 왼쪽 아래다(`BandWindow.xaml.cs:377~379` — 2.6 6단계 표). 스냅은 **좌·우 가장자리만**: 놓을 때 띠의 왼쪽(오른쪽) 변이 그 모니터 작업 영역의 왼쪽(오른쪽) 변에서 `band.snap_distance` 안이면 붙인다. 위·아래 변은 스냅하지 않고 작업 영역 안으로 clamp만 한다(`BandPlacement.Snap` 6단계 — 5.2). 끌기·잠금·위치 저장 규칙은 1단계 그대로. 1차에는 가로 띠 선택지(설정 항목)가 없다.
- **[7회차-6 폐기 — R13-72: 띠는 오른쪽 가장자리에만 있어 `BandSide`·`SideOf`·왼쪽 분기가 없다, 대체 = 세션 툴팁·응답 창·1회성 안내는 항상 카드(띠) 왼쪽(아래 "6단계 후속"), 툴팁 틀은 반전하지 않음]** **띠 쪽**(7회차-6 R13-65, SPEC F13 72행): `BandPlacement.SideOf(Rect band, Rect workArea) -> BandSide` = 띠 사각형의 가로 중심이 그 모니터 작업 영역의 가로 중심 이상이면 `Right`, 아니면 `Left`. 세션 툴팁과 띠에서 연 응답 창은 `Right`면 카드 **왼쪽**, `Left`면 카드 **오른쪽**에 뜬다(위 변을 카드 위 변에 맞추고 작업 영역 안으로 clamp — F22 6단계). 띠를 옮기면 다음 표시부터 바뀐다. 툴팁 틀(ART §5 `tooltip_frame` — 꼬리가 한쪽에 있는 9-슬라이스 1장)은 꼬리가 카드 쪽을 향하도록 `Left`일 때 좌우 반전해 그린다(글자 없는 틀이라 반전 재사용 허용 — ART §1 "반전 재사용"; 글자는 반전하지 않고 틀 위에 따로 그림)[기본값].
- **하위 트리 = 흐름 안 패널**(7회차-6 R13-65 — 5단계 `SubagentFlyout` 팝업 설계를 대체. 후속: SPEC F13 16회차 후속에서 "(플라이아웃)" 이름이 지워지고 GLOSSARY v0.8 `subagent_tree`가 "띠 안에 그리며 띠가 길어짐"으로 고쳐져 이 설계와 일치. 아래 변 고정이라 펼치면 띠가 **위로** 길어진다 — 6단계 후속 블록): 펼친 카드의 트리 행은 띠 창 안, 그 카드 바로 아래에 `BandRenderer`가 같은 `DrawingVisual`로 그린다(별도 `Popup`·`SubagentFlyout.xaml(.cs)` 없음). 폭은 띠 폭 그대로라 늘어나지 않고(SPEC F13 "띠 폭은 늘어나지 않는다"), 높이 = 행 수 × `band.row_height`. 펼침 상태 = App 런타임 sid 집합(`ExpandedSids`, 세이브 안 함 — 3단계 "접힘 상태는 저장하지 않는다" 그대로)이고 `CardContext.ExpandedSids`로 `SessionCards.Build`에 넘긴다. 귀결: ① 5단계 b15("재배치 때 열린 플라이아웃을 닫음")는 대상이 없다 — `DpiChanged`·`DisplaySettingsChanged`·clamp 재배치 뒤에도 펼침은 유지되고 다시 그려진다 ② 행이 0이 되면(턴 마감·퇴근) 그 sid를 펼침 집합에서 뺀다(토글 비활성) ③ 트리 행 클릭(좌클릭 = 그 행이 호출 중이면 응답 창, 우클릭 = L1)은 띠 창의 히트 테스트(`BandStackResult`의 행 사각형)로 받는다 ④ 펼침·접힘은 창 높이를 바꾸므로 위 "창 높이 변화" 규칙과 넘침 규칙을 탄다.
- **팝업류와 재배치**(7회차-6 R13-65): 세션 툴팁(`Popup`)은 띠 재배치·창 높이 변화·카드 목록 변화 때 닫는다(마우스가 다시 머물면 다시 연다 — 앵커를 따라 옮기지 않음, b15와 같은 단순 규칙). 응답 창은 내용이 sid·aid에 묶인 별도 창이라 띠 높이가 바뀌어도 열 때의 자리에 둔다(닫지 않음 — F22 6단계). 띠 옆 1회성 안내(①의 설치 전 세션 안내 — 5단계 "1회성 안내의 보류")도 같은 쪽(띠 반대편, 띠 위 변에 맞춤)에 뜬다[기본값]. (6단계 후속: "같은 쪽" = 항상 띠 왼쪽 — R13-72(7회차-6 R13-72))
- **클릭 통과(M7)**(7회차-6 R13-65): 세로 띠는 카드·트리 행·HUD가 창을 거의 채워 투명 면적이 가로 띠보다 작다(카드 사이 여백·원형 아바타 바깥 모서리 정도). 1안(알파 0 통과) → 3안 순서는 그대로이고, 크기가 자주 바뀌는 레이어드 창에서도 통과가 유지되는지는 M7 6단계 비고·M29 ④로 잰다.
- **HUD 세로 배치**(7회차-6 R13-65, SPEC F13 71행, [기본값]): 띠 맨 아래 HUD 블록은 위에서 아래로 `[+N]`(넘침이 있을 때) → `[⚠ N]`(앱 경고, 미해결 0이면 없음 — SPEC "재화 잔액 앞") → `[접힌 수]`(0이면 없음) → `[음표 잔액]` → `[호출 수]` → `[잠금]`을 한 줄씩 둔다. 줄 수가 바뀌면 블록 높이(줄 수 × `band.hud_row_height`)가 바뀐다. 각 항목의 좌클릭 동작("+N" 무동작·툴팁, ⚠ = 정보 탭, 접힌 수 = 전부 펼침, 잠금 토글)은 3·5단계 그대로. 세션 0개·카드 0장이면 HUD 블록만 남는다(R37 그대로).
- **띠 메뉴 축소**(7회차-6 R13-66, SPEC F13 69·70행): 우클릭 = 띠 통합 메뉴 = 머리글 / "응답…"(호출 중일 때만) / "터미널로" / "숙소 창에서 보기" / "잠시 치우기"(F22 6단계 메뉴 구성). 지목 행동·애정 게이지·즐겨찾기는 없다 — **요약 띠의 어떤 경로도 지목 행동 `Engine.Command`를 부르지 않는다**(좌클릭 = 응답 창만·그 외 무동작, 더블클릭 = 숙소 창은 그대로). 휴식 카드 = 머리글 / "숙소 창에서 보기" / "잠시 치우기", 널 카드 = 머리글("(미배정)") / "응답…" / "터미널로" / "잠시 치우기".
- **반응 표시 폐기와 현행 띠 반응 경로 제거**(7회차-6 R13-66): 위 5단계 "반응 표시"는 쓰지 않는다. 현행 코드의 띠 반응 경로 — 띠 좌클릭 말 걸기(`BandWindow.xaml.cs:401~403` `BandScene.LeftClickCommand`)·띠 우클릭 `UnitMenu`(`UnitMenu.xaml.cs:93`) → `App.RunCommand`(`App.xaml.cs:194~208`) → `_band?.NoteReaction()`(`App.xaml.cs:205`) → `BandWindow._reactionArmed`(`BandWindow.xaml.cs:39·85·108~123`) → `BandScene`의 반응 포즈·대사(`BandScene.cs:101~104`) — 는 ①의 띠 재작성에서 **제거 대상**이다(대체 없음, 6.1 C43). `App.RunCommand` 자체는 남는다(상점·개명 대화상자·②의 숙소 창이 부름) — 그 안의 `NoteReaction` 호출만 없어진다. Engine의 지목 행동 명령(`CommandKinds`의 `talk`·`snack`·`pet`·`gift`·`cheer`·`rename`)과 `Snapshot().LastReaction`·`LastReactionCharId`는 ②의 숙소 창용으로 **그대로 남고** ①에서는 띠에서 부르는 곳이 없다(tester 기준선: ①의 지목 행동은 Engine 단위 시험으로만 — 5c-7d 6단계).

**7회차 6단계 후속 — 아래 변 고정·띠 집어넣기·빼꼼 알림**(GAME_DESIGN §0-71·72·73(사용자 확인·보충 포함), GLOSSARY v0.8 `bar_stow`·`stow_handle`·`peek_alert`, SPEC 16회차 후속 F13 17·18행·수용 기준 21·47·53·54·74~86행, ART §5 "손잡이·빼꼼 알림" 행(새 그림 없음) — 이 블록이 바로 위 6단계 블록보다 우선한다)(7회차-6 R13-71):
- **아래 변 고정**(7회차-6 R13-71, 6.4 P37 확정 — 제안과 다르게): 띠의 맨 아래(HUD 블록)가 제자리에 있고 카드가 늘거나 하위 트리를 펼치면 창이 **위로** 자란다(SPEC 75행). 저장 위치 = 띠 **아래 변의 높이**(세이브 `settings.band_pos = {screen_name, bottom}`, 물리 px — F14 6단계 후속). 기본 위치 = 주 모니터 작업 영역 **오른쪽 아래**(띠 오른쪽 변 = 작업 영역 오른쪽 변, 아래 변 = 작업 영역 아래 변 — 작업 표시줄 바로 위). 표시 위치 = `BandPlacement.Place(bottom, width, height, workArea)` — x는 늘 오른쪽 가장자리, 아래 변 = 저장값을 [작업 영역 위 변 + 높이, 작업 영역 아래 변]으로 clamp(띠가 높아져 위 변이 작업 영역 위로 나가면 **표시만** 아래로 내림 — 저장값 불변)(5a R55 후속). 높이가 바뀌면 창의 Top과 Height가 **함께** 바뀌므로 `SetWindowPos`(위치 + 크기) 한 번으로 바꾼다 — 따로 바꾸면 아래 변이 한 프레임 흔들린다(깜빡임은 M29 ⑤). 넘침 기준(작업 영역 높이)·쌓는 순서(위 = 1순위)·HUD 블록 맨 아래는 6단계 그대로 — 1순위 카드는 카드 수에 따라 위아래로 움직인다(사용자 결정의 귀결).
- **오른쪽 가장자리 전용**(7회차-6 R13-72): 띠는 화면 오른쪽 가장자리에만 붙는다 — 좌우 스냅·왼쪽 붙이기·`BandSide`가 없다. 세션 툴팁·띠에서 연 응답 창·띠 옆 1회성 안내는 **항상 카드(띠) 왼쪽**(화면 안쪽)에 뜬다(SPEC 74행, F22 6단계 후속). 툴팁 틀은 반전하지 않는다. 다중 모니터에서는 띠가 놓인 모니터(저장 `screen_name`, 없으면 주 모니터)의 작업 영역 오른쪽 변.
- **띠 끌기 = 방향으로 가름**(7회차-6 R13-72, SPEC 78행): 카드·HUD 위 끌기도 막지 않는다(1단계 "카드 위 끌기는 막음" 폐기 — 클릭과의 구별은 판정 거리). 왼쪽 버튼을 누른 뒤 `DragGesture.Exceeds`(5a R52 — 숙소 창과 **같은 함수·같은 키 `ui.json` `drag.threshold`**를 공유한다. 이로써 이 키와 함수는 ①에서 생긴다)가 처음 참이 된 순간의 이동 벡터 (dx, dy)로 축을 **한 번** 정한다: |dx| > |dy| = 가로(집어넣기·꺼내기), 그 밖(같으면 포함) = 세로(위치 이동)[기본값 — 같을 때 세로]. 축이 정해진 뒤에는 바뀌지 않는다. 판정 거리를 넘지 않고 떼면 클릭(카드 좌클릭 규칙 그대로). 결과는 Core 순수 함수 `Core.Layout.BandStow.Decide(BandStowInput) -> StowAction`(5a R56): 꺼낸 상태에서 가로·dx > 0 → `Stow`, 가로·dx < 0 → `None`, 세로 → 잠금이 꺼져 있으면 `Move`(아니면 `None`); 집어넣은 상태(손잡이·빼꼼 알림 위 끌기)에서 클릭(손잡이) 또는 가로·dx < 0 → `Unstow`, 세로 → `Move`(손잡이를 가장자리를 따라 옮김, 잠금이면 `None`), 가로·dx > 0 → `None`. 위치 잠금은 **위아래 이동만** 막는다(SPEC 54행). `Move` 동안은 커서의 세로 이동만 따라가고 놓을 때 `bottom`을 저장한다.
- **집어넣기·꺼내기의 창 처리**(7회차-6 R13-72, App): 집어넣으면 띠 창이 오른쪽으로 미끄러져 사라지고(`band.stow_anim_ms` 동안 — 그 모니터 작업 영역 오른쪽 변에서 잘라 이웃 모니터로 넘어가 보이지 않게 **창 폭을 줄이며 내용을 오른쪽으로 민다**, 끝나면 `Hide`) 별도 소형 창 `StowHandleWindow`가 가장자리에 남는다 — `WindowStyle=None`·`AllowsTransparency=true`·`Topmost`·`ShowInTaskbar=false`·`ShowActivated=false`·`WS_EX_TOOLWINDOW`·`WS_EX_NOACTIVATE`(띠 창과 같은 처리). 손잡이 크기 = `band.handle_width` × `band.handle_height`(DIU, 데이터), 세로 자리 = 띠 아래 변에 손잡이 아래 변을 맞춤(HUD가 있던 자리)[기본값]. 손잡이 창은 그린 면 전체가 불투명 픽셀이라 전부 히트 영역이고(알파 0 영역을 두지 않음 — M7 클릭 통과 문제 없음), 띠 창은 숨겨져 있어 클릭 통과 대상이 아니다. 꺼내기는 반대 순서(손잡이 숨김 → 띠 창이 미끄러져 나옴). 애니메이션 동안만 1회성 `DispatcherTimer`가 돌고(F17 — 끝나면 정지) 평소에는 타이머가 없다. 그림은 새로 없다 — 손잡이는 렌더러가 그리는 둥근 막대(ART §5 "손잡이·빼꼼 알림" 행).
- **손잡이 표시**(7회차-6 R13-72, SPEC 76·80행): 미해결 앱 이상(`AppIssueBook.UnresolvedCount > 0`)이 있거나 설치 안내 화면이 떠야 할 상태(게이트 닫힘 — 훅 미설치·깨짐)이면 손잡이에 작은 경고 표시(ART §5 `warning` 아이콘을 손잡이 폭에 맞게 축소, 없으면 플레이스홀더 "!" — 렌더러가 그림)를 붙인다[기본값]. 건수는 표시하지 않는다(꺼내면 HUD에 있음).
- **집어넣은 상태 = 띠가 보이는 상태**(SPEC 80행): 5a R28 트레이 아이콘 배지는 `None`(바뀌지 않음). 1회성 안내 보류(5단계)는 "띠가 보일 때"를 "띠가 보이고 **꺼낸 상태**일 때"로 읽는다 — 집어넣은 동안 생긴 안내는 보류 집합에 들어갔다가 꺼낼 때 뜬다(SPEC 47행). 설치 안내 화면이 뜰 일이 생기면(게이트 닫힘) 화면을 띄우지 않고 손잡이 표시만 붙이며, 꺼내는 순간 띠 대신 설치 안내 화면을 띄운다(그때 집어넣은 상태는 풀림). 트레이 "띠 숨기기"(완전 숨김)는 그대로이며 숨기면 손잡이·빼꼼 알림도 함께 숨는다. 트레이 클릭·"띠 보이기"로 복귀할 때 집어넣은 상태를 어떻게 할지는 6.4 P40 확정(PM, 제안대로) — 숨김만 풀고 집어넣은 상태는 유지(손잡이로 돌아옴). 숨기기와 집어넣기는 서로 다른 상태이고 서로를 바꾸지 않는다(트레이 왼쪽 클릭이 집어넣음만인 상태에서 불리면 무동작)(7회차-6 R13-72). 빼꼼 알림은 응답 창이 열려 있는 동안 나온 채로 있고, 응답이 끝나 호출이 풀리면 들어간다(PM 확인).
- **세이브**(F14 6단계 후속): `settings.band_stowed`(bool)·`settings.band_pos`(아래 변)·`settings.band_locked`. 집어넣기·꺼내기·이동이 끝날 때 `MarkDirty`. 재시작하면 같은 상태로 시작한다(SPEC 79행 — 집어넣은 채 시작하면 띠 창을 띄우지 않고 손잡이만).
- **빼꼼 알림**(7회차-6 R13-73, SPEC 18·81~86행, 5a R57): 표시 조건 = 집어넣은 상태 ∧ 트레이 숨김 아님 ∧ 호출 중(`Calling` — asking·permission)인 세션 ≥ 1(접힌 카드·"+N"에 흡수된 카드의 세션 포함 — 구성원 R37 전체에서 고름. 휴식·퇴근 카드는 호출이 없다). 계기는 호출뿐(턴 완료·앱 경고 아님 — 앱 경고는 손잡이 표시). 모델 = Core 순수 함수 `Core.Layout.PeekModel.Build(IReadOnlyList<SessionCard> members, PeekClock clock, long nowMs, PeekConfig cfg) -> PeekView?`:
  - **대상**: 호출 중 카드마다 R47의 호출 대상 호기(`CallAid`, 메인이면 null)가 호출 상태에 들어간 시각 `CallSinceMs`를 보고 **가장 이른 카드 하나**(세션 사이로 넓힌 "가장 오래 기다린 요청" — 5a R57). 같으면 R21 순(permission 먼저 → 진짜 → 널 → sid 서수). `OthersCount` = 나머지 호출 중 세션 수(0이면 표시 없음).
  - **내용**(SPEC 82행): 그 세션의 세션 아바타 초상(일부만 보여도 됨 — 가장자리에서 반쯤 나옴) + 알림 말풍선(ART §5 `bubble_frame` + 말풍선 아이콘 `ask`(asking) 또는 `permission` + **세션 라벨 전체** — `LabelResolver` 결과를 `TextTrimming` 없이, 말풍선 폭이 `peek.max_bubble_width`(DIU, 데이터)를 넘으면 줄을 바꿔 전부 보인다[기본값]) + 나머지 수 "+N". 널 세션이면 회색 초상, 라벨 앞에 "(미배정)"을 붙이지 않는다(카드 라벨과 같음).
  - **주기**(SPEC 85행, GAME_DESIGN §0-73 (가)): 호출이 0 → 1 이상이 되는 순간(또는 호출 중인 채 집어넣은 순간)을 주기 시작 `t0`로 기억하고(`PeekClock`, App 런타임), `(now − t0) mod (timing.peek_period_sec × 1000) < timing.peek_show_sec × 1000`이면 "나옴", 아니면 "들어감". 주기 기본값 = **15초**(GAME_DESIGN §0-73 — 값은 데이터가 소유), 나와 있는 시간은 데이터만 소유(문서 근거 수치 없음 — 7회차 PM P2 관례). 교차 검증(R13): `0 < peek_show_sec < peek_period_sec`. 대상이 바뀌어도(먼저 부른 세션이 풀림) 주기는 이어 가고 내용만 바꾼다. 호출이 모두 풀리면 즉시 들어가고 `t0`를 지운다(다시 나오지 않음). **응답 창이 열려 있는 동안은 "나옴"으로 고정**(들어가지 않음)하고, 닫힌 뒤에도 호출이 남아 있으면 주기를 이어 간다.
  - **타이머**: 호출이 없거나 집어넣지 않았으면 타이머가 없다. 있으면 `PeekView.NextChangeMs`(다음 나옴/들어감 경계)에 1번 깨는 1회성 `DispatcherTimer` + 미끄러지는 동안만(`peek.slide_ms`) 프레임 타이머. F13 "애니메이션 타이머"(남은 시간 게이지·`Live` 응답 창 조건)와 별개이고 그 조건을 넓히지 않는다(F17). 빼꼼 알림에는 남은 시간 게이지를 그리지 않는다[기본값].
  - **뷰**(App `PeekWindow`): 손잡이와 같은 창 처리(`Topmost`·`ShowActivated=false`·`WS_EX_NOACTIVATE`·`WS_EX_TOOLWINDOW`·작업 표시줄 없음 — **포커스를 가져가지 않음**, SPEC 86행), 오른쪽 가장자리에서 왼쪽으로 미끄러져 나오고 세로 자리는 손잡이 바로 위[기본값]. 소리·운영체제 알림 없음(TA13-26 정적 검사 그대로). 그린 면만 히트 영역(투명 여백은 클릭 통과 — M7과 같은 1안, 실측 M31).
  - **조작**(SPEC 84행): 좌클릭(판정 거리 안) = 그 요청의 응답 창(`ResponseModel.Build(target, view.CallAid, …)` — 카드 좌클릭과 같은 R47 대상), 응답 창은 빼꼼 알림 왼쪽에 뜬다. 끌기(가로·dx < 0) = 띠 전체를 꺼냄(`Unstow` — 빼꼼 알림은 들어감). 우클릭·더블클릭·세로 끌기는 무동작(GAME_DESIGN §0-73 "조작은 좌클릭과 끌어서 꺼내기뿐").
  - **전체 화면 앱이 앞에 있을 때**(6.4 P42 확정(PM, 제안대로 — GAME_DESIGN §0-73 ③, 바탕화면 모드의 "전체 화면이면 숨김"과 같은 원칙)(7회차-6 검토) — 판정 방법은 실측 M31): 전면 창이 그 모니터 전체를 덮는 전체 화면이면(판정은 F23 "전체 화면 감지"와 같은 식 — `GetForegroundWindow`의 `DWMWA_EXTENDED_FRAME_BOUNDS` == 모니터 사각형, 셸·우리 창 제외) 그 "나옴" 구간을 건너뛰고 다음 경계에서 다시 판단한다(게임·발표를 가리지 않게). 손잡이는 그대로 둔다.
  - **접어 둔 카드**: 접힌 카드의 세션이 호출하면 R38대로 카드가 펼쳐지고(띠 안), 집어넣어져 있으면 빼꼼 알림도 나온다(대상 후보에 접힘 여부는 상관없음).
- **소유·데이터**: I5 — `Core/Layout/{BandStow,PeekModel}.cs`(신규 — R56·R57), `Core/Layout/BandPlacement.cs`(`Place`·`DefaultBottom` — 5.2 후속), `Core/Control/DragGesture.cs`(① 신규로 앞당김 — R52), `App/{StowHandleWindow,PeekWindow}.xaml(.cs)`(신규)·`BandWindow`(끌기 축·슬라이드)·`App.xaml.cs`(트레이 숨김·게이트·보류 안내와의 연결). I1 — `Types/`의 `StowAction`·`BandStowInput`·`PeekView`·`PeekConfig`·`PeekClock`·`SaveSettings`(`BandStowed`, `BandPos` 모양), 데이터 키(F20 6단계 후속), 세이브 v3 필드(F14). 

- **[7회차-3 폐기 — R13-37·44(칸 = 몸·말풍선·글자가 아니라 세션 카드, n호기는 카드가 아니라 트리 행), 대체 = 위 "세션 카드 모델"·5a R37. 6.4 P1은 R13-43·49로 대상 없음]**
  **세션 칸 모델**(7회차 SPEC F13): 띠는 방을 그리지 않고 **호기마다 칸 1개**를 가로로 늘어놓는다. 칸 = 몸(리그 축소 재생 또는 정적 포즈) + 상태 말풍선(R20) + 폴더명 +
  상태 글자(`strings` `state.<id>`) + **머문 시간** + n호기 번호 배지 + 호출 강조 + [M24 조건부] 남은 시간 고리. 칸 목록은 Core 순수 함수
  `Core.Layout.SessionCells.Build(BandModel model, long nowMs, BandLayoutConfig cfg) -> BandCells`(5.2)가 만들고 App은 그리기만 한다. 칸 하나 =
  `SessionCell(string Sid, string? Aid, int UnitNumber, string? CharId, bool IsNull, UnitState State, long StateSinceMs, string? FolderLabel, int? HostPid,
  bool Calling, CellEffect? Effect)`. 퇴근 칸은 `BandModel.RecentlyClosed`(퇴근 오버레이 규칙 그대로, `StateSinceMs = ClosedAtMs`)에서 온다.
  배정 없는 명단 캐릭터의 칸 여부는 SPEC에 없다 — 6.4 P1(제안: 퇴근 뒤 "휴식" 칸, 폭이 모자라면 가장 먼저 "+N"에 흡수).
- **머문 시간**(7회차 SPEC F13)(5단계 읽기 주석: 이 항목과 아래 "고정 정렬"·"호출 칸 강조"·"+N"은 1단계 문장이다 — "칸"은 세션 카드, `SessionCells`·`CellOrder`는 `SessionCards`·`CardOrder`, `ui.band.dwell` 표시는 카드 겉이 아니라 툴팁·응답 창·메뉴 머리글로 읽는다(명칭 대응표)(7회차-5 검토 정보)): `StateSinceMs` = 그 호기가 현재 상태에 들어간 시각. `SessionTracker`가 `SetMain`·`SetUnit`의 `ts`(상태가 실제로 바뀐 때만)를 호기별로
  보관해 `UnitStateView.StateSinceTs`로 내보낸다(5.2). humming 진입 = `hum_base`, bored 진입 = 기준 + 1시간(R1 `Expire`가 쓰는 시각 그대로)이라 재시작 뒤 재생해도
  같은 값이 나온다. 표시 = `max(0, now − StateSinceMs)`(R6 경과 규칙)을 분 단위로 내린 값, 형식 문자열은 `strings`(`ui.band.dwell` 등 키, 문구는 플레이스홀더 가능).
  표시 문자열 갱신 주기는 1분 경계마다 1회다(유휴 CPU, 아래 애니메이션 규칙).
- **고정 정렬**(7회차 SPEC F13, 7회차 R3)(3단계: 휴식 순위 6 추가·카드 상태 정의는 위 "카드 상태·정렬"과 R21 개정 — 7회차-3 SPEC F13): 5a **R21**이 단일 원천 — 상태 순위(permission → asking → working → humming → bored → off_duty) → 같은 상태 안에서는 **진짜
  캐릭터가 널보다 앞**(SPEC F13 "같은 상태 안에서 진짜 캐릭터 뒤") → 머문 시간 긴 순(`StateSinceMs` 오름차순) → `Sid` 서수 → 호기 번호. 설정으로 바꿀 수 없고
  (`settings.sort_key`는 숙소 창 전용 — SPEC F21), 즐겨찾기 최우선 칸이 없다. 소유자 `Core.Layout.CellOrder.Compare`.
- **호출 칸 강조**(7회차 SPEC F13): `Calling = State is Asking or Permission`. 강조는 칸 테두리(ART §5 `call_ring` 9-슬라이스, 그림이 없으면 단색 테두리)로 그린다.
- **"+N"**(7회차 SPEC F13)(5단계 읽기 주석: "칸"은 카드, `ui.band.cell_width`는 카드 폭 키로 이름 그대로 쓴다. 좌클릭 무동작·툴팁은 위 "HUD 축약" 5단계(7회차-5 검토 정보))(6단계: 아래 폭 식은 폐기 — 넘침은 작업 영역 **높이** 기준, 위 6단계 "넘침"·5a R55. 키 `ui.band.cell_width`는 `band.card_width`로 이름을 바꾼다(7회차-6 R13-65)): 표시 가능한 칸 수 = `floor((띠 최대 폭 − HUD 폭) / 칸 폭)`. 띠 최대 폭 = 띠가 놓인 모니터 작업 영역 폭(DIU), 칸 폭은 데이터
  `ui.band.cell_width`(기본값은 데이터만 소유하고 이 문서는 키만 둔다(7회차 PM P2)). 정렬 순으로 앞에서부터 채우고 남는 칸 수 N을 마지막 칸 자리에 "+N"으로 보인다(정렬 순이 곧 표시 우선순위).
- **HUD 축약**(7회차 SPEC F13)(3단계: 앱 경고·접힌 수·잠금 배치는 위 "HUD 축약" — 7회차-3 R13-47): 띠 오른쪽 끝에 재화 아이콘 + 잔액, 호출 수(= `Calling` 칸 수, 잘린 칸 포함). 상점·충원·설정 진입점은 트레이 메뉴와 숙소 창 HUD로 옮긴다
  (SPEC F21 HUD). 6회차 "진입점" 항목의 HUD 아이콘 4개는 폐기.
- **치수·배율**(7회차 ART D5)(3단계: 띠에서 리그를 돌리지 않으므로 `band.rig_scale`·`band.rig_playback`·`band.low_fps` 키는 삭제하고 아바타 크기 `band.avatar_size` [기본값 70]로 대체 — 7회차-3 R13-37)(6단계: 세로 띠라 "띠 높이"는 고정값이 아니다 — `band.height`[기본값 96]는 `band.card_height`(카드 한 장의 세로 칸, 값은 데이터만 소유 — 종전 96은 가로 띠 전체 높이의 기본값이라 옮겨 쓰지 않는다)로 바꾸고 `band.row_height`·`band.hud_row_height`를 더한다(F20 6단계)(7회차-6 R13-65)): 띠 높이 [기본값 96], 리그 배율 [기본값 0.5](ART §0 D5 표·§3a), 단위는 **WPF DIU**(1x 원화 px = 1 DIU — 모니터 DPI 배율은 WPF가 곱한다, 확정(7회차 PM P11)).
  값은 `ui.json`의 `band.height`·`band.rig_scale`이 소유하고 코드에 박지 않는다(관용성 — 숫자가 바뀌면 데이터 기본값만 바뀐다). 정수 물리 배율 `P`·최근접 확대·
  "아트 1px = 물리 정수 픽셀" 규칙은 폐기하고 그림은 부드러운 보간(`RenderOptions.BitmapScalingMode="HighQuality"`)으로 그린다(M16 축소).
- **[7회차-3 폐기(몸·포즈 부분만) — R13-37·ART §9-14: 띠는 초상 아바타, 대체 = 위 "세션 아바타"·"상태 배지". `DrawingVisual` 한 장에 그리는 것은 유지]**
  **그리기**(7회차 ART D3): 띠는 `WriteableBitmap`·`ArtImage` 대신 `DrawingVisual` 하나에 칸을 그린다. 몸은 App 인터페이스 `IBodyRenderer.Draw(DrawingContext dc, BodyDrawRequest req)`
  뒤에 두고 구현 2개 — `PlaceholderBodyRenderer`(ART §6 마지막 단계: 단색 사각형 + 이니셜 + 방향 삼각형, 널은 회색 틴트 — ① 착수 즉시 사용)와 `RigBodyRenderer`
  (Core 리그 플레이어의 그리기 목록을 변환 그룹 이미지로 합성 — 1안, 2단계에서 확정). 요약 띠의 포즈는 ART §3c대로 `floor_work`(일하는 중) / `stand`(그 외) +
  완수 `complete` 1회, 방향은 `sw` 고정. 재생 정책은 ART §9-14 — **기본 = 정적 포즈(키프레임 t=0) + `complete`만 1회 재생**, 저fps 재생([기본값 6], ART §9-14 예시값)은
  데이터 스위치 `ui.band.rig_playback`(`"static"`|`"low_fps"`)로 남기고 M8 ①로 확정한다(7회차 PM P3).
- **완수 연출**(7회차 SPEC F13, 7회차 R9)(3단계: 띠에서는 `complete` 포즈·아이콘 말풍선 대신 배지 `badge_complete` — 위 "완수 연출", 숙소 창은 아래 문장 그대로 — 7회차-3 R13-40): `TurnCompleted`(F1)로 생긴 `CellEffect(Kind: "complete", StartMs, UntilMs, BaseStateSinceMs)`가 살아 있는 동안 칸은 `complete`
  포즈 1회 + ART §5 `complete` 아이콘 말풍선을 보이고, `UntilMs`(= 시작 + `timing.complete_effect_sec`, 기본값은 데이터만 소유(7회차 PM P2)) 뒤 "~♪"로
  돌아간다. 칸의 `StateSinceMs ≠ BaseStateSinceMs`가 되면(상태 전이) 즉시 버린다. 트레이 알림 없음. 말풍선 문장이 있다면 룰 팩 플레이스홀더(`<char>_complete_<variant>`)
  — 1차는 아이콘만(7회차 R10).
- **위치·잠금·스냅·저장**(7회차 SPEC F13)(~~6단계: 스냅은 좌·우 변만, 기본 위치는 오른쪽 가장자리 — 위 6단계 "기본 위치·스냅"~~(7회차-6 R13-65) 후속: 스냅·`DragMove`·`snap_distance` 없음 — 오른쪽 가장자리 전용·아래 변 고정·끌기 축 판정(R56), 잠금은 위아래 이동만 막음 — 위 "6단계 후속" 블록(7회차-6 검토)): 끌기는 기존 `DragMove()`(칸 위가 아닐 때 — 칸 위 끌기는 클릭과 구분하지 않고 막는다) 유지. 놓을 때 띠 사각형의 각 변이
  그 모니터 작업 영역의 같은 변에서 데이터 `ui.band.snap_distance` 안이면 그 변에 붙인다(기본값은 데이터만 소유(7회차 PM P2)). **잠금 토글**(HUD 축약 옆 `lock` 아이콘 — ART §5 HUD
  아이콘 "띠 잠금" — 과 트레이 메뉴 항목)이 켜지면 `DragMove`를 부르지 않는다(7회차 ART §5). 위치·잠금은 세이브 `settings.band_pos`·`settings.band_locked`(F14 v2). 모니터 변경 시
  재배치 규칙(작업 영역 clamp·없는 모니터면 주 모니터 기본 위치)은 6회차 그대로.
- **[7회차-3 폐기 — R13-46 트레이 풍선 폐지(6.4 P4 소멸, `timing.notify_cooldown_sec` 삭제), 대체 = 위 "알림"·5a R28 트레이 아이콘 배지]**
  **알림 상한**(7회차 SPEC F13, 7회차 R3): 트레이 풍선은 **permission("!") 진입 때만**, 같은 세션에 대해 데이터 `timing.notify_cooldown_sec` 안에서는 다시 띄우지 않는다
  (기본값은 데이터만 소유(7회차 PM P2)). 띠를 숨겼을 때만 띄우는 현행 조건은 유지한다(SPEC F13 수용 기준이 숨김 경우만 요구 — 보이는 띠에서도 띄울지는 6.4 P4). "?"는 풍선 없이
  트레이 배지 아이콘만. 소유자는 `App.TrayNotices`(현행 클래스 개정, 5a R28).
- **[7회차-3 폐기 — R13-38 띠 좌클릭 말 걸기 폐지, 대체 = 위 "조작"(좌클릭 = 응답 창만, 말 걸기는 메뉴)]**
  **조작**(7회차 SPEC F13·F22): 좌클릭 = "?"·"!"이면 응답 창(F22), 그 외 진짜 캐릭터는 말 걸기(`Engine.Command(talk)`), 널은 무반응. 우클릭 = 통합 메뉴(F22).
  **더블클릭 = 숙소 창 열기**(F21 — 숙소 창이 없는 ① 단계에서는 무동작, 2단계에서 확정). WPF는 더블클릭 앞에 단일 클릭을 먼저 보내므로, 칸 위 좌클릭은
  `MouseLeftButtonUp`에서 시스템 더블클릭 시간(`GetDoubleClickTime`)만큼 지연 확정하고 그 안에 두 번째 클릭이 오면 더블클릭으로 처리한다(말 걸기가 두 번 나가지 않게).
- **[7회차-3 폐기(띠의 n호기 배지·오버레이 글자) — R13-44·48: 띠의 n호기는 트리 행, 오버레이는 `label_source`로 대체, 대체 = 위 "하위 트리"·"세션 라벨". WPF 텍스트 원칙·`PixelFont` 삭제는 유지(숙소 창 n호기 배지 포함)]**
  **n호기 배지·이니셜·오버레이 글자**(7회차 ART D1): 전부 WPF 텍스트(`FormattedText`를 `DrawingContext.DrawText`로)다. `PixelFont.cs`는 ① 완료 시 참조가 0이 되면 삭제한다.
  폴더명은 R8 `FolderLabel`, 널은 "(미배정)"(오버레이를 꺼도 유지 — 6회차 그대로).
- **애니메이션 타이머**(7회차 SPEC F17)(3단계: 띠 재생 대상이 없어 조건이 위 "애니메이션 타이머"로 바뀜 — 7회차-3 R13-37): 전역 `DispatcherTimer`는 "보이는 칸 중 재생 중인 연출(`complete`) 또는 `low_fps` 재생이 있을 때"만 돈다. 그 밖에는 멈추고(TA17-3 유지),
  상태 변경·1분 경계·창 이동 때만 다시 그린다.

**창**(위임 답):
- (4회차: 스택 전환) 최상위 WPF `Window` 1개(`BandWindow.xaml`), 속성 `WindowStyle="None"`, `AllowsTransparency="True"`,
  `Background="Transparent"`, `Topmost="True"`, `ShowInTaskbar="False"`, `ShowActivated="False"`, `ResizeMode="NoResize"`.
  Alt+Tab 목록에서도 숨기기 위해 `SourceInitialized`에서 `GetWindowLongPtr`/`SetWindowLongPtr`(P/Invoke)로 확장 스타일에
  `WS_EX_TOOLWINDOW`를 더한다(`ShowInTaskbar=false`만으로 Alt+Tab에서 빠지는지는 확신이 없어 M21). PokePet과 같은 창 형태(2.4).
  주의(5회차 #11): `ShowActivated=false`는 **첫 표시에만** 효과가 있고, 좌클릭·`DragMove` 때는 띠가 활성화되어 터미널의 키보드 포커스를
  가져간다. 1차는 설계를 바꾸지 않고, `WS_EX_NOACTIVATE`를 적용했을 때 우클릭 메뉴·개명 창의 입력이 되는지를 M21에서 잰다.
  앱 `ShutdownMode="OnExplicitShutdown"` — 띠 숨김·온보딩 창 닫힘이 앱 종료로 이어지지 않게 하고, 종료는 트레이 "종료"·
  로그오프에서만 `Application.Shutdown()`으로 한다.
- **[7회차 폐기 — SPEC 9회차 F13·ART D5, 대체 = 위 "치수·배율"·"+N"]** 크기: 아트 좌표계 기준 방 높이 48px + 말풍선 여유 24px = 72px, 폭 = `16(왼벽) + 40 × 바닥 슬롯 수 + 32(문) +
  16(오른벽)`. 화면 크기 = 아트 px × 정수 배율 S(설정 2/3/4, 기본 3[기본값]). 등급이 오르면 폭이 늘어난다.
- **[7회차 유지 + 잠금·스냅 추가 — 위 "위치·잠금·스냅·저장"(7회차 SPEC F13)]** 위치: 기본 = 주 모니터 작업 영역(작업 표시줄 제외, `System.Windows.Forms.Screen.PrimaryScreen.WorkingArea` — 트레이 때문에
  `UseWindowsForms`가 이미 켜져 있으므로 추가 의존 없음, 4회차: 스택 전환)의 왼쪽 아래에 붙임(6단계: 오른쪽 가장자리·위쪽 — 위 6단계 "기본 위치·스냅", 6.4 P37(7회차-6 R13-65)). 방 배경을 왼쪽 버튼으로
  끌면 이동(`DragMove()`, 캐릭터 위가 아닐 때), 놓으면 위치를 세이브 `settings.band_pos = {screen_name, x, y}`에 저장
  (`screen_name` = `Screen.DeviceName`, x·y = 물리 px). 띠 안의 캐릭터 순서를 바꾸는 드래그는 없다(SPEC F13).
- **클릭 통과**(4회차: 스택 전환): 방 영역 밖(말풍선 여유 띠의 빈 곳, 투명 픽셀)은 클릭이 아래 창으로 지나가야 한다. 1안 =
  `AllowsTransparency=true` 창은 픽셀 단위 알파의 레이어드 창이 되어 **알파 0 픽셀은 OS 히트 테스트를 통과한다**는 WPF 동작에
  기댄다(지식 기반 — 실측 M7 유지). 1안이 실측에서 실패하면 2안 = `WM_NCHITTEST` 훅(`HwndSource.AddHook`)에서 커서 위치가
  "방 사각형 ∪ 현재 말풍선 사각형들" 밖이면 `HTTRANSPARENT`를 돌려주는 영역 기반 히트 테스트, 그것도 다른 프로세스 창으로
  통과시키지 못하면 3안 = 커서가 그 영역 밖에 있는 동안 `WS_EX_TRANSPARENT`를 토글(마우스 위치는 애니메이션 타이머 주기로 확인).
  메모(5회차 #10): `HTTRANSPARENT`는 **같은 스레드의 아래 창**으로만 메시지를 넘기고 다른 프로세스의 창(바탕화면·다른 앱)으로는
  통과시키지 않는 것으로 알려져 있으므로, 띠 아래는 대개 다른 프로세스 창이라 2안은 거의 효과가 없다 — **1안이 실패하면 사실상 3안으로 간다**.
  2안은 M7에서 확인용으로만 한 번 시험한다.
- **[7회차 부분 폐기 — ART D5: 아래 "확대 1안·2안"과 "창 논리 크기는 물리 픽셀에서 역산(정수 P)" 문장은 폐기, 대체 = 위 "치수·배율"(DIU + 부드러운 보간).
  PerMonitorV2 매니페스트·`DpiChanged`·`DisplaySettingsChanged` 재배치·`SetWindowPos` 위치 지정은 유지]**
  **DPI·모니터**(위임 답, 4회차: 스택 전환): `app.manifest`에 `<dpiAwareness>PerMonitorV2</dpiAwareness>`를 명시해 모니터별 DPI
  인식 v2로 실행한다(.NET 8 WPF의 기본 인식 수준에 기대지 않고 명시 — 실제 적용 여부는 M16). WPF 좌표는 DIU(1/96인치)이고 현재
  배율은 `VisualTreeHelper.GetDpi(this).DpiScaleX`(= dpr). 그림은 아트 해상도 `WriteableBitmap`에 그린 뒤 다음 둘 중 하나로
  확대한다 — 1안: `Image` 요소에 `RenderOptions.BitmapScalingMode="NearestNeighbor"`, `UseLayoutRounding="True"`,
  `SnapsToDevicePixels="True"`를 주고 크기를 아래 논리 크기로 지정. 2안(M16에서 1안이 열 폭 정수를 지키지 못하면): 코드에서
  아트 px마다 `P×P` 물리 픽셀을 복제한 물리 해상도 `WriteableBitmap`을 만들어 1:1(물리 = 논리 × dpr)로 표시. 어느 쪽이든 픽셀
  아트가 번지지 않는다. 창의 `DpiChanged` 이벤트(모니터 이동·배율 변경), `Microsoft.Win32.SystemEvents.DisplaySettingsChanged`
  (모니터 추가·제거·해상도 변경)에서 위치를 다시 계산해 작업 영역 안으로 clamp하고, 저장된 `screen_name`의 모니터가
  `Screen.AllScreens`에 없으면 주 모니터 기본 위치로 옮긴다. WPF `Left`/`Top`(DIU)과 WinForms `Screen`(물리 px)의 좌표계가
  다르므로 위치 지정은 `SetWindowPos` P/Invoke로 물리 px에서 한다(M16).
  **창 논리 크기는 물리 픽셀에서 역산**한다: 정수 물리 배율 `P = round(S × dpr)`, 물리 크기 = 아트 px × P, **논리 크기(DIU) =
  물리 크기 / dpr**. 이렇게 해야 소수 배율(125%·150%)에서도 아트 1px이 물리 정수 픽셀(P)에 맞는다(2회차 N17, 4회차에 DIU 기준으로
  다시 씀).
- **트레이**(위임 답, 4회차: 스택 전환): `System.Windows.Forms.NotifyIcon` + `ContextMenuStrip` 메뉴 `상점 / 숙소 / 충원 / 설정 /
  정보(크레딧) / 띠 숨기기·보이기 / 종료`. **선택 근거**: .NET 8 Windows Desktop 공유 프레임워크에 들어 있어 NuGet 패키지 추가(승인
  게이트)가 없고, App 프로젝트에 `<UseWindowsForms>true</UseWindowsForms>` 한 줄만 더하면 된다. 대안 H.NotifyIcon(WPF 네이티브
  메뉴·XAML 정의가 장점이나 패키지 추가), P/Invoke `Shell_NotifyIcon`(의존 0이나 메시지 창·아이콘 수명·재등록(`TaskbarCreated`)을
  직접 구현해야 해 코드량이 큼)은 채택하지 않는다. 주의: `UseWindowsForms`를 켜면 `Application`·`MessageBox`·`Point` 등 이름이
  WPF와 겹치므로 App 프로젝트는 `ImplicitUsings`를 끄고 WinForms 형식은 `using WinForms = System.Windows.Forms;` 별칭으로만 쓴다.
  `NotifyIcon`·`ContextMenuStrip` 이벤트는 같은 UI 스레드에서 오지만 WPF 창 조작은 `Dispatcher`를 거친다(M20).
  **[7회차-3 폐기(이 단락의 `ShowBalloonTip` 알림·`BalloonTipClicked` 문장만) — R13-46, 대체 = 위 "알림"·5a R28. 메뉴·숨김 상태 저장·클릭 복귀·배지 아이콘 교체는 유지. 메뉴 머리에 미해결 앱 이상이 있을 때만 "문제 N건 보기"(F22)]**
  ~~왼쪽 클릭 = 띠 보이기·숨기기 전환.~~ 왼쪽 클릭 = 띠 복귀(숨김 중이면 보이고 `band_hidden = false`, 이미 보이면 `ShowBand()` 재호출만 — 현행 `TrayIcon.cs:48~53` → `App.ShowBandFromTray`(`App.xaml.cs:308~327`), 위 "알림"과 같은 동작. 숨기기는 트레이 메뉴 "띠 숨기기"로만)(7회차-5 검토 정보). "띠 숨기기"는 SPEC F13 6회차가 허용한 **사용자 숨김 예외**다(2회차 L7·N16). 숨긴 동안에도
  엔진·시뮬레이션은 그대로 돌고, 어느 호기가 새로 `asking`/`permission`이 되면 `NotifyIcon.ShowBalloonTip`으로 트레이 알림(Windows
  10/11에서는 시스템 알림으로 표시되는 것으로 알고 있으며, 표시 형태와 `BalloonTipClicked` 발생 여부는 M20)
  ("미쿠 1호기 · 허락해 주세요" 형식. SPEC F15가 cwd 사용처를 오버레이·단골로 한정하므로 폴더명은 넣지 않는다)을 띄운다. 알림은 호기·상태당 1회(**7회차 개정 — 위 "알림 상한": "!"만·세션당 1회·쿨다운, "?"는 배지만**(7회차 SPEC F13)), 트레이
  아이콘 자체도 "?"/"!" 배지 아이콘으로 바꾼다. 트레이 아이콘이나 알림을 클릭하면 띠가 복귀한다. 숨김 상태는 세이브
  `settings.band_hidden`에 저장한다.
- **[7회차 폐기 — SPEC 9회차 F13, 대체 = 위 "HUD 축약"·SPEC F21 숙소 창 HUD(2단계에서 확정)]** **진입점**(위임 답): 띠 오른쪽 위 HUD에 재화 아이콘+잔액, 그 옆 아이콘 4개(상점·숙소·충원·설정). 트레이 메뉴에도
  같은 진입점. 정보(크레딧)는 설정 창의 "정보" 탭과 트레이 메뉴.
- **[7회차 폐기 — SPEC 9회차 F13, 대체 = 위 "세션 칸 모델"·5a R21]** 레이아웃: 왼쪽부터 바닥 슬롯 구역 1..N, 오른쪽 끝에 문. 벽 슬롯은 뒷벽(바닥 슬롯 위). 즐겨찾기 1칸 = 바닥 구역 1.
  위치 배정 알고리즘은 R17 하나(`AgentView.Core.Layout.BodyLayout` — I5 소유이지만 `net8.0` Core에 두어 WPF 없이 테스트 가능,
  4회차: 스택 전환).
- **[7회차 폐기 — SPEC 9회차 F13, 대체 = 위 "고정 정렬"·"+N"·5a R21. 이름 순 비교의 `CodePointComparer` 규칙은 숙소 창 정렬(SPEC F21)에서 계속 쓴다]**
  표시 가능 몸 수 = 현재 등급의 바닥 슬롯 수(C4). 넘치면 "+N" 배지. 표시 순서(O): ① 진짜 캐릭터의 메인 호기(즐겨찾기 →
  선택한 정렬 순) ② 진짜 캐릭터의 n호기(소속 캐릭터 순서 → 호기 번호 오름차순) ③ 배정 없는 몸(정렬 순) ④ 널의 1호기(널 세션
  시작 시각 순) ⑤ 널의 n호기. 잘리는 것은 뒤에서부터. "이름 순" 정렬은 표시 이름을 NFC 정규화한 문자열의 **유니코드 코드 포인트
  순** 비교(로캘 무관, 같으면 합류 순)다. C#의 `string.CompareOrdinal`은 UTF-16 코드 단위 순이라 보충 평면 문자(U+10000 이상)와
  U+E000~U+FFFF 사이에서 코드 포인트 순과 어긋나므로 쓰지 않고, `EnumerateRunes()`로 `Rune.Value`를 차례로 비교하는
  `CodePointComparer`(5a R17)를 쓴다(4회차: 스택 전환).
- 말풍선(2회차 N12)(3단계: 요약 띠에서는 상태 배지(R40)가 말풍선을 대신하고 이 표는 숙소 창·바탕화면 전용 — GLOSSARY §5 "말풍선", 7회차-3 R13-37): `ui.json`의 `bubble` 표가 상태→말풍선을 정한다. 기본 `{"working": null, "asking": "?", "permission": "!",
  "humming": "~♪", "bored": "…", "off_duty": null}`. 말풍선 그림은 `assets/ui/bubble_<키>.png`.
- **[7회차-3 폐기 — R13-48 텍스트 오버레이 폐지, 대체 = 위 "세션 라벨"(널 "(미배정)" 유지 규칙은 R41로 이전)]**
  **[7회차 개정 — ART D1: "작은 비트맵 글꼴" → WPF 텍스트, 오버레이 끄기·"(미배정)" 유지 규칙은 그대로]** 오버레이: 몸 아래 한 줄 `폴더명 · 상태명`(작은 비트맵 글꼴, 설정으로 끔). 널은 끄더라도 "(미배정)" 유지.
- **퇴근 오버레이 판정**(6회차 #37·#38, 문언 정정)(3단계: 이름은 "퇴근 카드", 키는 `timing.off_duty_card_min`, `ClosedSessionView`에 `ExitCause` 추가 — 판정 규칙은 그대로, 7회차-3 SPEC F20): `SessionTracker.View()`는 **열린 세션만** 돌려주므로 퇴근한 세션은 `SessionView`로 판정하지 않는다
  (5회차 구현 지시의 "OffDuty + LastEventTs" 판정 문언은 폐기). 퇴근 오버레이는 `BandModel.RecentlyClosed`(`ClosedSessionView(Sid, CharId, Cwd, ClosedAtMs)`)
  기준이다 — Engine이 **라이브**(`Ingest`·`Tick`)에서 생긴 메인 `Closed`만 `timing.off_duty_overlay_min` 동안 보관하고(널 캐릭터 포함, 같은 sid가 다시 열리면
  제거), 기산점은 `Closed.Ts`(임계 퇴근이면 기준 + T, `Tick` 감지 시각이 아님), 따라잡기 `Closed`는 넣지 않으며 세이브에 보존하지 않는다(재시작 뒤 오버레이 생략
  수용, `GateReopened`도 건드리지 않음)(6회차 #36·#38).
- **[7회차 폐기 — SPEC 9회차 F22, 대체 = F22 "우클릭 통합 메뉴"]** 우클릭 메뉴: 프레임 없는 팝업(WPF `Popup` 또는 `WindowStyle=None`·`Topmost` 소형 `Window` — `UnitMenu.xaml`, 4회차: 스택 전환)에 아이콘 6개(간식·개명·즐겨찾기·쓰다듬기·선물·응원)와 애정
  게이지(단계, 다음 경계까지 막대, MAX). 응원은 `working`이 아니면 비활성. 널 몸은 클릭 이벤트를 무시.
- **[7회차 개정 — ART D3, 대체 = 위 "그리기"·"애니메이션 타이머". `DispatcherTimer` 사용·`CompositionTarget.Rendering`/`Storyboard` 금지는 유지]**
  애니메이션: 포즈별 프레임 수·fps는 스프라이트 메타데이터. 전역 애니메이션 타이머는 4fps[기본값], 화면에 변화가
  없으면(모든 보이는 몸이 1프레임 포즈이고 자막·말풍선 변화 없음) 타이머를 멈춘다. 타이머는 `DispatcherTimer`(4회차: 스택 전환).
  WPF의 `CompositionTarget.Rendering`·`Storyboard` 애니메이션은 화면 갱신마다 깨어나 유휴 CPU(M8)에 불리하므로 쓰지 않는다.
- 사운드 API(`System.Media`(`SoundPlayer`·`SystemSounds`), `System.Windows.Media.MediaPlayer`·`MediaElement`, NAudio 등 서드파티)를
  참조하지 않는다(5c 정적 검사, 4회차: 스택 전환).

**[7회차 폐기 — ART D2·D3·D5, 대체 = ART_SPEC §3·§6 + 이 문서 F21 리그 플레이어·시트(2단계에서 확정). 요약 띠의 1단계 플레이스홀더는 위 "그리기"의
`PlaceholderBodyRenderer`]** **스프라이트 규격**(PM 요청 제안):
- 몸 프레임 32×32 아트 px, 투명 PNG 시트. 경로 `assets/characters/<char_id>/<skin_id>/sheet.png` +
  `sheet.json`(`{"frame_w":32,"frame_h":32,"poses":{"work":{"row":0,"frames":4,"fps":4,"loop":true}, ...}}`).
- 필수 포즈 키 4종: `work`, `wait`, `rest`, `react`. 선택 키: `sit`, `walk`, `floor_sit`, `talk`, `eat`, `pet`,
  `cheer`, `sleep`, `hum`. 선택 키가 없으면 `poses.json`의 대체 사슬(예 `hum → sit → wait`, `cheer → react`)로 필수
  키에 떨어진다.
- 널: `assets/characters/_null/default/` 같은 규격, 같은 키.
- 가구: 바닥 40×32, 벽 32×24 아트 px, `assets/furniture/<id>.png`. 말풍선·배지·아이콘: `assets/ui/`.
- 플레이스홀더: PNG가 없으면 로더가 캐릭터별 단색 사각형 + 이니셜 프레임을 생성한다(작화 전 개발 가능). 플레이스홀더
  사용 여부는 시작 로그에 남긴다.

TA(2회차 N1)
- TA13-1 **(7회차 폐기 — SPEC 9회차 F13: 방·슬롯·구역 배정 폐기, 대체 TA13-11)**(4회차: 스택 전환): `BodyLayout.PlaceBodies`는 `AgentView.Core`(net8.0, WPF 참조 불가)의 순수 정적 메서드이며, 즐겨찾기 미쿠의 1호기가 `working`이면 구역 1, `bored`이면 rest 가구 자리,
  배정 없는 몸이면 rest 가구 자리(구역 1 아님)에 놓인다. 구역 1에 책상이 없으면 `floor_sit` 포즈로 구역 1 바닥.
  시그니처는 `PlaceBodies(BandModel model, DormGrade grade, string sortKey, IReadOnlyList<FurnitureDef> furnitureDefs, PosesConfig poses)`(가구 용도·포즈 키는
  데이터에서), `BodyPlacement.Zone` = 0은 "+N" 배지, 1..N은 바닥 구역, N+1은 문(`BodyLayout.DoorZone`)(6회차 #36).
- TA13-2 **(7회차 폐기 — SPEC 9회차 F13: 널은 "같은 상태 안에서" 진짜 뒤로 바뀜, 대체 TA13-12)**: 몸 수 > 표시 가능 수일 때 결과 끝에 `+N` 1개, 널 몸은 진짜 캐릭터 몸보다 뒤.
- TA13-3 **(7회차-3 폐기 — R13-46 풍선 폐지, 대체 TA13-26·TA13-28)**(7회차 유지 — 쿨다운 조건은 TA13-16이 더함): 띠를 숨긴 상태에서 어느 호기가 `permission`이 되면 트레이 알림이 1회 발생하고, 트레이 클릭 후 띠가 보인다.
- TA13-4 **(7회차 폐기 — ART D5: 정수 배율·최근접 확대 폐기, 대체 TA13-17·M16 축소)**: 배율 125%·150% 화면에서 아트 1px의 물리 폭이 모든 열에서 같은 정수다(스크린샷 열 폭 검사. WPF 확대 1안·2안 선택은 M16,
  4회차: 스택 전환).
- TA13-5: 널 몸에 대한 좌·우클릭은 `Engine.Command`(5회차 #3)를 호출하지 않는다. (7회차 유지 — 널의 "?"·"!" 좌클릭은 응답 창을 열 뿐 `Command`가 아니다(7회차 SPEC F22).)
- (TA13-6~TA13-10은 쓰지 않는다 — `tests/AgentView.App.Tests/Tester/F13_BandTests.cs:606`이 "TA13-9/10"을 우클릭 메뉴 테스트 묶음 이름으로 쓰고 있어 번호 충돌을 피한다(7회차 SPEC F13).)
- TA13-11(7회차 SPEC F13): `SessionCells.Build`는 `AgentView.Core`(net8.0)의 순수 정적 메서드이고, 세션 2개(메인 각 1)·n호기 1개 입력에서 칸이 정확히 3개이며 각 칸에
  상태·`StateSinceMs`·폴더명(R8)·호기 번호가 있다. 방·가구·구역 좌표 필드가 없다.
- TA13-12(7회차 SPEC F13, 5a R21): 상태가 섞인 칸 목록이 permission → asking → working → humming → bored → off_duty 순이고, 같은 상태 안에서 진짜가 널보다 앞, 그다음
  머문 시간 긴 순이다. `settings.sort_key`를 바꿔도 결과가 같다. 칸 수가 표시 가능 수를 넘으면 정렬 순 앞에서부터 채우고 끝에 `+N`(N = 남은 칸 수) 1개.
- TA13-13(7회차 SPEC F13): 상태가 바뀐 틱에서 그 칸의 `StateSinceMs`는 전이 ts이고, 같은 상태에 새 이벤트가 와도 바뀌지 않는다. 앱 재시작 뒤 이벤트 재생으로 같은 값이 나온다.
- TA13-14(7회차 SPEC F13, 7회차 R9): `TurnCompleted` 뒤 `complete_effect_sec` 동안 칸 효과는 `complete`, 그 뒤 없음. 그 사이 상태가 바뀌면 다음 `Build`에서 효과가 없다.
  트레이 알림 0건.
- TA13-15(7회차 SPEC F13): 잠금이 켜진 띠에서 끌기 시도는 위치를 바꾸지 않는다. 스냅 거리 안에서 놓으면 작업 영역 변에 붙는다(스냅 판정은 순수 함수
  `BandPlacement.Snap(Rect band, Rect workArea, double distance)`로 단위 테스트). 재시작 뒤 위치·잠금이 같다. (6단계: "작업 영역 변"은 왼쪽·오른쪽 변만 — 위·아래 변 스냅은 TA13-47로 대체해 읽는다(7회차-6 R13-65)) (후속: 스냅 문장·`BandPlacement.Snap` 단위 시험은 폐기 — 잠금은 TA13-51(위아래 이동만 막음), 위치 유지는 TA13-50으로 읽는다(7회차-6 검토))
- TA13-16 **(7회차-3 폐기 — R13-46, 대체 TA13-28)**(7회차 SPEC F13): 띠 숨김 중 같은 세션이 `notify_cooldown_sec` 안에 permission에 두 번 들어가면 풍선은 1회, 쿨다운 뒤에는 다시 1회. asking 진입은 풍선 0회(배지만).
- TA13-17(7회차 ART D5)(3단계: `band.rig_scale` → `band.avatar_size`로 읽는다 — 7회차-3 R13-37): `ui.json`의 `band.height`·`band.rig_scale`·`band.cell_width`를 바꾸고 재시작하면 코드 수정 없이 띠 높이·몸 크기·칸 폭이 바뀐다(관용성). (6단계: 키는 `band.card_width`·`band.card_height`·`band.row_height`·`band.hud_row_height`·`band.avatar_size`로 읽고, 바꾸면 띠 폭·카드 칸·트리 행·HUD 줄 높이가 코드 수정 없이 바뀐다(7회차-6 R13-65))
- TA13-18(7회차 ART D1): `src/AgentView.App/**`에 `PixelFont` 참조가 0건이다(① 완료 시점, 정적 검사). (5단계 후속: 검사 시점을 **② 완료**로 옮긴다 — `SpriteSheets.cs:355~359`(플레이스홀더 이니셜)·`OnboardingWindow.xaml.cs:65~69`(방 미리보기 경유)가 ① 뒤에도 남기 때문. ① 완료 시점에는 `BandWindow*`·새 `BandRenderer.cs`·`AvatarRenderer.cs`에 `PixelFont`·`BandScene`·`BandMetrics`·`BodyLayout` 참조 0건만 검사한다(5c-7d ⓓ, 6.1 C41)(7회차-5 검토 b11))
- (3단계 공통: TA13-11~TA13-15의 `SessionCells`·`SessionCell`·`CellOrder`·`CellEffect`는 명칭 대응표의 새 이름으로 읽는다 — 7회차-3 R13-42.)
- TA13-19(7회차-3 R13-49): `SessionCards.Build` — 명단 미쿠·린·렌, 미쿠만 세션, 렌 `on_leave`: `sessions_only`면 카드 1장(미쿠), `everyone`이면 미쿠 + 린(휴식) 2장(렌 없음). 세션 0개·`sessions_only`면 `Visible` 0장이고 `Hud`만.
  온보딩 직후(`hints_shown`에 `onboarding_idle_card` 없음)면 `sessions_only`여도 미쿠 휴식 카드 1장, 첫 `Opened` 뒤 0장(재시작해도 같음). 렌이 휴직 전부터 맡은 세션이 열려 있으면 그 세션 카드는 있다.
- TA13-20(7회차-3 SPEC F13): 정렬 — permission·asking·working·humming·bored·퇴근·휴식이 섞인 입력이 그 순서, 같은 상태 안에서 진짜 → 널 → 머문 시간 긴 순. n호기 하나가 permission이면 메인이 working이어도 그 카드는 맨 앞·`Calling`·`badge_permission`. ~~폭이~~ 높이가(작업 영역 높이 — R55)(7회차-6 검토) 모자라면 휴식 카드부터 "+N".
- TA13-21(7회차-3 R13-49): `TuckState` — 접은 카드는 `Visible`에서 빠지고 `TuckedCount`가 는다. 그 세션이 asking 또는 permission이 되는 스냅샷에서 자동 해제, 퇴근(`Closed`)에서 해제(`everyone`이면 그 캐릭터는 퇴근 카드 → 휴식 카드로 보임).
  ~~접힌 휴식 카드의 캐릭터가 세션을 받아도 접힌 채다.~~ (5단계: 접힌 휴식 카드의 캐릭터가 세션을 받으면 펼쳐진다. 접힌 널 카드의 세션이 진짜 캐릭터로 교체되면 그 카드는 접힌 채이고 세이브 `tucked`가 `null_sids`에서 `chars`로 옮겨진다. `everyone`에서 휴식 카드를 접고 `sessions_only`로 바꾸면 `TuckedCount`가 1 줄고, 다시 `everyone`이면 접힌 채 돌아온다(7회차-5 R13-62)) `Clear()`는 전부 해제. 세이브 `tucked` 왕복 뒤 같은 집합. 접힌 동안에도 그 세션의 상태 전이·토큰 지급은 접지 않았을 때와 같다.
- TA13-22(7회차-3 R13-40): `BadgeResolver` — 기본 `badges.json`에서 (permission)→`badge_permission`, (asking)→`badge_asking`, (humming, error)→`badge_error`, (off_duty, unplugged)→`badge_unplugged`, (off_duty, normal)→`badge_off_duty`, (working, subagent_wait)→`badge_subagent_wait`,
  (working)→`badge_working`, (humming, complete_effect)→`badge_complete`, (humming)→`badge_humming`, (bored)→`badge_bored`, (휴식)→`badge_idle`(6.4 P26 확정 — ART §5 11종)(7회차-4 P26). 행 순서를 바꾼 사용자 `badges.json`이면 결과가 그 순서를 따른다(코드 수정 없음). 열한 경우의 키가 모두 다르다(퇴근·심심은 같은 시계 그림이어도 키가 다르고 퇴근 카드는 반투명).
- TA13-23(7회차-3 R13-48): `LabelResolver` — `title`(구 `session_name`)(7회차-4 P23) + `SessionTitle` 있음 → 그 값, 없음 → sid 앞 8자 / `folder` → `FolderLabel` / ~~널 → `strings` `null.name`(두 설정 모두)~~ 널 → 진짜 카드와 같은 결과(널 세션 2개의 라벨이 서로 다르고 어느 쪽에도 "(미배정)"이 없다 — 툴팁 머리글·메뉴 머리글에는 있다)(7회차-5 R13-59) / 휴식 → 표시 이름. 설정을 바꾸면 다음 `Build`부터 바뀌고 세이브 왕복 뒤 같다. 설정 창에 오버레이 항목이 없다.
- TA13-24(7회차-3 R13-44·45): 하위 트리 — `SubagentStart`(`agent_type = "Explore"`) 뒤 행 1개 `Working`, 라벨 "Explore · <현재 도구> 중"(트랜스크립트 `ToolOpen`), `SubagentStop` 뒤에도 행이 `Done`으로 남고 숙소 창 호기는 제거, 메인 `TurnCompleted`에서 행 0개·플라이아웃 닫힘.
  `agent_type` null이면 "하위 2". 행이 없으면 펼침 토글 비활성. ~~펼쳐도 `BandWindow.ActualHeight`가 같다.~~(6단계: 펼치면 높이가 늘고 폭이 같다 — TA13-46(7회차-6 R13-65)) 하위 permission이면 행 `Calling`·점 `dot_calling`.
  (5단계: 완료 행이 있는 상태에서 같은 aid의 `SubagentStart`가 오면 그 행이 `Working`으로 돌아오고 행 수가 늘지 않는다. StopFailure·인터럽트로 턴이 마감돼도 행 0개. 플라이아웃을 연 채 `DpiChanged`를 일으키면 플라이아웃이 닫힌다(7회차-5 검토 b9·b15)) (6단계: "플라이아웃 닫힘"은 "펼침 해제(행 0일 때)"로, `DpiChanged` 문장은 TA13-46(펼침 유지)으로 대체해 읽는다(7회차-6 R13-65))
- TA13-25(7회차-3 R13-38): 카드 좌클릭 — `Calling` 카드는 응답 창 1개, working·humming·널·휴식·퇴근 카드는 `Engine.Command` 0건·창 0개. 더블클릭은 `IDormWindowHost.Open` 1회이고 응답 창이 열리지 않는다. 트리 행 우클릭은 메뉴 없이 `TerminalJump.TryJump(host_pid)` 1회.
  (5단계: 메인 asking(`StateSinceTs` = 10)·n호기 permission(`StateSinceTs` = 5)인 카드 좌클릭 → 응답 창 `aid` = 그 n호기, 머리글에 요청자 종류 이름. 순서를 바꾸면(메인 5·하위 10) `aid` = null(메인). 메뉴 "응답…"도 같은 대상(7회차-5 R13-57))
- TA13-26(7회차-3 R13-46): 정적 검사(`PolicyTests`) — `src/**/*.cs`에 `ShowBalloonTip`·`BalloonTipClicked`·`BalloonTipText`·`Windows.UI.Notifications`·`ToastNotification` 참조 0건. `TrayIcon.Balloon` 메서드가 없다.
- TA13-27(7회차-3 R13-47·49): HUD — 미해결 앱 이상 2건이면 경고 아이콘 + "2"가 잔액 왼쪽, 0건이면 없음. 좌클릭하면 설정 창 정보 탭이 열린다. 접힌 카드가 1장 이상이면 접힌 수가 HUD 옆에 있고 클릭하면 `TuckedCount = 0`.
- TA13-28(7회차-3 R13-46·47): `TrayNotices.Badge` — 띠 숨김 + 미해결 앱 이상 1건 + permission 카드 → `Warning`, 앱 이상 0건이면 `Permission`, asking만이면 `Asking`, 띠가 보이면 항상 `None`. 운영체제 알림 호출 0건(TA13-26과 짝, 통합 테스트에서 숨긴 채 permission·앱 이상을 만들어도 `NotifyIcon`의 풍선 API가 호출되지 않음 — 가짜 `ITrayIcon`의 호출 기록).
- TA13-29(7회차-3 R13-37): 아바타 — `portrait.png`가 없는 캐릭터는 색 원 + 이니셜, 널은 `_base` 초상(없으면 회색 원)의 회색 틴트. 리그 파일(`rig.json`)을 지워도 띠의 그림이 바뀌지 않는다(띠는 리그 비의존).
- TA13-30(7회차-3 R13-39): 툴팁 — 켜짐이면 머리글(라벨·폴더명)·본문·바닥글이 있고, working + `CurrentTool = "Bash"`면 본문은 "Bash 실행 중" 문구 키로 만든 문자열이며, 합성 트랜스크립트의 `tool_use.input`에 넣은 표식이 툴팁 문자열·로그에 없다. 꺼짐이면 `Popup`이 열리지 않고 세이브 왕복 뒤 같다. (5단계: "Bash 실행 중"·"하위 에이전트 응답 대기"·상태명 세 경우 모두 본문에 머문 시간이 있다. 널 카드 툴팁 머리글에 `null.name`이 있다(7회차-5 검토 b4, R13-59))
- TA13-36(7회차-5 SPEC F13): 카드 5장·표시 가능 3장 → `OverflowCount = 2`, `OverflowStates`가 숨은 두 카드의 상태별 수(R21 순, 0 생략). "+N" 좌클릭 → `Engine.Command` 0건·창 0개. `sessions_only` + 세션 0 + 퇴근 카드 1장이면 `Visible` 1장(최소 폭 아님), 퇴근 카드가 `off_duty_card_min` 뒤 사라지면 `Visible` 0장·HUD만(R13-62).
- TA13-37(7회차-5 R13-57): `SessionCards.Build` — 메인·n호기 2개 중 호출 중 호기의 `StateSinceTs`가 가장 이른 것이 `CallAid`(메인이면 null), 같으면 메인 → 호기 번호 순. 호출 중이 아닌 카드는 `CallAid == null`. 트리 행 좌클릭은 `CallAid`와 무관하게 그 행의 aid로 응답 창.
- TA13-38(7회차-5 R13-60): `CardContext.DecisionDeadlines`에 대상 호기 마감 = now + 10초 → `DecisionDeadlineMs` 있음·`DeadlineGauge.Fraction` = 10 / `response_window_sec`. now ≥ 마감 → null(배지는 그대로). 대상이 아닌 호기의 마감만 있으면 null. `DecisionDeadlines`가 비면(L2 꺼짐) 모든 카드 null이고 애니메이션 타이머가 멈춰 있다(TA17-3과 짝).
- TA13-39(7회차-5 R13-61): 연대기 사건(가짜 `Chronicle.Record`)을 만들어도 `BandWindow`의 그리기 목록에 자막 텍스트가 없고 띠 높이가 같다. `src/AgentView.App/BandWindow*`·`BandRenderer.cs`에 `Subtitles`·`ChronicleFeed` 참조 0건(정적 검사).
- TA13-40(7회차-5 R13-62): 띠 숨김 중 `PreInstallHint`가 참이 되면 안내가 뜨지 않고 `hints_shown` 무변경, 띠를 보이게 하는 순간 1회 뜨고 `pre_install_session`이 기록된다. 설치 안내 화면 중에도 같다. 문구는 `strings` `ui.hint.pre_install_session`에서 오고 `src/AgentView.App/**`의 이 경로가 `RulePackEngine`을 참조하지 않는다(① 묶음에 룰 팩 엔진 없음).
- TA13-41 **[7회차-6 폐기 — R13-66, 대체 = TA13-48(띠에서 지목 행동 경로 0)]**(7회차-5 R13-64): 진짜 working 카드의 메뉴에서 간식 → 그 카드 옆(카드 사각형 밖)에 반응 표시 1개, 아이콘 = `ui.json` `reaction_popup.icons[normal]`, 대사 줄 = `Reaction.LineKey` **키 문자열 그대로**(예: `dialogue.snack.normal` — 플레이스홀더, `strings.ko.json`의 한국어 문장이 아님. ① — 5c-7d)(7회차-5 R13-64). `timing.reaction_popup_sec` 뒤 사라진다. 표시가 떠 있는 동안 그 자리 클릭은 표시에 걸리지 않고(App.Tests: 내용의 `IsHitTestVisible == false`), 애니메이션 타이머는 멈춘 채다. 띠를 숨기면 즉시 사라지고, 그 카드를 접어도 사라진다. 척도·애정 변화는 표시가 없을 때(숙소 창 경로)와 같다.
- TA13-42 **[7회차-6 폐기 — R13-66, 대체 = TA13-48]**(7회차-5 R13-64): 같은 카드에 쓰다듬기 → 1초 뒤 말 걸기 → 그 카드의 반응 표시는 1개이고 말 걸기 반응으로 바뀌며 만료 시각이 말 걸기 시점 + 표시 시간. 다른 카드의 간식 반응은 따로 남는다. 같은 카드의 플라이아웃이 열려 있으면 표시가 플라이아웃 바깥에 붙고, 그 카드에 응답 창이 열리면 표시가 닫힌다.
- TA13-43 **[7회차-6 폐기 — R13-66, 대체 = TA13-48]**(7회차-5 R13-64): 지목 행동 없이는 뜨지 않는다 — 숙소 창 경로의 `Engine.Command`(가짜 `IDormWindowHost`)·잡담·연대기 사건·상태 전이·완수 효과로 `Snapshot().LastReaction`이 바뀌어도 띠의 반응 표시 0개. 띠 메뉴의 간식이 재화 부족으로 `Ok == false`면 0개. 널 카드 메뉴에는 지목 행동이 없어 표시가 생길 경로가 없다. 카드 A에 간식 → 카드 B에는 표시 0개(다른 카드의 행동, SPEC F13 15회차 수용 기준 셋째 줄).
- TA13-44(7회차-6 R13-65, SPEC F13 71행·9행): `BandStack.Arrange` — 카드 4장(permission·asking·working·휴식, 펼침 없음)·`H_avail` 충분 → `CardTops`가 R21 순으로 위에서 아래(간격 = `band.card_height`), HUD 블록 위 변 = 마지막 카드 아래 변, 창 높이 = 4 × `card_height` + HUD 블록 높이. `H_avail`을 카드 2장 + HUD("+N" 줄 포함)만 들어가게 줄이면 `VisibleCount = 2`·`OverflowCount = 2`이고 휴식 카드가 먼저 흡수되며 "+N"이 HUD 블록 첫 줄이다. 데이터의 카드·행·HUD 높이를 바꾸면 결과가 코드 수정 없이 따라 바뀐다.
- TA13-45 **[7회차-6 폐기 — R13-72 오른쪽 가장자리 전용(`SideOf` 없음), 대체 = TA13-52]**(7회차-6 R13-65, SPEC F13 72행): `BandPlacement.SideOf` — 작업 영역 x ∈ [0, 1920)에서 띠가 오른쪽 가장자리면 `Right` → 툴팁 `Popup`의 오른쪽 변 ≤ 카드 왼쪽 변. 왼쪽 가장자리면 `Left` → 툴팁 왼쪽 변 ≥ 카드 오른쪽 변. 띠 가로 중심이 작업 영역 가운데와 같으면 `Right`. 띠를 반대편으로 끌어 놓은 뒤 다음 툴팁이 반대쪽에 뜬다.
- TA13-46(7회차-6 R13-65, SPEC F13 5·33행): 하위 행 3개인 카드를 펼치면(6단계 후속: 아래 변 고정이라 **화면 기준**으로는 펼친 카드와 그 위 카드들이 3 × `band.row_height`만큼 올라가고 아래 카드·HUD는 제자리 — 아래 문장의 "내려감"은 띠 창 안 좌표로 읽는다(7회차-6 R13-71)) 그 아래 카드의 위 변이 3 × `band.row_height`만큼 내려가고 띠 창 높이도 같은 만큼 늘며 창 폭은 `band.card_width` 그대로다. 열린 `Popup` 수는 툴팁 외 0이고 `src/**`에 `SubagentFlyout` 형식이 없다(정적 검사). 펼친 채 `DpiChanged`를 일으켜도 펼침이 유지된다. 턴 마감으로 행이 0이 되면 펼침이 풀리고 창 높이가 돌아온다. 펼침 상태는 세이브에 없다(TA14-9와 짝).
- TA13-47 **[7회차-6 폐기 — R13-71(아래 변 고정·오른쪽 아래)·R13-72(좌우 스냅 폐지), 대체 = TA13-50·TA13-51]**(7회차-6 R13-65, SPEC F13 19·51행): 저장 위치 없이 시작하면 띠 오른쪽 변 = 주 모니터 작업 영역 오른쪽 변, 위 변 = 작업 영역 위 변(6.4 P37 [기본값]). `BandPlacement.Snap` — 왼쪽 변이 작업 영역 왼쪽 변에서 `snap_distance` 안이면 붙고, 위 변이 작업 영역 위 변에서 거리 안이어도 위로는 붙지 않는다(작업 영역 안 clamp만). 카드가 늘어 창 아래 변이 작업 영역 밖으로 나가면 표시 위치만 올라가고 세이브 `band_pos`는 바뀌지 않는다.
- TA13-48(7회차-6 R13-66, SPEC F13 69·70·74행·F22 32행 띠 부분): 띠 진짜 working 카드의 메뉴 항목 = `header`·`terminal`·`show_in_dorm`·`tuck_away`(호출 중이면 `reply` 추가)뿐이고 `talk`·`snack`·`rename`·`pet`·`gift`·`cheer`·`affection`·`favorite`·`on_leave`가 없다. 띠의 모든 조작(카드 좌클릭·더블클릭·메뉴 전 항목·트리 행 좌·우클릭·HUD)을 해도 가짜 Engine에 들어온 지목 행동 `Command`가 0건이다. 정적 검사(① 완료 시점): `src/AgentView.App/**`에 `NoteReaction`·`_reactionArmed` 0건, `BandWindow*`·`BandRenderer.cs`에 `LastReaction`·`ReactionPopup` 0건.
- TA13-49(7회차-6 R13-65, SPEC F13 71행 HUD): HUD 블록 — 미해결 앱 이상 2건·접힌 카드 1장·넘침 3장이면 위에서 아래로 "+3" · "⚠ 2" · 접힌 수 · 음표 잔액 · 호출 수 · 잠금. 미해결 0건이 되면 경고 줄이 없어지고 블록 높이가 `band.hud_row_height` 하나만큼 줄며 창 높이도 같이 준다.
- TA13-50(7회차-6 R13-71, SPEC F13 21·53·75행): 저장 위치 없이 시작하면 띠 오른쪽 변 = 주 모니터 작업 영역 오른쪽 변, 아래 변 = 작업 영역 아래 변. 카드를 2장 → 5장으로 늘리고 하위 트리 하나를 펼쳐도 HUD 블록의 화면 위치(아래 변)가 같고 창 위 변만 올라간다. 위아래로 끌어 놓은 뒤 재시작하면 세이브 `band_pos.bottom`이 같고 같은 아래 변으로 뜬다. 띠가 작업 영역보다 높아질 상황(위 변이 작업 영역 위로 나감)에서는 표시 위치만 내려가고 `band_pos`는 바뀌지 않는다. 높이 변화마다 `SetWindowPos` 호출이 1회(가짜 `INativeWindow` 기록).
- TA13-51(7회차-6 R13-72, SPEC F13 54·78행): `BandStow.Decide` — 꺼낸 상태: (dx 30, dy 5) → `Stow`, (dx −30, dy 5) → `None`, (dx 5, dy 30) → `Move`, (dx 20, dy 20) → `Move`(같으면 세로), 잠금 켬 + (dx 5, dy 30) → `None`, 잠금 켬 + (dx 30, dy 5) → `Stow`. 집어넣은 상태: 클릭 → `Unstow`, (dx −30, dy 5) → `Unstow`, (dx 30, dy 0) → `None`, (dx 0, dy 30) → `Move`(잠금이면 `None`). 판정 거리 안 이동은 클릭. 띠 카드 위에서 시작한 끌기도 같은 결과다. 숙소 창과 같은 `DragGesture.Exceeds`·같은 `drag.threshold` 키를 쓴다(정적 검사: 띠 쪽에 따로 둔 거리 상수 0).
- TA13-52(7회차-6 R13-72, SPEC F13 74행): 띠가 어느 높이에 있든 세션 툴팁·카드 좌클릭 응답 창·띠 옆 1회성 안내의 오른쪽 변 ≤ 카드(띠) 왼쪽 변. `src/**`에 `BandSide`·`SideOf`가 없다(정적 검사).
- TA13-53(7회차-6 R13-72, SPEC F13 76·77행): 띠를 오른쪽으로 끌어 밀면 `band.stow_anim_ms` 뒤 띠 창이 숨고 `StowHandleWindow`만 보이며 그 창의 오른쪽 변 = 작업 영역 오른쪽 변. 슬라이드 동안 띠 창의 오른쪽 변이 작업 영역 오른쪽 변을 넘지 않는다(이웃 모니터에 비치지 않음). 미해결 앱 이상 1건이면 손잡이에 경고 표시가 있고 0건이면 없다. 손잡이 클릭 또는 왼쪽 끌기 → 띠가 나오고 손잡이가 숨는다. 애니메이션이 끝나면 돌던 타이머가 0개다.
- TA13-54(7회차-6 R13-72, SPEC F13 79행·F14 21행): 집어넣은 채 저장·재시작 → 띠 창 없이 손잡이만, 같은 아래 변 높이, `band_locked` 같음. 꺼낸 채 재시작 → 띠가 보인다.
- TA13-55(7회차-6 R13-72·73, SPEC F13 80행): 집어넣은 상태 + permission 카드 + 미해결 앱 이상 1건 → `TrayNotices.Badge`는 `None`(띠가 보이는 상태). 트레이 "띠 숨기기" 뒤에는 `Warning`이고 손잡이·빼꼼 알림이 모두 숨는다. 집어넣은 동안 게이트가 닫히면(`hook_broken` 픽스처) 설치 안내 화면은 뜨지 않고 손잡이 경고 표시만 붙으며, 손잡이를 눌러 꺼내면 띠가 아니라 설치 안내 화면이 뜬다.
- TA13-56(7회차-6 R13-72, SPEC F13 47행): 집어넣은 동안 `PreInstallHint`가 참이 되면 안내가 뜨지 않고 `hints_shown` 무변경, 꺼내는 순간 1회 뜨고 기록된다(TA13-40과 짝).
- TA13-57(7회차-6 R13-73, SPEC F13 81행): 집어넣은 상태에서 세션 A가 asking이 되면 `PeekModel.Build`가 A의 `PeekView`를 내고 `PeekWindow`가 나온다. 턴 완료(`complete_effect`)·앱 이상 발생·퇴근만으로는 `null`. A의 카드가 접혀 있어도 나오고(그 카드는 R38대로 펼쳐짐), "+N"에 흡수된 카드여도 나온다. 꺼낸 상태에서는 어떤 호출에도 `null`.
- TA13-58(7회차-6 R13-73, SPEC F13 82행): `PeekView`는 초상 1개·아이콘 키 `ask`(asking)/`permission`(permission)·라벨 = `LabelResolver` 결과 그대로(40자 라벨도 자르지 않음 — 렌더 결과에 말줄임표 없음)를 갖고 카드·HUD·다른 세션 정보가 없다.
- TA13-59(7회차-6 R13-73, SPEC F13 83행): A(asking, 호출 대상 진입 ts 100)·B(permission, ts 50)·C(asking, 하위 호기 ts 30) → 대상 = C, `OthersCount = 2`. C가 풀리면 다음 `Build`의 대상 = B·`OthersCount = 1`, 주기 `t0`는 그대로. ts가 같으면 permission이 먼저.
- TA13-60(7회차-6 R13-73, SPEC F13 84행): `PeekWindow` 좌클릭 → 응답 창 1개, 대상 aid = 그 세션의 `CallAid`(R47 — TA13-37과 같은 규칙), `Engine.Command` 0건. 왼쪽으로 끌면 띠가 나오고 `PeekWindow`가 숨는다. 우클릭·세로 끌기는 무동작.
- TA13-61(7회차-6 R13-73, SPEC F13 85행): 가짜 시계 — `peek_period_sec = 15`, `peek_show_sec = s`: 호출 시작 t0에서 [t0, t0 + s초) 나옴, [t0 + s초, t0 + 15초) 들어감, t0 + 15초에 다시 나옴(`NextChangeMs`가 그 경계). 응답 창이 열린 동안은 경계가 지나도 나옴 유지. 호출이 풀리면 그 `Build`부터 `null`이고 그 뒤 15초가 지나도 다시 나오지 않는다. 데이터의 주기를 바꾸면 코드 수정 없이 주기가 바뀐다. 호출이 없을 때 빼꼼 관련 타이머 0개.
- TA13-62(7회차-6 R13-73, SPEC F13 86행): 트레이로 완전히 숨긴 동안 호출이 생겨도 `PeekWindow`가 보이지 않는다. 빼꼼 알림이 나올 때 전면 창(가짜 터미널 창)의 포커스가 바뀌지 않는다(`GetForegroundWindow` 같음 — 통합), `PeekWindow`·`StowHandleWindow`의 확장 스타일에 `WS_EX_NOACTIVATE`가 있다. 소리·운영체제 알림 호출 0건(TA13-26과 짝).
- TA13-63(7회차-6 R13-73, 6.4 P42 확정 — 판정 실측 M31)(7회차-6 검토): 전면 창이 모니터 전체를 덮는 전체 화면이면 그 "나옴" 구간에 `PeekWindow`가 보이지 않고, 전체 화면이 풀린 뒤 다음 경계에 나온다.
- TA13-64(7회차-6 R13-73, R13-72): 교차 검증 — 사용자 `timing.json`의 `peek_show_sec ≥ peek_period_sec`이면 실패 → 내장 + `DataFile` 1건. 내장 `peek_period_sec`이 15다.

**앱 이상 통지(F13·F14·F16 공용 블록 — 5a R43의 본문)**(GAME_DESIGN R13-47, SPEC 12회차 F13 "앱 경고"·F14·F16·F22·F24, 부록 12회차 위임 "앱 이상 모델·저장 재시도")(7회차-3 R13-47):
- **문제 모델**: `enum AppIssueKind { DataFile, SaveLoad, SaveWrite }`(데이터 표기 `data_file`·`save_load`·`save_write` — GLOSSARY `app_issue`의 세 종류 (a)(b)(c). 새 종류는 enum 값 + `strings` 키 + 조치 표 한 행으로 더한다 — 확장 여지).
  `sealed record AppIssue(string Id, AppIssueKind Kind, long RaisedAtMs, string SummaryKey, IReadOnlyList<KeyValuePair<string, string>> SummaryArgs, IReadOnlyList<IssueAction> Actions, bool Resolved, long? ResolvedAtMs)`,
  `enum IssueAction { OpenFolder, Retry, RestoreDefault }`(문구 "폴더 열기 / 다시 시도 / 기본값으로 복구" — `strings`). `SummaryArgs`에는 **파일 이름만**(경로·cwd·세션 정보 없음 — R12) 넣는다.
  (4단계: `enum AppIssueKind { DataFile, SaveLoad, SaveWrite, HookSilent }`(데이터 표기 `hook_silent` — GLOSSARY v0.3 네 번째 종류), `enum IssueAction { OpenFolder, Retry, RestoreDefault, ReinstallHooks, OpenSettings }`(새 문구 "훅 다시 설치 / 설정 열기" — `strings`, SPEC F16 13회차).
  `HookSilent`는 원인을 요약 키로 나눈다(아래 표). 같은 종류·같은 인자의 미해결 건은 1건으로 합치는 규칙(`Raise`)은 그대로라, 세션 악수·활동 대조 실패는 세션이 여럿이어도 **원인별 1건**이다 — 요약 인자에 세션 정보를 넣지 않는다(R12)(7회차-4 R13-52))

  | 종류 | 발생 지점(현행 코드) | 요약 키(`strings`) | 조치 | 해결 |
  |---|---|---|---|---|
  | `DataFile` | `GameDataLoader.Load`·`RigLoader.Load`·`RulePackLoader.Load`의 `DataIssue`마다 1건(`App.xaml.cs:123~141`의 풍선 대체) | `ui.issue.data_file`(인자 `file`·`path`, 교차 검증이면 `ui.issue.data_file_peer` + `peer`) | `OpenFolder`(사용자 데이터 폴더), `RestoreDefault`(그 사용자 파일을 `<이름>.disabled-<YYYYMMDD-HHMMSS>.json`으로 이름 바꿈 — 다음 시작부터 내장만 씀, 지금 실행은 이미 내장으로 돌고 있음) | `RestoreDefault` 성공 |
  | `SaveLoad` | `SaveStore.Load`가 `Restored`(백업 복구 — `:153~156` 풍선 대체) 또는 `Fresh`(둘 다 손상 → 새로 시작 — `:157~160` **모달 대체**) | `ui.issue.save_restored` / `ui.issue.save_fresh` | `OpenFolder`(`%APPDATA%\agentview` — 손상본 `save.corrupt-*.json` 보존 위치) | `OpenFolder` 실행(정보성 — 손상본은 이미 보존됨) |
  | `SaveWrite` | `SaveScheduler`의 실패 콜백(`SaveScheduler.cs:91~95` → `App.OnSaveFailed` `App.xaml.cs:799~802` 풍선 대체) | `ui.issue.save_write` | `Retry`(`SaveScheduler.FlushNow()` 즉시), `OpenFolder` | **다음 저장 성공**(자동 — SPEC F13 682) |
  | `HookSilent` — 설치가 깨짐(4단계)(7회차-4 R13-52) | F16 "설치 점검"(`install_check`)(App — `CheckStatus`·`SelfTest` 결과가 `Ok`가 아님) | `ui.issue.hook_silent_install`(인자 없음 — 어느 점검이 실패했는지는 `HookStatus` 이름으로 로그에만) | `ReinstallHooks`(동의 버튼과 같은 `App.InstallHooks` 경로 — 버튼 누름이 곧 동의) | ~~다음 설치 점검이 `Ok` 또는 `selftest`가 아닌 훅 이벤트 도착(자동)~~ **재점검 통과(`Ok`)뿐**(자동) — 이 건이 있는 동안 게이트가 닫혀 이벤트 커서가 멈추므로 훅 이벤트 도착으로는 해결될 수 없다(7회차-5 검토 b1). 결과가 `NotInstalled`(표지 항목 0개 — 사용자가 다 지움)로 바뀌어도 해결 [6.4 P34 확정(PM)]. **발생 조건** = `HookInstaller.IsBroken(status)`(5a R49) — `NotInstalled`(훅 미설치: 첫 실행 동의 전·사용자 제거)는 앱 이상이 아니라 이 건을 만들지 않는다(7회차-5 R13-62) |
  | `HookSilent` — 훅이 안 불림(4단계)(7회차-4 R13-52) | `HookSilenceMonitor`(5a R46)의 세션 악수(`session_handshake`) 실패·활동 대조(`activity_match`) 실패 | `ui.issue.hook_silent_handshake` / `ui.issue.hook_silent_activity`(인자 없음) | `OpenSettings`(6.4 P30 확정(R13-55) — 앱 설정 창의 훅 항목을 연다)(7회차-4 R13-55) (5단계: 도착지 = 설정 창 **훅 탭**(`App.OpenSettings(SettingsTab.Hooks)`, 내용은 F16 5단계 "설정 창 훅 항목")(7회차-5 검토 T8)) | 실패한 sid의 훅 이벤트 도착 또는 실패 뒤 처음 관측된 새 세션의 세션 악수 성공(자동 — R46) |

- **소유 클래스**: `Core.Issues.AppIssueBook`(순수, UI 스레드 전용, 세이브 안 함 — 세이브 자체의 이상을 세이브에 적는 순환을 피하고, 데이터 손상은 다음 시작에 다시 감지되므로 런타임 장부로 충분): `string Raise(AppIssueKind kind, string summaryKey,
  IReadOnlyList<KeyValuePair<string, string>> args, long nowMs)`(같은 종류·같은 인자의 **미해결** 건이 있으면 새로 만들지 않고 그 id), `bool Resolve(string id, long nowMs)`, `int ResolveKind(AppIssueKind kind, long nowMs)`, `IReadOnlyList<AppIssue> Items { get; }`
  (발생 시각 내림차순), `int UnresolvedCount { get; }`, `long Version { get; }`(바뀔 때마다 +1 — UI 갱신 판정). 현행 `App.DataIssues`(`App.xaml.cs:88`)·`SettingsWindow.FillDataIssues`(`:121`)·`OnSaveFailed`의 세 갈래를 이 한 곳으로 모은다.
  인스턴스는 `App`이 1개 갖고 `HudModel.WarningCount`·트레이·정보 탭이 같은 인스턴스를 읽는다. 모든 `Raise`·`Resolve`는 `AppLog`에 종류·id·파일 이름만 1줄(예비 대책 ④).
- **바인딩**: ① HUD 앱 경고 아이콘(요약 띠·숙소 창 HUD 같은 모양 — SPEC F21 955) = `UnresolvedCount > 0`일 때 ⚠ + 수, 좌클릭 → 설정 창 정보 탭 ② 트레이 = 띠 숨김 중 `TrayBadge.Warning`(R28), 메뉴 머리에 "문제 N건 보기"(`UnresolvedCount > 0`일 때만 —
  `ContextMenuStrip.Opening`에서 항목 표시·문구 갱신) ③ 정보 탭 문제 목록 = `Items`를 행마다 종류 · 발생 시각(로컬 시각 표시) · 요약 · 조치 버튼, 해결된 건은 "해결됨"(문구 `strings`)과 함께 회색으로 남는다(이번 실행 동안), 탭 아래에 "로그 폴더 열기"(`Paths.LogDir`를
  `explorer.exe`로 — 경로는 로그에 쓰지 않음). 조치 버튼 실행은 App(I5)이 하고 결과를 `Resolve`로 넘긴다.
  (5단계: 설정 창 진입은 `App.OpenSettings(SettingsTab tab)` 하나로 모은다 — `enum SettingsTab { General, Hooks, Info }`. 현행 `OpenSettings(bool about)`(`App.xaml.cs:374`)의 `true` = `Info`, `false` = `General`. 앱 경고 아이콘·트레이 "문제 N건 보기" = `Info` + 문제 목록으로 스크롤, 조치 `OpenSettings` = `Hooks`(7회차-5 검토 T8). 문제 목록 정렬 = 발생 시각 내림차순(최근 발생 순, 해결된 건도 제자리)(7회차-5 R13-62). 장부는 저장하지 않고 재시작 때 설치 점검·데이터 로드·세이브 로드·세 단계 확인이 다시 만든다(7회차-5 R13-62 확인))
- **저장 재시도 타이머**: `SaveScheduler`에 ① 생성자 인자 `long retryMs`(= 데이터 `save.retry_sec` × 1000 — SPEC F20 "저장 실패 재시도 간격", 기본값은 데이터만 소유(7회차 PM P2 관례); 현행 동작은 다음 디바운스 주기 재시도) ② `bool LastSaveFailed { get; }`
  ③ `Action? onSaveSucceeded`(실패 구간 뒤 첫 성공에서 1회 — `ResolveKind(SaveWrite)`)를 더한다. 실패 뒤에는 디바운스 대신 "마지막 실패 + `retryMs`"에 `Due`가 참이 된다. 실패 콜백은 현행대로 실패 구간당 1회(`_failureNotified`).
- **종료 확인**(예비 대책 ③): `ExitApp`을 `ExitApp(bool userInitiated)`로 나눈다. 트레이 "종료"(사용자 행동)만 `true` — `FlushNow()` 뒤 `LastSaveFailed`면 그때만 확인 대화상자("저장하지 못했어요 — 그래도 종료?", 키 `ui.exit.save_failed_confirm`·버튼 키 2개 — F24 `strings`).
  "취소"면 종료를 멈추고 계속 실행(`_exiting` 해제). 로그오프(`SessionEnding`)·`TooNew`·기본 데이터 손상 경로는 `false` — 대화상자 없음. 그 밖의 시점에는 끼어들지 않는다.
- **띠를 그릴 수 없는 수준**(예비 대책 ②): 기본 데이터 손상(`App.xaml.cs:127~132` `MessageBox`)과 `LoadStatus.TooNew`(`:146~150` `NoticeDialog`)는 **현행 모달 뒤 종료를 유지**한다 — 앱 창이며 운영체제 알림이 아니다. 3단계에서 모달이 줄어드는 곳은 `Fresh` 하나다.
- **운영체제 알림 0건**: 이 블록의 어느 경로도 `NotifyIcon` 풍선·토스트를 쓰지 않는다(TA13-26 정적 검사 + TA13-31).

TA(앱 이상)
- TA13-31(7회차-3 R13-47): 사용자 `mood.json`을 깨뜨려 시작 → `AppIssueBook`에 `DataFile` 1건, HUD 경고 "1", 운영체제 알림 0건. "기본값으로 복구" → 파일이 `.disabled-…json`으로 바뀌고 그 건 해결됨·경고 사라짐. 같은 상태로 다시 시작하면(파일이 비활성화됐으므로) 0건.
- TA13-32(7회차-3 R13-47): 세이브·백업을 모두 깨뜨려 시작 → 모달 0개, `SaveLoad`(`save_fresh`) 1건, 온보딩 진행. 세이브만 깨뜨리면 `save_restored` 1건. `save_version = 99`면 현행대로 모달 뒤 종료(장부 없음).
- TA13-33(7회차-3 R13-47): 가짜 `IFileMover`로 저장을 실패시키면 `SaveWrite` 1건(연속 실패에도 1건), `retryMs` 뒤 `Due`가 참, 성공하면 자동 해결. 실패 상태에서 트레이 "종료" → 확인 대화상자 1회, "취소"면 앱 계속. 성공 상태의 종료·로그오프 종료에서는 대화상자 0회.
- TA13-34(7회차-3 SPEC F22): 미해결 0건이면 트레이 메뉴에 "문제 N건 보기"가 없고, 1건 이상이면 메뉴 첫 항목이며 고르면 정보 탭이 열린다. 정보 탭에 "로그 폴더 열기"가 있다.
- TA13-35(7회차-4 R13-52): `HookSilent` 3가지 요약 키의 건이 동시에 미해결이면 HUD 경고 "3"(설치 점검 1·악수 1·활동 1 — 세션이 여럿이어도 원인별 1건). 설치 점검 건의 조치는 "훅 다시 설치", 악수·활동 건의 조치는 "설정 열기"이고 두 문구가 `strings`에서 온다. 해결 조건이 맞으면(TA16-14~16) 해결됨·건수 감소, 운영체제 알림 0건.

