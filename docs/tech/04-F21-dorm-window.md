### F21. 숙소 창 (7회차 신설 — 2단계)

1단계(①)가 F21에 기대는 것은 두 진입점뿐이다(7회차 SPEC F21): 요약 띠 더블클릭과 우클릭 메뉴 "숙소 창에서 보기"는 App 인터페이스 `IDormWindowHost`
(`void Open()`, `void Focus(string charId, long nowMs)`)를 부르고, ① 단계의 구현은 무동작이다. 아래가 ②의 본문이다.

**창 형태**(7회차 SPEC F21): WPF `DormWindow` — `WindowStyle=None`, `AllowsTransparency=false`(불투명 일반 창 — 레이어드 창 재그리기 비용을 피함, 벽 위쪽은 창 배경색 — ART §2b),
`Topmost=false`, `ShowInTaskbar=true`, `ResizeMode=NoResize`. 트레이 "숙소 열기"·띠 더블클릭·메뉴 "숙소 창에서 보기"로 열고, 닫기(`close` 아이콘)까지 상주. HUD 빈 곳을 끌어 이동,
위치·배율은 세이브 `settings.dorm_window`(F14 v2). 열려 있어도 요약 띠는 그대로다. 시뮬레이션은 하나(Engine)이고 창은 `Snapshot()`만 그린다.

**7회차 6단계 — 정면 뷰 + 깊이 있는 바닥**(GAME_DESIGN §0-67·68, ART v0.5 §0 D7·§2·§3a·§4a·§4d, SPEC 16회차 F21·F7·F6 — 이 블록이 아래 2단계 "기하"·"행동"·"리그" 문장 중 쿼터뷰·방향 4종·회전 전제와 다르면 이긴다)(7회차-6 R13-67):
- **투영**(5a R29 6단계, ART §2a): 바닥 칸 (x, z) — x는 화면 왼쪽 → 오른쪽, z는 뒷벽 → 화면 앞, (0,0) = 뒷벽에 붙은 맨 왼쪽 칸. `Projection.TileTopLeft(x, z, g)` = `(ox + tw·x, oy + Hw + th·z)`, 원점 `(ox, oy)` = 캔버스 왼쪽 위 (0, 0), 원근 축소 없음. `CanvasSize(W, D, g)` = `(tw·W, Hw + th·D)` — 기본 `geometry`(tw 96·th 48·Hw 192·rowPx 64, ART D7 표)에서 1등급 10×8 = 960×576, 5등급 18×14 = 1728×864(1x px). `FurnitureAnchor(x0, z0, d, g)` = footprint 앞 변 왼쪽 끝 `(ox + tw·x0, oy + Hw + th·(z0 + d))`(가구 그림의 아래 변 왼쪽 끝 — ART §4a), `CharacterAnchor(x, z, g)` = 발 앵커 `(ox + tw·x, oy + Hw + th·z)`(x·z 실수, 칸 중심이면 정수 + 0.5 — ART §2a), `PickTile(p, g, W, D)` = `(floor((p.x − ox)/tw), floor((p.y − oy − Hw)/th))`(범위 밖이면 null — 배치 모드·클릭·끌어 놓기). 상수는 코드에 없고 `dorm.json` `geometry`에서 읽는다(TA21-15).
- **뒷벽·벽 격자**(5a R29·R31 6단계, ART §2b, R13-68): 벽은 뒷벽 한 면(폭 `tw·W` × 높이 Hw)뿐이고 왼벽·오른벽은 없다. 벽 칸 (c, r) — c ∈ [0, W)(바닥 열과 같은 폭·세로로 맞음), r ∈ [0, Hw/rowPx)(아래부터). `WallCellBottomLeft(c, r, g)` = `(ox + tw·c, oy + Hw − rowPx·r)`, `WallDecoAnchor(c, r, n, g)` = 차지한 n열 영역의 아래 변 가운데 `(ox + tw·(c + n/2), oy + Hw − rowPx·r)`, `PickWallCell(p, g, W)` = 벽 영역(`oy ≤ p.y < oy + Hw`) 안에서 `(floor((p.x − ox)/tw), floor((oy + Hw − p.y)/rowPx))`. 벽 장식 그림은 기울이지 않은 정면 1장, 크기 ≤ `tw·n × rowPx·m`(ART §2b). 벽에 붙여 놓는 바닥 가구는 z = 0 줄에 속하고 벽 칸을 차지하지 않는다.
- **레이어와 깊이 정렬**(5a R30 6단계, ART §2d, SPEC F21 47행): 0 하늘 → 1 벽지·문 → 2 **벽 장식** → 3 바닥 → 4 카펫 → 5 바닥 가구와 캐릭터(한 목록, 키 = 가구 앞 변 `z0 + d`·캐릭터 발 z, 큰 키가 나중) → 6 overlay → (집힌 캐릭터) → 7 말풍선·배지 → 8 HUD. 같은 키면 가구 먼저·캐릭터 나중, footprint 안 점을 쓰는 캐릭터는 그 가구 키로 가구 바로 다음, overlay가 그 위. 벽 장식이 캐릭터·가구보다 먼저라 그 앞에 선 캐릭터·바닥 가구가 벽 장식을 가린다(R13-68). footprint가 직사각형이라 2단계 P13(큰 footprint 뒤 정렬 오류)은 대상이 없다(ART §9-7 닫힘).
- **캐릭터 방향**(ART §3a, SPEC F21 71행): `right` · `left` 2값. 그림은 `right` 1방향(파츠)이고 `left`는 루트 `scaleX = −1` 반전(캐릭터 데이터 `mirror: false`면 `left` 전용 파츠). 걷는 방향 = 이동의 가로(x) 성분이 양이면 `right`, 음이면 `left`, 앞뒤(z)로만 움직이면 직전 방향 유지(앞뒤 전용 걷기 그림 없음 — 같은 `walk`). 호출 중 "마스터 쪽을 봄"은 방향을 바꾸지 않고 `stand`로 표현한다. 가구 점의 방향 = 점 데이터 `dir`(`left`|`right`, 뒤집힌 가구면 R54로 반전) — 책상·피아노는 가구 뒤(벽 쪽)에 앉아 화면 쪽을 보고 앞판 overlay가 하체를 가린다(등을 보이는 그림 없음 — ART §4d). 숙소 창과 [1.5차] 바탕화면은 같은 리그·방향·포즈 묶음(R13-70).
- **호출 위치·문·널**(R13-67 "호출 때 화면 앞(방 아래쪽 가장자리)으로 걸어오는 연출" 유지): call 모드 = **앞 변**(z = D − 1)의 걷기 가능 칸 중 현재 위치에서 경로가 가장 짧은 빈 칸으로 가서 `stand`. 문 = 뒷벽의 1열 × 3행(열 = 등급 데이터 `door.col`), 문 앞 타일 = `(door.col, 0)` 1칸 — 몸이 생길 때·사라질 때 이 칸에서 나타나고 사라진다. 널 캐릭터의 대기 자리 = 문 앞 타일의 좌·우 이웃 `(door.col ± 1, 0)` 중 빈 걷기 가능 칸(왼쪽 먼저).
- **가구 그림·뒤집기**(ART §4a·§4d, SPEC F7 16회차): 가구 = 정면 그림 1장 `tw·w × (th·d + H)`(+ 같은 크기 `overlay` 1장), 뒤집힌 가구는 그 그림을 좌우 반전해 같은 footprint에 그린다(`PushTransform`으로 앵커 기준 `scaleX = −1` — footprint는 그대로). 방향 칸 이미지·4방향 시트는 없다.
- **표면**(ART §2b·§2c): 벽지 = `tw × Hw` 1장을 열마다 반복(뒷벽 한 면에 1종), 문 = `tw × Hw` 1장(반전 없음), 바닥 = `tw × th` 직사각형 + 변형 ≤ 3(`(x, z)` 해시), 카펫 = 9-슬라이스 `3tw × 3th`. 하늘 = 배경형 창문이 차지한 벽 칸 n×m의 **직사각형**(`PushClip(RectangleGeometry)`) 안에 반복.
- **끌어서 옮기기**(R13-69, SPEC F21 30·72~78행 — 아래 6단계 "끌어서 옮기기" 절).
- 아래 2단계 문장 중 이 블록으로 대체되는 것: "기하"의 `Projection`·`DepthOrder` 두 항목(쿼터뷰 식·레이어 4 키·`(x + z)`), "경로"의 `sw/se/nw/ne`, "호출 위치"의 "앞쪽 두 변·`sw`", "문"의 "문 앞 타일"(2칸), "널 캐릭터"의 대기 자리, "리그"의 파츠 경로·방향 반전, "`sheet.json` v2"의 `dirs.sw`, "포즈표"의 필수 8, "플레이스홀더"의 가구·벽 장식 모양, "표면 로딩", "하늘 클리핑"의 평행사변형, lint L3·L4·L6·L7·L8·L9·L10, `RigBake`의 방향 — 각 자리에 6단계 표시를 달았다.

