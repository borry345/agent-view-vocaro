### F22. 제어 표면 — 우클릭 통합 메뉴 · 응답 창 · 터미널 점프 (7회차 신설)

GAME_DESIGN §2b의 L0~L3 중 **L0·L1·응답 창(내용 + 터미널로)은 1차**, **L2·L2b는 [M24 조건부]**, L3는 범위 밖이다(7회차 R4·R7). (3단계: 이 절의 "[M24 조건부]"는 **"형식 확인됨(2026-11-12), 지연 실측 대기"**로 읽는다 —
결정 JSON·`answers` 경로·무결정 폴백·timeout 동작은 S15로 확인됐고 남은 것은 동기 훅 지연·파이프 왕복·NativeAOT 파이프 클라이언트 실측(M24)뿐이다 — 7회차-3 훅 확인) 메뉴·응답 창의 규칙은 Core 순수 함수가
정하고(테스트 가능), App은 WPF 창으로 그린다(7회차 SPEC F22).

**우클릭 통합 메뉴**(7회차 SPEC F22, 7회차 R4):
- 모델 = `Core.Control.MenuModel.Build(SessionCell cell, CharacterView? ch, MenuContext ctx) -> MenuSpec`. `MenuSpec(IReadOnlyList<MenuGroup> Groups, string? DefaultItemId)`,
  `MenuGroup(string Id, IReadOnlyList<MenuItem> Items)`, `MenuItem(string Id, string LabelKey, bool Enabled, bool Selectable)`. 항목 id와 순서:
  ① `session` 묶음(담당 세션이 있는 호기만) — `header`(폴더명 · 상태 · 머문 시간, 선택 불가) / `reply`(Calling일 때만) / `terminal` / `favorite`(진짜 캐릭터만)
  ② `actions` 묶음(진짜 캐릭터만) — `snack` · `rename` · `pet` · `gift` · `cheer`(working일 때만 Enabled). 말 걸기는 없다(좌클릭)
  ③ `character` 묶음(진짜 캐릭터만) — `affection`(게이지, 선택 불가) / `show_in_dorm`.
  널 캐릭터는 ①의 `header`·`reply`·`terminal`만 있다. `terminal`은 `cell.HostPid == null`이거나 퇴근 칸이면 Enabled = false(SPEC F22).
- `DefaultItemId` = 첫 번째 Enabled이고 Selectable인 항목(Calling이면 `reply`). 메뉴 창에서 `Enter` = 그 항목 실행, `Esc` = 닫기. 메뉴 창은 키 입력을 받아야 하므로
  **활성화되는 창**(`ShowActivated=true`)이며, 열 때 커서 위치에 놓고 모니터 작업 영역 안으로 clamp한다. 바깥 클릭(`Deactivated`)으로 닫힌다.
- 동작 연결: `reply` → 응답 창 열기(좌클릭과 같음), `terminal` → L1, `favorite`·지목 행동 → 기존 `Engine.Command`(CommandKinds 상수, 비활성 사유는 `Engine.Preview` — 6회차 그대로),
  `show_in_dorm` → `IDormWindowHost.Focus(charId, now)`(강조 시간 `timing.dorm_highlight_sec` — 2단계에서 확정). 6회차 `UnitMenu`(아이콘 6개)는 이 메뉴로 대체한다.
