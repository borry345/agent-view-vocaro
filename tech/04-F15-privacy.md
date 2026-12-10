### F15. 프라이버시

규칙 R12가 단일 원천이다. 구현 요점:
- 트랜스크립트 파서는 줄을 `using var doc = JsonDocument.Parse(lineBytes)`로 연 뒤 R12의 허용 키만 `TryGetProperty`로 뽑아 작은
  `sealed record`로 만들고 문서를 즉시 해제한다(원본 트리를 다른 객체에 넘기거나 보관하지 않음, 4회차: 스택 전환).
  `message.content[]`에서는 `type`·`name`·`id`·`tool_use_id`만 읽는다(`input`·`text`·`content`·`thinking` 미접근).
- 훅 작성기는 stdin JSON에서 허용 필드만 뽑아 쓴다. `tool_input`·`reason`·`background_tasks`·경로 필드는 파일에 쓰지
  않는다.
- `toolDenialKind`·`interruptedMessageId`는 키 존재 여부(bool)만 파서 출력에 남기고 값은 버린다. `entrypoint`는 헤드리스
  판별용 열거값으로 런타임 세션 속성에만 두고 세이브·로그에 쓰지 않는다(2회차 K7, SPEC F15 6회차).
- 로깅(2회차 K5): 앱 진단 로그(`%LOCALAPPDATA%\agentview\logs\app.log`)에는 **세션 ID(또는 경로의 SHA-256 앞 12자 해시)와
  개수만** 남긴다. 트랜스크립트 경로·cwd·폴더명은 로그에 쓰지 않는다. 파싱 실패 줄의 내용을 로그에 찍지 않는다(줄 번호·
  길이만). 로그는 1MB × 3개 회전[기본값].
- 네트워크(4회차: 스택 전환): 1차 앱은 네트워크 API를 쓰지 않는다. **허용 예외는 `System.IO.Pipes`(로컬 IPC, 단일 인스턴스
  "show" 전달)뿐**이고, `System.Net`으로 시작하는 모든 네임스페이스(`System.Net.Sockets`·`System.Net.Http`·`System.Net.WebSockets`
  등)와 `HttpClient`·`WebClient`·`TcpClient`·`Socket` 형식 참조를 금지한다. 정적 검사(5c `PolicyTests`)가 `src/**/*.cs`에서 이를
  확인한다. 패키지 추가 시 네트워크 기능을 끌어오는 패키지가 없는지는 5b 패키지 표의 승인 게이트에서 본다.