**기하는 Core 순수 함수, 상수는 데이터**(7회차 ART §2·§10, 7회차 ART D5):
- **[7회차-6 폐기 — R13-67 정면 뷰, 대체 = 위 6단계 "투영"·"뒷벽·벽 격자"·"레이어와 깊이 정렬"(아래 `Projection`·`DepthOrder` 두 항목)]**
  `Core.Dorm.Projection`(5a R29): `PointD TileTop(double x, double z, DormGeometry g)` = `(ox + (x − z)·tw/2, oy + (x + z)·th/2)`(tw·th = `geometry.tile`, ART §2a 식에서 64·32 대신
  데이터 값의 절반), `CanvasSize(W, D, g)` = `((W + D)·tw/2, (W + D)·th/2 + Hw)`, 원점 `(ox, oy) = (D·tw/2, Hw)`(캔버스 안에서 뒤쪽 모서리 꼭짓점 — 왼벽 길이 D만큼 오른쪽, 벽 높이만큼 아래),
  `WallCellAnchor(wall, c, r, g)` = 오른벽 `(ox + c·tw/2, oy + c·th/2 − r·rowPx)` / 왼벽 `(ox − c·tw/2, oy + c·th/2 − r·rowPx)`(ART §2b 앵커 식), `FurnitureAnchor(x0, z0, w, d, g)` = footprint
  앞 꼭짓점 = 타일 `(x0 + w − 1, z0 + d − 1)`의 아래 꼭짓점(ART §4a), `CharacterAnchor(x, z, g)` = 실수 타일 중심(윗 꼭짓점 + (0, th/2)), `PickTile(PointD p, g) -> (int x, int z)?`(역투영, 배치 모드·클릭용).
  ART 표의 수치(128×64, 192, 64)는 `dorm.json` `geometry`의 기본값이고 함수는 상수를 쓰지 않는다(TA21-2).
- `Core.Dorm.DepthOrder`(5a R30): 레이어 0 하늘(창문 영역) → 1 벽지·문 → 2 바닥 → 3 카펫 → 4 **바닥 가구와 캐릭터를 한 목록에서 정렬** → 5 overlay → 6 벽 장식 → 7 말풍선·배지 → 8 HUD(ART §2d).
  레이어 4의 키: 가구 = `(x0 + w − 1) + (z0 + d − 1)`(회전 후 점유 크기), 캐릭터 = 실수 `x + z`. 같은 키면 가구 먼저·캐릭터 나중(ART §2d "같은 키면 캐릭터가 뒤" = 뒤에 그림)이고, 같은 키의
  가구끼리는 `x0` 오름차순 → `iid` 서수, 캐릭터끼리는 호기 키 서수. footprint 안 점을 쓰는 캐릭터는 그 가구의 키를 받고, 그 가구에 `overlay`가 있으면 레이어 5에서 캐릭터 위에 덮는다(ART §4d).
  큰 footprint 뒤 캐릭터의 정렬 오류(ART §9-7)는 1차 단순 키로 수용하는 것을 제안한다 — 6.4 P13.
- **창 크기와 배율**(7회차 ART D5): 창 = 캔버스 × S + HUD(높이·배치는 데이터 `ui.dorm.hud_*` — 값은 데이터만 소유(7회차 PM P2)). S ∈ `ui.json` `dorm.scales` [기본값 {0.5, 0.75, 1.0}],
  기본 `dorm.default_scale` [기본값 0.75]. 열 때·모니터 이동·등급 변경 때 창이 그 모니터 작업 영역보다 크면 집합에서 한 단계 낮은 S를 쓰고(저장 값은 그대로, 표시만), 가장 작은 값도 넘치면 가장
  작은 값으로 둔다. 그림은 1x 원화를 `BitmapScalingMode=HighQuality`로 보간한다(M16 ①②). 배율 설정 통합(ART §9-3)은 **제안: 분리** — 숙소 창만 사용자 배율 설정을 가지고 띠는
  `band.rig_scale` 고정(사용자 설정 없음) — 6.4 P12.

**행동 2층 모델**(7회차 SPEC F21, GAME_DESIGN §6):
- 1층 모드 = F1 상태의 함수(표는 데이터 `behavior.json` `modes`): working → `work`, asking·permission → `call`, humming → `leisure`, bored → `wander`, 퇴근·배정 없음 → `rest`. 널 캐릭터 →
  `null_wait`(자유 행동 없음, 문 옆 대기).
- 2층 자유 행동(모드가 허용할 때, `Core.Dorm.Behavior.BehaviorPlanner`, 5a R35): 후보 = 비어 있고 모드가 허용하는 상호작용 점(`points[].modes`) + "걷기 N타일"(N은 데이터) + "제자리 서기".
  가중치 = 가구 안락도 × 최근 사용 회피(같은 점을 `recent_avoid_min` [기본값 10]분 안에 쓴 캐릭터면 × `recent_avoid_factor` [기본값 0.3]) × 애정 단계별 선호(데이터 표) — SPEC F21 기본값.
  난수는 주입된 `Random`(테스트 고정 시드). work 모드는 자유 행동 없이 idle 2종(`stretch`, `work` 변주)만, call 모드는 제자리 서성임(`stand`)·카메라 쪽 방향.
