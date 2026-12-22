# 나중에 한 번에 볼 항목

임의로 정한 것과 문서끼리 어긋나는 것을 모은다. "지금"은 현재 코드의 상태다. 결정이 나면 "결정" 칸을 채우고 명세에 반영한다.

## 문서끼리 어긋남

| # | 내용 | 지금 | 결정 |
|---|---|---|---|
| M1 | 띠 맨 아래 HUD: 목업은 `⚠ ◂N +N`만, F13은 재화 잔액·호출 수도 요구 | 명세대로 넣음(두 줄이 됨) | |
| M2 | 휴식 카드 배지: 목업은 "휴식" 글자, F13은 아이콘만 | 달 모양 아이콘 | |
| M3 | 널 카드 배지: 목업은 "배지 없음", F13은 일반 카드와 같이 표시 | 명세대로 배지 표시 | |

## 임의로 정한 것

| # | 내용 | 이유·영향 | 결정 |
|---|---|---|---|
| D3 | 카드 치수·색·퇴근 카드 투명도 0.45는 목업 값을 코드(`CardBandStyle`)에 둠 | 명세는 데이터 소유. 데이터 계획에서 `ui.json band.*`로 이전 | |
| D4 | 임시 초상(색 원)과 임시 배지 그림 | 에셋 없음 | |
| D10 | `ui.json`의 `band` 기본값 키를 선택 항목으로 추가, `schema_version`은 1 유지 | 데이터 계획에서 v2로 | |
| D13 | `ui.json`의 옛 키(`scales`·`default_scale`·`overlay_default`)와 `schema_version` 1은 띠 UI 작업까지 유지. 훅 매핑 v2·새 문구·초상 경로 규칙은 쓰는 단계에서 추가. `sync_timeout_sec`은 결정 모드 때 | 현행 띠 코드가 아직 사용 | |
| D14 | `EventRecordParser.Parse`는 그대로 두고 sid까지 돌려주는 `ParseDetailed`를 따로 추가 | 기존 호출부 유지(명세는 `Parse`의 반환형 변경) | |
| D18 | 세션을 여는 용도로 `SessionStart`를 쓰던 통합 테스트는 `UserPromptSubmit`으로 교체, 설치 기록 없는 "읽을 수 없는 설정"의 기대값은 미설치로 변경 | 명세(F1 `meta_only`, R49)가 바뀐 동작을 정함 | |
| D19 | Stop 보류(F1 5단계, TA1-35)로 바뀐 기존 테스트 갱신: 하위 에이전트가 살아 있는 채 Stop을 보내던 7건은 하위 에이전트를 먼저 끝내거나(F12·Engine) 보류 상태를 단언(TA1-6)하도록, idle_prompt·헤드리스 폴백 턴 종료는 `TurnCompleted`를 기대하도록 바꿈 | 명세(TA1-20·35)가 바뀐 동작을 정함. 단언을 지우거나 약화하지 않음 | |
| D20 | 완료 행(R39)이 호기 번호를 예약하지 않음. 같은 aid가 다시 시작하면 옛 번호가 비어 있을 때만 되돌려 줌 | 명세의 "번호 유지"와 "가장 작은 빈 번호"(기존 테스트)가 겹침 | |
| D21 | 훅 이벤트 없이 트랜스크립트만으로 세션을 열던 기존 테스트 9건과 Fx 훅 매핑에 `SessionStart → meta_only`를 더함. 테스트는 `SessionStart`를 먼저 보내도록 바꾸고 "훅 없으면 열리지 않음" 단언을 새로 추가 | 명세 F1 5단계(TA1-34)가 바뀐 동작을 정함 | |

## 남은 결함·빈틈

- 손으로 고친 세이브의 새 설정 값이 잘못되면 세이브 전체가 손상 처리됨(`band_pos`·`label_source`만 관용).
- 옛 버전 백업에서 복구하면 `save.v<N>.bak.json`이 남지 않음(기존 동작).
- 테스트 빈틈: v2 로드 때의 `save.v2.bak.json`, 기본 `ui.json` `band` 읽기.
- 미확인: Windows 확대 배율 125%·150% 화면, 트레이 정상 종료 때의 즉시 저장.
- 미확인: 훅의 AOT 게시 빌드와 실행 시간, 실제 터미널에서 잡히는 `host_pid`(M25·M27).
- 사용자가 덮어쓴 옛 `hook_mapping.json`(v1)에는 `SessionStart` 규칙이 없어 시작 사건이 활동으로 보임.
- 미확인(띠): 옆 모니터로 띠를 옮긴 경우, 실제 전체 화면 앱 앞에서 빼꼼 알림이 건너뛰는지, 트레이 메뉴와 맨 아래 줄의 ⚠·◂N 누르기, 트리 행 누르기. 판정 로직은 테스트가 덮는다.

