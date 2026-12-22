### F24. 룰 팩 텍스트 엔진 (7회차 신설)

**파일 형식**(7회차 SPEC F24 — 위임 답 "룰 팩 스키마 파일 형식"): 팩 파일 `Data/Default/packs/<pack>.json` = `{"schema_version": 2, "pack": <name>, "symbols": {<symbol>: [{id, text?, weight?, when?}]}}`,
패치 파일(사용자 폴더 전용) `{"schema_version": 2, "pack": <name>, "patch": true, "ops": [{"op": "append", "symbol", "option"}, {"op": "replace", "id", "option"}, {"op": "remove", "id"}]}`. 스키마 2개
`rulepack.schema.json`·`rulepack_patch.schema.json`(draft 2020-12, 후보 키는 `additionalProperties: false`로 `id·text·weight·when`만 — SPEC F24). 1차 팩: `dialogue`(F9), `chatter`(F10), `chronicle`(F11),
`guide`(F16 온보딩·1회성 안내 — 1단계 심볼 id), `furniture_events`(F7 피아노), [1.5차] `desktop`(F23). 이름 규칙: 심볼 `[a-z0-9_.]+`, 후보 id `<char|any>_<context>_<variant>`(SPEC F24).
- **`when` 값 문법**(7회차 SPEC F24): 필드 10종 각각에 값 1개 — 문자열이면 앞 2글자로 연산(`==`·`!=`·`<=`·`>=`, 없으면 `==`), 배열이면 `in`(원소 중 하나), `count_range`만 배열 `[min, max]`(양끝 포함 범위).
  필드값 형식: `state` = F1 내부 식별자 6종, `stage`·`count_range` = 정수, `mood_band` = low/mid/high, `time_of_day` = morning/day/evening/night(F21 `timing.time_of_day` 표), `mode` = band/dorm/desktop,
  `near` = 가구 태그(반경은 데이터 `behavior.near_radius_tiles`), `char` = 캐릭터 id, `event` = 연대기 사건 종류 + `turn_done`, `weekday` = mon~sun. 여러 필드는 AND. 그 밖의 필드·연산·형식은 로드 오류.
- **확장·토큰**(5a R24): `[symbol]`(정규식 `\[[a-z0-9_.]+\]`에 맞고 같은 팩에 있는 심볼만 참조, 아니면 글자 그대로)은 재귀 확장, 로드 때 참조 그래프 DFS로 **순환 = 오류, 최장 깊이 > 8 = 오류**(SPEC F24).
  `{token}` 8종 `{master}{char}{char_orig}{folder}{n}{count}{item}{stage}`만 허용(그 밖 = 로드 오류). **(3단계: 10종 — `{grade}`(숙소 등급)·`{amount}`(재화량) 추가, P19 확정·SPEC 11회차 F24 반영 — 7회차-3 P19)** 실행 때 문맥에 값이 없는 토큰은 빈 문자열 + 경고 로그 1회(토큰·팩·심볼별 프로세스당 1회).
  `{master}` 값 = `strings.ko.json` `player.title`(GAME_DESIGN §0c).
- **선택**(5a R35): `when` 통과 후보 중 `weight`(기본 1, 스키마 `exclusiveMinimum 0`) 가중 무작위(주입 `Random`). 같은 (팩, 심볼)의 최근 K개 id(`rulepacks.recent_k` [기본값 3])를 피한다.
  **K 부족 폴백**(SPEC F24 "후보가 모자라면 폴백은 TECH 위임" — 답): 피한 결과가 0개면 최근 목록의 **가장 오래된 id부터 하나씩 허용**해 후보가 1개 이상이 될 때까지 늘린다(즉 가장 오래전에 쓴 것을 다시 씀).
  통과 후보가 0이면 `when` 없는 후보로 같은 절차, 그것도 없으면 빈 문자열 + 경고 로그(심볼별 프로세스당 1회 — 로그 범람 방지). 선택된 id는 최근 목록에 넣는다(런타임 전용, 세이브 안 함).
- **플레이스홀더**: `text` 생략 → `id`를 그대로 표시(SPEC F24·R10).
- **로더 병합**(7회차 SPEC F24·F20): 팩별로 내장 파일을 읽고, 사용자 폴더 `%APPDATA%\agentview\data\packs\<pack>.json`이 있으면 `patch: true` → 내장 위에 `ops`를 순서대로 적용 / 없으면 파일 전체 대체.
  `append`의 `symbol`이 없으면 새 심볼, `replace`·`remove`의 `id`가 없으면 그 패치 파일 실패. **병합 뒤 결과에 스키마 + 구조 검사를 한 번 더**(SPEC F24) — 실패하면 그 사용자 파일을 버리고 내장을 쓰며 `DataIssue`(6회차
  F20 규칙 그대로).
- **1차 구조 검사 도구**: 테스트 `RulePackStructureTests`(내장 팩 전부) + 개발 명령 `tools/PackCheck <dir>`(net8.0 콘솔, Core·Data 참조) — 끊어진 심볼·미정의 토큰·순환·`when` 필드 오타·id 중복을 보고.
  금지어·`{master}` 누락 검사는 범위 밖(SPEC F24·R10). 문맥 표본 N회 확장은 2차(작문 단계).
