### F10. 상호작용 추상 대화

- `chatter.json`: `interval_sec = [120, 360]`[기본값, 균등 분포 난수], `lines[] = {kind: chat|praise|prank|solo, icon,
  text_key, min_stage?}`. 다음 대화 시각은 벽시계가 아니라 앱 내부 단조 시계로 잡는다(꺼진 동안 몰아서 나오지 않게).
- 참여자: 화면에 보이는 진짜 캐릭터의 몸(캐릭터 단위로 중복 제거) 중 무작위 2명. 1명이면 `solo`. 널은 제외.
- 애정·척도에 어떤 호출도 하지 않는다(`Chatter.cs`는 `CharacterSim`을 참조하지 않는다 — 5c 정적 검사 테스트로 확인, 4회차: 스택 전환).
  `min_stage` 조건은 `Chatter.Tick(long monoMs, IReadOnlyList<string> visibleChars, Func<string, int>? stageOf)` 오버로드로 단계 조회 델리게이트만 받는다(6회차 #24).
- 대화 줄 표시 시간은 별도 키를 두지 않고 연대기 자막 표시 시간 `chronicle.subtitle.display_sec`(4초[기본값])를 재사용한다(PM 결정 — RUN_LOG 2026-11-09 I4 후속, 6회차 #50).

TA(2회차 N1)
- TA10-1: 가짜 단조 시계로 `interval_sec=[120,360]`에서 1000회 표본의 간격이 모두 범위 안.
- TA10-2: 보이는 진짜 캐릭터가 1명(호기 여럿 포함)이면 `solo` 줄만 선택된다. 널 몸만 있으면 대화 없음.
- TA10-3: 대화 전후 모든 캐릭터의 `mood`·`affection`·`g_reset_sim_ms`가 같다.

