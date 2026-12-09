### F18. 앱 꺼짐 처리(따라잡기)

**따라잡기 구현**(위임 답, `AgentView.Core.Catchup.CatchupRunner` — 4회차: 스택 전환): 시작 시 훅 상태 OK 확인 후, 띠를 보이기 전에 다음을 수행한다. **훅 안내
화면 구간이 끝나 게이트가 다시 열릴 때도 같은 절차를 그대로 실행한다**(2회차 L1, SPEC F18 6회차 646행 — "꺼진 동안"을
"꺼졌거나 안내 화면이던 동안"으로 읽는다).
**호출 경로**(5회차 #1): 따라잡기는 `Engine`이 소유한다. `Engine.Startup(now)`과 `Engine.GateReopened(now)`가 생성자로 받은
`IEventSource`·`ITranscriptSource`·`ISaveFlusher`를 그대로 넘겨 `CatchupRunner.Run(state, events, transcripts, flusher, now)`을 부른다.
App은 Ingest 구현체(`EventReader`·`TranscriptScanner` — 각각 `IEventSource`·`ITranscriptSource` 구현)와 `SaveScheduler`(`ISaveFlusher`
구현)를 만들어 `Engine` 생성자에 넘기고, 같은 `EventReader`·`TranscriptScanner` 인스턴스를 `IngestWorker`에도 넘긴다(동시 사용 금지 규칙은 F17 일시정지·재개).
1. 이벤트 파일 2단계 재생: 세이브의 `ingest.event_cursor`(파일명, offset) 이전 이벤트는 "상태만" 모드, 이후 이벤트는
   "따라잡기" 모드로 `SessionTracker`에 넣는다. 온보딩 완료(기준선) 때 `event_cursor`가 이벤트 파일 끝으로 초기화되므로,
   기준선 이전 이벤트는 언제나 "상태만"이다 — 열린 세션 식별에만 쓰고 `session_end`·`absence_summary`·단골 갱신을 만들지
   않는다(2회차 K3).
2. 트랜스크립트 커서 이후의 델타를 **전체 트리 탐색(`ITranscriptSource.Poll(nowMs, fullWalk: true)`, 5회차 #3)으로** 읽는다(2회차 N23 — 꺼진 동안 생긴 슬러그 폴더·
   하위 에이전트 파일을 빠짐없이 찾기 위함). 각 `TokenDelta`의 재화 처리: 세이브 `null_sessions`에 있던 세션 → 버림. 그 외 →
   재화 지급(기준선 이후이므로, C3 PM 확정, SPEC 7회차 "널 캐릭터가 맡은 세션 제외"와 일치 — 3회차 #5). 경험치는 주지 않는다.
3. 따라잡기 모드에서 생긴 사건을 모아 **발생 시각 순으로** 처리: 숙소 업그레이드 완료(완료 시각), 꺼지기 전 시작된
   세션의 퇴근(`session_end` + 단골 갱신, 퇴근 보너스 없음 C2), 꺼진 동안 시작·종료된 세션은 개수와 재화 합만 모아
   `absence_summary` 1건(시각 = 마지막 그런 세션의 종료 시각, 1건 이상일 때만).
   확정 문언(6회차 #39, PM 결정 ㉛): 꺼짐·게이트 구간 모두 `absence_summary`는 **공백 중 시작·종료한 세션이 1건 이상일 때만** 기록하고(0건 요약 없음),
   `amount`는 **그 세션들의 토큰으로 생긴 재화만**이다. 공백 **전에** 시작한 세션이 공백 중 종료하면 `session_end` + 폴더 단골 갱신을 기록한다.
   **SessionEnd 없이 임계로 끝난 세션의 발생 시각**(2회차 K8): `SessionTracker`가 임계 퇴근을 판정할 때의 발생 시각은 "판정한
   now"가 아니라 **마지막 기준 시각 + T**다. 기준 시각은 R1의 해당 행이 쓰는 값(hum_base와 최근 n호기 ts의 최댓값, 또는 마지막
   이벤트·트랜스크립트 활동 ts). 이 가상 퇴근 사건도 위 시각순 병합에 들어간다. 이를 위해 따라잡기 중에는
   `SessionTracker.Tick`(5회차 #3)을 now에 한 번만 부르지 않고, 재생하는 **각 이벤트의 ts 직전마다**(그리고 마지막에 now로) 부른다 —
   그래야 "꺼진 동안 T가 지나 퇴근 → 같은 sid에 새 활동 → 재배정" 순서가 실제 시각대로 재현된다.
   **트랜스크립트 신호도 같은 스트림으로**(3회차 #4): 2단계에서 읽은 트랜스크립트 `activity`·`turn_end`·`ask_open/close` 등의
   신호를 훅 이벤트와 **하나의 시각순 스트림으로 병합**해 재생하고, 그 각 항목의 ts 직전마다 `Tick`을 돌린다(5회차 #3). 훅 이벤트가 없는
   세션(C7 — 훅 설치 전에 시작된 세션 등)도 이렇게 해야 마지막 활동 ts가 맞게 잡혀 정체 퇴근 시각(기준 + T)이 정확해진다. 토큰
   델타 자체는 이 스트림에서 상태를 바꾸지 않고, 그 메시지 ts 시점의 세션 담당(널 여부)을 R5로 판정하는 데만 쓴다.
   주석(6회차 #30): "항목별 `Tick`" 문언은 유지하지만 현 설계에서는 관측 효과가 없다 — `SessionTracker.ApplyEvent`·`ApplySignals`가 항목 ts 기준으로 그 세션의
   임계 만료를 먼저 적용하고 `Closed.Ts`는 항상 기준 + T라, 항목별 `Tick`을 빼도 결과가 같다(I3 2단계 빨강 증명에서 확인).
4. 아직 열린 세션: 세이브 `session_links`에 퇴근 전 링크가 있으면 `origin="resumed"`(F2 (마) — 저장된 캐릭터·assign_seq 유지,
   `start_recorded`가 true면 `session_start` 재기록 없음, `cut_at_ms = 지금`, 3회차 #1). 링크가 없으면 `origin="startup_inflight"`로
   현재 규칙에 따라 배정(`cut_at_ms = 지금`)하고, 진짜 캐릭터면 `session_start`를 지금 시각으로 기록.
5. 각 사건의 연대기 날짜 = 발생 시각의 게임 날짜(R6).
6. **이벤트 파일 정리**(2회차 K4): 1~5단계가 끝나고 `event_cursor`를 저장한 **뒤에만**, `event_cursor`가 가리키는 파일보다
   **완전히 앞선**(이름순으로 이전이며 커서가 이미 끝을 지난) 파일 중 보존 기간(7일)보다 오래된 것을 지운다. 삭제가
   `IOException`(공유 위반, 훅 프로세스가 열고 있음) 또는 `UnauthorizedAccessException`으로 실패하면(4회차: 스택 전환) 무시하고 다음 정리 기회(하루 1회 또는 다음 시작)로 미룬다.
   `event_cursor`가 가리키는 파일과 그 뒤의 파일은 지우지 않는다. 정리 직전의 커서 저장은 디바운스가 아닌 `ISaveFlusher.FlushNow()`(5회차 #3)로 즉시
   디스크에 쓴다(3회차 #14 — 커서가 저장되기 전에 파일이 지워진 채 크래시하면 재생 구간이 사라지므로). 시작 시 커서가 가리키는
   파일이 없으면(수동 삭제 등) 그 날짜 이후의 첫 파일을 offset 0부터 읽는다(3회차 #14).
   "보존 기간보다 오래된" 판정 정밀화(6회차 #15): **파일 이름의 날짜(UTC)의 하루 전체가 보존 기간을 넘겼을 때만** 지운다.
   **열린 질문**(6회차 #15): 자정 직후, 커서가 이미 다음 날 파일로 넘어간 뒤 전날 파일 끝에 늦게 붙은 쓰기(늦게 끝난 훅 프로세스)는 읽히지 않을 수 있다.
   완화안 후보 = `Poll`이 커서 파일의 직전 파일 끝도 1회 재확인. 미결.

**CatchupRunner 절차 확정 문언**(6회차 #29, I3 2단계 구현·PM 결정 ①~⑤): 위 1~6단계는 코드에서 다음 순서로 실행된다 — ① `ReplayAll`(상태만 재생; 게이트 재개처럼
`SessionTracker.HasSessions`가 true면 이미 라이브 상태가 있으므로 생략) → ② `Assigner.RestoreLinks`(+ 복원된 배정마다 `GameState.OnAssigned`) → ③ 따라잡기 구간
`Poll`(이벤트·트랜스크립트) → ④ `FlushNow` → ⑤ `Prune`.
- 사건 기록은 ts 순으로 정렬하고, 동시각이면 훅 이벤트 쪽을 먼저 둔다. 4단계의 `session_start`는 now 시각으로 기록한다(6회차 #29).
- 재화는 세션별로 `Economy.CreditTokens`를 나눠 불러 지급한다(합계는 한 번에 부른 것과 같음) — 그래야 `absence_summary`의 금액을 세션별로 산출할 수 있다(6회차 #29).
- 공백 중 열린 세션은 공백 중에는 배정하지 않고, 따라잡기 끝까지 열려 있으면 4단계의 `StartupInflight`로 배정한다. 공백 전 **널** 세션은 `Assigner`에 복원하지 않는다(6회차 #29).
- 폴더 단골 갱신은 **복원된 링크**(꺼지기 전 배정)의 세션만이고, 공백 중 시작한 세션은 제외한다(6회차 #31).
- `CatchupReport` 필드: `EventsReplayed` = 두 구간(상태만 + 따라잡기)의 훅 이벤트 수, `SignalsReplayed` = 따라잡기 `Poll`이 돌려준 트랜스크립트 신호 수(코드 `scan.Signals.Count`),
  `SessionsClosed` = 따라잡기 구간의 메인 `Closed` 전부. 형식 전체는 `CatchupReport(int EventsReplayed, int SignalsReplayed, long CurrencyCredited, int SessionsClosed, int AbsenceSessionCount)`(코드 대조, 6회차 #29).
- **열린 질문·알려진 한계**(6회차 #31, PM 결정 ②): 훅 이벤트 없이 트랜스크립트만 있던 공백 전 세션(C7)은 커서 시점에 "열림"으로 재구성되지 않는다 — 계약
  인터페이스(`ITranscriptSource`)가 커서 이전 트랜스크립트 활동 시각을 주지 않기 때문이다. 그 결과 그 세션의 링크는 복원되지 않고 공백 중 활동은 `absence`로
  처리된다. 수용.
- 재시작 시 링크 삭제 예약 재구성(6회차 #32·#35, PM 결정 ⑦): 링크 삭제 예약(`OnReleased`가 거는 `LinkKeepMs` 뒤 삭제)은 런타임 전용이라 재시작하면 사라진다.
  그래서 `Engine.Startup`(그리고 같은 공용 경로인 `GateReopened`) 직후 `GameState.ScheduleOrphanLinkExpiry(now)`가 열린 배정이 없는 링크를 `now + LinkKeepMs`로
  예약한다(기존 예약은 덮어쓰지 않음, `LinkKeepMs` = 퇴근 오버레이 시간 + T). 영구 잔존을 막고 조금 늦게 지워지는 쪽을 택한다.
- **실행 중 시간 공백**(위임 답): 게임 틱마다 `Δmono = SystemClock.MonoMs() 차`, `Δwall = SystemClock.WallMs() 차`(R6, 4회차: 스택 전환). 둘 중 하나라도
  `gap_threshold_sec = 180`[기본값]을 넘으면 그 틱의 시뮬레이션 증가 = 0(벽시계 규칙은 그대로 진행). 비교는 **초과**(`>`)다 — 임계와 같은 간격은 공백이
  아니다(PM 결정 ㉝, 6회차 #39). 공백이 끝나면
  1~3단계를 "따라잡기" 모드로 한 번 더 실행하지 않고 평소 폴링이 이어받는다(파일은 계속 쌓여 있으므로).
- **자동 시작**: HKCU `Software\Microsoft\Windows\CurrentVersion\Run` 값 `agentview` = `"<agentview.exe 경로>"`
  (쓰기는 `Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)` — Run 키가 없을 때도 등록 가능, 읽기는 `OpenSubKey(RunKeyPath, writable: false)`, 코드 기준 정정, 6회차 #45 — `App.AutoStart`, `net8.0-windows` 프로젝트에 둬
  Windows 전용 API 분석기 경고(CA1416)가 `TreatWarningsAsErrors`에 걸리지 않게 함, 4회차: 스택 전환). 경로는
  `Environment.ProcessPath`로 얻는다. 설정 체크박스와 레지스트리 실제 값을 시작 시 대조해 표시.
  환경 변수 `AGENTVIEW_DISABLE_AUTOSTART=1`이면 레지스트리 읽기·쓰기를 모두 하지 않는 개발 스위치(가짜 홈 실행용)이고, `AutoStart.cs`의 소유자는 I5다(5c, 6회차 #36).
  실제 로그인 세션에서의 동작 확인은 M23(6회차 #43).

TA(2회차 N1)
- TA18-1(2회차 K8): Stop ts=t0 뒤 앱이 꺼지고 t0+5h에 켜지면 `session_end`의 ts는 `t0+T`(=t0+3h)이고, 같은 구간의 숙소 완료
  사건(t0+2h)보다 뒤, 완료 사건과 시각순으로 기록된다.
- TA18-2(2회차 K8): 꺼진 동안 "T 경과 퇴근 → 같은 sid 새 활동"이 있으면 그 sid는 따라잡기 뒤 새 assign_seq로 열려 있다.
- TA18-3(2회차 K4): `event_cursor`가 가리키는 파일과 그 뒤 파일은 날짜가 오래돼도 지워지지 않는다. 삭제 실패는 예외 없이 넘어간다.
- TA18-4(2회차 L1): 게이트 닫힘 → 이벤트·토큰 발생 → 게이트 열림 시나리오에서 재화 반영·경험치 0·`absence_summary` 규칙이
  앱 재시작 시나리오와 같은 결과를 낸다.
- TA18-5: 공백 임계(180초)를 넘는 틱에서 `TickDelta.SimMs == 0`(5회차 #3), 게임 날짜·업그레이드는 벽시계대로 진행.
- TA18-6(3회차 #4): 훅 이벤트가 전혀 없고 트랜스크립트 활동만 있던 세션(마지막 활동 ts = a)이 꺼진 동안 끝나면, 따라잡기의
  정체 퇴근 사건 시각은 `a + T`이다(now가 아님).

