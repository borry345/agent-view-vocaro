# 세이브 형식

동작(언제 저장하고 손상되면 어떻게 하는지)은 `docs/spec/F14-save.md`에 있다. 여기에는 파일의 구성과 버전을 올리는 방법을 적는다.

## 파일

`%APPDATA%\agentview\` 아래에 있다.

| 파일 | 내용 |
|---|---|
| `save.json` | 세이브 |
| `save.bak.json` | 마지막으로 앱을 켤 때 읽은 세이브 |
| `save.json.tmp` | 쓰는 중인 파일 |
| `save.corrupt-YYYYMMDD-HHMMSS.json` | 읽지 못한 세이브를 남겨 둔 것(백업은 `save.bak.corrupt-…`) |
| `save.v<N>.bak.json` | 버전을 올리기 전의 원본 |
| `install_state.json` | 훅 설치 기록(`hook-contract.md`) |
| `chronicle.jsonl` | 연대기 |

UTF-8, BOM 없음, 들여쓰기 2칸, 줄바꿈 `\n`. 한글은 `\uXXXX`로 바꾸지 않고 그대로 쓴다.

## 최상위 키

타입은 `Core/Types/SaveModel.cs`에 있고, 키 이름은 속성 이름의 snake_case다.

| 키 | 내용 |
|---|---|
| `save_version` | 형식 버전. 지금 4 |
| `first_run_ms`, `last_game_day`, `sim_clock_ms` | 처음 실행한 시각, 마지막 게임 날짜, 시뮬레이션 시계(F19) |
| `onboarded` | 온보딩을 마쳤는지 |
| `economy` | 재화, 환산하고 남은 토큰 |
| `roster`, `favorites`, `characters`, `on_leave` | 보유 캐릭터, 즐겨찾기, 캐릭터별 상태(기분·애정·경험치), 휴직 목록 |
| `dorm`, `furniture`, `items` | 숙소 등급, 가구, 물건 |
| `session_links`, `null_sessions`, `folder_regulars` | 세션↔캐릭터 배정, 널 캐릭터가 맡은 세션, 폴더 단골 |
| `cheer_cooldowns`, `last_big_gift_ms`, `streaks` | 응원·선물의 쿨다운과 연속 횟수 |
| `ingest` | 읽은 위치(`transcript.md`) |
| `gate_closed_at` | 설치 안내로 읽기가 멈춘 시각. 열려 있으면 null |
| `settings`, `tucked` | 설정, 잠시 치운 카드 |
| `hook` | 훅 설치 상태의 표시용 사본. 원본은 `install_state.json`이다 |

- 세션 하나를 가리키는 키는 메인 `<세션 ID>#m<배정 순번>`, 하위 `<세션 ID>#a<에이전트 ID>`다. `cheer_cooldowns`가 쓴다. 번호가 재사용돼도 쿨다운이 이어지지 않는다.
- 세이브에는 트랜스크립트 경로, 세션 이름, 프로세스 ID를 넣지 않는다(F15).
- 저장하지 않는 것: 턴 중인 경험치 묶음, 세션 누적 토큰, 하위 에이전트 접힘 상태, 문제 목록, 응답 창 내용.

## 모르는 키를 지키는 방법

읽을 때 파일 전체를 `JsonObject` 트리로 들고 있다가, 쓸 때 모델에서 바뀐 값만 그 트리에 덮어쓴다(`Save/SaveTreeMerge`). 그래서 이 버전이 모르는 키와 그 순서, 바뀌지 않은 숫자의 원래 표기가 그대로 남는다. 다른 버전이 쓴 키나 지금은 없는 캐릭터의 데이터를 잃지 않기 위해서다.

## 쓰기

- `Save/AtomicFile`: 임시 파일에 쓰고 디스크에 내린 뒤 `File.Move(overwrite: true)`로 바꾼다. 실패하면 100ms 간격으로 5번 시도한다(M15).
- `Save/SaveScheduler`: 바뀐 뒤 `save.debounce_sec`(10초)를 기다려 쓰고, 계속 바뀌어도 `save.max_delay_sec`(60초) 안에는 쓴다. 실패하면 `save.retry_sec`(15초) 뒤에 다시 한다. 토큰 반영과 읽은 위치를 한 번에 쓰려고 바로 쓰지 않는다.
- 재화는 `long`이고 넘치면 `long.MaxValue`에서 멈춘다(`Core/Numerics/SaturatingMath`). 예외를 내면 다시 켤 때 같은 토큰을 다시 읽어 영영 시작하지 못하게 된다.

## 버전 올리기

`Save/SaveMigrations.Steps`에 "N → N+1" 단계를 더하고 `CurrentVersion`을 올린다. 읽을 때 저장된 버전에서 지금 버전까지 차례로 적용하고, 검증한 뒤 쓴다. 앱보다 높은 버전의 세이브는 건드리지 않고 안내한 뒤 끝낸다.

| 단계 | 바뀐 것 |
|---|---|
| 0 → 1 | `ingest.last_ingest_ms`를 더한다(값은 `first_run_ms`). 0은 배포된 적 없는 형식이고 단계 사슬을 시험하려고 둔 것이다 |
| 1 → 2 | `settings.scale`을 지운다. `band_locked`, `hints_shown`, `export_desktop`을 더한다 |
| 2 → 3 | `settings.overlay`를 지운다. `bar_scope`, `label_source`, `tooltip`을 데이터 기본값으로 더한다. 가로 띠의 위치는 버려 `band_pos`가 null이 되고(세로 띠는 기본 위치에서 시작), `band_stowed`는 false다. `tucked`와 `on_leave`를 빈 값으로 더한다. 온보딩을 마친 세이브는 온보딩 안내 카드를 이미 본 것으로 표시한다 |
| 3 → 4 | 옛 캐릭터 id 7개를 바꾼다(`miku` → `hatsune_miku`, `rin` → `kagamine_rin`, `len` → `kagamine_len`, `luka` → `megurine_luka`, `teto` → `kasane_teto`, `neru` → `akita_neru`, `una` → `otomachi_una`). 자리는 `roster`·`favorites`·`session_links`의 `char_id`, `furniture`의 `owner_char`, `characters`·`last_big_gift_ms`·`streaks`의 키, `folder_regulars`의 값, `tucked.chars`, `on_leave`다. 표에 없는 id는 그대로 둔다. `chronicle.jsonl`은 바꾸지 않는다 |

가구와 숙소(`furniture`, `dorm`)는 처음 형식 그대로다. 가구 격자 배치를 만들 때 4 → 5로 바꾼다(`planned.md`).