- **경로**(7회차 SPEC F21 위임 답 — 격자 경로 탐색): `Core.Dorm.PathFinder.FindPath(walkable, from, to) -> IReadOnlyList<(int x, int z)>?` = 걷기 가능 타일 위 **4방향 A\***(맨해튼 휴리스틱,
  대각 이동 없음 — 가구 모서리를 가로지르지 않게). footprint 안 상호작용 점이 목표면 점에 붙은 걷기 가능 타일까지 경로를 찾고 마지막 한 칸은 점으로 들어간다. 경로가 없으면 그 후보를 버린다.
  이동 속도·AI 판단 주기는 데이터 키(`behavior.walk_tiles_per_sec`, `behavior.ai_tick_ms` — 값은 데이터만 소유(7회차 PM P2)). 위치는 실수 (x, z)를 선형 보간하고 진행 방향으로 `sw/se/nw/ne`
  중 하나를 고른다(그림은 `sw`·`nw` + 루트 반전). (6단계: 방향은 `right`·`left` — 위 6단계 "캐릭터 방향"(7회차-6 R13-67). 4방향 A\*·대각 없음은 그대로)
- **전이 지연**(7회차 SPEC F21): 상태가 바뀌면 그 틱에 현재 행동을 끊고 말풍선은 즉시(0초), 새 모드의 이동은 `transition_delay_sec` [기본값 2] 안에 시작한다(다음 AI 판단 주기가 지연보다 짧아야
  한다 — R13 교차 검증 `ai_tick_ms ≤ transition_delay_sec × 1000`).
- **호출 위치**(7회차 R5)(6단계: "앞쪽 두 변"·"`sw` 방향"은 위 6단계 "호출 위치·문·널"의 앞 변(z = D − 1)·`stand`로 대체(7회차-6 R13-67)): call 모드는 **앞쪽 두 변**(x = W−1 또는 z = D−1)의 걷기 가능 타일 중 현재 위치에서 경로가 가장 짧은 빈 타일로 가서 `sw` 방향(카메라)으로 선다. 여러 호기가 부르면
  서로 다른 타일을 쓴다. 문으로 가지 않는다.
- **문**(7회차 R5)(6단계: 문 앞 타일은 뒷벽 문 열의 `(door.col, 0)` 1칸(7회차-6 R13-67)): 몸이 **생길 때**(충원 합류·n호기 출근·널 배정)는 문 앞 타일에서 나타나 걸어 들어오고, 몸이 **사라질 때**(n호기 퇴근·널 세션 퇴근 오버레이 종료)는 문 앞 타일까지 걸어가
  사라진다(루트 `alpha` 페이드). 진짜 캐릭터의 메인 몸은 퇴근해도 방에 남아 rest 모드가 된다(SPEC F1 "풀 복귀" — 방이 풀).
- **작업 가구 배정**(7회차 SPEC F21·F6): `Core.Dorm.DeskAssigner.Assign(workingUnits, desks, sortKey) -> 배정표`. working 호기를 숙소 창 정렬 설정 순(즐겨찾기→애정 / 합류 순 / 이름 순 —
  이름은 `CodePointComparer`, 6회차 R17의 정렬 규칙을 여기로 이전)으로, 같은 캐릭터의 n호기는 메인 뒤 번호 순, 널은 맨 뒤로 줄 세우고, `kind == "desk"` 가구의 work 점(`x + z`, `iid` 순)을
  앞에서부터 준다. 남은 호기는 바닥 작업(`floor_work`, 빈 걷기 가능 타일). 작업 집합이 바뀔 때만 다시 계산한다.
- **완수 연출**(7회차 R9): 띠와 같은 `CellEffect`(F1·F13)를 받아 그 자리에서 `complete` 1회 후 hum 모드 행동으로. 메인 humming + working n호기면 숨김(7회차 PM P6).
- **널 캐릭터**: 문 앞 타일에 붙은 벽쪽 타일(문 옆)(6단계: `(door.col ± 1, 0)` — 위 6단계 블록(7회차-6 R13-67)) 중 빈 곳에서 `stand`, 자유 행동 없음, 회색 틴트(아래 리그). **n호기 배지**: 몸 위 WPF 텍스트(1단계 F13과 같음).
- **"숙소 창에서 보기"**(7회차 SPEC F22): 창을 앞으로 + 그 캐릭터 `timing.dorm_highlight_sec` 동안 테두리 강조(그림 외곽선 대신 몸 사각형 둘레) + 말풍선 흔들림, 카메라 이동 없음.

**HUD**(7회차 SPEC F21): 창 아래(또는 위) 띠 한 줄 — 재화 잔액(`currency`), 안락도(`comfort` + 내림 정수), 비좁음(`cramped`, 조건부), `shop`·`inventory`·`decorate`·`upgrade`·`recruit`·`sets`·
`settings`·`close` 아이콘(ART §5). 진입점 위치·형태는 이 표가 답이고, 숙소 창의 정렬 설정(SPEC F21)은 HUD 명단·선물 대상 목록·책상 배정 순서에만 쓴다.
(3단계) 재화 잔액 왼쪽에 **앱 경고 아이콘**(`warning` + 미해결 수, 0이면 없음 — 요약 띠 HUD와 같은 `AppIssueBook`·같은 모양, 좌클릭 = 정보 탭)(7회차-3 R13-47). HUD 명단에서 캐릭터 우클릭 = 통합 메뉴(캐릭터 묶음에 "휴직/복직" — F22)이고, 휴직 캐릭터는 명단에
"휴직" 표시(문구 `strings`)를 단다(7회차-3 R13-49).
**휴직 캐릭터의 행동**(SPEC 12회차 F21 971, 7회차-3 R13-49): 행동 모드를 상태와 무관하게 `rest`로 고정한다(침구·좌석 우선, 없으면 배회). 휴직 전부터 맡은 세션이 진행 중이면 — 상태 동일성(R3)과 "휴식 행동만"(SPEC)이 부딪히는데, 이 문서는 **세션이 끝날 때까지는 상태 모드를 따르고 퇴근 뒤부터 rest 고정**으로 읽는다
(휴직은 "새 배정만 받지 않는" 규칙이고 현재 세션은 그대로 — PM 보충 ⑥. 6.1 C25와 같은 해석). (5단계: 이 해석은 GAME_DESIGN §0-62 "휴직 전환 뒤 맡은 세션이 끝날 때까지는 숙소 창 행동도 그 세션 상태를 평소대로(호출·콧노래 포함)"로 확정됐다(7회차-5 R13-62))
**연대기 자막**(5단계 — SPEC F21 15회차)(7회차-5 R13-61): 창이 열려 있는 동안 HUD 위(창 안 아래쪽 한 줄)에 연대기 자막을 순차 표시한다. `DormWindow`가 열 때 `SubtitleQueue` 인스턴스를 만들고 `Snapshot().ChronicleFeed`에서 열 때의 마지막 `Seq`보다 큰 줄만 넣으며, 닫을 때 인스턴스를 버린다(닫힌 동안의 자막은 버려지고 재생되지 않음 — F11 5단계). 표시 시간·상한·"외 N건"은 F11. 1초 게임 틱(`DispatcherTimer`)에서 `SubtitleQueue.Tick`을 부른다(현행 `Engine.cs:227`이 하던 일을 창 쪽으로). 요약 띠에는 자막이 없다.

