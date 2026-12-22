### F15. 프라이버시

요구: 세션 본문은 읽지 않는다. 허용 메타는 usage, 턴 경계, 툴 이름, 툴 결과 유무, 세션 ID, 메시지 ID,
cwd, 타임스탬프, 부모·하위 연결과, 트랜스크립트의 도구 거부 표식(`toolDenialKind`, 키 존재 여부만 사용하고
값은 저장·해석하지 않음), 인터럽트 표식(`interruptedMessageId`, 키 존재만), 세션 종류 메타(`entrypoint`,
헤드리스 여부 판별용 열거값), 터미널 호스트 PID(`host_pid`, 정수이며 경로·본문 아님), 조상 사슬(`ancestors` — 프로세스 번호·생성 시각의 정수만), 세션 제목(`session_title`, SessionStart 훅의 선택 필드이며 이벤트 파일과 앱 메모리에만 두고 세이브·연대기·로그에 쓰지 않음), 하위 에이전트 종류 이름(`agent_type`), 배경 하위 에이전트 개수(`bg_subagents`, 정수)이다. 훅 페이로드 중 저장하는 것은
이벤트명, session_id, cwd, tool_name, agent_id, 타임스탬프, permission_mode, Notification 종류(idle_prompt 등),
host_pid, ancestors, session_title, agent_type, bg_subagents(Stop 훅 페이로드의 `background_tasks` 중 하위 에이전트 개수, 정수 하나)뿐이다. `agent_pid`는 앱이 `ancestors`에서 고르는 런타임 값이며 파일에 쓰지 않는다. **프로세스 이름·실행 파일 경로·명령줄은 금지 목록에 명시**한다. 금지 대상은 메시지와 툴 입출력의 본문(tool_input 포함)이다. **금지 목록에 명시**: `last_assistant_message`, `agent_transcript_path`, `background_tasks[].description`·`command`(본문·경로). `background_tasks`에서 쓰는 것은 `type`·`agent_type`·개수뿐이며 그 개수 중 하위 에이전트 개수만 `bg_subagents`로 저장한다. cwd는 표시(폴더명
라벨·툴팁 머리글)와 폴더 단골 판정에만 쓰고 외부로 전송하지 않는다. 자격 증명 파일은 읽지 않는다. 원문을 외부로
전송하지 않는다.

9회차 원칙(GAME_DESIGN §0-27c): **"띠에는 상태만, 내용은 응답 창에만, 디스크에는 쓰지 않음"**. 경계 확장은 2건뿐이며
둘 다 화면 표시용이고 메모리·파이프로만 다룬다. 확장 ① (1차): AskUserQuestion의 tool_use 입력(질문 문장·선택지)만
트랜스크립트에서 읽어 응답 창에 **표시**한다. 저장·전송·로그·연대기·세이브는 금지하며 다른 도구의 입력은 계속 읽지
않는다. 확장 ② [M24 지연 실측 대기 — 형식은 공식 문서로 확인됨]: PermissionRequest의 tool_input 요약 한 줄(규칙은 TECH_SPEC 위임: Bash는 명령 앞 N자,
Edit/Write는 파일명만(경로 제외), 그 외는 도구 이름만)을 **명명 파이프로만** 앱에 전달해 응답 창에 표시하며 이벤트
파일에는 쓰지 않는다. M24 실패 시 "!" 응답 창은 도구 이름만 보여 준다.

