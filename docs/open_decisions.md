# 나중에 한 번에 볼 항목

임의로 정한 것과 문서끼리 어긋나는 것을 모은다. "지금"은 현재 코드의 상태다. 결정이 나면 "결정" 칸을 채우고 명세에 반영한다.

## 문서끼리 어긋남

| # | 내용 | 지금 | 결정 |
|---|---|---|---|
| M1 | 띠 맨 아래 HUD: 목업은 `⚠ ◂N +N`만, F13은 재화 잔액·호출 수도 요구 | 명세대로 넣음(두 줄이 됨) | |
| M2 | 휴식 카드 배지: 목업은 "휴식" 글자, F13은 아이콘만 | 달 모양 아이콘 | |
| M3 | 널 카드 배지: 목업은 "배지 없음", F13은 일반 카드와 같이 표시 | 명세대로 배지 표시 | |
| M4 | 완료된 하위 행: 목업은 "Plan · 완료", F13 행 라벨 꼴은 "종류 이름 · 도구 이름 중" | 가짜 데이터는 "Plan"과 ✓ 표시 | |

## 임의로 정한 것

| # | 내용 | 이유·영향 | 결정 |
|---|---|---|---|
| D1 | 작업 순서를 "화면(가짜 데이터) → 연결"로 바꿈 | 사용자 승인(2026-12-09) | 승인 |
| D2 | `src`의 감지·저장·게임 계산은 고쳐 쓰고 화면만 새로 만듦 | `tech/`가 개정 전제 | 카드 띠 방향 승인(2026-12-09) |
| D3 | 카드 치수·색·퇴근 카드 투명도 0.45는 목업 값을 코드(`CardBandStyle`)에 둠 | 명세는 데이터 소유. 데이터 계획에서 `ui.json band.*`로 이전 | |
| D4 | 임시 초상(색 원)과 임시 배지 그림 | 에셋 없음 | |
| D5 | "플러그 뽑힘" 카드의 초상을 회색으로 | 목업 따름, 명세에는 없음 | |
| D6 | 툴팁은 Windows 기본 모양 | 목업은 흰 둥근 말풍선 | |
| D7 | HUD 문구 `♪ {balance}`, `호출 {count}` | 명세에 문구 없음 | |
| D8 | 설정 창의 오버레이·배율 항목 제거, 옛 띠는 오른쪽 가장자리에 붙고 높이만 저장 | 세이브 v3이 해당 설정을 없앰 | |
| D9 | 없어진 설정을 보던 기존 테스트 단언을 v3 필드 단언으로 교체 | 테스트 약화 아님 | |
| D10 | `ui.json`의 `band` 기본값 키를 선택 항목으로 추가, `schema_version`은 1 유지 | 데이터 계획에서 v2로 | |
| D11 | 세이브 v3에 `l2_enabled`를 넣지 않음 | 명세에서 기본값 미정(P5) | |
| D12 | 문서에 없는 데이터 값: 완료 표시 5초, 세션 악수·활동 대조 대기 30초, 빼꼼 나와 있는 시간 4초, 저장 재시도 15초, 손잡이 14×56, 집어넣기 180ms, 빼꼼 슬라이드 220ms·말풍선 폭 220, 끌기 판정 6, 카드 칸 106·트리 행 18·HUD 줄 24, 게이지 폭 3·색 `#FFC857`, 널 틴트 `#808890` | `timing.json`·`ui.json`·`characters.json`에서 바꾸면 됨 | |
| D13 | `ui.json`의 옛 키(`scales`·`default_scale`·`overlay_default`)와 `schema_version` 1은 띠 UI 작업까지 유지. 훅 매핑 v2·새 문구·초상 경로 규칙은 쓰는 단계에서 추가. `sync_timeout_sec`은 결정 모드 때 | 현행 띠 코드가 아직 사용 | |
| D14 | `EventRecordParser.Parse`는 그대로 두고 sid까지 돌려주는 `ParseDetailed`를 따로 추가 | 기존 호출부 유지(명세는 `Parse`의 반환형 변경) | |
| D15 | 훅의 조상 사슬 상한 16 | 명세는 실측(M25) 뒤 결정 | |
| D16 | AskUserQuestion은 `questions[].question`·`options[].label`을 읽음 | 키 이름이 공식 문서에 없음. 실제 세션에서 확인 필요(M24) | |
| D17 | `StopFailure`는 지금 일반 턴 종료로만 처리. 오류 표시·완료 연출 없음은 세션 판정 작업에서 | 계획 순서 | |
| D18 | 세션을 여는 용도로 `SessionStart`를 쓰던 통합 테스트는 `UserPromptSubmit`으로 교체, 설치 기록 없는 "읽을 수 없는 설정"의 기대값은 미설치로 변경 | 명세(F1 `meta_only`, R49)가 바뀐 동작을 정함 | |
| D19 | Stop 보류(F1 5단계, TA1-35)로 바뀐 기존 테스트 갱신: 하위 에이전트가 살아 있는 채 Stop을 보내던 7건은 하위 에이전트를 먼저 끝내거나(F12·Engine) 보류 상태를 단언(TA1-6)하도록, idle_prompt·헤드리스 폴백 턴 종료는 `TurnCompleted`를 기대하도록 바꿈 | 명세(TA1-20·35)가 바뀐 동작을 정함. 단언을 지우거나 약화하지 않음 | |
| D20 | 완료 행(R39)이 호기 번호를 예약하지 않음. 같은 aid가 다시 시작하면 옛 번호가 비어 있을 때만 되돌려 줌 | 명세의 "번호 유지"와 "가장 작은 빈 번호"(기존 테스트)가 겹침 | |
| D21 | 훅 이벤트 없이 트랜스크립트만으로 세션을 열던 기존 테스트 9건과 Fx 훅 매핑에 `SessionStart → meta_only`를 더함. 테스트는 `SessionStart`를 먼저 보내도록 바꾸고 "훅 없으면 열리지 않음" 단언을 새로 추가 | 명세 F1 5단계(TA1-34)가 바뀐 동작을 정함 | |
| D22 | 훅 무응답 감시(`HookSilenceMonitor`): 헤드리스 세션은 설치 전 안내에서도 뺌, 설치 전 세션은 마지막 활동 뒤 T가 지나면 안내에서 빠짐(퇴근 신호가 없어서), 자가 시험 sid는 생성자 인자(기본 `selftest`)로 받음, 설치 시각을 모르면 새로 시작한 세션을 모두 설치 전으로 봄 | 명세는 "퇴근하면 사라진다"만 적고 퇴근 신호 경로가 없음 | |
| D23 | `LabelResolver.Label`: 명세 시그니처 `(SessionCard, LabelSource, Func)`는 카드에 세션 제목이 없어 쓸 수 없어, 원재료를 받는 `Label(kind, sid, sessionTitle, folderLabel, displayName, source)`로 만듦(`text` 함수 인자는 뺌 — 널 카드도 같은 규칙이라 문구 조회가 없음). `CardOrder`는 휴식 카드끼리 0을 돌려주고 안정 정렬에 명단 합류 순을 맡김. 새 테스트 프로젝트 `AgentView.Band.Tests`(Layout·Control·Issues 용). |
| D24 | 카드 구성(`SessionCards`) 임의 결정: ①`TuckState.Tuck(key, isNullSid=false)`로 키 종류를 받음(저장이 chars/null_sids로 갈라져서) ②`SessionView.DoneSubagents`를 `DoneSubagentView(Aid, UnitNumber, AgentType)` 목록으로 바꿈(완료 행에 호기 번호·종류가 필요, 계획 4 테스트는 `.Select(Aid)`로 고침) ③`CardContext`에 `Locked`·`Text`(표시 문구 조회, 없으면 키 그대로)·`AvailableHeight`·`ExpandedSids` 추가, `BandModel`에 `Effects`(`SessionEffect(sid, CardEffect)`)·`OnLeave` 추가, `BandCards`에 `Members`·`Stack` 추가 ④남은 시간 마감 키는 `sid|aid`(메인은 `sid|`) ⑤HUD 줄 수 = 잔액·호출·잠금 3줄 + 앱 경고(0이면 없음) + 접힌 수(0이면 없음) ⑥퇴근 카드는 세션 제목이 남아 있지 않아 제목 설정에서도 sid 앞 8자(폴더 설정이면 폴더) ⑦표시 상태가 하위 호출이 아니면 머문 시간은 메인 호기 기준(콧노래 중 하위가 일하는 경우 포함) ⑧문구 키 추가: `ui.card.row.unknown`·`ui.card.row.with_tool`·`ui.card.tooltip.subagent_wait`·`ui.card.tooltip.stay`·`state.idle` ⑨헤드리스 세션도 일반 세션처럼 카드가 됨(명세에 제외 규정 없음). |
| D25 | 띠 코어 묶음 C 임의 결정: ①`DecisionBook`(L2 대기 요청 장부)은 ①에 L2가 없어 만들지 않음(`PendingDecision` 형식만 둠) ②응답 창 선택지 버튼은 첫 질문의 선택지만 `option:<i>`로 냄(질문이 여럿인 경우는 L2 작업 때) ③`AppIssueBook`의 같은 건 판정 = 종류 + 요약 키 + 인자(훅 무응답 3원인이 요약 키로만 갈리므로) ④`PeekModel`은 `T0Ms`가 null이면 지금을 주기 시작으로 봄 ⑤`MenuItem` 이름이 WPF와 겹쳐 App의 `CardPreview`·`UnitMenu`에 `using MenuItem = System.Windows.Controls.MenuItem;` 별칭을 둠(두 파일은 계획 7에서 다시 씀) ⑥메뉴 `header` 문구 키 `ui.card.menu.header`는 `{label} · {state} · {stay}` 자리표시 문구 ⑦`ResponseModel`의 `Handled`는 메인이면 카드의 호출 대상이 메인이 아니거나 호출이 아닐 때, 하위면 그 호기가 호출 상태가 아닐 때 ⑧`SessionCard.CallSinceMs`(호출 대상 호기의 `StateSinceTs`) 추가. |

