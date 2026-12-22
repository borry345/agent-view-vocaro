### F14. 세이브

- 위치: `%APPDATA%\agentview\save.json`, 백업 `save.bak.json`, 임시 `save.json.tmp`, 손상본
  `save.corrupt-YYYYMMDD-HHMMSS.json`. 형식 = UTF-8 JSON(들여쓰기 2), 최상위 `save_version: 1`. 필드 목록은 R18.
- **원자적 쓰기**(4회차: 스택 전환): tmp에 쓰기(`FileStream`, `FileMode.Create`) → `FileStream.Flush(flushToDisk: true)`(OS 버퍼까지
  디스크로) → `File.Move(tmp, save.json, overwrite: true)`. **`File.Move(overwrite)`를 고른 근거**: 3회차의 `os.replace`와 같은 Win32
  `MoveFileEx(MOVEFILE_REPLACE_EXISTING)` 경로로 알고 있으며 대상 파일이 없을 때(첫 저장)도 동작한다. `File.Replace`(`ReplaceFile`)는
  대상이 반드시 있어야 하고 ACL·속성 병합 등 부수 동작이 있어 쓰지 않는다. 같은 볼륨 NTFS에서 이 이동이 "중간 상태 없이" 바뀌는지는
  Win32 문서가 원자성을 보장한다고 명시하지 않는 것으로 알고 있어 **M15에서 실측**한다(실패 시에도 시작 순서 ①~⑤의 bak 복구가
  안전망). 이동이 `IOException`(공유 위반) 또는 `UnauthorizedAccessException`(백신·인덱서가 파일을 잡은 경우 — 어느 예외로 오는지
  M15)으로 실패하면 100ms 간격 5회[기본값] 재시도하고, 그래도 실패하면 dirty를 유지한 채 트레이 알림을 띄우고 다음 디바운스 주기에
  다시 시도한다(2회차 N21). (3단계: "트레이 알림" → 앱 이상 `SaveWrite`, "다음 디바운스 주기" → `save.retry_sec` 뒤 — F13 "앱 이상 통지", 7회차-3 R13-47) 이동 연산은 테스트 주입을 위해 `IFileMover` 인터페이스 뒤에 둔다(TA14-3).
- **알 수 없는 필드 보존**(4회차: 스택 전환): `SaveStore`는 읽은 원본을 `System.Text.Json.Nodes.JsonObject` 트리로 보관하고, 형식이
  있는 `SaveModel`은 그 트리에서 만든 보기다. 저장 시 알려진 속성만 트리 안에서 제자리 갱신하고 나머지(알 수 없는 키, 고아 항목)는
  원래 노드를 그대로 쓴다 — 키 순서까지 보존(TA4-2). 직렬화는 공용 `JsonTextFormatter`(5c, 들여쓰기 2·`\n`·BOM 없음·비ASCII
  무이스케이프)로 해 내장 `Utf8JsonWriter`의 기본 이스케이프(비ASCII → `\uXXXX`)에 결과가 좌우되지 않게 한다.
