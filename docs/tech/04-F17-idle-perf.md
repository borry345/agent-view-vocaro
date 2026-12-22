### F17. 유휴 성능

- **폴링 주기**(위임 답): 이벤트 파일 2초, 활성 트랜스크립트 stat 3초, **`projects\*`·`subagents` 디렉터리 mtime stat
  3초**(2회차 K2), 전체 트리 탐색 30초(보조), 훅 상태 30초, 게임 틱 1초[모두 기본값]. SPEC F17 "2~5초 범위"는 감지 폴링 3종
  (이벤트·트랜스크립트·디렉터리)에 적용하며, 데이터 로더가 이 3개 값이 2~5초 안인지 검증하고 벗어나면 그 파일을 검증 실패로
  처리한다(O, R13). "활성" = 최근 `T + 1시간` 안에 바뀐 파일 또는 열린 세션의 파일. `subagents` 디렉터리 stat은 활성(열린)
  세션의 것만 한다(3회차 #13).
- 이벤트 파일 정리 직전의 커서 저장은 디바운스가 아니라 `SaveScheduler.FlushNow()`(5회차 #3)로 즉시 쓴다(3회차 #14, F18 6단계).
- **변경 기반**(4회차: 스택 전환): `IFileProbe.Stat(path)`가 돌려주는 `(Length, MtimeNs)`(= `FileInfo` 새로 만들기 또는
  `Refresh()` 후 `Length`·`LastWriteTimeUtc` — 캐시된 값을 쓰지 않음)가 같으면 파일을 열지 않는다. 파일시스템 이벤트
  (`FileSystemWatcher`/`ReadDirectoryChangesW`)는 쓰지 않는다 — 하위 폴더 수만큼 감시 비용이 늘고 버퍼 넘침 시 이벤트를 잃으며,
  SPEC이 폴링으로 정했다.
- 구현 확정(6회차 #16): 디렉터리 mtime stat은 별도 타이머가 아니라 **트랜스크립트 폴링에 합쳐** 돌고, 그 주기는 트랜스크립트 stat 주기와 디렉터리 stat 주기 중
  **짧은 쪽**이다.
- 유휴 세이브 쓰기(6회차 #40, 관찰): 유휴 중에도 `Engine.Tick`은 시뮬레이션 스텝마다 상태를 dirty로 표시하므로 세이브 쓰기는 `SaveScheduler` 규칙(디바운스
  10초·최대 60초[기본값])대로 주기적으로 일어난다. 결함이 아니며, 쓰기 빈도는 M8 실측 때 함께 기록한다.
- 수집(`Ingest`)은 `IngestWorker`의 전용 백그라운드 `Thread`(`IsBackground = true`) 1개에서 실행하고, 결과 묶음(`IngestBatch` =
  `ScanBatch` + `HookEvent` 목록 + 그 묶음 소비 직후의 `EventCursor`·`TranscriptState` 스냅샷 — F3 "적용된 커서" 원칙, 5회차 #6)을 `Channel.CreateUnbounded<IngestBatch>(new UnboundedChannelOptions { SingleReader = true,
  SingleWriter = true })`로 UI 스레드에 넘긴다. UI 쪽 단일 소비자는 `App` 시작 시 UI 스레드에서 시작한 `async` 루프
  (`await foreach (var b in reader.ReadAllAsync())` — `await` 뒤 계속 실행이 WPF `DispatcherSynchronizationContext`로 UI 스레드에
  돌아옴)이며 각 묶음에 대해 `Engine.Ingest`를 부른다. 작업자 스레드의 대기는 `CancellationToken`을 받는 `WaitHandle.WaitOne
  (주기)`로 해 종료 시 즉시 깨운다(4회차: 스택 전환). 게임 상태 변경은 UI 스레드에서만.
  **일시정지·재개 규칙**(5회차 #6): `IngestWorker.SetPaused(true)`는 **동기** 동작이다 — 진행 중인 폴링 1회가 끝나 작업자가 대기 상태에
  들어갈 때까지 호출한 스레드를 막고(`ManualResetEventSlim` 등으로 "멈춤 확인" 신호를 기다림), 돌아온 뒤에는 작업자가 `EventReader`·
  `TranscriptScanner`를 만지지 않는다. 게이트 닫힘: App이 `SetPaused(true)` → `Engine.GateClosed(now)`. 게이트 재개: 작업자가 멈춘 상태
  그대로 App이 UI 스레드에서 `Engine.GateReopened(now)`(같은 `EventReader`·`TranscriptScanner` 인스턴스를 `IEventSource`·`ITranscriptSource`로
  사용하는 따라잡기)를 부르고, 끝난 뒤 `SetPaused(false)`. 시작 따라잡기(`Engine.Startup`)는 `IngestWorker.Start` 전이므로 같은 규칙이
  자연히 성립한다. 일시정지 중에도 채널에 남은 묶음은 UI 소비 루프가 비우되, `Engine`은 게이트가 닫힌 동안 받은 묶음을 버리지 않고 적용한다
  (멈추기 직전 폴링분이며 그 스냅샷이 따라잡기 시작 커서가 된다). F1의 "집계 멈춤"은 새 폴링(파일 읽기)의 중단을 뜻하며, 멈추기 전에
  이미 읽어 채널에 들어간 묶음을 적용하는 것은 집계 재개가 아니다. 게이트가 닫힌 동안 파일에 새로 쌓인 토큰은 재개 시 F18 따라잡기가
  마지막 적용 스냅샷 커서부터 읽어 지급한다(F3 "안내 화면 구간"과 동일, 5회차 #16). (이 규칙의 범위는 트랜스크립트·이벤트
  파일 읽기다. 세이브·연대기·settings.json 쓰기와 자가 시험은 UI 스레드에서 동기로 한다 — O.)
- **유휴 CPU 측정 조건**(위임 답): 릴리스 빌드, Windows 11, 세션 0개, 명단 3명(배정 없는 몸 3개가 휴식 애니메이션),
  오버레이 켬, 시작 후 2분 안정화 뒤 10분 측정. 명령 `typeperf "\Process(agentview)\% Processor Time" -si 1 -sc 600`의
  평균 ÷ 논리 코어 수 ≤ 1%. 같은 조건에서 "세션 2개 활성"도 기록(목표 아님, 참고치). 측정 절차는 M8.
- **7회차 측정 조건 개정**(7회차 SPEC F17, 7회차 ART §9-14): 1% 상한은 **숙소 창이 닫혀 있고 요약 띠만 있을 때**다(SPEC F17). 띠 조건은 "명단 3명" 대신 "칸 3개(배정 없는 몸이
  칸으로 보이지 않으면 세션 3개 — 6.4 P1에 따름)"로 읽고, 띠 리그 재생 정책 두 가지(`static`·`low_fps`)를 각각 잰다. **(3단계: 띠에 리그 재생이 없으므로 정책 두 조건은 폐기, 조건 = "세션 카드 3장(세션 3개, 툴팁 꺼짐) + `bar_scope = sessions_only`" 1개.
  6.4 P1은 R13-43·49로 대상 없음 — 7회차-3 R13-37)** 숙소 창이 열려 있을 때와 [1.5차] 바탕화면 모드의 상한은
  1%와 별도의 수치이며 숙소 창 20마리 리그 재생 조건과 함께 2단계에서 확정한다(M8 개정 — 6.2). → 2단계 답: 측정 조건은 M8 ②(숙소 창)·M26([1.5차] 바탕화면)이고, 상한 **값**은 문서에
  근거가 없어 M8 ②·M26 측정값을 보고 PM이 데이터 키 `perf.dorm_idle_cpu_pct`·`perf.desktop_idle_cpu_pct`에 정한다(6.4 P16)(7회차 SPEC F17).

TA(2회차 N1)
- TA17-1: `(size, mtime_ns)`가 같은 파일에 대해 폴링 100회 동안 `open` 호출 0회(가짜 `IFileProbe`의 `OpenRead` 호출 계수,
  4회차: 스택 전환).
- TA17-2: `timing.json`의 감지 폴링 값이 1초 또는 6초면 로더가 그 파일을 검증 실패로 보고 내장 기본값을 쓴다.
- TA17-3: 화면 변화가 없을 때 애니메이션 타이머가 정지 상태다(`DispatcherTimer.IsEnabled == false`, 4회차: 스택 전환).
- TA17-4(5회차 #6 신규): 작업자가 묶음 N과 N+1을 채널에 넣었고 UI가 N만 적용한 시점에 `SaveScheduler.FlushNow()`를 부르면, 저장된
  `ingest.transcript_cursors`·`seen_ids`·`event_cursor`는 묶음 N의 스냅샷과 같다. 그 직후 프로세스를 죽이고 재시작하면 N+1 구간의 토큰은
  정확히 1회 지급된다(유실·중복 0, TA3-9와 짝). `SetPaused(true)`가 반환된 뒤 가짜 `IFileProbe`의 호출 수가 더 늘지 않는다.

