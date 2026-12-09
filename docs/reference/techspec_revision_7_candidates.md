# TECH_SPEC 7회차 후보 (실측 결과 반영, PM 누적 — 2026-11-09 시작)

> 7회차는 6.2 실측 표의 "상태" 열을 채우는 회차다. 각 M 항목이 "통과 / 조정(값) / 환경 한계"로 닫힐 때마다 여기에 번호를 붙여 쌓고, 실측 단계가 끝나면 tech-spec-writer에 한 번에 보낸다.

1. **M15 상태 = 통과(이 PC, 1회)**: 1만 회 × 1MB tmp→`File.Move(overwrite)` 교체 중 읽기 155,443회에서 중간 상태·누락 0. 막힌 Move의 예외는 FileShare.None / FileShare.Read / 읽기 전용 모두 `UnauthorizedAccessException`(0x80070005) — 재시도 조건(`AtomicFile.cs:51`) 안. 하네스 `Integration.Tests/AtomicReplaceTests.cs`(영구 회귀, 규모 `AGENTVIEW_M15_ITER`·`AGENTVIEW_M15_BYTES`). 미측정으로 남김: `File.Replace` 비교(프로덕션 미사용 — 생략 결정 ㊺), Defender 실시간 검사 상태(사용자 확인), `%APPDATA%` 볼륨(M22 때 기록). RUN_LOG 2026-11-09 M15 항목.
2. **M2 관찰 항목 추가**(결정 ㊺): 교체 직후 읽기 열기가 `IOException` 0x80070020(공유 위반)으로 실패할 수 있음이 M15에서 관측됨 → 실제 Claude Code가 settings.json을 쓰는 순간과 `HookInstaller.CheckStatus` 읽기가 겹칠 때의 HookStatus 흔들림 여부를 M2 때 함께 관찰(로그 `SettingsUnreadable` 1회성 발생 횟수).
3. **6.2 "상태" 열 운영 규칙**: 값은 "통과(환경, 횟수) / 조정(무엇을 어떤 값으로) / 환경 한계(무엇이 없어서)" 세 가지 + RUN_LOG 날짜. A군 선행 완료 항목(M1·M18·M19·M17①)도 같은 형식으로 채운다.
4. **M1 상태 = 통과(개발 환경)**: `Ingest.Tests/AppendConcurrencyTests` 8프로세스 × 200줄, 실제 훅 exe 병렬 — 찢긴 줄·유실 0(I2 선행 실측, RUN_LOG I2 항목). Defender 켠 상태 반복은 M15와 함께 사용자 확인.
5. **M18 상태 = 통과**: `Base.Tests/SchemaValidatorTests`(TA20-3·TA20-5, `_M18` 관찰: `items` after `prefixItems` 오류 인덱스가 prefix 기준 상대값 — 검증은 정확, 메시지 인덱스만 주의).
6. **M19 상태 = 통과**: `Integration.Tests/BclBehaviorTests`(team-lead 1라운드) — `JsonDocument` 중복 키는 마지막 값, `JsonNode.Parse`는 `ArgumentException`(TA16-7 경로), `IndentSize` 없음, `JsonNode` 숫자 텍스트 보존, `SnakeCaseLower` 존재, append 직후 mtime 즉시 갱신.
7. **M17① 상태 = 통과(개발 조건)**: Debug exe `RedirectStandardInput` 자가 시험(I2 선행). ②(실제 Claude Code 세션)는 M2와 함께 — 미결 유지.
8. **I5 후속 2차 반영(5c 시작 순서)**: 온보딩 완료 경로는 `InstallHooks`의 SelfTest 상태를 `StartRuntime(onboardingNow, knownStatus)`로 넘겨 SelfTest 1회(결정 ㉔·㊹). 일반 시작 경로 무변경. README 고지(TA16-1 서식 정규화) 추가 — F16 "사용자 고지는 README" 문장의 상태를 "완료"로.
9. M4 재정의: Notification `kind`는 설치 명령 `--kind idle_prompt`(매처)에서 오므로 실측 질문은 "매처 `idle_prompt`가 실제 발화하는가"(RUN_LOG 결정 ① 항목).
10. **M24 신설(GAME_DESIGN R4, L2 조건)**: PermissionRequest 훅의 결정 JSON 형식(`hookSpecificOutput.decision.behavior`)과 동기 훅 타임아웃 동작을 Claude Code 공식 문서로 확인하고, 동기 훅 1개가 터미널 프롬프트를 지연시키는 시간을 실측. 통과 시 L2를 1차에 합류, 아니면 1.5차.
11. **L1 `host_pid`(GAME_DESIGN R4, 1차)**: 훅 exe에서 부모 프로세스 사슬 추적(Toolhelp `th32ParentProcessID` 반복)이 Windows Terminal / VS Code 통합 터미널 / conhost 각각에서 어느 PID에 닿는지, 그 PID로 전면 창(`EnumWindows` + `GetWindowThreadProcessId`)을 찾아 `SetForegroundWindow`가 통하는지. 이벤트 스키마 v2 필드 추가.
12. **응답 창(GAME_DESIGN R7)**: (a) M24에 추가 — `AskUserQuestion`에 대한 `PreToolUse` 훅이 선택 결과를 대신 돌려줄 수 있는지(`updatedInput`류) 공식 문서 확인(PM 기억은 "있음", 미검증). (b) PermissionRequest 훅 입력의 `tool_input`에서 도구별 "입력 요약 한 줄"을 만드는 규칙(Bash = command 앞 80자, Edit/Write = 파일명만·경로 제외, 그 외 = 도구 이름만)과 이 요약이 이벤트 파일이 아니라 명명 파이프로만 앱에 가는 구조(F15 재작성 원칙 "디스크에는 쓰지 않음"). (c) "?" 판별이 훅(PreToolUse)과 트랜스크립트 양쪽에서 올 때의 우선·중복 처리. (d) 응답 창 유효 시간 N초(기본 30초)와 훅 `timeout`(기본 60초) 관계 — N < timeout 보장.