- 같은 메뉴를 요약 띠·숙소 창·[1.5차] 바탕화면이 공유한다 — `MenuModel`이 표시 모드를 입력으로 받지 않는 것이 그 보장이다(SPEC F22).
- **[7회차-3 개정 — R13-38·49, SPEC 12회차 F22: 표시 모드에 따라 달라지는 항목이 생겼다(말 걸기 = 띠에서만, 휴직/복직 = 숙소 창에서만, 잠시 치우기 = 카드에만). 위 "표시 모드를 입력으로 받지 않는다"는 이 세 항목을 뺀 나머지에만 성립]**
  **3단계 메뉴 모델**(7회차-3 SPEC F22): `MenuModel.Build(MenuTarget target, CharacterView? ch, MenuContext ctx) -> MenuSpec`, `MenuTarget` = `SessionCard`(띠) 또는 숙소 창·바탕화면의 몸이 가리키는 같은 모양(카드 종류·sid·char·상태·`HostPid`),
  `MenuContext(bool DormAvailable, MenuSurface Surface, bool OnLeave)`, `enum MenuSurface { Band, Dorm, Desktop }`. 항목 id와 순서:
  ① `session`(세션이 있는 카드·몸만) — `header`(폴더명 · 상태 · 머문 시간, 선택 불가) / `reply`(Calling) / `terminal` / `favorite`(진짜만) / **`tuck_away`**(`Surface == Band`, 묶음 끝 — 널 카드 포함)
  ② `actions`(진짜만) — **`talk`**(`Surface == Band`일 때만, 묶음 첫 항목 — R13-38) · `snack` · `rename` · `pet` · `gift` · `cheer`(working일 때만 Enabled)
  ③ `character`(진짜만) — `affection`(선택 불가) / `show_in_dorm` / **`on_leave`**(`Surface == Dorm`일 때만 있음, 라벨은 `OnLeave`면 "복직"·아니면 "휴직" — `strings`, 고르면 `Engine.Command(OnLeave)` — F2·F8).
  **휴식 카드**(`CardKind.Idle`, 띠): `header`(캐릭터 이름 · "휴식", 선택 불가) / ② / ③ / `tuck_away` — 세션 묶음(`reply`·`terminal`·`favorite`) 없음(SPEC F22 1026, PM 보충 ⑦). **널 카드**: ①의 `header`·`reply`·`terminal`·`tuck_away`만.
  `DefaultItemId` 규칙은 그대로(Calling이면 `reply`, 아니면 첫 활성·선택 가능 항목 — 띠 진짜 카드에서는 보통 `terminal`). 퇴근 카드는 `terminal` 비활성(1단계 규칙), `tuck_away`는 활성.
- **5단계 메뉴 구성**(SPEC F22 15회차 — 이 항목이 바로 위 3단계 목록보다 우선)(7회차-5 R13-58): 묶음 id와 순서 = ① `session`(세션이 있는 카드·몸만) — `header`(폴더명 · 상태 · 머문 시간, **널이면 앞에 "(미배정)"(`null.name`)** — R13-59) / `reply`(Calling — 대상은 `MenuTarget.CallAid`, R47) / `terminal`. **`favorite`는 이 묶음에 없다** ② `actions`(진짜만) — `talk`(`Surface == Band`) · `snack` · `rename` · `pet` · `gift` · `cheer` ③ `character`(진짜만 — 세션 유무 무관, 휴식 카드 포함) — `affection` / `show_in_dorm` / **`favorite`**(즐겨찾기는 캐릭터 속성, 동작은 종전 `CommandKinds.Favorite`) / `on_leave`(`Surface == Dorm`) ④ **`tuck`**(새 묶음, `Surface == Band`일 때 모든 카드 — 세션·휴식·널) — `tuck_away` 하나, 구분선 뒤 맨 끝(어느 묶음에도 속하지 않는 별도 항목 — SPEC F22 ④). 휴식 카드 = `header`(캐릭터 이름 · "휴식") / ② / ③(즐겨찾기 포함) / ④. 널 카드 = ①(`favorite` 없음) / ④. 즐겨찾기 토글의 활성은 세션 유무와 무관(휴식 카드·숙소 창 명단에서도 지정·해제). (5단계 — `Surface == Band`에서 ② `actions` 항목을 실행해 `Engine.Command`가 `Ok`면 App이 그 카드 옆에 반응 표시를 띄운다(F13 5단계 "반응 표시", 5a R51). `MenuModel`은 표시를 모른다 — 메뉴 항목 실행 뒤 App의 일이다(7회차-5 R13-64)) [7회차-6 폐기(이 괄호만) — R13-66: 띠 메뉴에 `actions` 묶음이 없어져 반응 표시가 뜰 경로가 없다, 대체 = 아래 6단계 메뉴 구성]
- **6단계 메뉴 구성**(SPEC 16회차 F22 9~12·32·35·36·39~41·46행 — 이 항목이 위 1·3·5단계 목록보다 우선)(7회차-6 R13-66): `MenuModel.Build`(시그니처 그대로)가 `ctx.Surface`에 따라 두 구성을 낸다. 묶음 사이는 구분선.
  **`Surface == Band`**(요약 띠 카드): ① `session` — 세션 카드 = `header`(세션 라벨 · 상태 · 머문 시간, 널이면 앞에 "(미배정)" `null.name`, 선택 불가) / `reply`(Calling일 때만 — 대상 `MenuTarget.CallAid`, R47) / `terminal`. 휴식 카드 = `header`(캐릭터 이름 · "휴식")만 ② `character` — `show_in_dorm` 하나(진짜 캐릭터의 세션 카드·휴식 카드만, 널 카드에는 이 묶음이 없다) ③ `tuck` — `tuck_away`(모든 카드). `actions` 묶음·`affection`·`favorite`·`on_leave`·`talk`는 없다.
  **`Surface == Dorm`·`Desktop`**(숙소 창·[1.5차] 바탕화면의 몸): ① `session`(담당 세션이 있는 호기만) — `header`(폴더명 · 상태 · 머문 시간) / `reply`(Calling) / `terminal` ② `actions`(진짜만) — `snack` · `rename` · `pet` · `gift` · `cheer`(working일 때만 Enabled — SPEC F13 74행) ③ `character`(진짜만, 세션 유무 무관) — `affection`(선택 불가) / `favorite` / `on_leave`(`Surface == Dorm`일 때만). `show_in_dorm`과 `tuck` 묶음은 없다(SPEC F22 "숙소 창에서 보기는 띠 메뉴에만, 잠시 치우기는 띠 카드에만"). 널 몸 = ①만.
  **`talk`는 어떤 구성에도 없다** — 말 걸기는 숙소 창·바탕화면의 좌클릭(F9·F21)이고 요약 띠에는 말 걸기 경로가 없다. `DefaultItemId` 규칙은 그대로(Calling이면 `reply`, 아니면 첫 활성·선택 가능 항목 — 띠 세션 카드는 `terminal`, 휴식 카드는 `show_in_dorm`). 동작 연결도 그대로이며, `Surface == Band`의 항목 중 `Engine.Command`로 가는 것은 **0개**다(`reply`·`terminal`·`show_in_dorm`·`tuck_away`는 Engine 명령이 아니다 — F13 6단계 "띠 메뉴 축소"). 문자열 키 `ui.menu.talk`는 쓰는 곳이 없어 만들지 않는다(F20 6단계).