- 시각 호출 단일화(R6, 4회차: 스택 전환): `DateTime.Now`·`DateTime.UtcNow`·`DateTimeOffset.Now`·`DateTimeOffset.UtcNow`·
  `Stopwatch`·`Environment.TickCount`·`Environment.TickCount64` 직접 호출은 `src/AgentView.Core/Time/SystemClock.cs`와
  `src/AgentView.Hook/**`(Core를 참조할 수 없는 별도 exe, R10 `ts` 기록용)에서만 허용한다. 같은 정적 검사가 확인한다.
  Core 밖에서 벽시계가 필요한 곳 — `SaveStore`(손상본 이름 `YYYYMMDD-HHMMSS`), `HookInstaller`(`installed_at_ms`), `Core.Logging.AppLog`
  (CODING_GUIDE §5 발생 시각) — 은 생성자 또는 `Init`으로 `IClockSource`를 주입받아 이 규칙을 지킨다(5회차 #5).
- `~/.claude/.credentials.json`과 `.env*`는 경로 상수로도 두지 않는다. `projects` 이외의 `~/.claude` 하위는
  `settings.json`만 연다(R12).

**7회차 재작성 — "띠에는 상태만, 내용은 응답 창에만, 디스크에는 쓰지 않음"**(SPEC 9회차 F15, GAME_DESIGN §0-27c):
- **허용 메타 추가**(7회차 SPEC F15): `host_pid`(정수 또는 null)를 훅 저장 필드와 런타임 세션 속성에 더한다. 경로·명령줄·창 제목·프로세스 이름은 이벤트에 쓰지 않는다
  (`HostPidProbe`는 사슬 탐색 중 `szExeFile`을 읽지 않는다 — 셸 제외는 PID 비교로만 한다, F1). 로그에는 `host_pid`도 쓰지 않는다(점프 실패 로그는 결과 코드만).
- **확장 ①(1차) — AskUserQuestion 입력 표시**(7회차 SPEC F15, 7회차 R7): 트랜스크립트 파서는 `message.content[]` 중 `type == "tool_use"`이고 `name == "AskUserQuestion"`인
  블록에서만 `input`을 연다. 그 안의 질문 문장·선택지 문구 필드만 뽑아 `AskContent`(메모리 전용 record, 모양은 5.1 데이터 모양)로
  만들고 나머지 키는 보지 않는다. **필드 이름은 확인 필요**(이 문서는 AskUserQuestion `input`의 키 이름을 읽은 적이 없다 — 트랜스크립트 본문 열람은 사용자 동의가
  필요하므로 PM이 확인, 6.2 M24 비고). (5단계: **부분 확인됨** — 최상위 `questions` 배열과 선택지의 `label`은 공식 문서 S15 §2(`updatedInput.questions`·`answers{질문 문장: label}`)로 확인됐다. 각 질문 안의 질문 문장·선택지 목록 키 이름은 문서 예시에 없어 미확인(M24)(7회차-5 검토 정보)) `AskContent`는 `ScanBatch`의 새 목록(`AskContents`)으로만 UI에 가고 `Engine`은 호기별 최신 1건을 런타임 표(`Snapshot().AskContents`)에만
  둔다 — 세이브·연대기·로그·이벤트 파일에 쓰지 않으며, `AskClose`가 오면 지운다. 다른 도구의 `input`은 계속 열지 않는다.
- **확장 ②([M24 조건부]) — PermissionRequest 입력 요약**(7회차 #12b): 동기 결정 훅(5.1 결정 모드)이 stdin의 `tool_input`에서 5a **R22** 규칙으로 요약 한 줄을 만들어
  **명명 파이프로만** 앱에 보낸다. 이벤트 파일 줄(R10)에는 요약을 쓰지 않는다(관찰 훅과 결정 훅이 같은 exe여도 레코드 생성 경로가 다르다 — `HookRecord`에 요약 필드가 없다).
  앱은 요약을 `Core.Control.DecisionBook`(메모리)에만 두고 결정·만료·퇴근 때 지운다. M24가 실패해 파이프가 없으면 "!" 응답 창은 도구 이름(`SessionView`의 대기 도구)만 보인다.
- **로그 규칙 보강**(7회차 SPEC F15): 파이프 서버·응답 창·점프는 로그에 메시지 종류·결과 코드·세션 ID 해시만 남긴다(R12). 요약·질문 문장·선택지·`host_pid`를 로그 문자열에
  넣지 않는다. 예외 메시지에 요약이 섞일 수 있는 경로(파이프 JSON 파싱 실패)는 예외 형식 이름만 남긴다.
- **네트워크 허용 예외 범위**(7회차 SPEC F15): `System.IO.Pipes`의 허용 용도를 "단일 인스턴스 show" + "L2 결정 파이프(로컬, `CurrentUserOnly`)"로 넓힌다. `System.Net`
  금지는 그대로다(`PolicyTests` 무변경).

**7회차 3단계 — 허용 메타 2종·금지 목록·세션명**(SPEC 11·12회차 F15, 부록 12회차 위임 "`session_title`의 수집 경로")(7회차-3 SPEC F15):
- **허용 메타 추가**: `agent_pid`(정수 — 런타임 감시에만, R42), `agent_type`(하위 에이전트 종류 이름 — 트리 행 라벨·n호기 필터에만). 둘 다 이벤트 파일 R10 v2 키이고 세이브·연대기·로그에 쓰지 않는다(`host_pid`와 같은 급).
  `background_tasks`에서 쓰는 것은 `type`과 그 개수(`bg_subagents`)뿐이다 — SPEC F15 "`type`·`agent_type`·개수"보다 좁게(`agent_type`은 쓸 곳이 없어 읽지 않음).
  (4단계: 이벤트 파일에 쓰는 것은 `agent_pid`가 아니라 **조상 사슬 `ancestors`**(조상마다 PID와 생성 시각 ms — 정수만, SPEC F15 13회차 허용 메타)다. `agent_pid`는 앱이 사슬로 고른 **런타임 값**이고 이벤트 파일·세이브·연대기·로그 어디에도 쓰지 않는다.
  훅의 사슬 수집은 Toolhelp 항목의 `th32ProcessID`·`th32ParentProcessID`와 `GetProcessTimes`의 생성 시각만 읽고 `szExeFile`(프로세스 이름)·이미지 경로·명령줄을 읽는 API(`QueryFullProcessImageName`·`GetModuleFileNameEx`·PEB 읽기)를 부르지 않는다 — SPEC F15 13회차 "프로세스 이름·실행 파일 경로·명령줄 금지"(7회차-4 SPEC F15))
- **금지 목록 명시**: `last_assistant_message`·`agent_transcript_path`·`background_tasks[].description`·`background_tasks[].command` — 훅 exe가 **읽지도 쓰지도 않는다**(F1 "훅 exe가 읽지도 쓰지도 않는 필드", TA1-28).
- **현재 도구 이름**(F13 툴팁·트리 행): 트랜스크립트 `tool_use` 블록의 `name`·`id`와 `tool_result`의 `tool_use_id`만 쓴다 — 2.2 허용 필드 그대로이고 `input` 미접근 규칙(확장 ①의 AskUserQuestion 예외 하나)은 바뀌지 않는다.
- **세션명 `session_title`의 수집·저장 경로**(제안 — 6.4 P23): SessionStart 훅 입력의 선택 필드이며 사용자가 붙였거나 앱(Claude Code)이 만든 제목이라 **사용자 입력 문구가 섞일 수 있다**. 제안 = ① 훅 exe가 R10 v2 키 `session_title`로 **이벤트 파일에만** 쓴다(훅 프로세스에서 앱으로 가는
  유일한 경로이고, 앱이 꺼져 있을 때 시작한 세션도 재생으로 이름을 얻는다. 파이프는 앱이 떠 있어야 하고 SessionStart에 왕복을 걸면 프롬프트를 늦춘다) ② 앱은 `SessionTracker`의 sid별 **런타임 표에만** 두고(마지막 non-null 값) **세이브·연대기·로그·트레이·연대기 자막에 쓰지 않는다**
  ③ 화면에는 세션 라벨(`label_source = session_name` — 4단계 값 이름 `title`(7회차-4 P23))과 툴팁 머리글에만 쓴다 ④ 4KB 줄 절단 규칙(가장 긴 값부터)이 이 값에도 적용된다. **SPEC 충돌**: SPEC F15의 "훅 페이로드 중 저장하는 것" 목록(SPEC 747·762행)에 `session_title`이 없다 — 이벤트 파일은 디스크다.
  이 제안을 채택하면 SPEC F15 저장 필드 목록에 `session_title`(이벤트 파일 한정, 보존 7일)을 더해야 한다(spec-writer 요청 — 보고). 대안 = 수집하지 않고 세션 라벨은 항상 sid 앞 8자(R13-48의 1차 원천을 포기).
  (4단계: **확정(사용자, R13-53)** — 제안대로 이벤트 파일 + 앱 메모리. SPEC 13회차 F15가 저장 필드에 `session_title`을 넣고 "세이브·연대기·로그에 쓰지 않음"을 수용 기준으로 올려 위 "SPEC 충돌"은 해소됐다. 설정 값 이름은 `label_source = title`(7회차-4 P23))

TA(2회차 N1)
- TA15-7(7회차-3 SPEC F15): 합성 SessionStart stdin의 `session_title`에 표식을 넣으면 이벤트 줄과 세션 라벨에는 있고, `SaveScheduler.FlushNow()`·연대기 기록·로그 회전 뒤 `save.json`·`save.bak.json`·연대기·`logs/app.log*`에는 없다(바이트 검색, 6.4 P23 제안 기준).
- TA15-8(7회차-3 SPEC F15): `agent_pid`·`agent_type`은 이벤트 줄에만 있고 세이브·연대기·로그에 없다(합성 큰 PID·특이 종류 이름으로 검색 — TA15-6과 같은 방식). (4단계: "`agent_pid`"는 "`ancestors`의 PID·생성 시각"으로 읽는다 — 이벤트 줄에만 있고, 앱이 고른 `agent_pid`는 이벤트 줄에도 없다(7회차-4 SPEC F15))
- TA15-9(7회차-4 SPEC F15): 정적 검사(`PolicyTests`) — `src/AgentView.Hook/**/*.cs`에 `szExeFile`(`PROCESSENTRY32W` 구조체 선언의 필드 정의 1곳 외) 참조·`QueryFullProcessImageName`·`GetModuleFileNameEx`·`GetProcessImageFileName` 참조 0건. 이벤트 줄의 `ancestors` 원소는 모두 길이 2 배열이고 원소는 정수 또는 null이다(`HookRecordContractTests`).
- TA15-1(4회차: 스택 전환): xUnit 정적 검사 테스트 `PolicyTests`(5c)가 `src/**/*.cs`에서 ① `System.Net` 네임스페이스·네트워크
  형식 참조 ② `.credentials`·`.env` 문자열 리터럴 ③ 허용 파일 밖의 시각 직접 호출(R6) ④ 사운드 API 참조(F13, `src/AgentView.App/Sounds.cs` 한 파일 제외 — 2026-12-11)를 모두 0건으로
  보고하고, 프로젝트 참조 그래프 검사(Core·Data·Ingest·Save·Installer의 `.csproj`에 `UseWPF`·`UseWindowsForms` 없음, TFM `net8.0`,
  Hook의 `ProjectReference`·`PackageReference` 0개)도 통과한다.
- TA15-2: 합성 트랜스크립트 픽스처의 본문 필드(`text`·`input`·`thinking`·`content` 문자열)에 표식 문자열을 넣고 앱을 돌린 뒤,
  세이브·연대기·로그·이벤트 파일 어디에도 표식이 없다.
- TA15-3: 합성 훅 stdin에 `tool_input`·`reason`을 넣어도 이벤트 파일 줄의 키 집합은 R10과 정확히 같다. (7회차: R10 = v2 키 ~~10개~~ **14개**(3단계 4키 추가, 4단계 `agent_pid` → `ancestors` — 수 그대로) — TA1-18(7회차-5 검토 T11))
- TA15-4(7회차 SPEC F15 — "디스크에는 쓰지 않음" 검사): 합성 트랜스크립트의 AskUserQuestion `input`과 [M24 조건부] 합성 결정 훅 stdin의 `tool_input.command`에 표식 문자열을
  넣고, 앱이 그 내용을 응답 창 모델(`AskContents`·`DecisionBook`)에 올린 뒤 응답 창을 열고 닫고 `SaveScheduler.FlushNow()`·연대기 기록·로그 회전까지 마친 시점에,
  `save.json`·`save.bak.json`·연대기 파일·`events/*.jsonl`·`logs/app.log*` 어디에도 표식이 없다(바이트 검색). 같은 표식이 응답 창 모델에는 있어야 한다(음성 대조).
- TA15-5(7회차 SPEC F15): AskUserQuestion이 아닌 `tool_use`의 `input`에 표식을 넣으면 파서 출력(`ScanBatch` 전체)에 표식이 없다(`input` 미접근 — TA15-2 확장).
- TA15-6(7회차 SPEC F15): `host_pid`는 이벤트 줄에 정수 또는 null로만 있고, 세이브·연대기·로그에는 그 값이 문자열로도 나타나지 않는다(합성 큰 PID로 검색).