## 남은 결함·빈틈

- 손으로 고친 세이브의 새 설정 값이 잘못되면 세이브 전체가 손상 처리됨(`band_pos`·`label_source`만 관용).
- `settings.dorm_window`를 아직 쓰지 않음. 숙소 창 작업에서 없으면 기본값으로 읽어야 함.
- 옛 버전 백업에서 복구하면 `save.v<N>.bak.json`이 남지 않음(기존 동작).
- 테스트 빈틈: v2 로드 때의 `save.v2.bak.json`, 기본 `ui.json` `band` 읽기.
- 미확인: Windows 확대 배율 125%·150% 화면, 트레이 정상 종료 때의 즉시 저장.
- 미확인: 훅의 AOT 게시 빌드와 실행 시간, 실제 터미널에서 잡히는 `host_pid`(M25·M27).
- 사용자가 덮어쓴 옛 `hook_mapping.json`(v1)에는 `SessionStart` 규칙이 없어 시작 사건이 활동으로 보임.
- 카드 띠 화면 중 아직 그리지 않은 것(계산은 Core에 있음): 끌어 옮기기, 집어넣기, 빼꼼 알림, 응답 창, 남은 시간 게이지 그리기. 카드·툴팁·우클릭 메뉴는 `CardBandPresenter`로 실제 모델에 연결됨(D27).