| D26 | 엔진 연결(계획 6) 임의 결정: ①`CatchupRunner.Run`에 선택 인자 `observe`(이벤트·스캔을 받는 콜백)를 추가해 따라잡기가 읽은 묶음을 `HookSilenceMonitor.Observe`로 넘김 ②`SessionTokens`는 열려 있는 세션의 라이브 `TokenDelta.Total`(메인·하위 모두)을 합산하고 세션이 닫히면 지움 ③`AskContents`는 호기별 최신 1건, `AskClose`의 `Ref`가 그 `ToolUseId`와 같을 때만 지움 ④완수 효과는 세션당 1개(새 완수가 옛것을 대체), `Tick`에서 `UntilMs` 지나면 지움 ⑤`ParseFault`·`AgentExit`는 신호 적용 뒤 순서로 처리 | 명세에 세부 순서·보관 방식이 없음 | |

## D35. 계획 8 첫 조각: 접기 저장, 에이전트 종료 감시, 훅 설치 시각 (F13 R38, F14 tucked, F17)
- 접은 카드 집합(`SaveModel.Tucked`)을 띠가 처음 그릴 때 복원하고, 접거나 자동 해제될 때 저장한다(`App.SaveTuck`). 널 sid는 첫 스냅샷에 카드가 없으면 정리한다(`TuckState.PruneNullSids`, 테스트 있음). 실제 캐릭터 id는 명단 접근이 띠 쪽에 없어 정리하지 않는다. 세션이 없는 접은 휴식 카드가 `sessions_only`에서 돌아오는 규칙(R13-62)과 충돌하지 않게 하려는 선택이다.
- `IngestWorker`는 `AgentExits`와 `EventPolled`를 이미 채운다(코드 확인). 앱이 `AgentWatch`를 넘기지 않아 종료 감시가 꺼져 있던 것을 `new AgentWatch(new ProcessProbe())`로 연결했다.
- 훅 설치 시각을 시작 때와 설치 직후 `Engine.SetHookInstalledAt`에 넘긴다(훅 무응답 판정용).
- 아직 안 한 것: 앱 이상 장부(`AppIssueBook`)의 App 연결과 HUD 경고 수, 전체 화면 감지, 1세대 창 정리, 훅 NativeAOT·시작 시간.

## 훅 NativeAOT 실측 (2026-12-10, M14)
- `dotnet publish`(AOT)가 이 PC에서 성공했다. `agentview-hook.exe` 2.5MB, 테스트 프로필에서 `PostToolUse` 30회: 첫 실행 96ms, 중앙값 30ms. 방식은 1안(NativeAOT)을 유지한다.
- `publish.ps1`은 이 PC의 PowerShell 실행 정책 때문에 바로 실행되지 않았다. 정책을 우회하지 않고 훅 게시 명령만 직접 실행했다. 앱 게시(단일 파일)는 이번에 확인하지 않았다.
- `host_pid`는 창이 없는 백그라운드 셸에서 돌려 null이었다(조상 사슬 8개는 기록됨). 실제 터미널(Windows Terminal·VS Code·conhost)에서의 값과 터미널 앞으로 가져오기는 미확인(M25).

## D42. 상점 창 새 디자인과 보관함 배치 삭제 (F5·F6·F7, 2026-12-10)

- 사용자가 A안 승인: 상점 창(충원·숙소·간식·가구)만 새로 만들고, 폐기된 칸 번호 배치 화면은 지웠다. 숙소 창(F21)이 생기기 전까지 가구를 배치할 화면이 없다. 엔진의 `place`·`unplace`는 격자 배치로 바꿀 때 함께 고친다.
- `dorm.json`에는 방 크기·문 위치가 없고 칸 수(`floor_slots`·`wall_slots`)만 있어 F06과 다르다. 숙소 탭은 방 크기를 표시하지 않는다.
- 초상화는 `assets/characters/<id>/<skin>/portrait.png`를 먼저 읽는다. 없으면 상점은 색 원, 띠는 기존 임시 그림이다.

## D44. 순서 변경과 에셋 폴더 (2026-12-11, 사용자 결정)

- 숙소 창(F21)은 첫 릴리즈 뒤로 미루고 바탕화면 모드(F23)를 먼저 한다. F23의 숙소 연출과 가구 상점은 설계 때 다시 정한다.
- 에셋 원본은 `assets/` 하나에 둔다(구조는 `assets/README.md`).
- `assets/effects/`, `assets/sounds/`는 출처를 확인한 파일만 커밋한다(`assets/CREDITS.md`). 확인해서 커밋한 것: bonk·pat 그림과 소리, "?"·"!" 그림.