**렌더 — 1안(기본)·2안(폴백)**(7회차 ART D3, ART §9-10):
- 1안: `DrawingVisual` 2장. **정적 층**(하늘·벽지·문·바닥·카펫·벽 장식)은 배치·등급·시간대가 바뀔 때만 `RenderTargetBitmap`으로 한 번 굽고 매 프레임 그 비트맵을 그린다. **동적 층**(레이어 4·5·7)은
  `DispatcherTimer`(`dorm.fps` — 값은 데이터만 소유) 틱마다 `DepthOrder` 목록 순으로 다시 그린다: 가구 = 방향 칸 이미지(6단계: 정면 그림 1장, 뒤집힌 가구는 반전 — 7회차-6 R13-67), 캐릭터 = `RigPlayer.Evaluate`의 `SlotDraw` 목록을 `PushTransform`(행렬)·
  `PushOpacity`로 이미지 합성. 창이 최소화·숨김이면 타이머를 멈춘다. 걷는 몸·재생 중 연출이 하나도 없으면 1fps 이하로 내리는 규칙은 F17 상한을 M8 ②로 잰 뒤 정한다.
- 2안: 같은 플레이어로 구운 128px 격자 시트(개발 도구 굽기 — 아래)를 덮어쓰기 시트 경로로 재생. 전환 스위치 `ui.json` `dorm.render_mode`(`"rig"`|`"baked"`), 전환 기준은 ART §9-10 —
  M8 ② 상한 초과가 리그 합성 때문임이 프로파일로 확인되거나 관절 이음새가 사용자 수용 기준을 못 넘을 때. 1안의 CPU는 **실측 전**이다.
- 렌더 상한·유휴 CPU 상한(SPEC F17 "숙소 창이 열려 있을 때 별도 수치")은 숫자를 정할 근거가 문서에 없다 — 6.4 P16(제안: M8 ② 측정값 + 여유로 PM이 데이터에 정함).