| D26 | 엔진 연결(계획 6) 임의 결정: ①`CatchupRunner.Run`에 선택 인자 `observe`(이벤트·스캔을 받는 콜백)를 추가해 따라잡기가 읽은 묶음을 `HookSilenceMonitor.Observe`로 넘김 ②`SessionTokens`는 열려 있는 세션의 라이브 `TokenDelta.Total`(메인·하위 모두)을 합산하고 세션이 닫히면 지움 ③`AskContents`는 호기별 최신 1건, `AskClose`의 `Ref`가 그 `ToolUseId`와 같을 때만 지움 ④완수 효과는 세션당 1개(새 완수가 옛것을 대체), `Tick`에서 `UntilMs` 지나면 지움 ⑤`ParseFault`·`AgentExit`는 신호 적용 뒤 순서로 처리 | 명세에 세부 순서·보관 방식이 없음 | |
| D27 | 띠 UI 1단계 임의 결정: ①`CardBandPresenter`가 `BandModel`→`SessionCards`→렌더러→툴팁·메뉴를 한 번에 만들고, 메뉴는 `IBandActions`(답하기·터미널·숙소에서 보기·잠시 치우기·트리 펼침)만 부른다 ②툴팁 폭 128·최대 140×70은 승인된 미리보기 값 그대로(ui.json 이전 예정) ③잠시 치우기 키는 캐릭터 id, 널 캐릭터는 세션 id ④`--preview-cards`는 이제 가짜 `BandModel`로 같은 경로를 탐(`UnitState`에 완료가 없어 휴식+완수 효과로 표현) | 명세에 연결 단위·키 규칙이 없음 | |

