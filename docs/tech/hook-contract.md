# 훅과 앱 사이의 약속

훅 exe(`AgentView.Hook`)는 다른 프로젝트를 참조하지 않는다. 그래서 아래 형식은 훅과 앱 양쪽에 따로 구현돼 있고, 한쪽을 바꾸면 다른 쪽도 바꿔야 한다. 두 구현이 같은지는 `Ingest.Tests/HookRecordContractTests`가 확인한다.

Claude Code 훅 자체의 동작(이벤트 종류, 입력 필드, timeout)은 `hooks_official_2026-11-12.md`에 있다.

## 훅 exe

- Claude Code가 이벤트마다 새 프로세스로 실행한다. 표준 입력으로 JSON을 받는다.
- 하는 일은 이벤트 파일에 한 줄을 추가하는 것, 그리고 허락 요청이면 앱에 요약을 보내는 것 둘뿐이다.
- 언제나 종료 코드 0으로 끝나고 표준 출력에 아무것도 쓰지 않는다. 예외는 모두 삼킨다. 훅이 실패해도 Claude Code 세션에 영향을 주지 않기 위해서다.
- 이벤트 폴더는 명령줄로 받지 않고 `LOCALAPPDATA` 환경 변수에서 직접 만든다. 한글 사용자 이름이 든 경로를 `settings.json`과 셸 인용에 싣지 않기 위해서다. 앱도 같은 변수에서 만들므로 둘이 같은 폴더를 본다.
- 빌드: NativeAOT, 창 없는 `WinExe`(콘솔 창이 깜빡이지 않게), JSON 소스 생성기, `InvariantGlobalization`. 시작 시간을 줄이려는 선택이다(측정값은 `measurements.md` M14).
- 프로세스의 이름이나 경로는 읽지 않는다. PID와 생성 시각만 읽는다(F15).

## 이벤트 파일

- 위치: `%LOCALAPPDATA%\agentview\events\events-YYYY-MM-DD.jsonl`. 날짜는 UTC다.
- 쓰기: `CreateFileW(FILE_APPEND_DATA)`로 열고 `WriteFile` 한 번(`Hook/AppendWriter`). 여러 훅이 동시에 써도 줄이 섞이지 않는다(M1).
- 한 줄은 UTF-8 JSON 객체 하나이고 `\n`으로 끝난다. 값이 없어도 키는 쓴다(null).
- 한 줄은 4,096바이트 미만이다. 넘으면 가장 긴 문자열 값부터 자른다.
- 앱은 마지막 `\n`까지만 읽는다. 쓰는 중인 줄은 다음 폴링에 읽는다.
- 보존: `timing.json` `ingest.event_retention_days`(7일)가 지났고 저장된 읽기 위치보다 앞선 파일만 지운다. 따라잡기가 끝나고 읽기 위치를 저장한 뒤에만 지운다. 저장 전에 지운 채 앱이 죽으면 다시 읽을 구간이 사라지기 때문이다.

### 한 줄의 키 (`v` = 2)

| 키 | 값 |
|---|---|
| `v` | 형식 버전. 지금 2. 파서는 1도 받는다(없는 키는 null로 본다) |
| `ts` | 훅이 실행된 시각(Unix ms) |
| `ev` | 이벤트 이름. 명령줄 `--event`가 먼저이고, 없으면 입력의 `hook_event_name` |
| `sid` | 세션 ID |
| `aid` | 하위 에이전트 ID. 메인이면 null |
| `tool` | 도구 이름 |
| `cwd` | 작업 폴더 |
| `pm` | 권한 모드 |
| `kind` | 알림 종류. 명령줄 `--kind`로 받는다 |
| `host_pid` | 터미널 창을 가진 조상 프로세스(또는 조상의 콘솔 창을 가진 프로세스)의 PID |
| `ancestors` | 조상 사슬 `[[pid, 생성 시각 ms 또는 null], …]`. 가까운 순, 훅 자신은 뺀다. 최대 16개 |
| `agent_type` | 하위 에이전트 종류. 빈 문자열이면 Claude Code 내부 에이전트다 |
| `session_title` | 세션 이름(SessionStart에만) |
| `bg_subagents` | 아직 도는 백그라운드 하위 에이전트 수(Stop에만) |

