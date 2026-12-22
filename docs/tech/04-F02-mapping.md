### F2. 세션↔캐릭터·호기 매핑

**구현**: `AgentView.Core.Assign.Assigner`가 유일한 배정 결정자다. 입력은 세션 열림·닫힘 신호(`SessionTracker`가 발행),
**배정 가능 캐릭터 목록**(`IReadOnlyList<AssignableChar>`, `AssignableChar(CharId, JoinSeq)` — `Engine`이 I4의 `Roster`에서 고아를 뺀
명단으로 만들어 넘기는 데이터, 2회차 N15: `Assigner`는 I4 네임스페이스 `AgentView.Core.Game`을 `using`하지 않는다), 즐겨찾기 순서,
단골 표. 출력은 `sealed record Assignment(string Sid, string? CharId, long AssignedAtMs, int AssignSeq, long? CutAtMs)`(5회차 #3).
**널 캐릭터 = `CharId == null`**이다 — 별도 형식·상수(`NullChar`, `CharId.Null`)를 두지 않는다. 캐릭터 id는 5절 전체에서 `string`이고
널 캐릭터는 `characters[]`에 없는 별도 객체(F4)이므로 id 값이 없다는 뜻을 `null`로 표현하는 것이 SPEC의 "널 캐릭터"와 맞는다
(`Assignment?` 자체가 `null`이면 "배정 없음", `Assignment.CharId`가 `null`이면 "널 캐릭터 배정"으로 구분한다, 5회차 #3). `cut_at_ms`(`CutAtMs`)는 R5의 지급
하한(아래)이며, 값이 없음은 C# `null`로 쓴다(3회차의 `None`, 4회차: 스택 전환).

- 배정 우선순위(SPEC F2) 구현 순서: `FavoritesFree`(즐겨찾기 시각 내림차순) → `RegularOf(cwdKey)`가 비어 있으면
  → `IdleByJoinOrder` → 널(`Assigner` 내부 private 메서드 이름, 5회차 #3).
- 폴더 키(`cwd_key`)는 R8: `Path.TrimEndingDirectorySeparator(Path.GetFullPath(cwd)).ToLowerInvariant()`(Windows에서
  `/`→`\`, `.`·`..` 정리, 끝 구분자 제거, 소문자 — 3회차의 `normcase(normpath())`와 같은 의미, 4회차: 스택 전환). 표시용
  폴더명은 정규화 전 cwd의 마지막 요소(`Path.GetFileName(Path.TrimEndingDirectorySeparator(cwd))`). `GetFullPath`가 상대 경로를
  현재 디렉터리 기준으로 확장하므로 입력 cwd가 절대 경로가 아니면 확장하지 않고 소문자·구분자 치환만 한다.
- 같은 폴더 동시 세션: 단골은 이미 다른 세션이 쥐고 있으면 "담당 세션 있음"이 되어 자연히 건너뛴다.
- 빈자리 채우기 `FillVacancies(now)`: 진짜 캐릭터가 빌 때(퇴근·충원·고아 복귀·명단 증가) 호출. 널 세션을 시작 시각
  오름차순으로 순회하며 위 우선순위로 빈 캐릭터를 고른다. 같은 틱에 새 세션 열림과 빈자리가 겹치면 `FillVacancies`를
  먼저 실행한 뒤 새 세션을 배정한다(SPEC F2 "널 교체가 먼저", 5회차 #3).
- 호기 번호: 세션마다 `used_numbers` 집합. 메인 = 1. `SubagentStart` 때 2부터 가장 작은 빈 번호. 해제는
  `SubagentStop`·정체·세션 퇴근.
- 호기 인스턴스 ID(R9): 메인 = `"{sid}#m{assign_seq}"`, n호기 = `"{sid}#a{agent_id}"`. 응원 쿨다운은 이 ID에
  붙으므로 번호를 재사용해도 쿨다운이 이어지지 않는다(SPEC F9⑦).
- 세션 열림 정의: 퇴근 상태가 아닌 세션에 처음 활동이 보일 때, 또는 `off_duty`인 세션에 새 활동이 올 때(재배정, 새
  `assign_seq`). 재배정 시 `session_links[sid]`의 `start_recorded`·`first_wait_recorded`는 **새 assign_seq마다 false로
  초기화**한다(2회차 L4, SPEC F11·F14 6회차 "배정 회차 단위").
- **지급 하한 `cut_at_ms`**(2회차 K1): (가) 앱 실행 중(라이브 모드)에 **처음 본 새 세션 ID**가 진짜 캐릭터를 받으면 `cut_at_ms
  = null` — 세션의 첫 레코드부터 재화·경험치를 준다. (나) 널 → 진짜 캐릭터 교체: `cut_at_ms = 교체 시각`. (다) 앱 시작·게이트
  재개 시점에 이미 진행 중이던 세션이 배정받을 때: `cut_at_ms = 배정 시각`(그 이전 토큰은 F18 따라잡기 규칙으로 재화만).
  (라) 퇴근 뒤 같은 sid 재배정: `cut_at_ms = null`(직전 회차 종료 이후의 레코드는 모두 새 회차 몫).
  `AssignOrigin` 대응(6회차 #8): `AssignOrigin.Reopen`의 의미 = (다) 중 **게이트 재개** 시점에 진행 중이던 세션의 배정(cut = 배정 시각, PM 결정 ①).
  (라) 퇴근 뒤 재배정은 `LiveNew`(cut = `null`)다. 코드 대조(커밋 773a2c4): `CatchupRunner.cs:130`은 시작·게이트 재개 모두 링크가 없으면 `StartupInflight`를
  넘기고 `Reopen`을 넘기는 호출자는 없다 — `Assigner.OnOpened`가 `LiveNew`가 아닌 모든 출처에 cut = 배정 시각을 주므로 결과는 같다(6회차 #8).
  (마) **`origin="resumed"`**(3회차 #1): 앱 재시작·게이트 재개 때 세이브 `session_links`에 같은 sid가 있고 그 세션이 아직 퇴근
  전이면(SPEC F2 149행 "같은 세션 ID가 퇴근 전에 다시 보일 때 이전 캐릭터를 그대로") 새로 배정하지 않고 **저장된 `char_id`·
  `assign_seq`를 유지**한다. `start_recorded`가 true면 `session_start`를 다시 기록하지 않고 `first_wait_recorded`도 유지한다.
  `cut_at_ms = 재개 시각`(앱 시작 또는 게이트가 다시 열린 시각) — 꺼짐·안내 화면 구간의 메시지는 F18 따라잡기 규칙(재화만)으로
  처리되고, 재개 이후 타임스탬프의 메시지만 라이브로 재화·경험치를 받는다. 저장된 캐릭터가 그 사이 고아가 되었어도 진행 중
  세션이므로 유지한다(F4).
  **컷 단위 = 메시지**(3회차 #9, 사용자 2026-11-09 확정, SPEC 7회차 새 문구 "컷 시각(교체·배정·재개) 이후 타임스탬프의 메시지부터
  재화·경험치 반영, 컷 순간 진행 중이던 턴의 나머지 메시지도 새 캐릭터가 받는다"): `cut_at_ms`는 턴 경계가 아니라 메시지
  `timestamp` 비교(`ts ≥ cut_at_ms`)로 적용한다. 컷 순간 진행 중이던 턴은 컷 이후 메시지만 그 캐릭터의 몫이고, 그 부분 턴도 턴
  종료 때 정상 정산된다(F12).
- 단골 갱신: 세션이 `off_duty`로 바뀌는 순간, **그 시점의 담당이 진짜 캐릭터**이고 그 세션의 시작(배정)이 첫 실행 이후이고
  앱이 그 세션을 "실행 중에 보았거나 꺼지기 전에 배정했던" 경우에만 `folder_regulars[cwd_key] = char_id`. 널로 시작했다가
  진짜로 교체된 세션도 종료 시점 담당이 진짜면 갱신하고, 널인 채 끝나면 갱신하지 않는다(2회차 L3, SPEC F2 6회차 172행).
  꺼진 동안·안내 화면 구간에 시작·종료된 세션과 기준선 이전 세션은 갱신하지 않는다(F18 규칙과 동일).
- **session_links 보존·정리**(O): `off_duty`가 된 세션의 링크는 퇴근 오버레이 유지 시간 + T가 지나면 세이브에서 지운다(같은
  sid가 다시 오면 새 배정이므로 필요 없음). `null_sessions`는 퇴근·교체 즉시 지운다.
- 고아 캐릭터(R14): 풀에 없는 명단 캐릭터는 배정 후보에서 빠진다. 진행 중 세션을 맡은 고아는 그 세션이 끝날 때까지
  유지한다.
- **휴직 `on_leave`**(SPEC 12회차 F2, GAME_DESIGN §0-49 층 3·PM 보충 ⑥, 7회차-3 R13-49): 고아와 같은 경로로 처리한다 — `Engine`이 `Assigner.SetAssignable`에 넘기는 목록을 **"고아가 아니고 `on_leave`가 아닌 명단"**으로 만든다
  (`Assigner`는 휴직을 모른다 — N15 비참조 유지). 따라서 즐겨찾기·단골·안 쓰는 캐릭터 세 순위와 `FillVacancies`(널 교체) 모두에서 빠지고, 전원 휴직이면 자연히 널 캐릭터가 맡는다. 이미 담당 세션이 있는 캐릭터를 휴직시키면
  그 `Assignment`는 건드리지 않는다(세션 끝까지 유지 — 고아 규칙과 같음). **복직**은 배정 가능 목록에 다시 넣을 뿐 `FillVacancies`를 부르지 않는다(SPEC "다음 세션부터" 문언 — 그 순간의 널 세션을 바로 교체하지 않음, 6.1 C26). 다음 빈자리 사건(퇴근·충원 등)부터는 후보다.
  토글은 `Engine.Command(CommandKinds.OnLeave = "on_leave", charId)` — 게임 규칙(척도·애정 동결)이 걸리므로 App이 세이브를 직접 바꾸는 UI 설정(5.4 "UI 소유 설정")이 아니다. 숙소 창 메뉴에서만 활성(F22). 저장 = 세이브 `on_leave[]`(F14 v3).

TA
- TA2-9(7회차-3 R13-49): 명단 미쿠·린, 린 `on_leave` → 새 세션 A는 미쿠, B는 널. 린이 즐겨찾기·A 폴더 단골이어도 같다. 린 복직 직후 B는 널 그대로이고, A 퇴근(빈자리) 때 B가 교체 후보 중 합류 순으로 고른 캐릭터를 받는다.
  미쿠가 A를 맡은 채 휴직하면 A의 배정은 그대로이고 다음 새 세션은 미쿠를 받지 않는다. 명단 전원 휴직이면 새 세션은 모두 널.
- TA2-1(4회차: 스택 전환): `Assigner`는 `AgentView.Core`(net8.0)의 UI·파일 I/O 비의존 클래스이며 SPEC F2의 예시(미쿠·린, 세션 A·B·C, A 퇴근 → C 교체)가 단위 테스트로 재현된다.
- TA2-2: 어떤 시점에도 `char_id → sid` 역색인의 값은 1개 이하(불변식 검사를 디버그 빌드에서 매 틱 수행).
- TA2-3: 널 세션의 토큰 델타는 `Economy.CreditTokens`(5회차 #3) **내부의 `isReal` 필터**에서 버려진다(R5 — 문언 정정, 효과는 "도달 전 버림"과 같다, 6회차 #22). 널→진짜 교체 세션과 시작 시점에
  이미 진행 중이던 세션·재개(resumed) 세션은 `cut_at_ms` 이후 타임스탬프의 메시지만 재화·경험치로 가고(컷 단위 = 메시지, SPEC
  7회차 문구 — 3회차 #9), 실행 중 처음 본 새 세션은 첫 레코드부터 간다(2회차 K1).
- TA2-4: `session_links`(sid→char_id·assign_seq·assigned_at·cut_at)와 `null_sessions`(sid·cwd·started_at)는 세이브에
  저장되고 토큰은 저장하지 않는다.
- TA2-5(2회차 L3): 널로 시작해 미쿠로 교체된 뒤 퇴근한 세션은 `folder_regulars[cwd_key] = miku`, 널인 채 퇴근한 세션은
  단골 표 무변경.
- TA2-6(2회차 L4): 퇴근 후 같은 sid가 재배정되면 `first_wait_recorded=false`가 되어 새 회차의 첫 "?"/"!"에서
  `first_wait`가 다시 기록된다.
- TA2-7(2회차 N15, 4회차: 스택 전환): `src/AgentView.Core/Assign/*.cs`에 `AgentView.Core.Game` 네임스페이스 참조(`using` 또는
  정규화된 이름 `AgentView.Core.Game.`)가 없다(5c 정적 검사 테스트 `PolicyTests`).
- TA2-8(3회차 #1): 미쿠가 맡은 세션 S가 진행 중일 때 앱을 재시작하면, 재시작 후에도 S는 미쿠(같은 assign_seq)이고 연대기의
  S `session_start`는 전후 합쳐 1건이며, 재개 시각 이전 타임스탬프의 메시지는 경험치에 들어가지 않는다(재화는 따라잡기 규칙만).

