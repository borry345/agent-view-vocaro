### F3. 토큰 총량→재화

**토큰 총량 정의**(R2): `message.usage`의 `input_tokens + output_tokens + cache_creation_input_tokens +
cache_read_input_tokens`(없는 키는 0). 가중치 표를 데이터에 두되 1차 값은 모두 1.

**환산표 형식**(위임 답, `economy.json`):

```json
"conversion": {
  "tokens_per_unit": 10000,
  "weights": { "input_tokens": 1, "output_tokens": 1,
               "cache_creation_input_tokens": 1, "cache_read_input_tokens": 1 }
}
```

- 재화 증가 = `floor((remainder + weighted_total) / tokens_per_unit)`, 나머지는 세이브 `economy.token_remainder`에
  보관해 손실이 없다. `tokens_per_unit` = 10000[기본값](근거: 이 PC의 한 응답이 캐시 읽기 포함 수만~수십만 토큰,
  S2. 실제 분포는 M11로 재조정). 값을 바꿔도 이미 지급된 재화는 다시 계산하지 않는다(누적 잔액만 저장하므로 자연히 성립).
  세이브에 남은 `token_remainder`(가중 토큰 수)는 환율이 바뀐 뒤 **새 `tokens_per_unit`으로 재환산**된다(SPEC 침묵, 단순·손실 없음 — PM 결정 ㊳, 6회차 #42).
- 재화는 C# `long`(4회차: 스택 전환). C#에는 상한 없는 기본 정수형이 없으므로 `long`(최대 약 9.22×10^18)을 쓰며, 기본 환산
  10000토큰/단위로 이 값에 닿으려면 약 9.2×10^22토큰이 필요하다. 세이브 JSON에도 정수로 쓴다.
  **재화 산술 = 포화**(PM 결정 5회차 E): 잔액·나머지 덧셈(`Economy.CreditTokens`)과 가중치×토큰 곱셈(`TranscriptExtractor.UsageTotal`),
  그 밖의 재화 증가 산술은 `checked` 예외 대신 **`long.MaxValue`에서 포화**한다(공용 도우미 `Core.Numerics.SaturatingMath` — 5a 아래).
  포화가 일어나면 그 자리에서 경고 레벨 로그를 **세션(프로세스 수명)당 1회**만 남기고(카테고리 `Game`, `UsageTotal` 쪽은 그 파일 소유자의
  카테고리 `Ingest`) 반복 기록하지 않는다. 차감은 "잔액 ≥ 비용 ≥ 0" 확인 뒤에만 하므로 그대로 둔다. 근거: SPEC 193행이 금지하는 것은
  게임 설계상의 "소지 한도"이고, `long.MaxValue`(약 9.2×10^18 재화 단위)는 실사용으로 도달할 수 없는 표현 한계라 SPEC 취지를 어기지
  않는다. `checked` 예외 방식은 오버플로가 세이브 전에 나면 재시작 따라잡기가 같은 델타를 다시 읽어 매번 죽는 "영구 기동 불가" 상태를
  만들어 CODING_GUIDE §4(죽지 않고 복구 가능)와 어긋난다. `BigInteger`는 세이브 변환기·스키마 비용만 늘린다(5회차 E — 4회차의 "PM 확인
  요청"은 이 결정으로 닫힘).
- **환산 배율 스키마 범위**(5회차 E·#13): 사용자가 덮어쓴 `economy.json`의 배율로 작업자 스레드에서 오버플로가 나면 백그라운드 `Thread`의
  미처리 예외로 프로세스가 종료되므로, 포화와 별도로 `economy.schema.json`이 범위를 강제한다 — `conversion.weights.*` = 정수 0~1000
  (기본 1의 1000배), `conversion.tokens_per_unit` = 정수 1~10,000,000(기본 10000의 1000배, 하한 1은 0으로 나누기 방지). 범위를 벗어나면
  F20 규칙대로 그 사용자 파일만 버리고 내장 기본을 쓴다. `[기본값]` 자체는 바꾸지 않는다(5회차 E).

**중복 집계 방지 구현**(위임 답, R3·R4. 2회차 N2·K5로 변경):
- 파일별 상태 `FileCursor{key, offset, size, mtime_ns}`. **키는 경로가 아니라 sid 기반**이다 — 메인 `"<sid>"`, 하위
  `"<sid>/a/<agentId>"`(2회차 K5). 경로는 매번 2.2 규칙(`projects\*\<sid>.jsonl`, `<sid>\subagents\agent-<aid>.jsonl`)으로
  다시 계산하며 세이브·로그에 경로를 쓰지 않는다(계산한 경로는 메모리 캐시에만 둔다 — 3회차 #8). 폴링 시 `(size, mtime_ns)`가
  같으면 열지 않는다. C#에서 `mtime_ns` = `(File.GetLastWriteTimeUtc(path) − DateTime.UnixEpoch).Ticks × 100`(1 tick = 100ns, 세이브
  필드명은 R18 그대로 `mtime_ns`), 읽기 열기는 `FileShare.ReadWrite | FileShare.Delete`로 해 Claude Code·훅의 쓰기와 앱의 정리를
  막지 않는다(4회차: 스택 전환). 다르면 `offset`부터 읽어 마지막 `\n`까지만 소비하고 `offset`을 그 위치로 옮긴다.
- **같은 sid가 여러 슬러그 폴더에 있을 때**(3회차 #8, M10): `projects\*\<sid>.jsonl`이 2개 이상 발견되면 그 sid의 커서 키를
  `"<sid>@<슬러그 폴더명 SHA-256 앞 8자>"`(하위는 `"<sid>@<해시>/a/<aid>"`)로 전환해 파일마다 따로 둔다. 기존 `"<sid>"` 커서는
  먼저 발견된(mtime이 이른) 쪽 키로 이름만 옮긴다. 토큰 중복은 전역 id 집합(R3)이 막으므로 키 전환은 오프셋 관리만을 위한 것이다.
  해시는 폴더명만 가리고 경로 자체는 세이브·로그에 쓰지 않는다.
- **전역 메시지 id 집합(시간 창)**(2회차 N2): `SeenIds{msg_id → (지급한 총량, 마지막 관측 ts)}`를 파일과 무관하게 **하나만**
  둔다. assistant 레코드마다 `t = UsageTotal(message.usage)`; `prev = seen.TryGetValue(id, out var e) ? e.Total : 0`(5회차 #3); `delta = max(0, t − prev)`;
  `seen[id] = (max(prev, t), ts)`; `delta > 0`이면 `TokenDelta(sid, agent_id, msg_id, ts_ms, delta)` 발행. 같은 id가 여러
  줄·여러 번·**여러 파일**(resume·continue로 이전 대화가 새 파일에 복사되는 경우, M10)에 나와도 최종 usage만큼만 한 번
  반영된다.
- 시간 창(3회차 #2로 하한 정정): 마지막 관측 ts가 `last_ingest_ms − 창`(`ingest.dedupe_window_days = 7`[기본값])보다 오래된
  id는 집합에서 뺀다. 창보다 오래된 메시지가 새 파일에 복사되어 다시 나타나는 경우를 막기 위해, **레코드 `timestamp`가
  `last_ingest_ms − 창`보다 이른 assistant 레코드는 지급하지 않는다.** 하한을 `now`가 아니라 `last_ingest_ms`(세이브 R18, 마지막으로
  수집을 마친 시각)에서 세는 이유: 앱이 창보다 오래(예 10일) 꺼져 있었다면 그 구간의 진짜 새 메시지도 `now − 창`보다 이르므로
  `now` 기준이면 따라잡기에서 버려진다. `last_ingest_ms − 창`보다 이른 메시지는 직전 수집 시점에 이미 창 안에서 보고 지급했거나
  (집합에서 빠진 것은 창 밖으로 밀려난 것뿐) 기준선 이전이다. `last_ingest_ms`는 매 수집 틱(라이브 폴링·따라잡기 완료)마다
  그 틱의 시작 시각으로 갱신하고, 기준선 때 기준 시각(`first_run_ms`)으로 초기화한다. 게이트가 닫힌 동안은 수집하지 않으므로
  갱신되지 않는다.
  구현 차이(6회차 #10, 수용): `TranscriptScanner`는 폴링마다 내부 `LastIngestMs`를 갱신하지만 `IngestBatch.TranscriptAfter`는 **커서·`seen_ids`가 바뀐 묶음에서만**
  non-null이고 `IngestWorker`는 내용 없는 묶음을 보내지 않는다. 따라서 **세이브에 저장되는 `last_ingest_ms`는 활동이 있는 묶음에서만 전진**한다(위 "매 수집 틱
  갱신"과 다름). 하한이 더 이르게 남는 쪽이라 지급이 줄지 않는 안전 방향이므로 수용한다(6회차 #10).
- 파일이 줄어들면(`size < offset`) 재작성으로 보고 처음부터 다시 읽는다. 전역 집합이 이미 지급한 id를 걸러 주므로 중복 지급은
  없고, 경고는 sid만 로그에 남긴다.
- 커서와 전역 집합은 세이브 `ingest.transcript_cursors`(키→offset·size·mtime_ns)와 `ingest.seen_ids`(id→총량·ts, 창 안의
  것만)에 저장한다. SPEC F14의 "로그 마지막 집계 시점과 반영된 메시지 ID"가 이것이다. 커서는 **활성 파일**(최근 T+1시간 안에
  바뀐 파일과 열린 세션의 파일)만 저장하고, 비활성 파일은 `(offset=size, size, mtime_ns)` 3정수만 남긴다(2회차 N5). 사라진
  파일의 커서는 지운다(로그 정리 영향 없음).
- **크래시 일관성**(2회차 N5): 토큰 반영(잔액·나머지)과 커서·`seen_ids` 갱신은 같은 메모리 상태에서 함께 바뀌고 **한 번의
  세이브 쓰기**로 함께 저장된다. 쓰기 전에 크래시하면 둘 다 이전 값으로 돌아가 다음 실행에서 같은 구간을 다시 읽어 한 번만
  반영한다.
- **"적용된 커서" 원칙**(5회차 #6): 작업자 스레드의 `TranscriptScanner`·`EventReader`가 가진 커서·`SeenIds`는 작업자만 바꾸고 UI
  스레드는 직접 읽지 않는다(데이터 경합 방지). 작업자는 묶음을 만들 때 그 묶음을 소비한 직후의 `TranscriptState`·`EventCursor`
  **불변 스냅샷**을 `IngestBatch`에 함께 담고, UI 스레드의 `Engine.Ingest`는 그 묶음의 델타를 적용한 **같은 호출 안에서** 스냅샷을
  `SaveModel.ingest`에 옮긴다. 세이브는 `SaveModel`만 쓰므로 **UI가 적용한 마지막 묶음의 커서만** 저장된다 — 작업자가 이미 다음 묶음을
  만들어 채널에 넣었더라도 그 커서가 먼저 저장되지 않아, 크래시 시 아직 적용 안 된 구간의 토큰이 유실되지 않는다(TA17-4). 스냅샷
  복사 비용(`SeenIds` 7일 창)을 줄이기 위해 변경이 없던 쪽은 `null`(직전 스냅샷 유지)로 보낸다. 복사 비용이 유휴 CPU에 주는 영향은 M8에서 함께 본다.

**기준선**(R5): 온보딩 완료 순간 `projects` 트리의 모든 `.jsonl`에 대해 `offset = 마지막 \n 위치`인 커서를 만든다.
그 이후 생긴 파일은 offset 0에서 시작. 기준선 이전 토큰은 어디에도 반영되지 않는다. 같은 순간 **`ingest.event_cursor`를 현재
이벤트 파일의 끝으로 초기화**한다(2회차 K3). 기준선 이전 이벤트는 "상태만" 모드로 재생해 열린 세션 식별에만 쓰고
`session_end`·`absence_summary`·단골 갱신을 만들지 않는다. 기준선 순간에 `first_run_ms`가 정해지므로 시간 창 규칙과 함께
기준선 이전 메시지가 복사본 파일로 다시 나타나도 지급되지 않는다(`timestamp < first_run_ms`인 레코드는 지급 안 함).

**안내 화면 구간**(2회차 L1, SPEC F3 6회차 190행): 게이트가 닫힌 동안 쌓인 토큰은 게이트 재개 시 F18 따라잡기 규칙으로
지급한다 — 진짜 캐릭터가 배정된(저장된 널 목록에 없는) 세션만, 경험치 없음.

**직렬 처리**: 모든 재화 변경은 메인 스레드의 `Economy` 메서드 하나씩을 통해서만 일어난다(5c). UI는 요청을 큐에
넣고 결과를 받는다. 각 메서드는 "잔액 확인 → 차감 → 세이브 dirty 표시"를 한 번에 수행하므로 음수·이중 차감이
없다. 기본 간식(상점 물건이 아닌 "간식 주기")은 예약 물건 id `"_basic"`으로 다루며(2회차 N10), `items.json`에 이 id의 행을
둘 수 없다(로더 검증).

TA
- TA3-1: 같은 `message.id`가 3줄(usage 동일)이면 델타 합 = 1회분. 2줄째가 더 큰 usage면 델타 합 = 최종값.
- TA3-2: usage가 줄 안에 두 번 있는 레코드(2.2 사실 2)에서 총량이 두 배가 되지 않는다(테스트 픽스처에 중첩
  `iterations` 포함).
- TA3-3: 토큰 종류만 다르고 합이 같은 두 메시지의 재화 증가가 같다.
- TA3-4: `Economy.BuyFurniture`·`Economy.BuyItem`(5회차 #3)을 같은 틱에 10번 호출해도 잔액은 0 미만이 되지 않는다.
- TA3-5: 재화 표시는 `strings`의 `currency.name`·`currency.format`으로 만든다.
- TA3-6(2회차 N2): 같은 `message.id`가 메인 파일과 다른 sid의 새 파일(resume 복사본)에 모두 있어도 지급은 1회분.
- TA3-7(2회차 K5): 세이브 JSON 전체에 트랜스크립트 경로 문자열이 없다(세이브 스냅샷 테스트에서 `projects` 경로 부분
  문자열 검색 0건). cwd 계열 값은 SPEC이 요구한 `null_sessions.cwd`와 단골 판정용 `cwd_key`(`folder_regulars` 키,
  `session_links.cwd_key`)에만 있다.
- TA3-8(2회차 K3): 온보딩 완료 직후 `event_cursor`는 이벤트 파일 끝이고, 그 전 이벤트로 인한 연대기·단골 변화가 0건.
- TA3-9(2회차 N5): 토큰 반영 후 세이브 쓰기 전에 프로세스를 죽이고 재시작해도 잔액은 정확히 1회분만 늘어 있다.
- TA3-10(3회차 #2): `last_ingest_ms = t0`로 저장하고 앱을 10일 끈 사이 진짜 캐릭터 세션이 쓴 메시지(ts가 t0+1일~t0+9일)는 다음
  시작 따라잡기에서 전부 재화로 지급된다(`now − 7일` 하한이었다면 버려졌을 메시지 포함). ts < t0 − 7일인 복사본 메시지는 지급 0.
- TA3-11(5회차 E 신규): 잔액 `long.MaxValue − 5`인 세이브에 재화 10단위 델타를 적용하면 예외 없이 잔액이 `long.MaxValue`가 되고(상한
  도달 전까지 단조 증가, 도달 후 유지 — 소지 한도로 증가가 멈추는 구간은 실사용 범위에 없음), 경고 로그는 같은 프로세스에서 두 번째
  포화 때 추가되지 않는다. 사용량 4키가 `long.MaxValue`인 합성 레코드의 `UsageTotal`도 예외 없이 `long.MaxValue`를 돌려준다.