- `ts`, `ev`, `sid`가 없는 줄은 버린다.
- `SessionEnd`는 프로세스를 조사하지 않고 쓴다(`host_pid`, `ancestors`가 null). Claude Code가 이 훅에 주는 시간이 1.5초뿐이기 때문이다.
- 생성 시각은 `(FILETIME − 116444736000000000) / 10000`(내림)이다. 앱의 `ProcessProbe`도 같은 식을 써야 두 값을 비교할 수 있다.
- `host_pid`, `ancestors`, `agent_type`, `session_title`, `bg_subagents`는 세이브와 로그에 쓰지 않는다. 앱을 다시 켜면 이벤트 파일을 다시 읽어 복원한다. 그래서 이벤트 파일 보존 기간은 퇴근 임계(`off_duty_threshold_min`)보다 길어야 한다.
- 입력의 본문 필드(`last_assistant_message`, `agent_transcript_path`, `background_tasks[].description`, `command` 등)는 읽지 않는다. `background_tasks`는 `type`이 `subagent`인 개수만 센다.

### 조상 사슬을 쓰는 이유

앱은 에이전트 프로세스가 사라졌는지 지켜본다(F1 "플러그 뽑힘"). 어느 프로세스가 에이전트인지는 이름을 읽지 않고 정한다: 같은 세션의 연속한 두 이벤트에서 PID와 생성 시각이 모두 같은 가장 가까운 조상이다. 훅 프로세스와 그 셸은 실행마다 바뀌고 에이전트는 남기 때문이다.

- 첫 이벤트가 아니라 연속한 두 이벤트를 비교한다. `--resume`으로 프로세스가 바뀌어도 경계에서 한 번만 틀리고 다음 이벤트에 바로잡힌다.
- 생성 시각이 같을 때만 지켜본다. PID가 재사용되면 가짜 퇴근 대신 "감지 없음"이 된다.
- 앱 시작 때 이벤트를 다시 읽는 동안에는 프로세스를 열지 않는다. 예전 프로세스는 죽어 있는 것이 당연해서다. 다시 읽기가 끝난 뒤 세션마다 마지막 후보만 연다.

## 허락 요청 요약 (훅 → 앱 파이프)

`PermissionRequest`이면 이벤트 줄을 쓴 **뒤에** 앱으로 요약을 보낸다. 앱이 없거나 느려도 이벤트 줄은 남는다.

- 이름: `agentview-ask-` + SHA-256(`%LOCALAPPDATA%\agentview` 경로를 대문자로 바꾼 것)의 앞 16자(16진). 데이터 폴더마다 파이프가 하나다(시험 프로필과 실제 프로필이 섞이지 않는다).
- 방향은 훅 → 앱 한쪽이다. `CurrentUserOnly`. 연결은 200ms까지만 기다린다.
- 한 줄 JSON: `{sid, aid, tool, ts, summary, questions}`.
  - `summary`: 명령은 앞 80자, 파일 도구는 파일 이름만, 그 밖은 없음(`Hook/InputSummary`).
  - `questions`: AskUserQuestion일 때 `[{question, options[]}]`.
- 이 내용은 응답 창을 그리는 데만 쓰고 파일에 쓰지 않는다(F15, F22).
- 앱 쪽 수신은 `App/AskListener`다. 이름 규칙은 `Core/Control/AskSummaries.PipeName`과 `Hook/AskPipe.Name`에 중복돼 있다.

응답 창에서 허용·거부를 눌러 Claude Code에 답을 돌려주는 기능은 없다. 훅은 관찰만 한다.

## `settings.json`에 넣는 항목

`Installer/HookInstaller`가 `%USERPROFILE%\.claude\settings.json`의 `hooks`에 이벤트마다 그룹 하나를 넣는다.

```json
{
  "matcher": "idle_prompt",
  "hooks": [
    { "type": "command",
      "command": "\"C:/…/agentview-hook.exe\" --av-hook agentview-v1 --event Notification --kind idle_prompt",
      "async": true,
      "timeout": 10 }
  ]
}
```

