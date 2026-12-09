### F5. 충원

`economy.json`:

```json
"recruit": {
  "pick_until_roster_size": 5,
  "cost_bands": [ { "min_n": 2, "max_n": 2, "cost": 0 },
                  { "min_n": 3, "max_n": 5, "cost": 1500 },
                  { "min_n": 6, "max_n": 10, "cost": 4000 } ]
}
```
[기본값] n = 충원 후 명단 인원(고아 제외, 널 제외). 구간은 연속·겹침 없음을 로더가 검증. 마지막 구간보다 큰 n은
마지막 구간 비용. 가챠는 주입된 `System.Random`의 `Next(후보 수)`로 고른다 — 운영은 `Random.Shared`, 테스트는 `new Random(seed)`
(TA5-2의 시드 고정을 위해 암호용 난수 대신 주입형을 쓴다, 4회차: 스택 전환); 후보 = 풀 − 명단(고아 제외 기준 풀). 충원 성공 시
`Assigner.FillVacancies` 호출(5회차 #3), 연대기 `recruit`.

TA
- TA5-1: 버튼 활성 조건 = 후보 ≥ 1 AND 명단 < 숙소 상한 AND 재화 ≥ 비용. 비활성일 때 사유 문자열 키를 표시. **비활성 사유는 `Engine.Preview(Command)`의
  `ReasonKey`**다(상태·난수 무변경, 6회차 #38). 충원 후보 목록은 `BandModel.RecruitCandidates`(= `Roster.Candidates()`, 6회차 #36).
- TA5-2: 명단 5명 이하 구간의 충원은 `Economy.Recruit(string? pick)`(Engine 경로는 `Recruit(pick, now)` 오버로드, 6회차 #24)의 `pick`이 필수(`pick`이 `null`이면 `TxResult(Ok: false, ...)`), 6명째부터는 `pick`을 무시하고 가챠
  결과가 명단에 없던 캐릭터다(난수 시드 고정 1000회 테스트에서 중복 0)(5회차 #3).
- TA5-3: 충원 성공 직후 같은 틱에서 가장 오래된 널 세션이 새 캐릭터로 교체되고 `cut_at_ms = 교체 시각`이다.

