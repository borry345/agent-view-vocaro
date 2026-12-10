### F23. 바탕화면 모드 [1.5차 — 설계만, 1차 구현 범위 밖] (7회차 신설)

이 절은 **설계만** 적는다. 구현은 숙소 창(②) 뒤 1.5차이며, 1차 코드는 아래 인터페이스를 막지 않게만 짠다(행동 모드 표에 `desktop` 열 자리, 표시 모드 열거값 `desktop`)(7회차 SPEC F23, 7회차 R2).
- **창**: 캐릭터마다 투명 소형 `Window`(`WindowStyle=None`·`AllowsTransparency=true`·`Topmost=true`·`ShowInTaskbar=false`·`WS_EX_TOOLWINDOW`·`ShowActivated=false`), 크기 = 리그 캔버스 × 배율(데이터) +
  말풍선 여백. 클릭 통과는 F13 M7 결과를 따른다. 토글 켬 = 숙소 창에서 캐릭터 제거(가구만), 끔 = 숙소 창이 열려 있으면 문으로 걸어 들어오기, 닫혀 있으면 즉시 복귀(세이브 `settings.export_desktop`).
- **걷기 표면**: `EnumWindows`로 보이고(`IsWindowVisible`) 최소화되지 않고(`IsIconic` 거짓) 숨겨지지 않았고(`DwmGetWindowAttribute(DWMWA_CLOAKED)` 0) 도구 창이 아니고 우리 프로세스가 아닌 최상위 창의
  `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` 윗변 + 주 모니터 작업 영역 아래 변(작업 표시줄 위). 위 창에 가려진 윗변 구간은 뺀다(Z 순서 앞 창들의 사각형으로 잘라 냄). 표면 목록 갱신 주기는 데이터
  (`desktop.surface_poll_ms`). 서 있던 창이 움직이거나 사라지면(다음 갱신에서 그 구간이 없음) 낙하.