- 이벤트: `PermissionRequest`, `PostToolUse`, `PostToolUseFailure`, `Stop`, `SessionEnd`, `SubagentStart`, `SubagentStop`, `Notification`(`idle_prompt`만), `SessionStart`, `StopFailure`. `matcher`는 Notification에만 있다.
- `--av-hook agentview-v1`이 표지다. 앱은 이 표지가 든 항목만 자기 것으로 보고, 설치·제거 때 그것만 건드린다.
- 경로는 슬래시와 큰따옴표로 쓴다. cmd와 bash 어느 쪽이 실행해도 같은 뜻이 되게 하려는 것이다.
- 설치는 표지 항목을 모두 지운 뒤 배열 끝에 더한다. 쓰기 직전에 파일 수정 시각을 다시 확인하고, 그사이 바뀌었으면 다시 읽어 최대 3번 시도한다.
- 쓸 때는 `Save/JsonTextFormatter`로 원래의 들여쓰기, 줄바꿈, BOM, 숫자 표기, 한글을 지킨다. 줄 배치는 정규화된다.
- 백업은 `settings.json.agentview.bak` 하나를 같은 폴더에 둔다. 시크릿이 들어 있을 수 있어 다른 곳에 복사하지 않는다.
- 설치 기록은 `%APPDATA%\agentview\install_state.json`(표지, 훅 경로, 이벤트 목록, 설치 시각)이다.

### 설치 상태 점검 (`CheckStatus`)

이 순서로 본다. 먼저 걸린 것이 결과다.

1. `settings.json`이 없다 → `NotInstalled`. 있는데 읽을 수 없다 → 설치 기록이 있으면 `SettingsUnreadable`, 없으면 `NotInstalled`
2. 표지 항목이 하나도 없다 → `NotInstalled`(설치 기록이 남아 있어도)
3. `disableAllHooks`가 true → `Disabled`
4. 설치 기록이 없거나 이벤트 그룹이 빠졌다 → `Partial`
5. 훅 exe 경로가 지금 것과 다르거나 파일이 없다 → `ExeMissing`
6. 이벤트 폴더에 쓸 수 없다 → `EventsDirUnwritable`
7. 마지막 자가 시험(훅을 직접 실행해 한 줄이 쓰이는지)이 실패였다 → `SelftestFailed`

자가 시험은 `SelfTest`가 따로 돌리고 `CheckStatus`는 그 마지막 결과만 본다. 그래서 앱은 자가 시험을 먼저 하고 점검한다.

자가 시험이 통과해도 Claude Code가 실제로 훅을 부른다는 보증은 아니다. 그래서 실행 중에도 따로 확인한다(`Core/Sessions/HookSilenceMonitor`, F16).

`Ok`가 아니면 설치 안내 창을 띄우고 읽기를 멈춘다. 멈춘 동안에는 읽기 위치를 전진시키지 않고, 다시 열리면 앱 시작과 같은 따라잡기를 한 번 돈다.

## 단일 인스턴스

- 이름: `agentview-` + SHA-256(Windows 사용자 SID)의 앞 16자. 뮤텍스는 `Local\` + 이름, 파이프는 같은 이름이다.
- 두 번째 인스턴스는 파이프에 `show\n`을 쓰고 끝난다.
- 파이프 이름은 로그인 세션을 구분하지 않으므로 SID를 넣어 다른 사용자와 겹치지 않게 했다.
- `--uninstall-hooks`는 이 확인보다 먼저 처리한다. 앱이 실행 중이어도 훅을 지울 수 있다.

## 알려진 빈틈

- 앱 폴더만 지우면 `settings.json`에 훅 항목이 남아 Claude Code가 없는 exe를 부른다. 지우기 전에 `agentview.exe --uninstall-hooks`를 실행해야 한다.
- 훅을 설치하기 전에 열려 있던 세션에는 훅이 불리지 않을 수 있다(재지 않음, M5).
- `SessionEnd` 훅이 Claude Code 종료 중에 끝까지 실행되는지 확인하지 않았다. 일하는 중에 `/exit`하면 "플러그 뽑힘"으로 보일 수 있다.
- 자정 직후 읽기 위치가 다음 날 파일로 넘어간 뒤 전날 파일 끝에 늦게 붙은 줄은 읽지 못할 수 있다.
- Claude Code가 훅을 상주 셸 하나로 실행한다면 조상 규칙이 그 셸을 에이전트로 고른다(재지 않음, M27).