- **트리 행 우클릭**(7회차-3 R13-44): 메뉴를 열지 않고 `TerminalJump.TryJump(그 세션 HostPid)` — 메뉴 모델을 거치지 않는다(SPEC F22 "메뉴 없이"). `HostPid == null`이면 무동작 + 칸 근처 짧은 안내(점프 실패 안내와 같은 문구 키).
- **트레이 메뉴**(7회차-3 SPEC F22): `ContextMenuStrip.Opening`에서 `AppIssueBook.UnresolvedCount > 0`이면 맨 위에 "문제 N건 보기"(`strings` 형식 문자열 + 구분선)를 넣고 고르면 정보 탭(F16). 0이면 항목 없음. 나머지 항목·순서는 현행.

**응답 창**(7회차 SPEC F22, 7회차 R7):
- 모델 = `Core.Control.ResponseModel.Build(SessionCell cell, ResponseInputs inputs, long nowMs) -> ResponseView`. `ResponseInputs(string? DisplayName, long SessionTokens,
  AskContent? Ask, PendingDecision? Pending, string? PendingTool, bool L2Available)`. `ResponseView`:
  - (5단계 — 입력 재정의: 위 `Build(SessionCell …)`은 폐기. **`ResponseModel.Build(MenuTarget target, string? aid, ResponseInputs inputs, long nowMs)`**, `ResponseInputs`에 맨 뒤 선택 인자 `UnitStateView? Requester`. `target` = `MenuTarget.From(card)`(띠) 또는 숙소 창 몸의 같은 모양, `aid` = 응답할 요청의 호기 — 카드 좌클릭·`reply`는 `target.CallAid`(5a R47 가장 오래 기다린 요청), 트리 행 좌클릭은 그 행의 aid. `Ask`·`Pending`·`PendingTool`은 App이 `(sid, aid)`로 고른다(`AskContents` 키 `sid|aid`, `DecisionBook.PendingFor(sid, aid)`, 그 호기의 `UnitStateView.PendingTool`)(7회차-5 검토 T5, R13-57))
  - 머리글 5항목 = 캐릭터 표시 이름(널은 "(미배정)") · 폴더명(R8) · 머문 시간 · 세션 id 앞 8자(툴팁 = 전체 sid) · 세션 누적 토큰(아래). (5단계: `aid != null`이면 이름 뒤에 **요청자** = `Requester.AgentType`, 없으면 "하위 n"(`ui.band.row_fallback`) — 6항목. 머문 시간은 그 호기의 `StateSinceTs` 기준(7회차-5 R13-57))
  - 본문 = "?"는 질문 문장 + 선택지(`AskContent`, 확장 ①) / "!"는 도구 이름(`PendingTool`) + [M24 조건부] 입력 요약 한 줄(`PendingDecision.Summary`).
  - 버튼 = "?"는 [L2b] 선택지 버튼들 + `answer_in_terminal`("직접 답하기(터미널로)") / "!"는 [L2] `allow`·`deny` + `terminal`. 버튼은 전부 1탭(확인 창 없음).
  - 상태 = `Live` / `Expired`(now ≥ `Pending.DeadlineMs`) / `Handled`(호기가 더 이상 Calling이 아님) / `OffDuty`(세션 퇴근). `Expired`·`Handled`면 허용·거부·선택지 버튼이
    비활성이고 본문 아래 안내(`Expired` = "터미널에 프롬프트가 떠 있어요", `Handled` = "이미 처리됨" — 문구는 `strings` 키·플레이스홀더)와 `terminal`만 남는다. `OffDuty`면 `terminal`도 비활성.
    M24 실패 구성(`L2Available == false`)에서는 허용·거부·선택지 버튼이 처음부터 없다.