- **빈 이벤트 커서**(6회차 #39, PM 결정 ㉙): 이벤트 파일이 하나도 없을 때의 기준선 커서처럼 `File`·`Date`가 `null`이고 `Offsets`가 없거나 빈 커서는
  `ingest.event_cursor`에 JSON **`null`**로 직렬화한다(스키마의 `anyOf` null 허용을 그대로 쓰고 스키마는 완화하지 않음). 읽는 쪽은 `null`을 빈 커서로 본다.
  (`{"file": null, "offset": 0}`로 쓰면 스키마 위반으로 다음 로드가 손상 판정·Fresh가 되던 결함의 수정.)
- 쓰기 시점(2회차 N5): 상태가 바뀌면 dirty 표시 후 **디바운스 10초**[기본값](`save.debounce_sec`) — 마지막 변경 뒤 10초
  동안 추가 변경이 없거나 첫 변경 뒤 60초가 지나면 1회 쓴다. 종료(트레이 "종료", Windows 로그오프 WPF `Application.SessionEnding`/
  `Application.Exit`, 4회차: 스택 전환) 시 즉시 쓴다. 재화 변경마다 즉시 쓰지 않는다 — 토큰 반영과 커서를 한 번의 쓰기로 묶기 위함(F3 크래시 일관성).
- **시작 순서**(SPEC F14 그대로): ① save 읽기·JSON 파싱·스키마 검증 ② 성공 → save를 bak로 복사(덮어쓰기) → 사용
  ③ 실패 → bak 검증 ④ bak 성공 → save를 손상본 이름으로 보존, bak를 save로 복사(bak는 건드리지 않음) → 사용
  ⑤ 둘 다 실패 → 알림 창, save와 bak를 모두 손상본 이름으로 보존, 새 시작(온보딩). (3단계: ④의 복구와 ⑤의 "알림 창"은 앱 이상 `SaveLoad`로 — 모달 없음, F13 "앱 이상 통지", 7회차-3 R13-47)
- **버전·마이그레이션**(위임 답): `SaveMigrations.Steps`(`IReadOnlyDictionary<int, Func<JsonObject, JsonObject>>`, 키 1 = 1→2
  변환 …) 사슬(4회차: 스택 전환). 낮은 버전 → 메모리에서 순서대로 변환 후
  검증, 원본을 `save.v<N>.bak.json`으로 보존한 뒤 저장. **앱이 아는 것보다 높은 버전** → 세이브·백업을 수정하지 않고
  "새 버전 앱에서 만든 세이브" 안내 후 종료(덮어쓰면 데이터 손실). 알 수 없는 추가 필드는 그대로 보존(라운드트립).
- **단일 인스턴스**(4회차: 스택 전환): 이름 `N = "agentview-" + <사용자 SID 문자열(WindowsIdentity.GetCurrent().User.Value)의
  SHA-256 앞 16자>`. `new Mutex(initiallyOwned: true, @"Local\" + N, out bool createdNew)`; `createdNew == false`면 두 번째
  인스턴스 — `NamedPipeClientStream(".", N, PipeDirection.Out, PipeOptions.CurrentUserOnly)`로 1초 안에 연결해 UTF-8 `"show\n"`을
  쓰고 즉시 종료한다(연결 실패도 종료). 세이브 파일을 열기 전에 수행한다. 첫 인스턴스는 뮤텍스를 프로세스 수명 동안 쥐고(GC로
  해제되지 않게 정적 필드 보관), 백그라운드 스레드의 `NamedPipeServerStream(N, PipeDirection.In, 1, PipeTransmissionMode.Byte,
  PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous)` 루프에서 "show"를 받으면 `Dispatcher.BeginInvoke`로 띠를 보이고 앞으로
  가져온다. `Local\` 뮤텍스는 **터미널 서비스(원격 데스크톱) 세션** 네임스페이스 범위이고(로그온 세션이 아님, 5회차 D⑥) 명명 파이프
  이름은 세션 구분이 없으므로 뮤텍스·파이프 이름 모두에 SID 해시를 넣어 다른 사용자와 겹치지 않게 한다(뮤텍스 이름 `Local\agentview-<SID 해시>`는 유지). 앞선 인스턴스가 비정상 종료해 뮤텍스가 버려진 경우의 동작(`AbandonedMutexException` 또는
  `createdNew == true`)과 `CurrentUserOnly`의 실제 효과는 M21.

**7회차 — 세이브 v2(필드 목록과 버전 전략, 격자 세부는 2단계에서 확정)**(SPEC 9·10회차 F14):
- **버전**(7회차 SPEC F14): `save_version`을 2로 올린다(`SaveMigrations.CurrentVersion = 2`, 단계 `[1]` = v1 → v2 신설). 낮은 버전은 메모리에서 변환 후 검증하고 원본을
  `save.v1.bak.json`으로 보존한다(6회차 규칙 그대로). v1 세이브 = SPEC이 말하는 "8회차 슬롯 세이브"다(현행 코드가 쓰는 유일한 형식).
- **v2 추가·변경 필드**(7회차 SPEC F14, 7회차 SPEC F13·F21·F16):

  | 필드 | 모양 | 원천 기능 | 비고 |
  |---|---|---|---|
  | `settings.band_pos` | `{screen_name, x, y}` \| null | F13 | v1 그대로(물리 px) |
  | `settings.band_locked` | bool | F13 | 신규, 기본 false |
  | `settings.dorm_window` | `{pos: {screen_name, x, y} \| null, scale: number}` | F21 | 신규. `scale`은 데이터 배율 집합의 원소여야 하고 아니면 로드 시 데이터 기본값으로 바꾼다(7회차 ART D5) |
  | `settings.scale` | (삭제) | — | v1의 정수 띠 배율(2/3/4)은 의미가 사라져 v1 → v2에서 지운다(7회차 ART D5) |
  | `settings.l2_enabled` | bool | F16·F22 [M24 조건부] | 기본값은 SPEC §4 미확정 2 — 6.4 P5 |
  | `settings.hints_shown` | `[hint_id]` | F16 1회성 안내 | 신규(툴팁·강조·자막 1회성 — 재시작 뒤에도 다시 안 뜸) |
  | `settings.export_desktop` | bool | [1.5차] F23 | 신규, 기본 false |
  | `furniture[].placed` | 바닥 가구 `{part: "floor", x, z, rot}` / 벽 장식 `{part: "wall", wall: "left"\|"right", col, row}` / 카펫 `{part: "carpet", x, z, w, d}` \| null | F7 | 2단계 확정 — 좌표는 F6 원점 기준(7회차 SPEC F7). (6단계: v4에서 바닥 가구 `{part: "floor", x, z, flipped}`, 벽 장식 `{part: "wall", col, row}`(7회차-6 R13-67·68)) |
  | `dorm.surfaces` | `{wallpaper_left: iid\|null, wallpaper_right: iid\|null, floor: iid\|null}` | F7 | 벽지·바닥 소유는 `furniture[]`(부위 확장)에 있고 여기는 적용 중인 인스턴스만 가리킨다(7회차 SPEC F7). (6단계: v4에서 `{wallpaper: iid\|null, floor: iid\|null}`(7회차-6 R13-67)) |
  | 세트 달성 | (저장 안 함) | F7 | 2단계 확정 — 배치에서 매번 계산하는 파생 값이라 저장하지 않는다(배치가 복원되면 달성 상태도 같게 복원 — SPEC F14 수용 기준 충족)(7회차 SPEC F14) |

- **v1 → v2 이행**(7회차 SPEC F14 — "8회차 슬롯 세이브 이행 세부" 위임 답 1단계분): ① `settings.scale` 삭제, `settings.band_locked = false`·`hints_shown = []`·
  `export_desktop = false` 추가, `dorm_window`는 null 위치 + 데이터 기본 배율. ② 가구: `is_default`인 항목과 `def_id`가 **시작 가구 집합**(`dorm.json` `start_layout` — F6 2단계 확정,
  GAME_DESIGN §9-18① 책상·침대·소파 + 창문)에 있는 항목은 그 기본 좌표에 놓고, 같은 `def_id`가 둘 이상이면 첫 항목만 놓는다. 나머지 소유 가구는 `placed = null`(보관함).
  `owner_char`·`iid`는 보존. ③ 재화·명단·애정·링크·커서 등 슬롯과 무관한 필드는 그대로 둔다(알 수 없는 필드 보존 규칙 — 6회차). 현행 기본 가구는 2종(`desk_basic`·`bed_basic`,
  2.6)이라 v1 세이브에는 소파·창문이 없다 — 이행이 이 둘을 새로 지급할지는 6.4 P7.
  **→ P7 확정(사용자, 2026-11-12 — 지급)**: ④ 시작 가구 집합 중 v1에 같은 `def_id`가 없는 항목(현행 데이터 기준 소파·창문)은 **새 인스턴스로 지급**해 시작 좌표에 놓는다(`is_default = true`, 새 `iid`, `owner_char = null`). 재화는 바꾸지 않는다.
  시작 좌표가 이미 이행된 가구와 겹치면(R31 실패) 그 새 인스턴스는 `placed = null`(보관함)로 둔다(7회차-3 P7).

**7회차 3단계 — 세이브 v3**(SPEC 12회차 F14·F13·F2, 부록 12회차 위임 "트리 접힘·접힌 카드 집합·`on_leave` 집합의 저장 방식, 텍스트 오버레이 키 이행")(7회차-3 SPEC F14):
- **버전**: v2가 아직 구현되지 않았지만 지시대로 단계를 나눠 `CurrentVersion = 3`, 단계 `[1]` = v1 → v2(위), `[2]` = v2 → v3(아래). 원본 보존 파일은 시작 버전 기준 하나(`save.v1.bak.json` 또는 `save.v2.bak.json`) — 6회차 규칙 그대로. (5단계: ②에서 단계 `[3]` = v3 → v4(가구 이행)가 더해진다 — 아래 "① 묶음의 이행 범위", 6.4 P35 확정(7회차-5 검토 b11))
- **v3 추가·삭제 필드**:

  | 필드 | 모양 | 원천 | 비고 |
  |---|---|---|---|
  | `settings.bar_scope` | `"sessions_only"` \| `"everyone"` | F13 층 1 | 이행 기본 = 데이터 `ui.band.bar_scope_default`(SPEC F20 — PM 가정 `sessions_only`, R13-49) |
  | `settings.label_source` | ~~`"session_name"`~~ `"title"` \| `"folder"`(7회차-4 P23 — GLOSSARY v0.3 개명. v3는 아직 구현 전이라 이 값이 저장된 세이브는 없지만, 관용성 원칙대로 로더는 `"session_name"`을 `"title"`로 읽는다) | F13(R13-48) | 이행 기본 = 데이터 `ui.band.label_source_default`(SPEC F20 — PM 가정 ~~`session_name`~~ `title`). **옛 `settings.overlay` 값과 무관**(오버레이는 상태 글자까지 포함한 다른 설정이라 대응시키지 않는다) |
  | `settings.tooltip` | bool | F13(R13-39) | 이행 기본 = 데이터 `ui.band.tooltip_default` |
  | `settings.overlay` | (삭제) | — | v2 → v3에서 지운다(R13-48) |
  | `tucked` | `{"chars": [char_id…], "null_sids": [sid…]}` | F13 층 2 | 캐릭터 id 기준(진짜), 널 카드는 sid. 로드 때 명단에 없는 캐릭터 id·열리지 않은 널 sid는 첫 `Snapshot` 뒤 정리(퇴근 해제 규칙과 같은 결과) |
  | `on_leave` | `[char_id…]` | F2·F8 층 3 | 고아 id는 보존(R14) |
  | 하위 트리 접힘 | (저장 안 함) | F13 | F13 "하위 트리" — SPEC F14 735 위임 답 |
  | 퇴근 카드 경과·`exit_cause`·`session_title`·`agent_pid` | (저장 안 함) | F1·F13 | 이벤트 파일 재생으로 재구성(SPEC F14 721)·런타임 전용(F15) |
  | 앱 이상 장부 | (저장 안 함) | F13 | F13 "앱 이상 통지" |

- **v2 → v3 이행**: `settings.overlay` 삭제, `bar_scope`·`label_source`·`tooltip`을 데이터 기본값으로 추가, `tucked = {"chars": [], "null_sids": []}`, `on_leave = []`. 다른 필드는 그대로(알 수 없는 필드 보존).
  (5단계: **`onboarded == true`인 세이브는 `settings.hints_shown`에 `onboarding_idle_card`를 더한다**(없을 때만) — 이 id가 없으면 F13 R37 ④가 이미 온보딩을 마친 기존 사용자에게 미쿠 휴식 카드를 띄운다. `onboarded == false`(온보딩 중 종료된 세이브)는 더하지 않는다(7회차-5 검토 T9). `tucked` 키 규칙(진짜 = `char_id`, 널 = `sid`)은 R13-62 확정 규칙과 같다 — 모양 무변경(7회차-5 R13-62))
- **① 묶음의 이행 범위**(6.4 P35 확정 — PM, 제안대로, 화면 차이 없음)(7회차-5 검토 b11): v1 → v2 단계 ②(가구를 시작 배치 좌표로 옮기고 소파·창문을 지급 — P7)는 `dorm.json` v2 `start_layout`과 `Core.Dorm.Placement.Validate`(R31, ② I4)를 쓰므로 ①이 혼자 구현할 수 없다. 확정 = ①은 `CurrentVersion = 3`으로 **v1 → v2의 설정 부분(①)만**과 v2 → v3을 구현하고 `furniture[]`·`dorm`은 v1 모양 그대로 둔다(①의 v2·v3 스키마는 이 두 필드를 v1 모양으로 받는다). 가구·`dorm.surfaces` 이행은 ②에서 **v3 → v4 단계**(`CurrentVersion = 4`, 원본 보존 `save.v3.bak.json`)로 더한다 — 내용은 위 "v1 → v2 이행" ②③④ 그대로. ①에서는 띠가 방을 그리지 않으므로 가구 모양이 v1이어도 화면에 차이가 없다(현행 상점·배치 코드는 ② 전까지 v1 모양을 그대로 쓴다). 〔기록: 채택하지 않은 대안 = ①에 `dorm.json` v2 `start_layout`·`Placement.Validate`·`Economy` 배치 API 개정을 함께 넣어 v1 → v2를 한 번에〕. 버전 순서 정리: **v3 = ①의 현재 버전**(`CurrentVersion = 3`, 단계 [1] v1 → v2 설정 부분, [2] v2 → v3), **v4 = ②**(단계 [3] v3 → v4 가구·`dorm.surfaces`, `CurrentVersion = 4`). 위 "v2 추가·변경 필드" 표의 `furniture[].placed`·`dorm.surfaces` 두 행과 5a R18 v2의 같은 두 필드는 실제로는 v4에서 생긴다고 읽는다. 전제 코드 확인(6.1 C41): ①이 바꾸지 않는 `Economy.Place`·상점·`CrossValidator`가 v1 `SlotRef`를 그대로 쓰므로 깨지는 곳이 없다.
- **6단계 — v3 → v4 이행(②, 정면 뷰 모양)**(SPEC 16회차 F14 20행 위임 "기존 세이브의 회전 값·면별 벽지 이행", ART v0.5 §4a·§2b, 6.4 P35 확정의 v4 단계에 포함)(7회차-6 R13-67·68): `CurrentVersion = 4`, 단계 `[3]` = v3 → v4, 원본 보존 `save.v3.bak.json`. **목표 모양**(5a R18 v2 6단계 괄호): 바닥 가구 `placed = {part: "floor", x, z, flipped}`, 벽 장식 `{part: "wall", col, row}`, 카펫 `{part: "carpet", x, z, w, d}`, `dorm.surfaces = {wallpaper: iid|null, floor: iid|null}`. 규칙:
  ① **v1 슬롯 모양**(`placed = {slot_type, index}` — 현행 코드가 쓰는 유일한 모양, 6.1 C42): 위 "v1 → v2 이행" ②③④ 그대로(시작 가구는 `start_layout` 좌표에 `flipped` = 그 표의 값, 나머지는 `placed = null`, 소파·창문 지급 — P7). `dorm.surfaces`는 `start_layout`의 벽지·바닥 `def_id`를 가진 인스턴스(없으면 새로 지급 — P7과 같은 방식)를 가리킨다.
  ② **방어 규칙 — 쿼터뷰 모양의 `placed`**(관용성. 현행 코드는 이 모양을 쓴 적이 없어(6.1 C42) 실제 세이브에는 없다고 본다 — 손으로 고친 세이브·개발 빌드 대비): 바닥 가구 `{part: "floor", x, z, rot}` → `rot`를 지우고 `flipped = (rot == 180 || rot == 270)`(쿼터뷰에서 그려 둔 방향은 `sw`(0°)·`nw`(90°)이고 `ne`(180°)·`se`(270°)는 그 좌우 반전이었다 — ART v0.4 D5 표 "방향 4종 중 2종 제작+반전"), 좌표 (x, z) 유지, 점유는 회전 전 footprint (w, d)로 되돌린 뒤 `Placement.Validate`(R31) — 실패하면(90°·270°로 (d, w)를 차지하던 가구가 이제 겹치거나 방 밖) 그 가구만 `placed = null`(보관함, 재화 무변경). 벽 장식 `{part: "wall", wall: "right", col, row}` → `{part: "wall", col, row}`(쿼터뷰 오른벽은 z = 0 변을 따라 x 방향으로 놓인 벽이라 정면 뷰 뒷벽과 같은 축 — 04-F06 2단계 "x는 오른벽을 따라") 후 Validate, 실패하면 보관함. `wall: "left"`인 벽 장식은 대응하는 벽이 없어 **보관함**. `dorm.surfaces = {wallpaper_left, wallpaper_right, floor}` → `wallpaper = wallpaper_right ?? wallpaper_left`(같은 이유로 오른벽 쪽 우선), 다른 쪽 벽지 인스턴스는 `furniture[]`에 그대로 남아 보관함에서 다시 적용할 수 있다(재화 무변경). [기본값 — 화면에 보이는 차이는 이 모양의 세이브가 있을 때만 생긴다]
  ③ 이행 중 생긴 보관함 이동은 로그에 개수만(가구 id 목록 없음 — R12와 같은 결). 다른 필드는 그대로(알 수 없는 필드 보존).
- TA14-11(7회차-6 R13-67·68, SPEC F14 20행): v3 픽스처(가구 v1 슬롯 모양, `desk_basic`·`bed_basic` 기본 + 구매 2개) → `save_version = 4`, `save.v3.bak.json` 존재, 기본 가구는 `start_layout` 좌표·`flipped` 값, 구매 가구는 `placed = null`, `dorm.surfaces.wallpaper`가 시작 벽지 인스턴스. 방어 픽스처: `{part: "floor", rot: 270}` 가구 → `flipped = true`·좌표 유지(겹치지 않으면), `rot: 90`인 2×1 가구가 회전 전 footprint로 다른 가구와 겹치면 `placed = null`, `wall: "left"` 액자 → `placed = null`, `wallpaper_left = A`·`wallpaper_right = B` → `surfaces.wallpaper = B`이고 A는 소유 목록에 남는다. 모든 경우 `economy.balance`가 바이트 수준으로 같다.
- **6단계 후속 — v3에 띠 위치·집어넣은 상태**(SPEC 16회차 후속 F14 21행, GAME_DESIGN §0-71·72 ⑤)(7회차-6 R13-71): v3 필드에 더한다 — `settings.band_stowed`(bool, 이행 기본 `false` = 꺼낸 상태), `settings.band_pos` 모양을 `{screen_name, bottom}`(띠 아래 변의 물리 px y — 세로 띠는 오른쪽 가장자리 전용이라 x를 저장하지 않음)으로 바꾼다. **이행(v2 → v3 단계 `[2]`, ①)**: 옛 `band_pos = {screen_name, x, y}`(가로 띠의 왼쪽 위)는 세로 띠 위치로 옮길 근거가 없어 **버리고 `null`**(= 기본 위치 오른쪽 아래)[6.4 P41 확정(PM, 제안대로)(7회차-6 R13-72) — 화면 차이: 기존 사용자의 띠가 처음 한 번 오른쪽 아래에서 뜬다]. `band_locked`는 그대로. ①의 v3은 아직 구현 전이라 v3 정의를 바꾸는 것이고 새 버전(v4 이후)은 만들지 않는다 — 버전 순서(v3 = ①, v4 = ②)는 P35 그대로. 로더 관용성[기본값]: 이 필드 하나 때문에 세이브 전체가 손상 처리되지 않도록 `save.schema.json`은 `band_pos`를 "객체 또는 null"로만 검사하고, 로더가 `bottom`(정수)이 없으면 `null`로 읽는다(손으로 고친 세이브·옛 모양).
- TA14-12(7회차-6 R13-71·72, SPEC F14 21행): v2 픽스처(`band_pos = {screen_name, x: 100, y: 900}`, `band_locked = true`) → v3에서 `band_pos = null`, `band_stowed = false`, `band_locked = true`. `band_stowed = true`·`band_pos.bottom = 800`으로 저장 → 재시작 → 같은 값. `band_pos = {screen_name, x, y}` 모양(이행 뒤 손으로 되돌림)을 읽으면 `null`로 읽고 오류 건이 없다.
- **저장 방식**: 셋 다 세이브 한 파일(F14 "로컬 JSON 하나"). `bar_scope`·`label_source`·`tooltip`은 UI 설정이라 App이 `SaveModel.Settings`를 직접 바꾸고 `MarkDirty`(5.4 "UI 소유 설정"), `tucked`는 App의 `TuckState`가 바뀔 때 같은 방식, `on_leave`는 `Engine.Command`(F2 — 게임 규칙).
- TA14-8(7회차-3 SPEC F14): v2 픽스처(`settings.overlay = false`)를 읽으면 `save_version = 3`, `settings.overlay` 키 없음, `bar_scope`·`label_source`·`tooltip` = 데이터 기본값, `tucked`·`on_leave` 빈 값, `save.v2.bak.json` 존재. (5단계: `onboarded = true` 픽스처는 이행 뒤 `hints_shown`에 `onboarding_idle_card`가 정확히 1개 있고, 첫 `SessionCards.Build`(세션 0개·`sessions_only`)의 `Visible`이 0장이다(미쿠 휴식 카드 없음). `onboarded = false` 픽스처는 그 id가 없다(7회차-5 검토 T9)) v1 픽스처는 두 단계를 차례로 밟아 같은 v3이 되고
  소파·창문 인스턴스가 1개씩 생기며 `economy.balance`는 바이트 수준으로 같다(7회차-3 P7). (5단계: 소파·창문 지급 기대는 6.4 P35 확정에 따라 ②의 v3 → v4 단계 뒤 — ① 기준선에서는 `furniture[]`가 v1과 같다(7회차-5 검토 b11))
- TA14-10(7회차-5 R13-62): 세이브·백업을 모두 깨뜨려 새로 시작하면(`LoadStatus.Fresh`) `onboarded = false`라 온보딩이 다시 나오고 `hints_shown`이 비어 있다(첫 실행과 같음). 앱 이상 장부는 세이브에 없고, 재시작하면 `SaveLoad` 건이 다시 만들어지지 않는다(그 시점의 세이브는 정상이므로) — 장부 비저장의 확인.
- TA14-9(7회차-3 SPEC F14): `bar_scope`·`label_source`·`tooltip`·`tucked`·`on_leave`를 바꿔 저장 → 재시작 → 같은 값. 하위 트리를 펼친 채 재시작하면 접힌 상태로 시작한다.
- 소유: `SaveMigrations`·`save.schema.json`(I1). 5a R18이 필드 목록의 단일 원천이므로 2단계에서 R18을 v2로 다시 쓴다.

TA(2회차 N1)
- TA14-1: `SaveStore.Load` 단위 테스트 5경우(4회차: 스택 전환 — 이름만) — (정상 save) → bak 갱신 / (깨진 save, 정상 bak) → save 복구·손상본 1개·bak 바이트
  무변경 / (둘 다 깨짐) → `fresh`·손상본 2개 / (save_version 99) → `too_new`·두 파일 바이트 무변경 / (save_version 0 가정의
  구버전 픽스처) → 마이그레이션 후 `save.v0.bak.json` 존재.
- TA14-2: 두 번째 인스턴스 실행 시 `save.json`의 mtime이 바뀌지 않고 프로세스가 3초 안에 종료한다.
- TA14-3: `IFileMover.Move`를 가짜로 5회 실패(`IOException`·`UnauthorizedAccessException` 섞어서)시키면 dirty가 유지되고 알림
  1회, 6번째 주기에서 성공하면 dirty 해제(4회차: 스택 전환). (3단계: "알림 1회" = 앱 이상 `SaveWrite` 1건이고 운영체제 알림 0건, 성공 시 그 건 해결 — TA13-33과 짝, 7회차-3 R13-47)
- TA14-4: 디바운스 동안 변경 100회가 있어도 쓰기는 1회.
- TA14-5(4회차 #2 신규): 첫 인스턴스 프로세스를 강제 종료(작업 관리자 종료 상당, `Process.Kill`)한 직후 앱을 다시 실행하면 새
  인스턴스가 뮤텍스를 얻어 정상 시작한다(버려진 뮤텍스를 "다른 인스턴스 실행 중"으로 오판하지 않음). 통합 테스트, M21과 함께 확인.
- TA14-6(7회차 SPEC F14)(5단계: 기대 버전 ~~2~~ → **3**(현행 `CurrentVersion = 3`이라 v1은 두 단계를 차례로 밟는다 — 원본 보존은 시작 버전 기준 `save.v1.bak.json` 하나)(7회차-5 검토 T10). 가구 좌표 기대(아래 둘째 줄)는 6.4 P35 확정에 따라 ②의 v3 → v4 단계 뒤에 검사한다 — ② 이후 이 TA의 기대 버전은 4. ① 기준선에서는 `furniture[]`가 v1과 같음을 검사): v1 픽스처(가구 `desk_basic`·`bed_basic` 기본 + 구매 가구 2개, `settings.scale = 3`)를 읽으면 `save_version = 2`, `save.v1.bak.json` 존재,
  기본 가구는 시작 배치 좌표, 구매 가구는 `placed = null`, `settings.scale` 키 없음, 재화·명단·애정·`session_links`·커서는 바이트 수준 값이 같다.
- TA14-7(7회차 SPEC F14): `band_locked`·`band_pos`·`dorm_window`·`hints_shown`을 바꿔 저장 → 재시작 → 같은 값. `dorm_window.scale`이 배율 집합 밖이면 데이터 기본값으로 로드된다.

