## 3. 기능 목록 (Feature List)

SPEC과 같은 ID·이름을 쓴다. 주 클래스 열은 4회차에 C# 클래스(프로젝트 접두 `AgentView.` 생략)로 바꿨다
(4회차: 스택 전환). 7회차: SPEC 9회차의 F21~F24를 더하고 F13 이름을 "요약 띠"로 바꾼다(7회차 SPEC F13). F21·F23·F24의 주 클래스는 2단계에서 확정한다.

| ID | 기능 | 주 클래스(5c) |
|---|---|---|
| F1 | 세션·에이전트 감지와 상태 판별 | `Ingest.EventReader`, `Ingest.TranscriptScanner`, `Core.Sessions.SessionTracker`, `Hook.Program`, ~~`Hook.AgentPidProbe`~~ `Hook.AncestorProbe`(조상 사슬 수집)·`Ingest.AgentPidSelector`(지속 조상 규칙)·`Ingest.AgentWatch`(`exit_cause`·대기 중 소멸 퇴근, 7회차-3 SPEC F1)(7회차-4 R13-50) |
| F2 | 세션↔캐릭터·호기 매핑 | `Core.Assign.Assigner` |
| F3 | 토큰 총량→재화 | `Ingest.TranscriptScanner`, `Core.Game.Economy` |
| F4 | 캐릭터 | `Core.Game.Roster`, `Data` 기본 데이터 |
| F5 | 충원 | `Core.Game.Economy`, `Core.Game.Roster` |
| F6 | 숙소 | `Core.Game.Economy`, `Core.Dorm.Placement`(걷기 가능·비좁음 — 7회차 SPEC F6) |
| F7 | 꾸미기 | `Core.Game.Economy`, `Core.Dorm.{Placement,Comfort}`, `App.ShopWindow`, `App.DormWindow`(배치 모드)(7회차 SPEC F7) |
| F8 | 기분 | `Core.Game.CharacterSim` |
| F9 | 애정 | `Core.Game.CharacterSim`, `App.UnitMenu` |
| F10 | 상호작용 추상 대화 | `Core.Game.Chatter` |
| F11 | 연대기 | `Core.Game.Chronicle` |
| F12 | 숙련 경험치 계산·저장 | `Core.Game.CharacterSim` |
| F13 | 요약 띠(구 띠 UI) | `App.BandWindow`, `Core.Layout.SessionCards`·`CardOrder`·`BadgeResolver`·`TuckState`(7회차-3 — 1단계 이름 `SessionCells`·`CellOrder`는 F13 명칭 대응표로 대체)(7회차-3 R13-37), `Core.Issues.AppIssueBook`(앱 이상, 7회차-3 R13-47) |
| F14 | 세이브 | `Save.SaveStore`, `App.SingleInstance` |
| F15 | 프라이버시 | 전 프로젝트(R12) |
| F16 | 온보딩 | `App.OnboardingWindow`, `Installer.HookInstaller` |
| F17 | 유휴 성능 | `Ingest.*`, `App.BandWindow` |
| F18 | 앱 꺼짐 처리 | `Core.Catchup.CatchupRunner`, `App.AutoStart` |
| F19 | 시간 흐름 | `Core.Time.Clocks` |
| F20 | 콘텐츠 데이터화 | `Data.GameDataLoader`, `Data/Default/*.json`, `Data/Schemas/*.schema.json` |
| F21 | 숙소 창 | `App.DormWindow`, `App.RigBodyRenderer`, `Core.Dorm.{Projection,DepthOrder,Placement,PathFinder,DeskAssigner}`, `Core.Dorm.Behavior.BehaviorPlanner`, `Core.Rig.*`, `Data.RigLoader`(7회차 SPEC F21) |
| F22 | 제어 표면 — 우클릭 통합 메뉴·응답 창·터미널 점프 | `App.SessionMenu`, `App.ResponseWindow`, `App.TerminalJump`, `App.DecisionPipeServer`, `Core.Control.DecisionBook`, `Hook.HostPidProbe`(7회차 SPEC F22) |
| F23 | 바탕화면 모드 [1.5차] | (설계만) `App.Desktop.*`(1.5차)(7회차 SPEC F23) |
| F24 | 룰 팩 텍스트 엔진 | `Core.Text.{TokenExpander,RulePackEngine}`, `Data.RulePackLoader`(7회차 SPEC F24) |

---

