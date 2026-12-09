# 계획 4 — 세션 판정 (F1)

**Spec:** `tech/04-F01-session-detect.md`(7회차 1·3·4·5단계 블록, TA1-20~39), `tech/5a-shared-rules.md` R1·R39·R42·R44·R45·R46·R48, `tech/5.2-core.md` SessionTracker·HookSilenceMonitor 행
**Constraint:** 새 필드는 기존 record의 맨 뒤 선택 인자. 상태 6종 고정(상태 6값 `UnitState` 그대로). `SessionTracker`가 상태를 정하는 유일한 곳. 기존 테스트는 지우거나 약화하지 않는다(스펙이 바꾼 동작은 테스트 갱신 사유를 `open_decisions.md`에 적는다).

- [x] 1. 타입 + 하위 이벤트 필터·메타(`host_pid`·`session_title`·`agent_type`)·`CurrentTool`(R48)·`StateSinceTs`·`PendingTool` — TA1-23·24
- [x] 2. Stop 보류(R45)·`SubagentWait`·`TurnCompleted`·완료 없는 턴 마감·완료 행(R39) — TA1-20·25·32·35·36
- [ ] 3. `error` 플래그(R44)·`ApplyFaults`·StopFailure·순서 모순 — TA1-27
- [ ] 4. `ApplyAgentExits`·`ExitCause`·소멸 퇴근 뒤 재출근 규칙 — TA1-26·31
- [ ] 5. 훅 이벤트를 본 세션만 연다·`FirstHookTs` — TA1-34
- [ ] 6. `HookSilenceMonitor`(R46) — F16 악수·대조·설치 전 안내