**리그 플레이어·포즈 출처·시트·플레이스홀더**(7회차 ART D3·D6·§3·§6·§10):
- **파일**: 공용 `assets/characters/_rig/rig.json`, 캐릭터별 `assets/characters/<char>/rig_overrides.json`(선택), 파츠 `assets/characters/<char>/<skin>/parts/<slot>.png`(~~`_nw`, `mirror: false`면
  `_se`·`_ne`~~ 6단계: `right`만, `mirror: false`면 `<slot>_left.png` — 뒤 방향 파츠 없음(7회차-6 ART v0.5 §6)), 덮어쓰기 `assets/characters/<char>/<skin>/overrides/sheet.{png,json}`(ART §6). 스키마는 `Data/Schemas/rig.schema.json`·`rig_overrides.schema.json`·`sheet.schema.json`(I1). 이 파일들은
  포함 리소스가 아니라 exe 옆 `assets\`의 **에셋 데이터**다(SPEC F20 "데이터 파일" — 코드가 아님). 로더 `Data.RigLoader`.
- **`rig.json` 모델 확정**(ART §6 스케치 기준, TECH 확정분 표시): `{schema_version, canvas: [w, h], anchor: [x, y], bones: [{id, parent, pos: [x, y], rot, scale: [sx, sy]}],
  slots: [{id, bone, z, pivot: [px, py], attachment, size: [w, h]}], animations: {<pose_key>: {fps, loop, bones: {<bone_id>: [keys]}, slots: {<slot_id>: [keys]}}}}`.
  TECH 확정분 ① 키프레임 대상을 `bones`/`slots` 두 이름 공간으로 나눈다(스케치의 `keys` 하나에서는 본과 슬롯 id가 같을 때(`torso`) 구분이 안 됨) ② 본 키 값 = `pos`·`rot`·`scale`·`alpha`,
  슬롯 키 값 = `attach`·`z`(키 값 종류 6가지 그대로 — ART §6·D6-5) ③ 키 `t`는 **초**, 애니메이션 길이 = 마지막 `t`, `fps`는 저fps 재생·2안 굽기의 표본 간격 ④ 키 값은 그 채널의 **절대값**(설정
  자세 대체 — 임포터가 상대값을 변환) ⑤ `rot`는 도(°), 감은 그대로 선형(짧은 쪽으로 감지 않음) ⑥ 슬롯 `size`는 색 사각형 플레이스홀더의 크기·히트 영역(그림이 없을 때 필요 — ART 스케치에 없는 필드, 6.4 P17)
  ⑦ `attachment` = 기본 그림 이름(없으면 슬롯 id). ⑧ **루트 본은 `"parent": null`로 적고 정확히 하나 정의한다**(ART §6 "형식 확정 보충" ⑧, PM 결정 — `parent`가 null인 본이 0개 또는 2개 이상이면 로드 오류, 다른 본의 `parent`는 정의된 본 id여야 함)(ART §6 반영 요청 P17의 후속 — 7회차-4 P17) 그 밖의 키는 스키마 `additionalProperties: false`로 **로드 오류**(SPEC F21 "메시·IK·제약 필드가 있으면 로드 오류"). 본 ≤ 20, 부모 순환·없는 부모·
  없는 본을 가리키는 슬롯은 로드 오류. `rig_overrides.json`은 `animations`·`slots`(추가만)·`mirror` 키만 갖는다(`tint`는 아래 `characters.json`).
- **보간**(5a R25): 선형 기본, `ease: "in"|"out"|"inout"` = `u²` / `1 − (1 − u)²` / `3u² − 2u³`(u = 구간 진행률). `attach`·`z`는 계단식(직전 키 값). 루프면 `t mod 길이`, 아니면 마지막 키에서 멈춤.
- **평가**(`Core.Rig.RigPlayer.Evaluate`, 5a R25): 본 월드 행렬 `M = M_parent × T(pos) × R(rot) × S(scale)`(루트의 부모 = 앵커 이동 + 반전), 알파는 부모 사슬 곱. 슬롯 그리기 = `M_bone ×
  T(−pivot × 그림 크기)`, 목록은 `z` 오름차순(같으면 `slots` 배열 순). 결과 `SlotDraw(SlotId, Attachment, Matrix2x3, Alpha, Z, Tint)`는 WPF 비의존이다. **반전** = 루트에 `scaleX = −1`(앵커 x 기준) 한 번
  (ART §3a). 방향 `se`·`ne`는 `sw`·`nw` 파츠 + 반전, `mirror: false`면 전용 파츠. (6단계: `left` = `right` 파츠 + 루트 반전, `mirror: false`면 `_left` 파츠(7회차-6 ART v0.5 §3a))
- **틴트·스킨**: 파츠 조회는 `<skin>` → `default` 스킨 → 색 사각형 순(ART §3b 상속). 널 캐릭터 = `default` 파츠의 회색 틴트(색은 `characters.json` `null_character.tint` — SPEC F20 "널 캐릭터 틴트 색").
  색 사각형 플레이스홀더 = 슬롯 `size` 사각형을 `characters.json` `tint: {hair, outfit}`로 채움 — 본이 `hair`·`tail`로 시작하는 슬롯은 hair, 나머지는 outfit(ART §3b 2색). 틴트 이미지는 로드 때 한 번
  만들어 캐시한다(WPF에 색 행렬이 없으므로 픽셀 변환).
- **포즈 출처 선택**(`Core.Rig.PoseSourceResolver.Resolve`, 5a R26): ① 그 캐릭터·스킨의 덮어쓰기 `sheet.json`에 그 키의 행이 있으면 시트 ② `rig_overrides.json`에 그 키 애니메이션 → 캐릭터 전용
  ③ 공용 `rig.json`의 그 키 → 공용 ④ 없으면 `poses.json` 대체 사슬로 다음 키에서 ①부터 다시. 스킨에 시트가 없으면 오류 없이 다음 단계(SPEC F21·ART D6-2). 대체 사슬의 끝에도 없으면 `stand`, 그것도 없으면
  1단계 플레이스홀더.
- **`sheet.json` v2**(덮어쓰기 시트 전용으로 축소): `{frame_w, frame_h, anchor, mirror, poses: {key: {dirs: {sw: {row, frames}, nw?: {...}}, fps, loop}}}`(ART §6). v1(`poses.key.row` 직접)은
  `dirs.sw`로 읽어 호환한다. (6단계: `dirs`의 키는 `right`(필수)·`left`(선택, `mirror: false`일 때) — `sw`·`nw`·`ne`·`se`는 스키마가 거부. v1 `row`는 `dirs.right`로 읽는다(ART v0.5 §6)(7회차-6 ART v0.5)) 6회차의 "몸 전체 32px 시트"(`<char>/<skin>/sheet.json`)는 읽지 않는다(Assets에 파일 0개 — 2.6).
- **포즈표 개정**(7회차 ART §3c)(6단계: `required`에 `carried`를 더해 **9**(대체 사슬 → `stand`), 공용 17키, 방향은 전부 좌·우 — ART v0.5 §3c. [1.5차] `fall`·`sit_edge`·`climb`은 그때 추가(F23)(7회차-6 ART v0.5)): `poses.json` v2 — `required` = `stand·walk·work·floor_work·sit·sleep·react·complete`(8), 선택 8(`hum·eat·pet·cheer·talk·stretch·play_piano·wave`),
  `fallback`은 ART §3c 표 그대로, `states`: working → `work`(책상) / `floor_work`(바닥 — 행동이 정함), asking·permission → `stand`, humming → `hum`, bored·off_duty·idle → `stand`(이동 중 `walk`),
  `actions`·`reactions`의 6회차 키 재매핑: `wait → stand`, `rest → stand`, `floor_sit → floor_work`, `sleep`은 키 유지(필수로 승격). 이 매핑은 v1 → v2 데이터 변환 규칙이다.
- **플레이스홀더 2단계와 로더 우선순위**(7회차 ART §6): 캐릭터 = 전용 파츠 → 공용 리그 + 색 사각형 파츠 → (리그가 없거나 로드 오류) 단색 사각형 + 이니셜 + 방향 삼각형(1단계 `PlaceholderBodyRenderer`).
  가구 = PNG 없으면 footprint 다이아몬드 채움 + 높이 H 상자 테두리 + 이니셜 + 앞면 화살표, 벽 장식 = 기울인 평행사변형 + 이니셜, 벽지·바닥·카펫 = 해시 색 평면. (6단계: 가구 = footprint 직사각형 윗면(`tw·w × th·d`) 채움 + 높이 H 앞면 테두리 + 이니셜 + **뒤집기 표시(좌우 화살표)**, 벽 장식 = 차지한 칸 크기 직사각형 + 이니셜 — ART v0.5 §6(7회차-6 ART v0.5)) 사용한 플레이스홀더는 시작 로그에
  키 목록으로 1회 남긴다(6회차 그대로).
- **표면 로딩**(7회차 ART §2b·§2c)(6단계: 위 6단계 "표면"으로 대체 — 뒷벽 한 면, 벽지 열 반복, 문 반전 없음, 바닥 직사각형, 카펫 `3tw × 3th`(7회차-6 R13-67)): 벽지 = 오른벽용 1장을 2열 단위로 반복(홀수 폭은 반을 잘라 씀), 왼벽은 좌우 반전, `_left.png`가 있으면 그것. 바닥 = 다이아몬드 + 변형(최대 3), 변형 고르기 =
  `(x, z)`의 FNV-1a 해시 mod 변형 수(현행 `SpriteSheets.ColorFor`와 같은 해시). 카펫 = 9-슬라이스 384×192(데이터 크기)에서 영역 안 위치(모서리·변·중앙)로 조각을 골라 타일마다 그린다. 문 = 2×3 칸
  그림(왼벽이면 반전).
- **하늘 클리핑**(7회차 ART §2b)(6단계: 평행사변형 → 직사각형 `PushClip(RectangleGeometry)`(7회차-6 R13-67)): 배경형 창문이 놓인 벽 칸 n×m의 평행사변형(벽 격자 앵커로 계산)을 `PushClip(StreamGeometry)`로 걸고 그 안에 `assets/sky/<time>.png`(128×128)를 반복해 그린 뒤 창문 그림을 위에 그린다.
  시간대 4구간은 실제 벽시계(F19), 경계 시각은 데이터 `timing.time_of_day` — 룰 팩 `when.time_of_day`와 같은 표를 쓴다(값은 데이터만 소유).
- **색조 변형**(ART §9-8): **제안** — `furniture.json` 행에 `variant_of` + `hsl: [dh, ds, dl]`을 허용하고 로드 때 원 그림에 HSL 시프트를 한 번 적용해 캐시(그림 파일 수 절감) — 6.4 P18.
- **`SpriteSheets.cs` 변경점**(2.6): 몸 32px 시트·`MakePlaceholder`(32px)·`FrameSize` 상수는 폐기, `ResolvePose`는 `PoseSourceResolver`로 이전, 가구는 `MakeFurniturePlaceholder`(40×32/32×24)를
  footprint 플레이스홀더로 교체, 남는 역할 = 덮어쓰기 시트 로드·재생(`OverrideSheets`)과 PNG 읽기(`TryReadPng`). `ArtImage` 기반 그리기는 `BitmapSource` + `DrawingContext`로 바뀐다.

**에셋 lint 테스트**(7회차 ART §7 — `tests/AgentView.Base.Tests/AssetLintTests.cs`, 한 테스트가 `assets/` 전수 검사, 파일이 없으면 해당 검사는 건너뛰고 통과):
TA21-L1 공용 `rig.json`의 `canvas`·`anchor`가 ART D5 값(128×128·(64,120))과 다르면 **경고**(관용성 — 값의 소유자는 `rig.json`이고 첫 리그에서 바뀔 수 있으므로 오류로 두지 않음,
ART §7은 "이어야 한다" — 6.4 P17과 함께 확인), 덮어쓰기 시트의 칸·앵커는 `rig.json` 값과 같아야 함(오류), 본 ≤ 20·순환 없음·슬롯 본 존재·필수 8키 애니메이션 /
L2 키 값 종류 6가지 외 필드 = 로드 오류 / L3 각 캐릭터 `default` 스킨에 공용 슬롯 전부의 `sw` 파츠(없으면 플레이스홀더 + 로그 — 정보) / L4 `mirror: true`인데 `_se`·`_ne` 있음 = 정보, `false`인데 4묶음 미완 = 오류 /
L5 파츠 PNG ≤ 캔버스, 피벗이 그림 안 / L6 덮어쓰기 `sheet.json` 칸·앵커 = `rig.json` 캔버스·앵커, 포즈 키 존재, 공용 16키를 덮는 행 = 경고, 행 없음 = 오류 아님 / L7 바닥 가구 PNG 크기 = `(w+d)·tw/2 × ((w+d)·th/2 + H)` × `dirs` 수,
벽 장식 `(tw/2)·n × (rowPx·m + (th/2)·n)`, 벽지·바닥·카펫·문·하늘 크기(`geometry` 기반 식 — ART §7 수치는 기본값) / L8 footprint 다이아몬드 좌·우·아래 밖 불투명 픽셀 0 / L9 `flip` 대상은 반전 쌍만 /
L10 회전 가능 가구의 점 4방향 회전이 footprint 안·인접 규칙 유지 / L11 `assets/CREDITS.md`에 `assets/` 아래 모든 PNG·리그 파일 한 줄씩(ART §8d) / L12 PNG 0개에서도 앱 시작(플레이스홀더, 방향 표시),
`rig.json`만 있으면 색 사각형 리그로 포즈·걷기(통합 테스트 TA21-6과 짝). (7회차 ART §7)
(6단계 lint 개정 — ART v0.5 §7, 위 항목 중 같은 번호를 대체)(7회차-6 ART v0.5): L1 필수 **9키**(`carried` 포함) / L3 `default` 스킨에 공용 슬롯 전부의 **`right`** 파츠 / L4 `mirror: true`인데 `_left` 있음 = 정보, `false`인데 `right`·`left` 두 묶음 미완 = 오류, `_nw`·`_ne`·`_se` 파츠 파일 = **경고**(v0.5 폐지) / L6 공용 **17키**를 덮는 행 = 경고, `dirs` 키는 `right`·`left`만 / L7 바닥 가구 PNG = `tw·w × (th·d + H)`(overlay 같은 크기, `dirs` 배수 없음), 벽 장식 ≤ `tw·n × rowPx·m`, 벽지 `tw × Hw`, 바닥 `tw × th` × 변형 수, 카펫 `3tw × 3th`, 문 `tw × Hw`, 하늘 128×128(전부 `geometry` 기반 — ART §7 수치는 기본값) / L8 가구 그림 폭 = footprint 폭 `tw·w`이고 좌·우·아래로 넘치는 불투명 픽셀 0(위로만 — ART §2d 범위 규칙) / L9 **`furniture.json` `sprite`에 `dirs`·`flip` 필드가 있으면 로드 오류**(구 "반전 쌍" 검사 대체 — 스키마 `additionalProperties: false`) / L10 `flippable` 가구의 점을 R54로 뒤집으면 footprint 안 점은 안에, 인접 점은 인접에 있고 방향이 좌↔우로 바뀜(구 4방향 회전 검사 대체).

**개발 도구 2종**(7회차 ART §6·§10, 7회차 ART §9-9 — 제품 코드 밖 `tools/`, 새 NuGet 패키지 없음, `PolicyTests`의 `src/**` 그래프 밖):
- `tools/RigImport`(net8.0 콘솔, `System.Text.Json`만): **DragonBones JSON 부분집합 → `rig.json`**. 변환 대상 = 본(부모·이동·회전·크기 — `[DragonBones 필드: 확인 필요]`), 슬롯(그림·z — `[DragonBones 필드: 확인 필요]`),
  키프레임(이동·회전·크기·투명도·그림 교체 — `[DragonBones 필드: 확인 필요]`, 상대값 → 절대값 변환, 시간 단위 → 초 `[DragonBones 필드: 확인 필요]`). 입력에 메시·웨이트·IK·제약·클리핑이 있으면
  (`[DragonBones 필드: 확인 필요]`) **변환 전체를 거부**하고 어느 본·슬롯인지 표준 오류에 적는다. DragonBones 런타임 라이브러리는 쓰지 않는다. 출력은 `rig.schema.json`으로 검증한다.
- `tools/RigBake`(net8.0-windows, `AgentView.App` 프로젝트 참조 — `RigBodyRenderer`를 그대로 씀): 캐릭터 × 스킨 × 포즈 × 방향(`sw`·`nw` — 6단계: `right`, `mirror: false`면 `left`도(7회차-6 ART v0.5))을 `fps` 간격으로 128px 격자에 그려 `overrides/` 형식(`sheet.png` + `sheet.json` v2)으로 낸다(2안).
- 구조 검사 도구 `tools/PackCheck`는 F24.

**끌어서 옮기기 `drag_carry`**(7회차 6단계 신설 — GAME_DESIGN §0-69, SPEC 16회차 F21 30·72~78행, ART v0.5 §2d·§3c, GLOSSARY v0.7 `drag_carry`·`carried`)(7회차-6 R13-69):
- **소유 분리**: 판정은 Core 순수 함수 둘 — 클릭/끌기 구별 `Core.Control.DragGesture.Exceeds`(5a R52, I5)와 놓을 자리 결정 `Core.Dorm.Behavior.DropResolver.Resolve`(5a R53, I7). App `DormWindow`(I5)는 마우스 입력(누름·이동·뗌, `CaptureMouse`/`ReleaseMouseCapture`)·히트 테스트·좌표 변환(화면 → 캔버스 1x px = 창 좌표 ÷ 배율 S − 캔버스 오프셋)만 하고, 행동 상태는 `BehaviorPlanner`(I7)가 갖는다(`BeginCarry`·`EndCarry` — 5.2). 렌더는 행동 상태를 바꾸지 않는다(5c-7b 계약 그대로).
- **누름·히트 테스트**: 배치 모드가 아닐 때 왼쪽 버튼 누름 지점에서 캐릭터를 찾는다 — 직전 프레임에 그린 몸 사각형(리그 슬롯 그리기 사각형의 합, 그림이 없으면 슬롯 `size` — 6.4 P17) 중 **그리기 순서가 가장 뒤인 것**(화면에서 가장 앞)부터. 맞으면 그 호기를 "누름 후보"로 두고 마우스를 캡처한다. 가구·빈 바닥은 배치 모드 밖에서 무동작(종전).
- **클릭/끌기 구별**(R52): 누른 채 움직이는 동안 `DragGesture.Exceeds(누름 점, 현재 점, ui.drag.threshold)`가 처음 참이 되면 끌기 시작 — `BehaviorPlanner.BeginCarry`(그 호기의 현재 행동·가구 점 점유를 놓고, 집기 전 실수 위치·행동을 기억). 한 번도 참이 되지 않고 떼면 **클릭** = 종전 좌클릭 동작(말 걸기 `Engine.Command(talk)`, "?"·"!"면 응답 창 — F9·F22). 끌기가 된 누름은 떼어도 클릭 동작이 없다.
- **집힌 동안**(ART §2d·§3c): 포즈 `carried`(좌·우 — 방향은 집기 전 방향 유지), 발 앵커 = 커서 위치(캔버스 좌표, 칸에 맞추지 않음). 정렬 목록에서 빼서 레이어 6 overlay 뒤·말풍선 앞에 그린다(R30). 상태 말풍선·n호기 배지·호출 강조는 몸을 따라 그대로 보인다(에이전트 상태 표시가 끌기로 가려지지 않게 — R13-69 ③). 끌리는 동안 그 호기는 자유 행동·이동·가구 사용을 하지 않으며, 상태가 바뀌어도 놓을 때까지 `carried`다(놓은 뒤 새 상태로 판단). 집힌 동안에도 시뮬레이션(F1 상태·재화·척도)은 평소대로다.
- **놓기**(R53): 떼는 순간 App이 `DropInput`(놓은 점의 캔버스 좌표, 창 클라이언트 영역 안 여부, 상태·배정·널 여부, 집기 전 위치)을 만들어 `DropResolver.Resolve`를 부르고 결과를 `BehaviorPlanner.EndCarry`에 넘긴다 — `Return`(창 밖: 집기 전 위치·행동으로 즉시), `UsePoint`(그 가구 점으로 — 콧노래 중·심심해요·퇴근·배정 없음일 때만), `Stand`(가장 가까운 걷기 가능 칸에 내려섬). working·asking·permission은 `Stand` 뒤 `timing.drag_linger_sec` 동안 머문 뒤 제 모드 행동(책상 점 / 앞 변 호출 자리)으로 돌아간다. 내려선 뒤에는 `react` 1회 뒤 `stand`(그 뒤 결과 행동), **대사 말풍선 없음** — 6.4 P39 확정(PM, 제안대로 — GAME_DESIGN §0-69 보충, SPEC F21 76행, ART §3c도 같게 고쳐짐)(7회차-6 R13-69).
- **지목 행동 아님**: 끌기·놓기는 `Engine`을 부르지 않는다 — 애정·심심함 척도·성장률·연속 카운트·응원 쿨다운이 바뀌지 않고(SPEC F21 76행·F9 16회차) 세이브에 남는 것도 없다(행동은 런타임 표시 상태).
- **배치 모드**: 캐릭터 누름을 받지 않는다(가구 끌기가 우선 — SPEC F7 12행·F21 77행). 배치 모드로 들어갈 때 끌리던 캐릭터가 있으면 `Return`으로 끝낸다.
- **널 캐릭터**(6.4 P38 확정 — PM, 제안대로, GAME_DESIGN §0-69 보충·SPEC F21 30행)(7회차-6 R13-69): 끌 수 있고, 놓으면 가구를 쓰지 않으며(`UsePoint` 없음 — 자유 행동이 없는 모드) `Stand` 뒤 `drag_linger_sec` 머문 다음 문 옆 대기 자리로 돌아간다.
- **창·포커스**: 숙소 창은 불투명 일반 창(`AllowsTransparency=false`)이라 클릭 통과 문제는 없다. 캡처 중 커서가 창 밖에서 떼어지면 `LostMouseCapture`·`MouseLeftButtonUp`의 화면 좌표로 "창 밖"을 판정한다(다중 모니터·DPI는 M30 ②). 숙소 창과 바탕화면 사이를 끌어 넘나드는 것은 1.5차(SPEC 미확정 20).
- **데이터 키**(F20 6단계): `ui.json` `drag.threshold`(DIU — 숙소 창·바탕화면 공용, 6단계 후속: 요약 띠 끌기도 같은 키라 ①에서 생김 — `DragGesture`도 ①의 것을 재사용(7회차-6 R13-72)), `timing.json` `drag_linger_sec`. 값은 데이터만 소유(7회차 PM P2 관례 — 문서에 근거 수치 없음).

TA
- TA21-1(7회차 SPEC F21): `DormWindow`는 `WindowStyle=None`·`Topmost=false`이고, 위치·배율을 바꿔 재시작하면 같은 값이다(F14 TA14-7과 짝). 열려 있어도 `BandWindow`가 보인다.
- TA21-2 **[7회차-6 폐기 — R13-67 쿼터뷰 투영 폐지, 대체 = TA21-15]**(7회차 ART D5): `geometry`를 32×16·벽 48·행 16으로 바꾼 픽스처에서 `Projection.TileTop(1, 0)`이 `(ox + 16, oy + 8)`이 되고 코드 수정이 없다. 기본값에서 1등급 10×8의 캔버스 = 1152×768, 5등급 18×14 = 2048×1216(ART §2a).
- TA21-3(7회차 SPEC F21): 1080p 작업 영역에서 5등급·S 1.0이면 표시 S가 0.75로 내려가고 저장 값은 1.0 그대로다.
- TA21-4 **[7회차-6 폐기 — R13-67·68(레이어 순서 변경: 벽 장식이 캐릭터·가구 아래), 대체 = TA21-16]**(7회차 ART §2d): `DepthOrder` — 키가 같은 가구와 캐릭터는 가구가 먼저, 캐릭터가 의자 점(footprint 안)에 있으면 의자 바로 뒤, overlay는 그 캐릭터 뒤. 벽 장식은 모든 캐릭터 뒤(레이어 6).
- TA21-5(7회차 SPEC F21): `PathFinder` — 가구 footprint·방 밖을 지나지 않고, 대각 이동이 없고, 막힌 목표는 `null`. 상태 전이 뒤 `transition_delay_sec` 안에 이동이 시작되고 말풍선은 같은 틱에 바뀐다.
- TA21-6(7회차 ART §7 L12): `assets/`가 비어 있으면 1단계 플레이스홀더로, `rig.json`만 있으면 색 사각형 파츠로 10명 모두 `walk`·`sit`·`work`가 재생된다(그림 0장 진행).
- TA21-7(7회차 SPEC F21)(6단계: "앞쪽 변" = z = D − 1 줄, 문 앞 타일 = `(door.col, 0)` 1칸, 문 옆 = `(door.col ± 1, 0)`(7회차-6 R13-67)): call 모드 호기는 앞쪽 변 타일에 서고 문 앞 타일로 가지 않는다. 충원 합류 몸은 문 앞 타일에서 나타난다. 널 몸은 문 옆에서 자유 행동이 없다.
- TA21-8(7회차 SPEC F21): 책상 1개(work 점 1)·working 호기 3개 → 정렬 설정 첫 캐릭터만 `work`, 둘은 `floor_work`. 정렬 설정을 바꾸면 배정이 바뀐다.
- TA21-9(7회차 SPEC F21): `rig.json`에 `ik`·`mesh` 같은 모르는 키가 있으면 로드 오류(그 캐릭터는 1단계 플레이스홀더 + `DataIssue`). 본 21개면 오류.
- TA21-10(7회차 ART D6): 스킨 `winter`에 `special_dance` 시트 행이 없고 `default`에 있으면 `winter`는 리그 경로(전용 → 공용 → 대체 사슬)로 재생되고 오류·경고가 없다.
- TA21-11(7회차 ART §6): `RigPlayer.Evaluate` — 선형·ease 구간 중간값, `attach`·`z` 계단식, 루트 반전 시 슬롯 x가 앵커 기준으로 뒤집힘, 부모 알파 곱(행렬 단위 테스트).
- TA21-12(7회차 SPEC F21): 숙소 창 좌클릭·우클릭·"?"/"!" 응답 창 동작이 요약 띠와 같은 `MenuModel`·`ResponseModel` 결과를 쓴다. 배치 모드 밖 가구 클릭은 무동작.
- TA21-14(7회차-5 R13-61): 숙소 창을 연 채 연대기 사건 → 창 안에 자막 1줄(표시 시간 뒤 사라짐). 창을 닫고 사건 2건 → 다시 열어도 자막 0줄, 연대기 로그에는 2줄. 요약 띠의 그리기 목록에는 어느 경우에도 자막이 없다(TA13-39와 짝).
- TA21-13(7회차 ART §6): `tools/RigImport`가 메시가 든 입력에서 출력 파일을 만들지 않고 0이 아닌 종료 코드와 대상 본·슬롯 이름을 낸다(픽스처 형식은 DragonBones 필드 확인 뒤 작성).
- TA21-15(7회차-6 ART v0.5 §2a·§2b, SPEC F21 44·46행): `Projection` — 기본 `geometry`에서 1등급 10×8 캔버스 = 960×576, 5등급 18×14 = 1728×864. `TileTopLeft(1, 0)` = `(96, 192)`, `CharacterAnchor(0.5, 0.5)` = `(48, 216)`, `FurnitureAnchor(x0 = 2, z0 = 0, d = 1)` = `(192, 240)`, `WallCellBottomLeft(2, 1)` = `(192, 128)`, `PickTile((100, 250))` = (1, 1), `PickWallCell((100, 100))` = (1, 1). `geometry`를 32×16·벽 48·행 16으로 바꾼 픽스처에서 `TileTopLeft(1, 0)` = `(32, 48)`이고 코드 수정이 없다. `Projection`에 `Wall` 형식 인자가 없다(정적 검사).
- TA21-16(7회차-6 R13-67·68, SPEC F21 47행·F7 59행): `DepthOrder` — 그리기 순서가 하늘 → 벽지·문 → 벽 장식 → 바닥 → 카펫 → (가구·캐릭터 정렬 목록) → overlay → 집힌 캐릭터 → 말풍선. z = 0 줄 책상(d = 1, 키 1) 뒤 벽 칸의 액자는 책상·모든 캐릭터보다 먼저 그려진다. 책상 앞 줄(z = 1.5)에 선 캐릭터는 책상 뒤에(나중) 그려지고, 책상보다 뒤 줄은 없다(z = 0 줄은 책상이 차지). 책상 work 점을 쓰는 캐릭터는 책상 바로 다음, 책상 overlay는 그 캐릭터 다음. 앞 변 z가 같은 가구 둘은 `x0` 순.
- TA21-17(7회차-6 R13-67, SPEC F21 71행): 방향 — 가로 성분 +로 걸으면 `BodyIntent.Dir == "right"`, −면 `"left"`, z로만 걸으면 직전 값 유지. 책상 work 점(`dir: "right"`)의 가구를 뒤집으면 그 점을 쓰는 캐릭터의 방향이 `"left"`. `Dir`이 `right`·`left` 외의 값을 갖는 경로가 없다. `sheet.json`에 `dirs.sw`가 있으면 스키마 실패(그 시트만 무시 + `DataIssue`).
- TA21-18(7회차-6 R13-69, SPEC F21 72행): `DragGesture.Exceeds` — 거리 = 임계면 거짓, 임계 초과면 참. 숙소 창에서 임계 이하로 움직이고 떼면 말 걸기 `Engine.Command(talk)` 1회(호출 중이면 응답 창 1개), 넘기면 그 호기의 포즈가 `carried`이고 발 앵커가 커서를 따라가며 떼어도 `Command`가 0건이다.
- TA21-19(7회차-6 R13-69, SPEC F21 73행): `DropResolver` — 걷기 가능 칸 위에 놓으면 `Stand(그 칸)`. 가구 footprint(점 아님) 위에 놓으면 가장 가까운 걷기 가능 칸(거리 동률이면 z 작은 쪽 → x 작은 쪽). 벽 영역(바닥 밖·창 안)에 놓으면 z = 0 줄의 가장 가까운 걷기 가능 칸.
- TA21-20(7회차-6 R13-69, SPEC F21 74행): humming·bored·off_duty·배정 없음 캐릭터를 빈 소파 점 칸에 놓으면 `UsePoint(소파, 점)`이고 다음 프레임부터 `sit`. 점이 차 있으면 `Stand`(가장 가까운 칸).
- TA21-21(7회차-6 R13-69, SPEC F21 75행): working·asking·permission 캐릭터를 소파 점에 놓아도 `UsePoint`가 아니라 `Stand`. 가짜 시계로 `drag_linger_sec × 1000 − 1`ms에는 그 칸에 있고, 그 뒤 원래 모드 행동(working = 책상 점, 호출 = 앞 변)으로 이동을 시작한다. 끌리는 동안에도 상태 말풍선·호출 강조가 그려진다.
- TA21-22(7회차-6 R13-69, SPEC F21 76행·F9 16회차): 같은 캐릭터를 10번 끌어 놓은 전후로 가짜 Engine의 `Command` 0건, 세이브의 그 캐릭터 애정·척도·`g_reset_sim_ms`·`streaks`·`cheer_cooldowns`가 같다.
- TA21-23(7회차-6 R13-69, SPEC F21 77행·F7 12행): 배치 모드에서 캐릭터를 누르고 임계 넘게 움직여도 `carried`가 되지 않고 위치가 그대로이며, 같은 동작으로 가구는 끌린다.
- TA21-24(7회차-6 R13-69, SPEC F21 78행): 창 클라이언트 영역 밖에서 떼면 `Return` — 다음 프레임에 집기 전 실수 위치·행동(같은 가구 점이면 다시 그 점)이다.
- TA21-25(7회차-6 ART v0.5 §7): lint — 공용 `rig.json`에서 `carried` 애니메이션을 지우면 오류, `furniture.json`의 `sprite`에 `dirs`가 있으면 로드 오류, `parts/torso_nw.png`가 있으면 경고, 2×1·H112 가구 PNG가 192×160이 아니면 오류(기본 `geometry`).
- TA21-26(7회차-6 R13-69, 6.4 P38·P39 확정): 널 캐릭터를 소파 점에 놓으면 `Stand`(가구 사용 없음)이고 `drag_linger_sec` 뒤 문 옆 대기 자리로 돌아간다. 어떤 캐릭터든 놓은 직후 포즈 순서가 `react`(1회) → `stand`이고 대사 말풍선이 그려지지 않으며 `Engine`·`Reaction`이 생기지 않는다(SPEC F21 76행). ~~(P38이 "널은 끌 수 없음"으로 정해지면 이 TA는 "널 누르고 움직여도 `carried` 아님"으로 바뀐다.)~~

