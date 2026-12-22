### F19. 시간 흐름

두 시계는 R6이 정의하고 `AgentView.Core.Time.Clocks`(규칙)와 `SystemClock`(OS 시각 읽기의 유일한 파일)이 유일한 구현이다
(4회차: 스택 전환). `SystemClock`은 `IClockSource { long WallMs(); long MonoMs(); }`를 구현하고 테스트는 가짜 구현을 주입한다.
- 벽시계: `DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()`(UTC epoch ms). 단조 시계: `Environment.TickCount64`(ms) — 3회차의
  `time.monotonic()`(Windows에서 시스템 절전 시간을 포함하는 틱 카운터)에 대응시키려는 선택이며, `Stopwatch.GetTimestamp()`(고해상도
  성능 카운터)는 1초 틱에 해상도가 필요 없어 쓰지 않는다. 두 단조 원천이 절전 구간을 포함하는지는 지식 기반이며, 어느 쪽이든 공백
  규칙(둘 중 하나가 180초 초과면 시뮬레이션 0)이 벽시계 차로 절전을 잡으므로 설계는 바뀌지 않는다(확인은 M19). 게임 날짜 = `floor((now − first_run_ms) / 12h) + 1`, 단 표시값은
  `max(계산값, 세이브의 last_game_day)`로 뒤로 가지 않는다. 게임 날짜는 연대기 로그 줄의 `day`와 HUD(`BandModel.GameDay`)에 나오며 **자막에는 날짜를 넣지
  않는다**(PM 결정 ㉝, 6회차 #39). 공백 임계 비교는 초과(`>`)다(F18, 6회차 #39).
- 시뮬레이션 시계: 세이브 `sim_clock_ms`(누적). 틱마다 R6의 규칙으로 증가.
- **시계 역행·전진**(위임 답): 모든 경과 계산은 `elapsed = max(0, now − t)`. 저장된 시각이 미래면(`t > now`) 그 값을
  `now`로 clamp해 세이브에 다시 쓴다. 대상: `last_big_gift_ms`, `streaks.window_start_ms`, `cheer_cooldowns`,
  `dorm.upgrade.started_at_ms`(완료 예정 = started + duration, 남은 시간이 duration을 넘지 않음), `first_run_ms`(역행
  감지 시 clamp하지 않고 `last_game_day`로 날짜만 유지). 전진(시계를 미래로)은 정상 경과로 취급한다(업그레이드 완료,
  날짜 증가). 시뮬레이션은 공백 규칙(180초)에 걸려 증가하지 않는다. 시뮬레이션 증가량은 `max(0, min(Δmono, Δwall))`이라
  역행 틱에서도 음수가 되지 않는다(2회차 K6).

TA(2회차 N1)
- TA19-1: `first_run_ms`부터 12h−1ms는 1일차, 12h는 2일차. 시계를 1일 되돌려도 표시 날짜는 줄지 않는다.
- TA19-2: `Δwall = −10s`, `Δmono = 1s`인 틱의 `TickDelta.SimMs == 0`. `Δwall = 1s`, `Δmono = 1s`이면 1000(5회차 #3).
- TA19-3: 미래로 저장된 `last_big_gift_ms`는 로드 직후 now로 clamp되어 세이브에 다시 쓰인다.