- **기존 데이터 기계 변환 규칙**(7회차 SPEC F24 — GAME_DESIGN §4b 마이그레이션):
  ① `dialogue.json` 행 → 팩 `dialogue`, 심볼 `<action>.<reaction>`(예 `talk.normal`), 후보 id = `any_<action>_<reaction>_<n>`(행 순서 n), `text` = 행의 `line_key`가 가리키는 `strings` 문장(있는 문장은
  유지 — GAME_DESIGN §4b "기존 문장 유지, '당신'만 `{master}`"), `when`: `mood_band` → `mood_band`, `state` → `state`, `min_stage`만 → `stage: ">=a"`, `max_stage`만 → `"<=b"`, 둘 다 → `stage: [a..b]` 배열(`in`).
  `dialogue_set`이 `default`면 `char` 조건 없음(1차 데이터는 전부 `default`). 변환 뒤 `dialogue.json`과 `strings`의 `dialogue.*` 키는 삭제.
  ② `chatter.json` 줄 → 팩 `chatter` 심볼 `chatter.<kind>.<n>`(줄마다 1개, 후보 1개, `min_stage` → `stage: ">=a"`), `chatter.json` v2는 `interval_sec`와 `lines: [{kind, icon, symbol}]`만 남긴다 —
  **아이콘은 후보 필드가 될 수 없으므로**(SPEC F24 "후보는 id·text·weight·when만") 줄 표에 남긴다.
  ③ `chronicle.json` `templates` → 팩 `chronicle` 심볼 `chronicle.<type>`(후보 1개), `subtitle`·`rotate_bytes`·`dedupe_tail_lines`는 `chronicle.json` v2에 남김. 템플릿 토큰 변환: `{char}` 유지,
  `{furniture}` → `{item}`, `{count}` 유지, `{name}`(개명 후 이름) → `{char}`이고 개명 전은 `{char_orig}`, **`{grade}`·`{amount}`는 8종에 없어 변환 대상이 없다** — 6.4 P19.
  (3단계: P19 확정으로 `{grade}`·`{amount}`는 그대로 유지·변환한다 — `chronicle.dorm_upgrade`·`absence_summary` 템플릿의 숫자가 살아남는다, 7회차-3 P19)
- **UI 문구 데이터 `strings` 추가 키**(SPEC 12회차 F24 — 앱 경고·문제 목록·종료 확인·메뉴 "휴직/복직"·"문제 N건 보기")(7회차-3 SPEC F24): F20 3단계 표의 `strings.ko.json` 행이 목록의 원천이다. 룰 팩이 아니라 `strings`이고 `{master}` 치환(R24)은 `UiText.Format`이 그대로 한다.
  ④ 신규 사건 `piano_concert`(F7)·`turn_done`(F1 — `when.event` 값 전용, 연대기에는 쓰지 않음 — SPEC F11)은 플레이스홀더 후보만(`any_piano_concert_1`).
- **`{master}` 치환기**(5a R24): `Core.Text.TokenExpander`가 룰 팩과 **UI 고정 문구(`strings`)** 둘 다의 토큰 치환을 맡는다 — App `UiText.Format`(`UiText.cs:33`)은 이름 인자 치환 전에
  `{master}`를 `TokenExpander`로 치환하도록 바뀐다. `strings`의 "당신"(1건 — `chronicle.first_wait`, 변환 뒤 룰 팩으로 이동)은 `{master}`로 기계 치환한다(SPEC F24).
- **호출 지점**: F9 반응 = `CharacterSim`이 고른 `Reaction`의 `LineKey`를 심볼 이름(`dialogue.<action>.<reaction>`)으로 바꾸고 App이 문맥(char·stage·mood_band·state·mode)과 함께 `RulePackEngine.Expand` /
  F10 = `Chatter.Tick`이 줄의 `symbol`을 돌려줌 / F11 = `Chronicle.Record`가 기록 시점에 `chronicle.<type>`을 확장해 파일의 `text`에 쓴다(파일 `params` 규칙(R12)은 그대로) / F16 = 온보딩·안내 심볼(1단계 F16) /
  F7 = 피아노 이벤트 / [1.5차] F23 = `desktop` 팩. 메뉴·설정 UI 고정 문구는 `strings` 그대로.

TA
- TA24-1(7회차 SPEC F24): 후보에 `id·text·weight·when` 밖 키가 있으면 스키마 실패. 같은 팩 id 중복·없는 심볼 참조·순환·깊이 9·토큰 `{foo}`·`when.color`·연산 `>`는 각각 로드 오류(구조 검사가 보고).
- TA24-2(7회차 SPEC F24): 고정 시드로 가중치 3:1 후보 2개를 1만 회 고르면 비율이 가중치에 맞고(허용 오차 테스트 상수), K = 3에서 후보 4개면 연속 4회가 서로 다르다. 후보 2개면 세 번째 선택은 가장 오래전 것이다.
- TA24-3(7회차 SPEC F24): `when` 통과 0개 → `when` 없는 후보, 그것도 없으면 `""` + 경고 1회. `text` 없는 후보는 `id` 표시. `{master}`는 기본 "마스터", `player.title`을 바꾸면 바뀐다.
- TA24-4(7회차 SPEC F24): 사용자 패치 `append`·`replace`·`remove`가 적용되고, 병합 결과가 스키마에 어긋나면 내장 팩 + `DataIssue`. `patch` 없는 사용자 파일은 전체 대체.
- TA24-5(7회차 SPEC F24): 기계 변환 — 6회차 `dialogue.json` 17행이 `dialogue` 팩 후보 17개가 되고, 조건(기분 구간·상태·단계)이 같은 결과를 낸다(6회차 선택기와 표본 대조). `chatter` 아이콘이 줄 표에 남는다.