- **세션 누적 토큰**: `Engine`이 라이브 `Ingest`에서 받은 `TokenDelta.Total`을 sid별로 더한 런타임 표(세이브 안 함, 널 세션 포함). 따라서 "앱이 관측한 구간의 합"이다 — 앱 시작
  전·기준선 전 토큰은 들어가지 않는다(6.1 C16 — 확정(7회차 PM P10)). `Total`은 가중 합이며 1차 가중치가 모두 1이라 원값과 같다.
- **한 번에 1개**: App은 `ResponseWindow` 인스턴스를 하나만 둔다. 다른 칸을 열면 기존 창의 내용을 바꿔 다시 놓는다. `Esc`·바깥 클릭(`Deactivated`)으로 닫히고, 닫아도
  상태·말풍선은 바뀌지 않는다(창은 표시만 한다).
- **위치 계산**(SPEC 부록 9회차 위임 답): 클릭한 칸의 화면 사각형 기준 — 띠가 그 모니터 작업 영역의 아래 절반에 있으면 칸 **위**에, 위 절반이면 칸 **아래**에, 칸 가운데에
  수평 정렬하고 작업 영역 안으로 clamp한다. 숙소 창·바탕화면에서는 캐릭터 몸 사각형을 같은 규칙에 넣는다.
  (6단계 — 세로 띠에서 연 응답 창(7회차-6 R13-65): 띠의 카드·트리 행에서 연 응답 창은 위·아래가 아니라 **카드 옆**에 뜬다 — `BandPlacement.SideOf`가 `Right`면 카드(행) 사각형의 왼쪽, `Left`면 오른쪽(세션 툴팁과 같은 쪽), 위 변을 카드(행) 위 변에 맞추고 작업 영역 안으로 clamp. 위치는 열 때 한 번 계산하고, 띠 높이가 바뀌거나 띠가 재배치돼도 응답 창을 옮기거나 닫지 않는다(내용은 sid·aid에 묶여 있음). 열릴 때 세션 툴팁은 닫는다(같은 쪽이라 겹침). 숙소 창·바탕화면 몸에서 연 응답 창은 위 문장(몸 사각형의 위·아래) 그대로)
  (6단계 후속(7회차-6 R13-72·73): 띠는 오른쪽 가장자리 전용이라 `SideOf`·`Left` 분기가 없다 — 띠의 카드·트리 행에서 연 응답 창은 **항상 카드(행) 왼쪽**. 빼꼼 알림(`peek_alert`)을 좌클릭해 연 응답 창은 빼꼼 알림 사각형의 왼쪽, 대상 = 그 세션의 `CallAid`(R47). 응답 창이 열려 있는 동안 빼꼼 알림은 들어가지 않는다(F13 6단계 후속))
- **갱신**: 응답 창이 열려 있는 동안 UI는 `Snapshot()`마다 `ResponseModel.Build`를 다시 불러 상태(`Handled`·`OffDuty`·남은 시간)를 반영한다. 남은 시간 고리는 1초 갱신이며
  `Live`인 동안에만 타이머가 돈다(F17). (5단계: 이름 = 남은 시간 게이지 `deadline_gauge`, 값은 5a R50 `DeadlineGauge.Fraction` — 카드 배지 둘레와 같은 값. 시간이 다 되면 게이지가 사라지고(`Expired`), L2가 꺼져 있으면 처음부터 없다(7회차-5 R13-60))