## D28 — 실제 띠 창 `CardBandWindow` (계획 7 둘째 조각)
- 임의 결정: 1세대 `BandWindow`는 `App`에서만 떼고 파일은 남겼다(`BandScene`·`BandRenderer`·`UnitMenu`가 테스트와 얽혀 있어 삭제하지 않는다). 정리는 계획 8에서 한다.
- 임의 결정: 잠시 치우기(`TuckState`)는 창 안 메모리에만 둔다. 저장(`SaveModel.Tucked`) 연결은 계획 8.
- 임의 결정: 답하기(`Reply`)는 응답 창을 만들 때까지 아무것도 하지 않는다. 터미널은 `host_pid`의 주 창을 앞으로 가져온다(창이 없으면 무시).
- 임의 결정: 집어넣은 상태의 손잡이는 `ui.json` `handle_width/height`(없으면 14×56)의 어두운 막대와 `◂`이다. 목업 모양과의 비교는 아직 안 했다.
- 임의 결정: HUD 우클릭 메뉴는 상점·숙소·모집·설정·띠 숨기기(트레이 메뉴와 같은 키). 위치 잠금 토글은 아직 메뉴에 없다.
- 미검증: 실제 창의 끌기·집어넣기·여러 모니터·125%/150% 확대는 눈으로 확인하지 못했다(결정 로직은 `BandStow`·`DragGesture` 테스트가 덮는다).

| D29 | 응답 창(F22) 임의 결정: ①①에는 L2가 없어(D25) `L2Available=false`로 `ResponseModel`을 불러, 창에는 정보와 "터미널로" 버튼만 나옴(허용·거부·선택지는 L2 작업 때) ②세션 토큰은 0으로 넘김(표시 안 함) ③창은 코드로만 그린 임시 모양이며 목업과 비교하지 않음(계획 7 마지막 스크린샷 검증에서 비교) ④창은 열린 동안 매 스냅샷마다 다시 만들고, 카드가 사라지면 닫힘. |

## D30. 빼꼼 알림 연결 (R57, F13)

- ① 판정은 `PeekModel`이 하고, 앱은 주기 시작 시각(`T0Ms`)만 가진다. 호출이 없어지면 `T0`를 비우고 다시 생기면 그 시각부터 센다.
- ② `FullscreenFront`는 항상 `false`로 넘긴다. 전체 화면 감지는 아직 없다(계획 8에서 확인).
- ③ 초상은 카드와 같은 임시 색 원이다. 모양은 코드로 그린 임시 모양이며 목업 A-6과 스크린샷 비교는 마지막 검증 때 한다.
- ④ 알림 위치는 띠 손잡이 높이에 맞추고, 오른쪽 절반(35px)은 작업 영역 밖으로 둔다. 말풍선 글자는 세션 이름이다.
- ⑤ 알림을 누르면 응답 창(D29)을 열고, 왼쪽으로 끌면 `BandStow.Decide(OnPeek)`대로 띠를 되돌린다.
- ⑥ 전용 단위 테스트는 없다. 판정은 기존 `PeekModelTests`, `BandStow` 테스트가 다룬다.

## D31. 카드 남은 시간 게이지는 ①에서 그리지 않는다 (F13, F22)

- `spec/F13` 수용 기준대로 응답 기능(L2)이 꺼져 있으면 게이지는 없다. ①에는 L2가 없으므로(D25) 그리지 않는다.
- `DeadlineGauge.Fraction`과 `SessionCard.DecisionDeadlineMs`는 L2 때 쓰도록 남긴다. 그때 그리기는 카드 배지 둘레에 그린다(그림 파일 없이, 토큰 링과 다른 자리).
