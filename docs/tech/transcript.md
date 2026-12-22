# 트랜스크립트 읽기

Claude Code가 쓰는 대화 기록(`.jsonl`)에서 토큰 사용량과 몇 가지 신호를 읽는다. 읽기만 한다. 한 줄의 전체 모양은 `transcript_jsonl_schema.json`에 있다.

아래 "관찰"은 개발 PC의 실제 파일 2개에서 필드 이름과 숫자만 확인한 것이다(2026-11). 공식 사양이 아니다.

## 파일 위치

- 메인: `%USERPROFILE%\.claude\projects\<슬러그>\<세션 ID>.jsonl`
- 하위 에이전트: `…\<세션 ID>\subagents\agent-<에이전트 ID>.jsonl`
- 슬러그는 작업 폴더 경로에서 `:`와 `\`를 `-`로 바꾼 것으로 보인다(관찰). 앱은 슬러그를 계산하지 않고 `projects\*\<세션 ID>.jsonl`로 찾는다.
- 같은 세션 ID의 파일이 여러 슬러그 폴더에 있을 수 있다.

## 읽는 것

`Ingest/TranscriptExtractor`가 줄마다 허용한 키만 꺼내고 `JsonDocument`를 바로 버린다. 본문(`text`, `thinking`, 도구 입력과 결과)은 읽지 않는다(F15).

| 읽는 것 | 쓰는 곳 |
|---|---|
| `type`(`assistant`, `user`, `system`만 쓴다), `timestamp`, `message.id` | 활동 시각, 중복 판정 |
| `message.usage`의 정수 4개(`input_tokens`, `output_tokens`, `cache_creation_input_tokens`, `cache_read_input_tokens`) | 토큰 총량(F3) |
| `message.stop_reason`, `system`의 `subtype`(`turn_duration`) | 턴이 끝났다는 보조 신호 |
| content 블록의 `type`, `name`, `id`, `tool_use_id` | 도구가 열리고 닫힌 짝(지금 쓰는 도구) |
| `toolDenialKind`, `interruptedMessageId` | 키가 있는지만 본다 |
| `entrypoint` | `cli`가 아니면 헤드리스로 본다(추측이다. 재지 않음, M3) |
| `isSidechain` | 하위 에이전트 줄 |
| AskUserQuestion 도구 입력의 `questions[].question`, `options[].label` | 응답 창. 본문을 읽는 유일한 예외이고 메모리에만 둔다 |

### 토큰을 셀 때 주의할 것

- 같은 `message.id`가 여러 줄에 나온다(content 블록마다 한 줄, 관찰). 그래서 줄마다 더하지 않고 ID마다 지급한 총량을 기억해 늘어난 만큼만 준다(`Ingest/SeenIds`).
- 한 줄 안에 사용량 키 4개가 두 번 나온다. 두 번째는 중첩된 `iterations`로 보인다(관찰). `message.usage` 바로 아래의 정수만 읽는다. 안쪽까지 더하면 두 배가 된다.
- `--resume`, `--continue`는 이전 대화를 새 세션 ID의 파일에 복사하는 것으로 보인다. 중복 판정을 파일별이 아니라 전체 하나로 하는 이유다.
- 중복 기록은 `ingest.dedupe_window_days`(7일) 동안만 둔다. 하한은 지금 시각이 아니라 마지막으로 읽은 시각에서 센다. 앱이 그보다 오래 꺼져 있었어도 그사이의 새 메시지가 버려지지 않게 하려는 것이다.
- `cost-state` 레코드는 세션에 한두 개뿐이고 언제 갱신되는지 몰라 쓰지 않는다.
- 트랜스크립트는 추가 전용이라고 가정한다(`/compact`는 경계 레코드를 덧붙이는 것으로 보인다). 재지 않았다(M10).

## 읽은 위치

세이브의 `ingest`에 있다. 경로 문자열은 저장하지 않는다.

- `transcript_cursors`: 키 → `{offset, size, mtime_ns}`
  - 키는 메인 `<세션 ID>`, 하위 `<세션 ID>/a/<에이전트 ID>`
  - 같은 세션 ID가 여러 슬러그에 있으면 `<세션 ID>@<슬러그 이름 SHA-256 앞 8자>`
- `seen_ids`: 메시지 ID → `[지급한 총량, 마지막으로 본 시각]`
- `event_cursor`: `{file, offset}` 또는 null(훅 이벤트 파일)
- `last_ingest_ms`: 마지막 읽기의 시작 시각

읽기 스레드만 이 값들을 바꾼다. 읽은 묶음(`IngestBatch`)에 그 시점의 사본을 실어 보내고, `Engine.Ingest`가 묶음을 적용한 같은 호출 안에서 세이브로 옮긴다. 그래서 세이브에는 "화면에 반영된 데까지"의 위치만 들어가고, 토큰 반영과 읽은 위치가 한 번의 쓰기로 함께 저장된다.

## 훅과 함께 쓰는 규칙

- 세션은 그 세션 ID의 훅 이벤트를 한 번이라도 봐야 열린다. 트랜스크립트만 있는 세션은 카드도 없고 토큰도 반영하지 않는다. 첫 훅 이벤트보다 이른 메시지의 토큰은 주지 않는다.
- 아직 열리지 않은 세션의 토큰은 버리지 않고 퇴근 임계 시간 동안 보류했다가, 세션이 열리면 판정한다(`Engine`의 보류 큐).
- 한 묶음을 적용하는 순서: 훅 이벤트(시각순) → 배정 → 트랜스크립트 신호 → 토큰. 훅과 트랜스크립트가 다르게 말하면 훅이 이긴다.
- 트랜스크립트는 훅보다 늦게 쓰일 수 있다. 그래서 Stop 뒤 `post_stop_grace_sec`(3초) 동안 온 같은 턴의 줄은 그 턴에 넣는다. 턴 마감 대기와 Stop 뒤 유예가 같은 키를 쓰는 것은 둘이 어긋나지 않게 하려는 것이다.
- 폴더 감시(`FileSystemWatcher`)는 쓰지 않고 주기마다 읽는다(`timing.json` `poll`). 하위 폴더 수만큼 비용이 늘고 버퍼가 넘치면 이벤트를 잃기 때문이다.