- **물리**: 중력 가속·낙하 최대 속도·걷기 속도는 데이터(`desktop.*`), 위치는 물리 px. 드래그 = 마우스 캡처로 창 이동, 놓으면 낙하. (6단계: 드래그는 숙소 창의 끌어서 옮기기와 **같은 조작**이다 — 클릭/끌기 구별은 5a R52 `DragGesture.Exceeds`·같은 키 `ui.json` `drag.threshold`를 공유하고, 끌리는 동안 포즈 `carried`(ART v0.5 §3c), 지목 행동이 아니다(애정·척도 무변화). 놓은 뒤의 규칙(낙하·창 가장자리)과 숙소 창 ↔ 바탕화면 넘나들기는 1.5차 착수 때(SPEC 미확정 19·20)(7회차-6 R13-69·70))
- **6단계 — 지금 고정하는 것만**(GAME_DESIGN §0-70, SPEC 16회차 F23 9행)(7회차-6 R13-70): 세부(창 가장자리 탐지, 다른 창과의 상호작용 종류, 작업 방해 한도)는 1.5차 착수 때 사용자와 다시 정하고, 이 절의 나머지 설계는 그때까지 **초안**으로 둔다. 1차와 맞물려 지금 고정하는 것은 둘이다 — (a) 숙소 창과 **같은 리그·같은 방향(`right`·`left`)·같은 포즈 묶음**(`poses.json` v2, 숙소 창 F21 6단계 "캐릭터 방향" 규칙 그대로)을 쓴다 (b) **끌기 조작과 클릭/끌기 구별 규칙**을 숙소 창과 공유한다(R52). 1.5차 전용 포즈 이름은 ART v0.5 §3c대로 `fall`(낙하)·`sit_edge`(창 위 가장자리에 앉기)·`climb`(창 옆면) — 그때 `poses.json`에 선택 키로 더하고 대체 사슬은 각각 `carried`·`sit`·`walk`(ART §3c). 아래 "작업 방해 한도" ⑤의 "창 가장자리 앉기"는 `sit_edge`로, "물리"의 낙하는 `fall`로 읽는다.
- **전체 화면 감지**(6단계 후속: 같은 식을 ①의 빼꼼 알림이 먼저 구현한다 — F13 6단계 후속, M31. 1.5차는 그 함수를 재사용(7회차-6 R13-73)): 전면 창(`GetForegroundWindow`)이 셸·우리 창이 아니고 그 `EXTENDED_FRAME_BOUNDS`가 그 모니터 사각형 전체와 같으면 모든 캐릭터 창을 숨기고, 아니게 되면 다시 보인다.
- **주 모니터만**: `Screen.PrimaryScreen` 작업 영역 밖으로 나가지 않는다(가장자리에서 방향 전환).
- **에이전트 연동**: 상태 말풍선 유지, "?"·"!"면 화면 가운데 아래로 걸어와 `wave`(세션당 1회 — 1단계 R28과 같은 장부를 쓰는 별도 키. 3단계: R28이 배지 규칙으로 바뀌어 장부가 없어졌으므로 바탕화면 모드가 sid별 "연출함" 집합을 따로 둔다 — GAME_DESIGN R13-46 "유지" 항목, 7회차-3 R13-46), 응답 창·우클릭 메뉴는 F22 그대로.
- **작업 방해 한도**(SPEC F23 "TECH에서 정한다"): ① 다른 창을 옮기거나 닫거나 크기를 바꾸는 API(`SetWindowPos`·`MoveWindow`·`PostMessage(WM_CLOSE)` 등)를 **우리 창 외 핸들에 호출하지 않는다**(정적 검사:
  `Desktop/**`에서 그 API의 첫 인자가 자기 창 핸들인지 리뷰) ② 포커스를 가져가지 않는다(`ShowActivated=false`, 클릭 때만 예외 — 응답 창·메뉴) ③ 호출 연출은 세션당 1회 ④ 캐릭터 간 장난은 화면 밖으로
  밀어내지 않는다 ⑤ 행동 후보는 데이터 `behavior.json` `modes.*.desktop` 열(가구 없음 — 작업 = 바닥에 앉아 노트북, 여가·배회·휴식 = 걷기·창 가장자리 앉기·추상 대화)(GAME_DESIGN §6).
- **새 실측**: M26(아래 6.2) — 창 가장자리 탐지 정확도(다양한 앱·DPI·가상 데스크톱), 전체 화면 감지, 소형 창 N개(명단 최대 10)의 유휴 CPU([1.5차] 상한 — 6.4 P16과 같은 방식).

### F23 구현 (2026-12-11, 첫 릴리즈 — 위 초안과 다르면 이 절이 이긴다)

- 설계: `docs/superpowers/specs/2026-12-11-desktop-mode-design.md`. 숙소 연출과 가구는 숙소 창 때 만든다.
- `Core/Desktop`: `SurfaceMap`(표면), `BodyPhysics`(중력·걷기·끌기), `ActorRoster`(띠 카드 → 나오는 캐릭터), `ActorBrain`(동작), `EffectTimeline`·`SoundCues`.
- `App/Desktop`: `DesktopStage`(타이머·창·조작), `ActorWindow`, `RigBody`(chibi-rig 0.2.0)·`PictureBody`, `SpeechBubble`, `ActorEffects`. `App/Sounds.cs`, `App/Win32/WindowTops.cs`.
- 설정값: `Default/desktop.json`. 세이브: `settings.export_desktop`(처음 끔), `settings.sound`(처음 켬).
- 행동 후보는 `behavior.json`이 아니라 `desktop.json`의 `rest`다.
- TA23-1~9: 리그 로드, 데이터, 표면·물리, 행동, 메뉴·설정, 몸, 창 탐지, 창·조작, 효과·소리 — 각 `Desktop*Tests`·`RigAssetTests`·`WindowTopsTests`·`EffectAssetTests`.
