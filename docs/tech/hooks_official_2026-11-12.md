# Claude Code 훅 공식 문서 확인 기록 (PM, 2026-11-12)

출처: https://code.claude.com/docs/en/hooks (docs.claude.com/en/docs/claude-code/hooks 에서 301 리다이렉트). 사용자 허락(2026-11-12) 아래 공식 문서만 읽음.
목적: TECH_SPEC 6.2 **M24**(동기 훅 결정 형식·timeout·AskUserQuestion 경로)와 R13이 추가한 질문(SessionEnd reason, SubagentStart의 종류 이름)을 "미검증"에서 "확인됨"으로.
이 문서는 한 시점의 스냅샷이다. 문서가 바뀌면 날짜를 바꿔 새 파일을 쌓는다.

## 1. M24 — PermissionRequest 동기 훅 (L2)

- **발화 시점**: "Runs when Claude Code is about to ask you for permission to use a tool." 즉 **권한 대화상자가 뜨기 전에** 훅이 돈다. 비동기(`async: true`)가 아닌 훅은 끝날 때까지 기다린다(timeout 상한).
- **결정 JSON(확인됨)**:
  ```json
  {"hookSpecificOutput":{"hookEventName":"PermissionRequest",
    "decision":{"behavior":"allow","updatedInput":{...},"updatedPermissions":[],"message":"...","interrupt":false}}}
  ```
  `behavior` = `"allow"` | `"deny"`. `updatedInput`·`updatedPermissions`는 allow 전용, `message`·`interrupt`는 deny 전용. **exit code 2는 이 이벤트에서 무시**되고 권한 흐름은 그대로 진행된다(거부는 반드시 `decision`으로).
- **결정이 없을 때**: 권한 흐름 그대로(대화상자 표시). 프롬프트를 못 띄우는 세션(헤드리스 백그라운드 서브에이전트)에서는 **거부**된다. `--permission-prompt-tool`·SDK `canUseTool`이 있으면 훅과 호스트가 나란히 돌고 먼저 결정한 쪽이 이긴다.
- **timeout**: `command` 훅 기본 600초. 시간이 다 되면 훅을 취소하고 **출력을 버리므로 결정 없음** → 대화상자. 따라서 우리 설계 "N초 안에 답 없으면 결정 없이 종료 → 정상 폴백"은 **공식 동작과 일치**한다. 훅 설정의 `timeout`을 N보다 크게 두면 된다(우리가 설치하는 훅 항목에 `timeout` 명시).
- **Notification `permission_prompt`**는 프롬프트가 **약 6초 기다린 뒤**에야 발화한다 → "!" 판정의 1차 원천은 PermissionRequest 훅이어야 하고 Notification은 보조(현행 SPEC F1과 일치).
- 여러 훅은 **병렬** 실행. 같은 핸들러가 여러 settings 파일에 있으면 1회만.
- **남은 M24 항목 = 실측뿐**: 동기 훅 1개가 프롬프트 표시를 얼마나 늦추는지(지연 체감), 명명 파이프 왕복 시간, NativeAOT 훅 exe에서 파이프 클라이언트 동작.

## 2. M24 — AskUserQuestion 대답 경로 (L2b)

- **확인됨 — 경로가 있다.** `AskUserQuestion`에 대한 **PreToolUse** 훅이 `permissionDecision: "allow"` + `updatedInput`을 돌려주되, `updatedInput`에 **원래 `questions` 배열 + `answers` 객체**(질문 문장 → 선택한 label, 다중 선택은 쉼표로 이어 붙임)를 넣는다. `"allow"`만으로는 부족하다. Claude가 `answers`를 스스로 채우는 일은 없다.
  ```json
  {"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"allow",
    "updatedInput":{"questions":[...원본...],"answers":{"Which framework?":"React"}}}}
  ```
- PreToolUse가 timeout되면 **도구 호출을 막지 않고** 정상 권한 흐름으로 간다(`onFailure: "block"`을 주지 않는 한) → 폴백 안전.
- 여러 PreToolUse 훅의 우선순위: deny > defer > ask > allow. `defer`는 `-p` 비대화형 전용 — 우리와 무관.
- **함의**: 선택지형 "?"는 훅이 트랜스크립트보다 먼저 알린다(GAME_DESIGN §2b L2b 가정 그대로). 응답 창의 선택지 버튼 → 파이프 → 훅이 `answers`를 돌려준다. "직접 답하기(터미널로)"는 결정 없이 종료(timeout 전) → 터미널에 원래 질문이 뜬다.

## 3. SessionEnd

- 입력: 공통 필드 + `reason`. 값: `clear`(/clear), `resume`(대화형 /resume으로 세션 전환), `logout`, `prompt_input_exit`(프롬프트 입력 중 종료), `other`. (`bypass_permissions_disabled`는 v2.1.234에서 제거.)
- 결정 제어 없음. **기본 timeout 1.5초**(훅별 `timeout`을 더 주면 최대 60초) → **훅 exe는 SessionEnd에서 1.5초 안에 이벤트를 써야 한다**(파일 append만 하는 현행 설계는 충족, 파이프 왕복은 금지).
- 함의(R13-40 플러그): 정상 종료는 모두 SessionEnd로 온다. **강제 종료(터미널 닫힘·프로세스 kill·크래시)는 훅이 없다** → `agent_pid` 생존 확인이 유일한 감지 경로(설계 유지).

## 4. SubagentStart / SubagentStop