수용 기준
- 주어진 세션 로그에서, 앱이 읽어 사용하는 정보는 usage 메타, 턴 경계, 툴 이름, 툴 결과 유무, 세션 ID, 메시지 ID, cwd, 타임스탬프, 부모·하위 연결, 도구 거부 표식(`toolDenialKind`의 키 존재 여부만), 인터럽트 표식(`interruptedMessageId`의 키 존재만), 세션 종류 메타(`entrypoint`), 터미널 호스트 PID(`host_pid`), 조상 사슬(`ancestors`), 세션 제목(`session_title`), 하위 에이전트 종류 이름(`agent_type`), 배경 하위 에이전트 개수(`bg_subagents`, 정수)뿐이어야 하며, 사용자·어시스턴트 메시지 본문과 툴 입출력 본문은 저장·표시·사용되지 않아야 한다. 단 아래 확장 ①(AskUserQuestion 입력의 응답 창 표시)과 확장 ②([M24 지연 실측 대기 — 형식은 공식 문서로 확인됨])는 예외다.
- 주어진 `toolDenialKind`와 `interruptedMessageId`는, 키 존재 여부만 사용되고 그 값은 저장·해석되지 않아야 한다.
- 주어진 훅 페이로드에서, 저장되는 필드는 이벤트명·session_id·cwd·tool_name·agent_id·타임스탬프·permission_mode·Notification 종류·host_pid·ancestors·session_title·agent_type·bg_subagents(정수)뿐이어야 하며 tool_input과 메시지 본문은 저장되지 않아야 한다.
- 주어진 훅 페이로드의 `last_assistant_message`·`agent_transcript_path`·`background_tasks[].description`·`background_tasks[].command`는, 읽어 저장·표시·전송하지 않아야 하며 `background_tasks`에서 사용되는 값은 `type`·`agent_type`·개수뿐이어야 한다.
- 주어진 `agent_pid`는, 앱이 `ancestors`에서 고르는 런타임 값이어야 하고 이벤트 파일·세이브·로그 어디에도 쓰이지 않아야 하며 외부로 전송되지 않아야 한다. `agent_type`은 하위 에이전트 종류 이름(도구 이름과 같은 급의 메타)만 담아야 한다.
- 주어진 조상 사슬(`ancestors`)은, 프로세스 번호와 생성 시각(정수·시각)만 담아야 하고 프로세스 이름·실행 파일 경로·명령줄은 이벤트 파일 어디에도 없어야 하며 외부로 전송되지 않아야 한다.
- 주어진 세션 제목(`session_title`)은, 이벤트 파일과 앱 메모리에만 있어야 하고 세이브·연대기 로그·앱 로그 어디에도 쓰이지 않아야 한다.
- 주어진 cwd는, 세션 라벨(`label_source`가 폴더명일 때)·툴팁 머리글 표시(F13)와 폴더 단골 판정(F2)에만 사용되어야 하고 외부로 전송되지 않아야 한다.
- 주어진 `~/.claude/.credentials.json` 등 자격 증명 파일은, 앱이 열거나 읽지 않아야 한다.
- 주어진 앱 실행 중, 세션 본문이나 로그 원문을 외부로 보내는 네트워크 전송은 없어야 한다.
- 주어진 세이브·연대기 로그·표시 자막에, 세션 본문 조각이 포함되지 않아야 한다.
- 주어진 크레딧·비공식 고지 문구와 권리자별 표기는, 데이터 파일에서 읽혀 표시되어야 하며 이를 가져오기 위한 네트워크 요청이 없어야 한다(F16).
- 주어진 `host_pid`는, 정수 값만 이벤트에 실려야 하고 경로·명령줄·창 제목·본문이 아니어야 하며 외부로 전송되지 않아야 한다.
- 주어진 원칙에 따라, 요약 띠의 카드·툴팁·트리 행에는 상태와 도구 이름·종류 이름까지만 표시되어야 하고 질문 본문·선택지·도구 입력 요약은 응답 창(F22)에만 표시되어야 한다. 확장은 ①·② 둘뿐이며 세 번째 확장은 없어야 한다.
- 주어진 AskUserQuestion의 tool_use 입력(질문 문장·선택지)은, 트랜스크립트에서 읽어 응답 창에 표시하는 데에만 쓰여야 하고 저장·전송·로그·연대기·세이브에 남지 않아야 한다.
- 주어진 AskUserQuestion 외 도구의 tool_use 입력은, 읽거나 사용하지 않아야 한다.
- [M24 지연 실측 대기 — 형식은 공식 문서로 확인됨] 주어진 PermissionRequest의 tool_input 요약 한 줄은, 명명 파이프로만 앱에 전달되어 응답 창에만 표시되어야 하며 이벤트 파일에 쓰이지 않아야 한다. 요약 규칙(Bash는 명령 앞 N자, Edit/Write는 파일명만(경로 제외), 그 외는 도구 이름만)은 TECH_SPEC 위임이다.
- [M24 지연 실측 대기 — 형식은 공식 문서로 확인됨] 주어진 M24가 실패해 파이프가 없을 때, "!" 응답 창은 도구 이름만 표시해야 한다.
- 주어진 응답 창에 질문 본문·선택지·입력 요약이 표시된 뒤에, 세이브·연대기 로그·이벤트 파일·앱 로그 어디에도 그 문자열이 없어야 한다(검사 항목).