**L1 터미널 점프**(7회차 SPEC F22, 7회차 #11):
- `App.TerminalJump.TryJump(int hostPid) -> JumpResult`(`enum JumpResult { Ok, NoPid, NoWindow, Denied }`). ① `EnumWindows`(Z 순서 위에서부터)로 보이고 소유자 없는 최상위 창 중
  `GetWindowThreadProcessId == hostPid`인 첫 창을 고른다(창 고르기는 순수 함수 `TerminalJump.PickWindow(IReadOnlyList<WindowInfo> windows, int pid)`로 분리해 단위 테스트)
  ② 최소화돼 있으면 `ShowWindow(SW_RESTORE)` ③ `SetForegroundWindow`. 메뉴 클릭 직후라 우리 프로세스가 마지막 입력을 받았으므로 대개 허용된다(GAME_DESIGN §2b).
  ④ 실패하면 우회 1회 — `AttachThreadInput(현재 UI 스레드, 전면 창의 스레드, true)` → `SetForegroundWindow` → 분리. 그래도 실패면 `Denied`.
- 실패 표시: 칸 근처에 짧은 안내(문구 `strings` 키, 플레이스홀더)만. 로그는 결과 코드만(R12 — `host_pid` 미기록).
- 한계(SPEC F22): Windows Terminal·VS Code는 창까지만 앞으로 오고 탭은 고르지 않는다. VS Code는 창 여러 개가 같은 프로세스일 수 있어 Z 순서 첫 창이 그 세션의 창이 아닐 수 있다
  — M25 관찰 항목. `host_pid`가 가리키던 프로세스가 끝나 같은 PID가 재사용되면 다른 창이 앞으로 올 수 있다 — 수용(6.1 C21, 7회차 PM P8).

**L2·L2b 결정 파이프**(7회차 SPEC F22, 7회차 #10·#12) [M24 조건부]:
- **이름**: `SingleInstance.NameFor(사용자 SID) + "-decide"`(단일 인스턴스 이름 규칙 재사용 — 사용자별로 갈림). 훅 exe는 Core·App을 참조하지 않으므로 같은 계산(`WindowsIdentity`
  SID → UTF-8 → SHA-256 앞 16자)을 Hook 프로젝트에 **중복 구현**하고, 두 구현의 동일성을 계약 테스트(`DecidePipeNameContractTests`)가 확인한다(R10 `HookRecord`와 같은 방식).
  NativeAOT에서 `WindowsIdentity`를 쓸 수 있는지는 M24 항목이다(안 되면 `GetTokenInformation(TokenUser)` + `ConvertSidToStringSidW` P/Invoke로 대체).
- **서버**(App `DecisionPipeServer`, L2가 켜져 있을 때만): `NamedPipeServerStream(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
  PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous)` 수락 루프(백그라운드). 연결 1개 = 요청 1개. 요청 줄을 읽으면 `Dispatcher.BeginInvoke`로 UI 스레드의
  `DecisionBook.Add`에 넘기고, 결정·만료·처리됨 중 먼저 오는 것을 기다려 응답 줄을 쓰고 닫는다. 게임 상태는 만지지 않는다(5c 스레드 규칙).
- **메시지**(UTF-8 JSON 한 줄 + `\n`, 한 줄 4KB 미만 — R10과 같은 상한):
  요청(훅 → 앱) `{"v":1,"kind":"permission"|"ask","sid":str,"aid":str|null,"tool":str,"summary":str|null,"ask":<질문·선택지>|null,"deadline_ms":long}` —
  `deadline_ms` = 훅 시작 벽시계 + `--wait-sec`×1000. `ask`의 모양은 AskUserQuestion `input` 필드 확인 뒤 정한다(확인 필요). (5단계 — 파이프에 싣는 질문 필드 확정(7회차-5 검토 b8): `"ask":{"questions":[{"text":str,"options":[str,…]}]}|null` — `AskContent`/`AskQuestion(Text, Options)`와 같은 모양이고 `options`는 선택지 `label` 문자열만. 훅이 stdin `tool_input.questions`의 각 질문에서 질문 문장과 선택지 `label`만 뽑아 넣는다(질문 문장의 원래 키 이름은 미확인 — M24, 선택지 `label`은 S15 §2로 확인). 원본 `questions` 배열·설명·다중 선택 여부 등 그 밖의 필드는 싣지 않는다(F15 — 원본은 훅 메모리에만, L2b 응답 때 그대로 되돌림). `kind == "permission"`이면 `ask = null`, `summary` = R22)
  응답(앱 → 훅) `{"v":1,"decision":"allow"|"deny"|"answer"|"none","answer":<선택 결과>|null}`.
- **훅 쪽**(결정 모드, 5.1): 연결 시도 상한(M24 실측으로 정하는 작은 값) 안에 서버가 없으면 **결정 없이 즉시 exit 0, stdout 없음**. 연결되면 `deadline_ms`까지 응답을 기다리고,
  `none`·시간 초과·파이프 오류면 결정 없이 exit 0. `allow`/`deny`면 Claude Code 결정 JSON을 stdout에 쓰고 exit 0 — ~~**형식은 미검증**(GAME_DESIGN §2b·후보 #10이 적은
  `hookSpecificOutput.decision.behavior = "allow"|"deny"`는 PM 기억이며 공식 문서 확인은 M24). `answer`(L2b)의 출력 형식·존재 여부도 **미검증**(후보 #12a, M24).~~
  **형식 확인됨(2026-11-12), 지연 실측 대기**(7회차-3 훅 확인): L2 = `{"hookSpecificOutput":{"hookEventName":"PermissionRequest","decision":{"behavior":"allow"}}}` / `"deny"`(+ 선택 `message`) — `updatedInput`·`updatedPermissions`는 쓰지 않는다(입력을 바꾸지 않음).
  거부는 반드시 `decision`으로(exit 2는 이 이벤트에서 무시 — S15 §1). L2b = `{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"allow","updatedInput":{"questions":<stdin tool_input.questions 원본 그대로>,"answers":{<질문 문장>:<선택 label>}}}}`
  — `allow`만으로는 부족하고 `questions` 원본 + `answers`가 필요하다(S15 §2). 다중 선택은 label을 쉼표로 이어 붙인다. 원본 `questions`는 훅 exe가 stdin에서 받아 그대로 되돌리며 파이프·이벤트 파일에는 싣지 않는다(F15 — 훅 프로세스 메모리 안에서만).
  "직접 답하기(터미널로)" = `none`(결정 없이 종료 → 터미널에 원래 질문). 결정 훅 설정의 `timeout`은 `sync_timeout_sec`로 명시한다(공식 기본 600초에 기대지 않음).
- **`DecisionBook`**(Core 순수, UI 스레드 전용): `Add(PendingDecision req, long nowMs)`, `PendingFor(string sid, string? aid, long nowMs) -> PendingDecision?`(같은 호기 여럿이면 가장 오래된
  `Live`), `Decide(string reqId, Decision d)`, `Expire(long nowMs)`, `OnUnitState(string sid, string? aid, UnitState s)`(Calling이 아니게 되면 그 호기의 대기 요청을 `none`으로 닫음),
  `OnClosed(string sid)`. `PendingDecision(string ReqId, string Sid, string? Aid, string Kind, string Tool, string? Summary, AskContent? Ask, long DeadlineMs)` — 요약·질문은
  여기에만 있다(F15 확장 ②).
- **N초 규칙**: 버튼은 `now < DeadlineMs`일 때만 활성. 앱이 `deadline_ms`를 쓰고 훅도 같은 값까지만 기다리므로 둘의 판단이 같다(같은 PC 벽시계). 경계에서 사용자가 누른 결정이
  훅 종료 뒤 도착하면 파이프 쓰기가 실패하고 창은 `Expired`로 바뀐다(결정은 전달되지 않음 — 터미널 프롬프트가 정상 동작).
- ~~**세션 칸 고리**: `SessionCell`에 맨 뒤 선택 인자 `long? DecisionDeadlineMs`를 두어 띠 칸에도 남은 시간 고리를 그린다(SPEC F22 "칸과 창에 표시").~~ (5단계: 대체 = 세션 카드의 **남은 시간 게이지** — `SessionCard.DecisionDeadlineMs`(R47 대상 호기의 마감)를 `BandRenderer`가 "!"·"?" 배지 둘레에 그린다(F13 5단계 "남은 시간 게이지", 5a R50)(7회차-5 R13-60))
- **L2 토글 끔**: 서버를 멈추고 `DecisionBook`의 대기 요청을 전부 `none`으로 닫는다. 결정 그룹 제거는 F16 L2 토글.

TA
- TA22-1(7회차 SPEC F22): `MenuModel.Build` — 진짜 캐릭터·working 칸은 세 묶음 순서(session/actions/character), `reply` 없음, `cheer` Enabled. 진짜·permission 칸은 `reply`가 있고
  `DefaultItemId == "reply"`, `cheer` 비활성. 널 칸은 `header`·`terminal`(+Calling이면 `reply`)만. `HostPid == null`이거나 퇴근 칸이면 `terminal` 비활성. 결과에 `talk` 항목이 없다.
- TA22-2(7회차 SPEC F22): 메뉴 창에서 `Enter`는 `DefaultItemId`를 실행하고 `Esc`는 닫는다(App.Tests, 창 생성 없이 키 처리 메서드 단위 시험).
- TA22-3(7회차 SPEC F22): `ResponseModel.Build` — 머리글 5항목이 채워지고 sid는 앞 8자 + 전체 툴팁. Calling에서 벗어나면 `Handled`(허용·거부·선택지 비활성, `terminal`만), 퇴근이면
  `terminal`도 비활성. `L2Available == false`면 허용·거부·선택지 버튼이 없다. "!"의 본문은 `PendingTool`(요약 없음).
- TA22-4(7회차 SPEC F22): 응답 창을 연 채 다른 칸으로 다시 열면 창 인스턴스 수는 1이다. 응답 창을 닫아도 `Snapshot()`의 상태·말풍선이 같다.
- TA22-5(7회차 SPEC F22): `TerminalJump.PickWindow` — 같은 PID의 보이는 소유자 없는 최상위 창 중 Z 순서 첫 창을 고르고, 보이지 않거나 소유자가 있는 창만 있으면 `NoWindow`.
  존재하지 않는 PID면 `NoWindow`(`NoPid`는 호출자가 `HostPid == null`일 때 쓰는 값이며 이때 메뉴 항목은 비활성 — TA22-1). 실제 전면화 성공 여부는 M25.
- TA22-6(7회차 SPEC F22) [M24 조건부]: 가짜 파이프 서버로 결정 모드 훅을 실행 — `allow` 응답이면 stdout에 결정 JSON 1개·exit 0, `none`·서버 없음·`deadline_ms` 초과면 stdout 0바이트·exit 0.
  이벤트 파일 줄에는 요약이 없다(TA15-4와 짝).
- TA22-7(7회차 SPEC F22) [M24 조건부]: `DecisionBook` — 같은 호기 요청 2건이면 오래된 것부터, `now ≥ DeadlineMs`면 `Expired`, 호기 상태가 working으로 바뀌면 대기 요청이 `none`으로 닫힌다.
- TA22-8(7회차 SPEC F22): `DecidePipeNameContractTests` — App과 Hook의 파이프 이름 계산이 같은 SID에서 같은 문자열을 낸다.
- (3단계: TA22-1의 "결과에 `talk` 항목이 없다"는 `Surface ≠ Band`일 때로 좁힌다 — 7회차-3 R13-38.)
- TA22-9(7회차-3 SPEC F22): `MenuModel.Build` — 띠 진짜 working 카드: `actions` 첫 항목 `talk`, `session` 끝 `tuck_away`, `on_leave` 없음. 같은 캐릭터를 `Surface = Dorm`으로: `talk`·`tuck_away` 없음, `character`에 `on_leave`(라벨 휴직/복직이 `OnLeave`에 따라 바뀜).
  휴식 카드: `header`·`actions`·`character`·`tuck_away`, `reply`·`terminal`·`favorite` 없음. 널 카드: `header`·`terminal`·`tuck_away`(+Calling이면 `reply`)만.
- TA22-10(7회차-3 훅 확인) [M24 지연 실측 대기 — 형식은 공식 문서로 확인됨]: 가짜 파이프 `allow` → stdout이 S15 §1의 `hookSpecificOutput.decision.behavior = "allow"` JSON 하나, `deny` → `"deny"`, L2b `answer` → `permissionDecision: "allow"` + `updatedInput.questions`(stdin 원본과 바이트 의미 동일) + `answers`.
  이벤트 파일·파이프 요청 줄에 `questions` 원본이 없다.
- TA22-11(7회차-3 SPEC F22): 트리 행 우클릭은 `MenuModel.Build`를 부르지 않고 L1 1회. 미해결 앱 이상이 있을 때 트레이 메뉴 첫 항목이 "문제 N건 보기"(TA13-34와 짝).
- (5단계: TA22-1·TA22-9의 "`session` 묶음의 `favorite`"·"`session` 끝 `tuck_away`"는 TA22-12로 대체해 읽는다 — 7회차-5 R13-58.)
- TA22-12(7회차-5 R13-58): `MenuModel.Build` — 띠 진짜 working 카드: 묶음 순서 `session`(`header`·`terminal`, `favorite` 없음) / `actions`(첫 항목 `talk`) / `character`(`affection`·`show_in_dorm`·`favorite`) / `tuck`(`tuck_away`). 휴식 카드: `header` / `actions` / `character`(`favorite` 있음·활성) / `tuck`. 널 카드: `session`(머리글에 `null.name` 포함) / `tuck`, `character`·`favorite` 없음. `Surface = Dorm`이면 `tuck` 묶음이 없고 `character`에 `on_leave`. 휴식 카드의 `favorite`를 고르면 `Engine.Command(favorite)` 1회·세이브 `favorites` 맨 앞. (6단계: 띠(`Surface = Band`) 부분은 TA22-14로 대체해 읽는다 — 띠에는 `actions`·`favorite`가 없다. `Surface = Dorm` 부분의 `favorite`·`on_leave`·`tuck` 없음은 유지(7회차-6 R13-66))
- TA22-13(7회차-5 검토 T5, R13-57): `ResponseModel.Build(MenuTarget, aid, …)` — `aid` = n호기·`Requester.AgentType = "Explore"`이면 머리글 6항목에 "Explore", `AgentType` null이면 "하위 n". 그 호기가 Calling에서 벗어나면 메인이 아직 Calling이어도 `Handled`. `SessionCell` 형식은 `src/**`에 없다(정적 검사 — 1단계 이름 미사용). 파이프 요청 줄의 `ask`는 `questions[].text`·`options[]`만 갖고 합성 stdin의 다른 질문 필드에 넣은 표식이 요청 줄에 없다(b8).
- (6단계: TA22-1·TA22-9·TA22-12의 띠 구성 문장(`actions`·`talk`·`favorite`·`affection`이 띠에 있음)은 TA22-14로 대체해 읽는다 — 7회차-6 R13-66.)
- TA22-14(7회차-6 R13-66, SPEC F22 32·35·36·39·40·41·46행): `MenuModel.Build` — `Surface = Band` 진짜 working 카드: 묶음 `session`(`header`·`terminal`) / `character`(`show_in_dorm`만) / `tuck`(`tuck_away`), `DefaultItemId == "terminal"`. 같은 카드가 permission이면 `reply`가 `header` 다음에 있고 `DefaultItemId == "reply"`. 띠 휴식 카드: `session`(`header`만, 머리글에 "휴식") / `character`(`show_in_dorm`) / `tuck`. 띠 널 카드: `session`(머리글에 `null.name`, `terminal`, Calling이면 `reply`) / `tuck` — `character` 없음. 띠 구성 어디에도 `talk`·`snack`·`rename`·`pet`·`gift`·`cheer`·`affection`·`favorite`·`on_leave`가 없다. `Surface = Dorm` 진짜 working 호기: `session` / `actions`(`snack`·`rename`·`pet`·`gift`·`cheer`, `cheer` 활성) / `character`(`affection`·`favorite`·`on_leave`), `show_in_dorm`·`tuck_away`·`talk` 없음. 같은 호기가 humming이면 `cheer` 비활성. 세션 없는 캐릭터(`Surface = Dorm`): `actions`·`character`만. 널 몸(`Surface = Dorm`): `session`만.
- TA22-15(7회차-6 R13-65)(6단계 후속: `Right`/`Left` 조건을 지우고 "항상 카드 왼쪽"으로 읽는다 — `Left` 문장은 폐기(7회차-6 R13-72)): 응답 창 위치 — 띠가 `Right`일 때 카드 좌클릭으로 연 응답 창의 오른쪽 변 ≤ 카드 왼쪽 변이고 위 변 = 카드 위 변(작업 영역 안일 때), ~~`Left`면 왼쪽 변 ≥ 카드 오른쪽 변.~~ 작업 영역 맨 아래 카드에서 열면 clamp로 위로 올라간다. 응답 창을 연 채 다른 카드가 늘어 띠 높이가 바뀌어도 응답 창 위치가 같다. 숙소 창 몸에서 연 응답 창은 몸 사각형 위·아래 규칙(TA21-12와 짝).

