# 계획 3 — 훅·수집·설치 (F1, F15, F16)

**Spec:** `tech/5.1-hook-ingest.md`, `tech/04-F01-session-detect.md`, `tech/04-F16-onboarding-hooks.md` 3·5단계, `tech/5a-shared-rules.md` R10·R27·R42·R48·R49
**Constraint:** 실제 `~/.claude/settings.json`·실제 프로필을 읽거나 쓰지 않는다(테스트는 임시 폴더). 새 필드는 기존 record의 맨 뒤 선택 인자.

- [x] 1. 훅 v2 14키 + 파서 v1·v2 (`ParseResult`, `AncestorRef`, `HookEvent`) — TA1-18·28·38
- [x] 2. `HostPidProbe`·`AncestorProbe`(순수 함수 + 수집) — TA1-19·30
- [x] 3. `AgentPidSelector`·`IProcessProbe`·`AgentWatch`·worker 연결 — TA1-29·33·37, T1 빈 묶음
- [x] 4. 트랜스크립트 `ToolOpen`/`ToolClose`·`ParseFault`·`TranscriptStart` — R48, R46 입력
- [x] 5. 설치 10그룹 + R49 `IsBroken` + `hook_mapping.json` v2 — TA16-12
