### F15. 프라이버시

상태: 구현됨.

요구: 세션의 본문(메시지, 도구 입력과 출력)은 읽지 않는다. 읽는 것은 아래 메타뿐이고, 어떤 것도 외부로 보내지 않는다. 앱은 네트워크를 쓰지 않는다.

#### 트랜스크립트에서 읽는 것

- usage, 턴 경계, 도구 이름, 도구 결과 유무, 세션 ID, 메시지 ID, cwd, 타임스탬프, 부모·하위 연결.
- 도구 거부 표식(`toolDenialKind`)과 인터럽트 표식(`interruptedMessageId`): 키가 있는지만 본다. 값은 저장하지도 해석하지도 않는다.
- 세션 종류(`entrypoint`): 헤드리스 여부를 가리는 데만 쓴다.

#### 훅이 저장하는 것

- 이벤트 파일 한 줄에 쓰는 필드: 이벤트명, `session_id`, `cwd`, `tool_name`, `agent_id`, 타임스탬프, `permission_mode`, Notification 종류, `host_pid`, `ancestors`, `session_title`, `agent_type`, `bg_subagents`.
- `host_pid`는 정수다. `ancestors`는 프로세스 번호와 생성 시각뿐이다. 프로세스 이름, 실행 파일 경로, 명령줄은 쓰지 않는다.
- `bg_subagents`는 Stop 페이로드의 `background_tasks` 중 종류가 하위 에이전트인 것의 개수다. 각 항목의 `type`만 읽는다.
- `session_title`은 SessionStart 때만 쓴다. 이벤트 파일과 앱 메모리에만 두고 세이브·연대기·로그에 쓰지 않는다.
- `agent_pid`는 앱이 `ancestors`에서 고르는 실행 중 값이다. 어디에도 쓰지 않는다.

#### 읽지 않는 것

- 메시지 본문과 도구 입출력 본문(`tool_input` 포함). 아래 "내용 표시"의 두 경우만 예외다.
- 훅 페이로드의 `last_assistant_message`, `agent_transcript_path`, `background_tasks[].description`·`command`.
- 자격 증명 파일(`~/.claude/.credentials.json` 등).

#### cwd

- 세션 라벨(폴더명일 때), 툴팁 머리글, 폴더 단골 판정(F2)에만 쓴다.

#### 내용 표시

원칙: 띠에는 상태만, 내용은 응답 창에만, 디스크에는 쓰지 않는다. 예외는 아래 둘뿐이다.

- 질문(AskUserQuestion)의 질문 문장과 선택지 이름. 기다리는 동안은 훅이 로컬 파이프로 보낸 것을, 답한 뒤에는 트랜스크립트의 것을 응답 창에 보인다. 다른 도구의 입력은 읽지 않는다.
- 허락 요청(PermissionRequest)의 요약 한 줄. 셸 도구(Bash, PowerShell)는 명령의 앞 80자, Edit·Write는 파일 이름(경로 제외), 그 밖의 도구는 없다. 훅이 로컬 파이프로만 앱에 보내고 이벤트 파일에는 쓰지 않는다.
- 둘 다 앱 메모리에만 있다. 파이프는 이 사용자 전용이다.

수용 기준
- 주어진 세션 로그에서, 앱이 읽어 사용하는 정보는 usage 메타, 턴 경계, 툴 이름, 툴 결과 유무, 세션 ID, 메시지 ID, cwd, 타임스탬프, 부모·하위 연결, 도구 거부 표식(`toolDenialKind`의 키 존재 여부만), 인터럽트 표식(`interruptedMessageId`의 키 존재만), 세션 종류 메타(`entrypoint`), 터미널 호스트 PID(`host_pid`), 조상 사슬(`ancestors`), 세션 제목(`session_title`), 하위 에이전트 종류 이름(`agent_type`), 배경 하위 에이전트 개수(`bg_subagents`, 정수)뿐이어야 하며, 사용자·어시스턴트 메시지 본문과 툴 입출력 본문은 저장·표시·사용되지 않아야 한다. 단 "내용 표시"의 두 예외(질문, 허락 요청 요약)는 별도 기준을 따른다.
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
- 주어진 원칙에 따라, 요약 띠의 카드·툴팁·트리 행에는 상태와 도구 이름·종류 이름까지만 표시되어야 하고 질문 본문·선택지·도구 입력 요약은 응답 창(F22)에만 표시되어야 한다. 내용 표시의 예외는 질문과 허락 요청 요약 둘뿐이어야 한다.
- 주어진 AskUserQuestion의 입력(질문 문장·선택지 이름)은, 훅의 로컬 파이프와 트랜스크립트에서 읽어 응답 창에 표시하는 데에만 쓰여야 하고 저장·전송·로그·연대기·세이브에 남지 않아야 한다.
- 주어진 AskUserQuestion 외 도구의 tool_use 입력은, 읽거나 사용하지 않아야 한다.
- 주어진 PermissionRequest의 tool_input 요약 한 줄은, 로컬 파이프로만 앱에 전달되어 응답 창에만 표시되어야 하며 이벤트 파일에 쓰이지 않아야 한다. 요약은 셸 도구(Bash·PowerShell)이면 명령 앞 80자, Edit·Write이면 파일명만(경로 제외)이어야 하고 그 외 도구는 없어야 한다.
- 주어진 앱이 꺼져 있어 파이프로 받지 못한 허락 요청일 때, "!" 응답 창은 도구 이름만 표시해야 한다.
- 주어진 응답 창에 질문 본문·선택지·입력 요약이 표시된 뒤에, 세이브·연대기 로그·이벤트 파일·앱 로그 어디에도 그 문자열이 없어야 한다(검사 항목).
