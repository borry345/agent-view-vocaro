### F11. 연대기

- 파일: `%APPDATA%\agentview\chronicle.jsonl`(세이브와 별도). 한 줄 = `{"v":1, "ts": ms, "day": 게임날짜, "type":
  "...", "char": id|null, "params": {...}, "text": "렌더링된 문장"}`. `params`에는 숫자·캐릭터 id·가구 id만 넣고
  **cwd·폴더명·세션 본문은 넣지 않는다**(R12). 템플릿 렌더에만 쓰는 인자(sid, 개명의 `{name}` 등)는 `text`를 만드는 데만 쓰고 **파일의 `params`에는
  쓰지 않는다**(6회차 #22).
- 파일 I/O: `Chronicle(GameData data, SaveModel save, string filePath)` 생성자가 경로를 받고, 게임 날짜는 `Chronicle.DayOf(long ts)`가 계산한다(6회차 #24).
  파일을 열 때(생성자) 비어 있지 않은 파일의 마지막 바이트가 `\n`이 아니면 `\n` 1개를 먼저 추가하고 경고 로그를 남긴다 — 크래시로 끊긴 마지막 줄은
  그대로 보존하되 다음 기록은 새 줄에서 시작한다(PM 결정 ㉚, 6회차 #39). 쓰기 실패(`IOException`·`UnauthorizedAccessException`)는 로그 후 삼킨다(5c 오류
  규칙 예외, 6회차 #23).
- 사건 type: `join, recruit, dorm_upgrade, furniture_buy, affection_stage_up, session_start, session_end,
  first_wait, absence_summary, rename`. 템플릿은 `chronicle.json`의 `templates[type]`.
- **로그 회전**(위임 답): 삭제하지 않는다. 파일이 5MB[기본값]를 넘으면 `chronicle-YYYYMMDD-HHMMSS.jsonl`로 이름을
  바꾸고 새 파일을 연다. 회전된 파일도 지우지 않는다.
- 자막 대기열: 표시 4초[기본값], 대기 상한 5[기본값]. 상한 초과분은 대기열 마지막 항목을 "외 N건"(템플릿
  `subtitle.more`)으로 대체 표시. 로그에는 모두 개별 기록. 정확한 의미(6회차 #39, PM 결정 ㉜): 상한을 넘으면 앞의 (`queue_max` − 1)건을 그대로 두고
  마지막 1칸을 병합 칸 "외 N건"으로 쓰며, N = 표시되지 않는 나머지 건수다.
- **자막(연대기 자막 `chronicle_caption` — GLOSSARY v0.6)의 자리 = 숙소 창만**(5단계 — GAME_DESIGN §0-61·§0-62 2026-11-17 보충, SPEC F11·F21 15회차)(7회차-5 R13-61): 요약 띠는 자막을 보이지 않는다(F13 5단계). 기록(파일 추가)은 숙소 창 유무와 무관하게 종전대로이고, **자막 대기열은 숙소 창 쪽이 소유**한다 — `Chronicle`은 대기열에 넣지 않고(현행 `Chronicle.cs:78` `Subtitles.Enqueue` 제거, `Chronicle.Subtitles` 속성·`Engine.cs:227`의 `Subtitles.Tick`·`:475` 스냅숏 읽기 제거) 렌더된 줄을 런타임 피드 `Engine.Snapshot().ChronicleFeed`(`sealed record ChronicleText(long Seq, long Ts, string Text)`, 단조 증가 `Seq`, 최근 `subtitle.queue_max`건만 보관 — 세이브 안 함)로 낸다. `SubtitleQueue`(순수 클래스, I4 파일 그대로)의 **인스턴스는 App `DormWindow`가 열 때 만들고 닫을 때 버린다** — 열 때 피드의 마지막 `Seq`를 기준으로 잡아 그보다 큰 `Seq`만 넣으므로, **창이 닫힌 동안 생긴 자막은 버려지고 다시 열어도 재생되지 않는다**. 표시 시간·대기열 상한·"외 N건" 병합은 위 규칙 그대로(`SubtitleQueue`가 계속 소유). `BandModel.Subtitles`는 ②에서 지운다(①에서는 띠가 읽지 않을 뿐).
- 기록 조건(널 제외, 메인만, 시작 기록된 세션만 종료 기록, 최초 입력 대기는 **배정 회차마다** 1회)은 `Chronicle`의
  `Record()`가 아닌 호출자(`Assigner`·`SessionTracker` 연결부인 `Engine`)가 판단한다. 판단 함수는 R16 하나(4회차: 스택 전환).
- **크래시 뒤 중복**(2회차 N5): 연대기는 사건마다 즉시 파일에 추가되고 세이브는 디바운스 저장이라, 크래시 후 재생에서 같은
  사건이 다시 생길 수 있다. 이를 허용하되 각 줄에 `"key": "<sid 또는 char>|<type>|<ts>"`를 넣고, 시작 시 현재 파일의 마지막
  1000줄[기본값]의 key 집합을 읽어 같은 key의 기록·자막을 건너뛴다. 이 `key`의 sid는 **평문**으로 둔다 — sid는 F15 허용 메타이고, R12의 "`params`에는 숫자·
  캐릭터 id·가구 id만" 규칙은 `params` 필드에 대한 것이라 `key` 필드와 별개다(PM 결정 ㊲, 6회차 #42).

TA(2회차 N1)
- TA11-1: 자막 7건을 한 번에 넣으면 대기열 표시는 4건 + "외 3건" 1건이고 로그에는 7줄.
- TA11-2: 널 세션의 열림·퇴근·"!"에서 `session_start`·`session_end`·`first_wait`가 0건.
- TA11-3: 파일 크기가 회전 임계를 넘으면 기존 파일이 `chronicle-<ts>.jsonl`로 남고(삭제 0) 새 파일에 이어 쓴다.
- TA11-4: 같은 key의 사건을 두 번 `Chronicle.Record`(5회차 #3)하면 두 번째는 무시된다. 연대기 줄의 `params`·`text`에 cwd·폴더명이 없다.
- TA11-5(7회차-5 R13-61): 숙소 창이 닫힌 동안 사건 3건 → 로그 3줄·`ChronicleFeed` 3건, 창을 연 뒤 자막 표시 0건. 연 채 사건 2건 → 자막 2건 순차 표시. 창을 닫았다 다시 열면 닫힌 동안의 건은 나오지 않는다. TA11-1(4건 + "외 3건")은 창이 열린 동안의 대기열로 읽는다.

