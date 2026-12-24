# 측정값

실제로 재 본 것만 적는다. 재지 않은 것은 맨 아래에 모았다. 코드 주석의 "M숫자"는 이 문서의 번호다.

## 잰 것

### M1. 여러 훅이 같은 파일에 동시에 쓸 때 (2026-11-09, 개발 PC 1회)

- 방식: 8개 프로세스가 각각 200줄(줄 길이 1,000바이트)을 같은 파일에 추가.
- `CreateFileW(FILE_APPEND_DATA)` + `WriteFile` 1회: 깨진 줄·빠진 줄·중복 0.
- `FileStream`의 `FileMode.Append`: 697줄이 빠졌다.
- 실제 훅 exe 40개를 동시에 실행: 40줄 모두 정상.
- 그래서 훅은 `FileStream`을 쓰지 않고 `Hook/AppendWriter`로 쓴다. 회귀 테스트는 `Ingest.Tests/AppendConcurrencyTests`.
- 안 한 것: 배포용 exe 50개 × 10회, 백신을 켠 상태의 반복.

### M14. 훅 exe의 크기와 실행 시간

- 2026-12-10, 개발 PC, 시험 프로필: NativeAOT `agentview-hook.exe` 2.5MB. `PostToolUse` 30회에서 첫 실행 96ms, 중앙값 30ms.
- 그보다 앞선 측정(같은 PC)에서는 10회 중앙값이 약 405ms였다. 같은 소스를 다른 파일 이름으로 빌드하면 약 70ms였고, 그 파일을 `agentview-hook.exe`로 이름만 바꾸면 약 390ms였다. 파일 이름에 반응하는 환경 요인(백신 등)을 의심했고 원인은 확인하지 않았다.
- NativeAOT 빌드는 이 PC에서 추가 설치 없이 된다. Git Bash에서 돌리면 `ProgramFiles(x86)` 환경 변수가 없어 `vswhere.exe`를 못 찾고 실패한다. `publish.ps1`이 이를 보정한다.

### M15. 파일 바꿔치기 (2026-11-09, 개발 PC `%TEMP%` 볼륨 1회)

- `File.Move(tmp, dst, overwrite: true)`로 1MB 파일을 1만 번 바꾸는 동안 15만 5천 번 읽었다. 파싱 실패, 크기 불일치, 파일 없음 0.
- 대상이 잠겨 있으면 `UnauthorizedAccessException`(0x80070005)이 난다. 바꾼 직후 읽으려 열면 공유 위반 `IOException`(0x80070020)이 날 수 있다.
- 회귀 테스트는 `Integration.Tests/AtomicReplaceTests`(환경 변수 `AGENTVIEW_M15_ITER`, `AGENTVIEW_M15_BYTES`).

### M17. 창 없는(WinExe) 훅 exe가 표준 입력을 읽는가 (2026-11-09, 개발 조건)

- Debug exe가 리다이렉트된 표준 입력과 Git Bash 파이프를 끝까지 읽어 이벤트 한 줄을 쓰고 0으로 끝났다.
- Claude Code가 실제로 실행하는 경로에서는 따로 재지 않았다.

### M18. JsonSchema.Net 8.0.5

- draft 2020-12 키워드가 기대대로 동작한다(`Base.Tests/SchemaValidatorTests`).
- `prefixItems` 뒤 `items`의 오류 메시지에 나오는 인덱스는 prefix 뒤부터 센 값이다. 검증 결과는 맞다.

### M19. System.Text.Json과 .NET 8의 동작 (`Integration.Tests/BclBehaviorTests`)

- 중복 키: `JsonDocument`는 마지막 값을 쓰고 `JsonNode.Parse`는 `ArgumentException`을 낸다.
- .NET 8에는 들여쓰기 폭 옵션이 없다. 그래서 `settings.json`은 `Save/JsonTextFormatter`로 쓴다.
- `JsonNode`는 숫자의 원래 글자를 보존한다.
- 파일에 추가하면 수정 시각이 바로 바뀐다.

### 바탕화면 모드 (2026-12-11, 12코어 PC, 배포본, 60초)

- 리그 캐릭터 10명: CPU는 코어 하나의 39.5%(전체의 3.3%), 메모리 233MB(F23). 0.3.0 리그와 데이터 행동을 넣기 전의 값이다.

## 재지 않은 것

| 번호 | 내용 |
|---|---|
| M2 | Windows에서 Claude Code가 훅 명령을 어떤 셸로 실행하는지, 콘솔 창 깜빡임, 한글 경로 |
| M3 | 헤드리스(`claude -p`)에서 Stop·Notification·SessionEnd가 오는지 |
| M5 | 훅 설치 전에 열린 세션에 훅이 적용되는지 |
| M6 | 병렬 도구 호출의 이벤트 순서, Stop과 PostToolUse의 시각 역전 폭(유예 3초의 근거) |
| M7 | 투명 창의 빈 픽셀 클릭이 아래 창으로 통과하는지(배율 100%, 150%) |
| M8 | 띠만 있을 때 유휴 CPU 1% 이하 |
| M9, M10, M11 | 같은 메시지 ID의 사용량이 줄마다 다른지, 트랜스크립트가 추가 전용인지, 토큰 분포 |
| M12 | `disableAllHooks`와 관리형 정책 키의 정확한 이름 |
| M13 | 새 파일이 생기면 폴더 수정 시각이 바로 바뀌는지 |
| M16 | 그림 보간 품질과 모니터별 배율 |
| M20 | WPF와 WinForms 트레이 아이콘의 공존 |
| M21 | 비정상 종료 뒤 단일 인스턴스, 포커스를 가져가지 않는지. `App/SingleInstance.cs`의 주석은 "M21에서 쟀다"고 하지만 기록이 없다 |
| M22 | 단일 파일 배포본의 시작 시간과 임시 폴더 압축 해제 여부 |
| M23 | 자동 시작 레지스트리 값이 실제 로그인에서 동작하는지 |
| M25 | `host_pid`가 Windows Terminal, VS Code, conhost에서 어느 프로세스에 닿는지, 터미널 앞으로 가져오기 성공률 |
| M27 | 조상 사슬 규칙이 실제로 claude 프로세스를 고르는지, 관리자 권한 터미널을 열 수 있는지 |
| M29, M31 | 세로 작업 표시줄·여러 모니터에서의 띠, 빼꼼 알림의 포커스와 전체 화면 판정 |

테스트 중에 훅 exe를 실행하는 `Process.Start`가 약 180초 멈춘 뒤 접근 거부로 실패한 일이 있었다(단독 실행에서도 세 번에 한 번). 원인은 확인하지 않았다.