- **SubagentStart 입력**: 공통 + `agent_id` + **`agent_type`**(내장 에이전트는 `general-purpose`·`Explore`·`Plan` 같은 이름, 커스텀은 frontmatter `name`, 플러그인은 `plugin:name`). 서브에이전트 재개와 인프로세스 팀 메시지마다 다시 발화한다.
- **SubagentStop 입력**: 공통 + `stop_hook_active`, `agent_id`, `agent_type`, `agent_transcript_path`, `last_assistant_message`, `background_tasks`, `session_crons`.
- **주의(F1에 영향)**: Claude Code **내부 에이전트**(프롬프트 제안, `/btw`)도 SubagentStop을 낸다 — `agent_type`이 **빈 문자열**. → **n호기 생성은 `agent_type`이 비어 있지 않은 SubagentStart만** 대상으로 해야 가짜 호기가 안 생긴다.
- **F15**: `last_assistant_message`·`agent_transcript_path`·`background_tasks[].description`은 본문/경로이므로 저장 금지(현행 원칙 그대로). `agent_type`은 도구 이름과 같은 급의 메타 → **허용 메타에 추가**(R13-45 행 라벨 원천).

## 5. Stop / StopFailure / Notification

- **Stop 입력**: 공통 + `stop_hook_active`, `last_assistant_message`, **`background_tasks`**, `session_crons`. 사용자 **인터럽트로 멈춘 턴에는 Stop이 안 온다**. API 오류는 **StopFailure**가 대신 온다.
- `background_tasks`: 진행 중인 백그라운드 작업 배열. 항목 = `id`, `type`(`shell`·`subagent`·`monitor`·`workflow`·`teammate`·`cloud session`·`MCP task`), `status`, `description`(≤1000자, 본문), `command`(shell만), `agent_type`(subagent만), `server`/`tool`/`name`. **"세션이 끝남"과 "백그라운드 작업을 기다리며 멈춤"을 구별**하라고 명시.
  - **함의(R13-40 하위 대기)**: 메인 Stop이 왔는데 `background_tasks`에 `type == "subagent"`가 있으면 **턴 완료가 아니라 하위 에이전트 대기**다. 플래그 `subagent_wait`의 1차 원천으로 쓸 수 있다(저장은 `type`·`agent_type`·개수만).
  - **함의(F1 턴 완료)**: 인터럽트된 턴은 Stop이 없으므로 "일하는 중"에 머문다. 트랜스크립트의 `interruptedMessageId`(F15 허용, 키 존재만)로 보완하거나 퇴근 임계에 맡긴다 — TECH 확인 항목.
  - **함의(R13-40 오류 X)**: **StopFailure 훅 = API 오류**. 세션별 `error` 플래그의 자연스러운 원천 후보(훅 8종에 StopFailure 추가 검토).
- **Notification 입력**: `message`, `title`(선택), `notification_type`. 종류: `permission_prompt`(약 6초 뒤), `idle_prompt`, `auth_success`, `auth_storage_failure`, `elicitation_*` 4종, **`agent_needs_input`**, **`agent_completed`**, `quota_auto_resume_*` 3종, `plugin_notification`. 결정 제어 없음. (`agent_needs_input`·`agent_completed`는 백그라운드 에이전트용으로 보이나 상세는 미확인.)

## 6. 공통 입력 필드

`session_id`, `prompt_id`(첫 입력 전엔 없음), `transcript_path`(비동기 기록이라 메모리보다 늦을 수 있음), `cwd`, `scratchpad_dir`(v2.1.257+), `permission_mode`(`default`·`plan`·`acceptEdits`·`auto`·`dontAsk`·`bypassPermissions`; 수동 모드는 `default`로 옴), `effort`, `hook_event_name`. 서브에이전트 안에서 발화하면 `agent_id`·`agent_type`.
`SessionStart` 입력의 `source`: `startup`·`resume`·`clear`·`compact`·`fork`(+ `session_title` 선택 — 세션명 후보! GLOSSARY §9-23 `session_name`과 연결).

## 7. 공통 출력 필드

`continue`(false면 처리 중단), `stopReason`, `suppressOutput`(효과 없음), `systemMessage`(사용자에게 경고), `terminalSequence`. `async: true` 훅은 timeout을 강제하지 않으며 결과를 막거나 바꿀 수 없다. 비동기가 아닌 훅은 프로세스 종료 뒤 최대 10초까지 출력 읽기를 마친다.

## 8. 문서에 반영할 곳(요약)

| 발견 | 반영 |
|---|---|
| L2 결정 JSON·무결정 폴백·timeout 동작 확인 | TECH 6.2 M24 "형식 확인됨(2026-11-12)", 남은 항목 = 지연 실측. GAME_DESIGN §2b L2 "M24 조건부" → "형식 확인, 지연 실측 대기" |
| L2b `answers` 경로 확인 | 같은 곳. SPEC F1 (c)·F22 L2b 문구 "경로 있음" |
| SessionEnd reason 5종·1.5초 | SPEC F1 매핑표(reason 불문 유지), TECH 훅 exe 설계(SessionEnd 1.5초) |
| 내부 에이전트의 빈 `agent_type` | SPEC F1 n호기 생성 조건, TECH 필터 |
| `agent_type` 존재 | SPEC F15 허용 메타 추가, R13-45 행 라벨 |
| Stop `background_tasks` | SPEC F1 하위 대기 플래그 원천, 턴 완료 판정 보완 |
| Stop은 인터럽트에 안 옴 / StopFailure | SPEC F1 보완(인터럽트 턴), 오류 X 원천 후보 |
| `session_title`(SessionStart) | GLOSSARY §9-23 세션명 원천 후보 |
