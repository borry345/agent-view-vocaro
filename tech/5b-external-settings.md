## 5b. 외부 서비스 설정 점검표 (External Service Checklist)

외부 클라우드 서비스는 없다. 대신 앱이 의존하는 로컬 외부 시스템(Claude Code 설정)을 점검한다.

| 설정 | 없으면 깨지는 것 | 보이는 증상 | 확인 상태 |
|---|---|---|---|
| `~/.claude/settings.json`의 `hooks`에 앱 8그룹 | 상태 판정 전부 | 앱이 설치 안내 화면만 표시(`NOT_INSTALLED`/`PARTIAL`) | 구조는 S6 기준, 실행 미확인 |
| `agentview-hook.exe` 경로 유효(앱 이동·재설치 후) | 훅이 실패해도 세션은 계속(비차단) → 이벤트 없음 | `EXE_MISSING`; `install_state` 경로 ≠ 현재 경로면 동의 후 재설치 안내(2회차 N19) | 설계 |
| 앱 삭제 후 settings.json에 훅 잔존 | Claude Code가 없는 exe를 매번 호출 | 훅 오류 표시 가능(세션 비차단) | 안내 문구·`--uninstall-hooks`(N19), 증상은 M2 |
| settings.json 백업 `settings.json.agentview.bak` | 병합 실수 복구 불가 | — | 시크릿 포함 가능 고지(N20) |
| `disableAllHooks: true`가 아님 | 모든 훅 미발화 | `DISABLED` | M12 |
| 관리자 정책(관리형 설정의 훅 제한) | 사용자 훅 미발화 | 자가 시험은 성공하는데 이벤트가 안 옴 | M12 |
| 훅 적용 시점(세션 시작 시 스냅샷 여부) | 설치 전 열린 세션은 이벤트 없음 | 해당 세션은 트랜스크립트 기반 working/"?"만 | M5 |
| 훅 실행 셸(Windows에서 cmd/bash) | 명령 인용이 깨지면 미실행 | 이벤트 없음, Claude Code 훅 오류 표시 | M2 |
| 이벤트 디렉터리 쓰기 권한 | 기록 실패 | `EVENTS_DIR_UNWRITABLE` | 설계 |
| [M24 조건부] 결정 그룹(동기 `PermissionRequest`·[L2b] `PreToolUse(AskUserQuestion)`)과 그 `timeout` | L2·L2b 응답 | 결정 JSON 형식이 틀리면 결정이 무시되고 터미널 프롬프트가 뜬다(추정 — M24). `timeout` ≤ N이면 응답 창 버튼이 살아 있는데 훅이 먼저 끊긴다. 앱이 꺼져 있으면 프롬프트가 연결 시도 상한만큼 늦게 뜬다 | ~~**미검증 — M24**(7회차 #10·#12)~~ **형식 확인됨(2026-11-12, S15)** — timeout 만료 = 출력 버림 = 결정 없음 → 대화상자, `command` 훅 기본 timeout 600초(우리는 `sync_timeout_sec` 명시). 남은 것 = 지연 실측(M24)(7회차-3 훅 확인) |
| `SessionStart`·`StopFailure` 관찰 그룹(3단계 추가) | 세션명 라벨·`error` 플래그(StopFailure) | 8그룹 설치본은 `Partial` → 재설치 안내 1회. 그룹이 없으면 라벨은 sid 앞 8자, API 오류 턴은 정체 퇴근까지 working | 설계(F16), 발화는 실측 M27(7회차-3 훅 확인) |
| 비동기 `SessionEnd` 훅이 Claude Code 종료 때 끝까지 실행되는지 | `exit_cause` 구분 | 실행이 끊기면 정상 종료가 `unplugged`로 보일 수 있음(R42가 humming·bored 종료에는 붙이지 않아 범위가 줄어듦 — 4단계: humming·bored 소멸은 `Normal` 퇴근이라 working 중 종료만 남음(7회차-4 R13-51)) | **미확인 — M27 ③**(공식 문서는 async 훅 timeout 비강제만 적음)(7회차-3 훅 확인) |
| 터미널 창 전면화 허용(Windows 포그라운드 잠금) | L1 점프 | `SetForegroundWindow`가 false — 작업 표시줄 단추만 깜빡임 | 설계(`AttachThreadInput` 우회 1회), **실측 M25**(7회차 #11) |

설치 순서: (사용자만 가능) 온보딩에서 동의 버튼 → 앱이 병합·자가 시험 → (사용자만 가능) 이미 열린 Claude Code 세션
재시작 권장. 제거: 설정 → "훅 제거" → 앱이 표지 항목만 삭제.

**개발 환경 점검표**(4회차: 스택 전환 — 클라우드 서비스는 아니지만 구현 착수 전 사용자만 할 수 있는 설치·승인 항목):

| 설정 | 없으면 깨지는 것 | 보이는 증상 | 확인 상태 |
|---|---|---|---|
| **.NET 8 SDK**(8.0.x, x64) | 빌드·테스트·publish 전부 | `dotnet --list-sdks` 빈 결과, `dotnet build`가 "No .NET SDKs were found" 류 오류 | **설치됨**(PM 확인 2026-11-09: `dotnet --list-sdks` 8.0.427; 런타임 WindowsDesktop 8.0.23/9.0.7/10.0.1)(5회차 SDK). NativeAOT 도구 체인 여부는 아래 행 — 여전히 미확인(M14) |
| **NativeAOT 도구 체인**(훅 exe 1안) | 훅 exe NativeAOT publish | publish 단계에서 링커(`link.exe`)·Windows SDK를 찾지 못한다는 오류 | Windows에서 NativeAOT는 Visual Studio(또는 Build Tools)의 "C++를 사용한 데스크톱 개발" 워크로드가 필요한 것으로 알고 있다 — **실측 M14**. 없으면 2안(자체 포함 단일 파일 + 트리밍)으로 진행하며 앱 기능은 같다. 설치는 사용자만 가능(수 GB) |
| **NuGet 패키지 추가 = 승인 게이트** | 해당 패키지를 쓰는 프로젝트의 복원·빌드 | `dotnet restore` 실패 | 아래 표 전체를 사용자 승인 후 추가. `.claude/settings.json`의 승인 게이트(`npm install` 등)에 `dotnet add package`·`dotnet restore`가 들어 있는지는 PM 확인 필요(5c 끝 "PM 조치 필요") |
| NuGet 피드 접근(nuget.org) | 패키지·암묵 팩 복원 | restore 시 네트워크 오류 | 개발 PC 전용(앱 런타임은 네트워크 0, F15). 실측: 첫 restore |

**NuGet 패키지 목록**(승인 게이트용 — 이 목록 밖의 패키지는 추가하지 않는다):

| 패키지 | 용도 | 프로젝트 | 대안(채택 안 한 이유) |
|---|---|---|---|
| `JsonSchema.Net` **8.0.5 고정**(2025-12-28, 라이선스 표기 MIT, net8.0 포함, 의존성 `JsonPointer.Net` — 9.x는 json-everything "Open Source Maintenance Fee" EULA라 올리지 않음, PM 확인 2026-11-09 nuget.org)(5회차 M18) | 데이터 17개·세이브의 JSON Schema draft 2020-12 검증(F20·F14) | `AgentView.Data`(Save는 Data 경유) | NJsonSchema(Newtonsoft 기반·2020-12 지원 확신 없음). 9.x(비수익 개인 프로젝트라 유지비 면제 대상이지만 EULA 수락이 따라 PM 보류). Corvus.JsonSchema(Apache-2.0, 소스 생성 — 설계 변경이 커서 보류). 키워드 동작·오류 경로·트리밍 경고는 M18(5회차 M18) |
| `xunit` | 단위 테스트 프레임워크 | `tests/*` 전부 | MSTest·NUnit(PM 확정 xUnit) |
| `xunit.runner.visualstudio` | `dotnet test`에서 xUnit 테스트 실행 | `tests/*` 전부 | 없음(xUnit 실행에 필요) |
| `Microsoft.NET.Test.Sdk` | `dotnet test` 테스트 호스트 | `tests/*` 전부 | 없음(필요) |
| `ChibiRig.Wpf` **0.2.0**(+ `ChibiRig.Runtime` 0.2.0, `SkiaSharp` 3.119.4가 함께 들어온다. MIT)(2026-12-11 사용자 결정) | 바탕화면 모드의 리그 캐릭터 재생(F23). nuget.org가 아니라 저장소 `packages/`의 파일(`nuget.config`) | `AgentView.App` | 소스 복사(두 벌), 스프라이트 시트로 굽기(캐릭터마다 단계·용량) |
| (암묵) `Microsoft.DotNet.ILCompiler` + `runtime.win-x64.Microsoft.DotNet.ILCompiler` | `PublishAot=true` 시 SDK가 자동으로 받는 AOT 컴파일러 팩 | `AgentView.Hook`(publish 때만) | 2안(AOT 없이 단일 파일). SDK가 restore 때 자동으로 받는 것으로 알고 있음 — M14에서 실제로 받아지는지 확인. `PackageReference`에는 적지 않는다(Hook "패키지 0" 규칙은 소스 의존 기준) |
| (암묵) win-x64 런타임 팩(`Microsoft.NETCore.App.Runtime.win-x64`, `Microsoft.WindowsDesktop.App.Runtime.win-x64`) | 자체 포함 publish(앱, 훅 2안) | `AgentView.App`, `AgentView.Hook`(2안) | 프레임워크 의존 배포(사용자에게 .NET 8 Desktop Runtime 설치 요구). M22 |

모의(mock) 라이브러리는 넣지 않는다 — 인터페이스(`IFileProbe`, `IFileMover`, `IClockSource`, `IEventSource` 등)와 손으로 만든 가짜
객체로 충분하다. 트레이는 WinForms `NotifyIcon`(공유 프레임워크)이라 패키지가 없다(F13).

---

