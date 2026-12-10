# 바탕화면 모드(F23) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 명단의 캐릭터가 바탕화면을 돌아다니며 세션 상태를 몸짓으로 알리고, 누르고 끌 수 있게 한다.

**Architecture:** 위치·중력·행동 고르기는 `Core/Desktop`의 순수 함수와 작은 상태 객체다(시각·난수를 받는다). `App/Desktop`은 캐릭터마다 투명 창 1개를 두고, 몸은 chibi-rig 리그 또는 그림 한 장이다. 상태 판정은 새로 만들지 않고 띠가 쓰는 `SessionCards.Build`(`BarScope.Everyone`) 결과를 쓴다.

**Tech Stack:** .NET 8, WPF, ChibiRig.Runtime·ChibiRig.Wpf 0.2.0(로컬 nupkg), SkiaSharp 3.119.4, xunit.

**Spec:** `docs/superpowers/specs/2026-12-11-desktop-mode-design.md` (수용 기준 `spec/F23-desktop-mode.md`)

## Global Constraints

- `TreatWarningsAsErrors`, `Nullable` 켬, `ImplicitUsings` 끔. `.gitattributes`가 `* -text`라 CRLF를 지우지 않는다.
- R6: `SystemClock` 밖에서 `DateTime.Now`·`Stopwatch`·`Environment.TickCount`를 쓰지 않는다. `Core`는 `System.Random`을 생성자로 받는다.
- `Core`는 WPF·chibi-rig를 참조하지 않는다. 패키지 참조는 `App`에만 더한다.
- 다른 창을 옮기거나 닫거나 크기를 바꾸지 않는다. `SetWindowPos`는 자기 창 핸들에만. 클릭 때 말고 포커스를 가져가지 않는다.
- 화면 문구는 `strings.ko.json`, 수치는 데이터 파일. 로그에 경로·창 제목을 남기지 않는다.
- 숫자 처음 값: 초당 30장, 창 위치는 물리 px, 데이터 값은 DIP(App이 배율을 곱한다).
- 개발 실행·실행 확인은 `APPDATA`·`LOCALAPPDATA`·`USERPROFILE`을 시험 폴더로, `AGENTVIEW_DISABLE_AUTOSTART=1`, `AGENTVIEW_HOOK_DIR` 설정. 실제 Claude 설정을 건드리지 않는다. 화면 캡처는 앱 창만.
- 테스트 삭제·약화·스킵 금지. 기준선 1,409 통과·경고 0. 사용자의 앱이 실행 중이면 `-c Release`.
- 커밋 끝: `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`. 원격 push 없음.

## Review Focus

0. 효과·소리 파일이 없거나 소리 장치가 없다 → 동작만 하고 앱은 죽지 않는다. (Task 9)
1. 캐릭터 폴더가 깨졌거나(JSON 오류, 그림 없음, 모르는 동작) 비어 있다 → 앱은 죽지 않고 그림 한 장 또는 임시 그림이 나온다. (Task 6)
2. 최대화 창(윗변이 화면 맨 위) → 그 위에 올라가 화면 밖으로 사라지지 않는다. (Task 3)
3. 배율 150%, 작업 표시줄이 위나 옆 → 발이 작업 영역 아래 변에 닿는다. (Task 3·6)
4. 띠를 숨긴 채 "?" 캐릭터를 좌클릭 → 응답 창이 열린다. (Task 8)
5. 내보내기를 켠 채 훅 게이트가 닫히거나 앱을 끈다 → 캐릭터 창이 남지 않는다. (Task 8)

---

### Task 1: chibi-rig 패키지 (TA23-1)

**Files:**
- Create: `packages/ChibiRig.Runtime.0.2.0.nupkg`, `packages/ChibiRig.Wpf.0.2.0.nupkg` (`../../chibi-rig-v0.2.0/download/`에서 복사), `nuget.config`, `tests/AgentView.App.Tests/RigAssetTests.cs`
- Modify: `Directory.Packages.props`, `src/AgentView.App/AgentView.App.csproj`, `tests/AgentView.Base.Tests/PolicyTests.cs`, `tech/5b-external-settings.md`

**Interfaces:**
- Produces: App에서 `ChibiRig.CharacterIO.Load(string folder)`, `ChibiRig.ChibiPlayer`, `ChibiRig.ChibiRenderer.ViewMatrix`, `ChibiRig.Wpf.SkiaSurface` 사용 가능.

- [ ] **Step 1: 실패하는 테스트**

```csharp
[Theory]
[InlineData("miku")] [InlineData("teto")] [InlineData("adachi_rei")]
public void Shipped_rig_loads_with_every_desktop_motion(string id)
{
    ChibiCharacter c = CharacterIO.Load(Path.Combine(Fx.RepoRoot(), "assets", "characters", id, "default", "rig"));
    Assert.Equal("root", c.Bones[0].Name);
    foreach (string m in new[] { "stand", "walk", "sit", "sleep", "floor_work", "wave", "question", "alert", "complete", "carried", "react", "pet", "talk", "greet", "laugh" })
        Assert.True(c.Animations.ContainsKey(m), m);
}
```

- [ ] **Step 2:** `dotnet test tests/AgentView.App.Tests` → 컴파일 실패(`ChibiRig` 없음).
- [ ] **Step 3: 패키지 연결.** `nuget.config`는 `<clear/>` 뒤 `nuget.org`와 `local`(=`packages`)을 두고 `packageSourceMapping`으로 `ChibiRig.*`→local, `*`→nuget.org(중앙 버전 관리에서 원본이 둘이면 NU1507 경고가 오류가 된다). `Directory.Packages.props`에 `ChibiRig.Wpf` 0.2.0, App에 `PackageReference`.
- [ ] **Step 4: 정책 테스트 목록 갱신.** `ApprovedPackages`에 `["ChibiRig.Wpf"] = "0.2.0"`, `AgentView.App` 규칙의 Packages에 `"ChibiRig.Wpf"`. `tech/5b`에 ChibiRig.Wpf·Runtime 0.2.0과 SkiaSharp 3.119.4를 승인 목록으로 적는다(사용자 결정 A).
- [ ] **Step 5:** `dotnet build AgentView.sln` 경고 0, `dotnet test AgentView.sln --no-build` 전부 통과.
- [ ] **Step 6: Commit** `feat: reference chibi-rig 0.2.0 from local packages`

### Task 2: `desktop.json` (TA23-2)

**Files:**
- Create: `src/AgentView.Core/Types/DesktopConfig.cs`, `src/AgentView.Data/Default/desktop.json`, `src/AgentView.Data/Schemas/desktop.schema.json`
- Modify: `src/AgentView.Core/Types/GameData.cs`(마지막에 `DesktopConfig Desktop`), `src/AgentView.Data/DataFiles.cs`, `GameDataLoader.cs`, `tests/AgentView.Base.Tests/DefaultDataTests.cs`·`SchemaValidatorTests.cs`(파일 수 18→19)

**Interfaces:**
- Produces:
```csharp
public sealed record DesktopConfig(int SchemaVersion, double DisplayHeight, double MarginRatio, int FramesPerSec, int SurfacePollMs,
    double WalkSpeed, double Gravity, double MaxFallSpeed, double CallSpacing, double TalkDistance,
    IReadOnlyList<int> MoveWhileWorkingSec, int CompleteMs, int ReactMs, int WaveMs, int PetMs, int BonkMs, int BubbleMs, int EffectFps, double EffectSize, double MarkSize,
    IReadOnlyDictionary<string, string> Motions, IReadOnlyList<DesktopRestAction> Rest);
public sealed record DesktopRestAction(string Action, int Weight, IReadOnlyList<int> Sec);
```

- [ ] **Step 1: 실패하는 테스트**

```csharp
[Fact]
public void Desktop_defaults_TA23_2()
{
    Assert.Equal(30, Data.Desktop.FramesPerSec);
    Assert.Equal("floor_work", Data.Desktop.Motions["working"]);
    Assert.Equal(new[] { "stand", "walk", "sit", "sleep" }, Data.Desktop.Rest.Select(r => r.Action));
}
```

- [ ] **Step 2:** `dotnet test tests/AgentView.Base.Tests` → 컴파일 실패.
- [ ] **Step 3: 구현.** 값: `display_height` 150, `margin_ratio` 0.35, `frames_per_sec` 30, `surface_poll_ms` 250, `walk_speed` 60, `gravity` 1600, `max_fall_speed` 1200, `call_spacing` 110, `talk_distance` 220, `move_while_working_sec` [60,180], `complete_ms` 1800, `react_ms` 900, `wave_ms` 2000, `pet_ms` 1167, `bonk_ms` 3000, `bubble_ms` 6000, `effect_fps` 12, `effect_size` 70, `mark_size` 40. `motions` 키→값: stand·walk·sit·sleep·wave·complete·carried·pet 은 같은 이름, working→floor_work, asking→question, permission→alert, landed→react, bonk→bonk, chat→talk, praise→greet, prank→laugh. `rest`(action, weight, sec): stand 4 [4,10], walk 3 [3,8], sit 2 [10,30], sleep 1 [30,90]. 스키마는 모든 키 필수, `additionalProperties: false`, 수는 0보다 큼.
- [ ] **Step 4:** 전체 빌드·테스트 통과(`data-reference`에 함께 복사된다).
- [ ] **Step 5: Commit** `feat: add desktop mode data file`

### Task 3: 걷는 표면과 물리 (TA23-3)

**Files:**
- Create: `src/AgentView.Core/Desktop/{Surface.cs, SurfaceMap.cs, BodyPhysics.cs}`, `tests/AgentView.Band.Tests/Desktop{SurfaceMap,Physics}Tests.cs`

**Interfaces:**
- Produces (모두 물리 px, namespace `AgentView.Core.Desktop`):
```csharp
public sealed record Surface(double Left, double Right, double Y, long OwnerId);            // OwnerId 0 = 바닥
public sealed record WindowRect(long Id, double Left, double Top, double Right, double Bottom);
public sealed record DesktopBounds(double Left, double Top, double Right, double Bottom);    // 주 모니터 작업 영역
public static IReadOnlyList<Surface> SurfaceMap.Build(IReadOnlyList<WindowRect> frontToBack, DesktopBounds bounds, double headroom, double minWidth);
public enum BodyMode { Standing, Walking, Falling, Held }
public sealed record BodyState(double X, double Y, BodyMode Mode, long OnId, double VelocityY, bool FacingLeft, double? TargetX, bool FloorOnly);
public sealed record PhysicsConfig(double Gravity, double MaxFall, double WalkSpeed);
public static BodyState BodyPhysics.Step(BodyState body, IReadOnlyList<Surface> surfaces, DesktopBounds bounds, PhysicsConfig cfg, double dtSec);
public static BodyState BodyPhysics.Hold(BodyState body, double x, double y);
public static BodyState BodyPhysics.Release(BodyState body);
public static BodyState BodyPhysics.WalkTo(BodyState body, double targetX);
public static BodyState BodyPhysics.DropToFloor(BodyState body);   // 창 위에서 바닥까지 통과 낙하
```

규칙: `Build`는 바닥(작업 영역 아래 변)을 항상 넣고, 각 창의 윗변에서 앞 창 사각형에 가린 구간을 뺀다. `Y - headroom < bounds.Top`이거나 폭 < `minWidth`인 구간은 버린다. `Step`: 낙하는 속도에 중력을 더해(상한) 이전 Y와 새 Y 사이의 가장 위 표면에 선다. 서 있던 `OnId`의 구간이 같은 높이(±1)로 X를 포함하지 않으면 낙하. 걷기는 `TargetX`까지. 표면 끝과 화면 끝에서는 멈추고 돌아서서(`FacingLeft` 뒤집기) `Standing`.

- [ ] **Step 1: 실패하는 테스트** (`Bounds` = 0,0,1920,1040, `Cfg` = 1600,1200,60)

```csharp
[Fact] public void Maximized_window_top_is_not_a_surface() =>
    Assert.Single(SurfaceMap.Build(new[] { new WindowRect(7, 0, 0, 1920, 1040) }, Bounds, 150, 40));

[Fact] public void Covered_part_of_a_window_top_is_cut()
{
    var s = SurfaceMap.Build(new[] { new WindowRect(1, 400, 300, 600, 900), new WindowRect(2, 200, 500, 900, 900) }, Bounds, 150, 40);
    Assert.Equal(new[] { (200d, 400d), (600d, 900d) }, s.Where(x => x.OwnerId == 2).Select(x => (x.Left, x.Right)).OrderBy(x => x.Item1));
}

[Fact] public void Falls_and_lands_on_the_highest_surface_below()
{
    var surfaces = new[] { new Surface(0, 1920, 1040, 0), new Surface(100, 500, 600, 5) };
    BodyState b = new(300, 100, BodyMode.Falling, 0, 0, false, null, false);
    for (int i = 0; i < 200 && b.Mode == BodyMode.Falling; i++) b = BodyPhysics.Step(b, surfaces, Bounds, Cfg, 1.0 / 30);
    Assert.Equal((BodyMode.Standing, 600d, 5L), (b.Mode, b.Y, b.OnId));
}
```
같은 파일에 `Falls_when_its_window_moves`(OnId 5가 Y 610으로 바뀌면 `Falling`), `Walking_turns_back_at_the_screen_edge`(TargetX 3000 → X 1920, `Standing`, `FacingLeft`), `DropToFloor_passes_through_windows`(착지 Y 1040), `Held_body_ignores_gravity`.

- [ ] **Step 2:** `dotnet test tests/AgentView.Band.Tests` → 컴파일 실패.
- [ ] **Step 3: 구현.**
- [ ] **Step 4:** 같은 명령 → 통과.
- [ ] **Step 5: Commit** `feat: desktop walking surfaces and gravity`

### Task 4: 행동 고르기 (TA23-4)

**Files:**
- Create: `src/AgentView.Core/Desktop/{ActorInput.cs, ActorRoster.cs, ActorBrain.cs}`, `tests/AgentView.Band.Tests/Desktop{Roster,Brain}Tests.cs`

**Interfaces:**
- Consumes: `BandCards.Members`(`SessionCards.Build`, `BarScope.Everyone`, 접힘 없음), `BodyState`, `DesktopConfig`.
- Produces:
```csharp
public enum Situation { Rest, Working, Asking, Permission, Complete }
public enum CallBubble { None, Question, Alert }
public sealed record ActorInput(string Key, string? CharId, Situation Situation, string? Sid, string? CallAid, int? HostPid);
public static IReadOnlyList<ActorInput> ActorRoster.From(IReadOnlyList<SessionCard> members);   // Key = CharId, 임시는 "sid:"+Sid
public sealed record BrainStep(string Motion, BodyState Body, CallBubble Bubble);
public sealed class ActorBrain {
    public ActorBrain(DesktopConfig cfg, Random rng, ISet<string> calledSids);   // calledSids는 전 배우가 공유
    public BrainStep Tick(ActorInput input, BodyState body, long monoMs, DesktopBounds bounds, double callOffsetX);
    public void Pet(long monoMs);
    public void Bonk(long monoMs);
    public void Social(string motion, bool faceLeft, long monoMs);               // Rest일 때만 받는다
    public bool Resting { get; }
}
```

규칙(설계 "행동" 표): 카드 하나당 Permission > Asking > Working > Complete(`Effect` 있음) > Rest. 한 캐릭터에 카드가 여럿이면 가장 높은 것. `IsNull`은 `Calling`일 때만. 처음 보는 sid의 호출 = (창 위면 `DropToFloor`) → 화면 가운데+`callOffsetX`로 걷기 → `wave`(`WaveMs`) → `question`/`alert`; 이미 본 sid는 그 자리에서 바로 반복. 말풍선은 호출 내내. Complete는 `CompleteMs` 뒤 Rest. `Held`·`Falling`이면 `carried`, 사용자가 놓아 착지하면 `landed`를 `ReactMs`. Working 중에는 `MoveWhileWorkingSec` 간격으로 짧게 걸었다가 돌아온다.

- [ ] **Step 1: 실패하는 테스트**

```csharp
[Fact] public void Temporary_actor_only_while_an_unassigned_session_calls()
{
    Assert.Empty(ActorRoster.From(new[] { Null("s1", UnitState.Working) }));
    Assert.Equal("sid:s1", Assert.Single(ActorRoster.From(new[] { Null("s1", UnitState.Asking) })).Key);
}

[Fact] public void First_call_walks_to_the_bottom_center_waves_once_then_repeats()
{
    var called = new HashSet<string>(); var brain = new ActorBrain(Cfg, new Random(1), called);
    List<string> motions = Run(brain, Asking("miku", "s1"), start: At(100), seconds: 30);   // 물리와 함께 30fps
    Assert.Equal(new[] { "walk", "wave", "question" }, Distinct(motions));
    Assert.Contains("s1", called);
    Assert.Equal(new[] { "question" }, Distinct(Run(brain, Asking("miku", "s1"), start: At(100), seconds: 5)));
}
```
같은 파일에: `Working_plays_floor_work`, `Complete_plays_once_then_rests`, `Release_plays_carried_then_react`, `Rest_uses_only_the_data_actions`(난수 시드 100번), `Permission_wins_over_working_for_one_character`. `Null`·`Asking`·`At`·`Run`·`Distinct`는 테스트 파일의 도우미다.

- [ ] **Step 2:** 컴파일 실패 확인.
- [ ] **Step 3: 구현.** 동작 이름은 전부 `cfg.Motions[...]`에서 읽는다.
- [ ] **Step 4:** `dotnet test tests/AgentView.Band.Tests` 통과.
- [ ] **Step 5: Commit** `feat: desktop actor behaviour`

### Task 5: 내보내기 설정, 메뉴, 가구 탭 (TA23-5)

**Files:**
- Modify: `src/AgentView.Core/Types/SaveSettings.cs`, `src/AgentView.Data/Schemas/save.schema.json`, `src/AgentView.Core/Control/MenuModel.cs`, `src/AgentView.Core/Types/UiConfig.cs`, `Default/ui.json`, `Schemas/ui.schema.json`, `Default/strings.ko.json`, `src/AgentView.App/UiKeys.cs`, `TrayIcon.cs`, `Cards/ShopContent.cs`, `App.xaml.cs`
- Test: `tests/AgentView.Base.Tests/SaveStoreTests.cs`, `tests/AgentView.Band.Tests/MenuModelTests.cs`, `tests/AgentView.App.Tests/ShopContentTests.cs`

**Interfaces:**
- Produces: `bool SaveSettings.ExportDesktop`(기본 false), `bool SaveSettings.Sound`(기본 true), `bool UiConfig.ShopFurnitureTab`(기본 false), `App.ToggleDesktop()`, `App.ToggleSound()`, `ui.tray.sound`="효과음", `ui.menu.bonk`="콩 때리기", 문자열 `ui.tray.export_desktop`="바탕화면에 내보내기", `ui.menu.talk`="말 걸기". Desktop 메뉴 = session 그룹(`reply`, `terminal`) + actions 그룹(`talk`, `pet`, `bonk`)뿐. 임시 배우는 session 그룹만.

- [ ] **Step 1: 실패하는 테스트** — 저장 후 다시 읽어 `Settings.ExportDesktop` 유지; `Desktop_menu_has_only_the_first_release_items`(`Ids(..,"actions") == {"talk","pet","bonk"}`, "character" 그룹 없음); `Shop_hides_the_furniture_tab`(`tab:Furniture` 버튼 없음, `Select(ShopTab.Furniture)`는 충원 탭). 기존 `Desktop_has_no_on_leave…`의 Desktop 기대값과 가구 구매 테스트(`ShopFurnitureTab = true` 데이터로)는 새 결정에 맞게 고친다.
- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현.** 트레이 항목은 `AddRunning`으로, `Checked = Settings.ExportDesktop`. 트레이 "상점"은 `ShopTab.Recruit`을 연다. `ToggleDesktop`은 `ChangeSettings`만 한다(창은 Task 8).
- [ ] **Step 4:** 전체 빌드·테스트 통과.
- [ ] **Step 5: Commit** `feat: export-to-desktop setting and desktop menu`

### Task 6: 몸 — 리그, 그림 한 장, 임시 그림 (TA23-6)

**Files:**
- Create: `src/AgentView.App/Desktop/{ActorLayout.cs, ActorBody.cs, RigBody.cs, PictureBody.cs, PictureMotion.cs}`, `tests/AgentView.App.Tests/DesktopBodyTests.cs`

**Interfaces:**
- Produces:
```csharp
internal sealed record ActorLayout(double Width, double Height, double FootX, double FootY, Rect Art);   // DIP
internal static ActorLayout ActorLayout.For(double canvasW, double canvasH, double rootX, double rootY, double displayHeight, double marginRatio);
internal abstract class ActorBody { FrameworkElement Element; ActorLayout Layout; void Play(string motion); void Advance(double dtSec, bool faceLeft); static ActorBody Load(string assetsDir, string? charId, string skinId, bool gray, DesktopConfig cfg); }
internal static (double OffsetY, double AngleDeg) PictureMotion.At(string motion, double tSec);
```
찾는 순서 `assets/characters/<id>/<skin>/`의 `rig/` → `body.png` → `portrait.png` → 임시 그림(색 원과 첫 글자). 그림 한 장의 캔버스는 정사각, 발 = 아래 가운데. 리그는 `player.FacingRight = faceLeft`(원본이 오른쪽을 본다). 없는 동작은 `stand`. `walk`는 위아래 튐, `carried`는 좌우 기울임, `wave`·`question`·`alert`는 좌우 흔들림, 그림은 뒤집지 않는다. 임시 배우는 회색.

- [ ] **Step 1: 실패하는 테스트**

```csharp
[Fact] public void Foot_is_the_root_pivot_and_hair_has_room()
{
    ActorLayout l = ActorLayout.For(1024, 1024, 512, 864, 150, 0.35);
    Assert.Equal(l.Art.X + 75, l.FootX, 3);
    Assert.Equal(l.Art.Y + 126.5625, l.FootY, 3);
    Assert.True(l.Art.X >= 150 * 0.35 && l.Art.Y >= 150 * 0.35);
}

[Fact] public void Broken_rig_falls_back_to_the_picture()   // 임시 폴더에 rig/character.json = "{", portrait.png 있음
    => Sta(() => Assert.IsType<PictureBody>(ActorBody.Load(dir, "x", "default", false, Fx.Defaults.Desktop)));
```
같은 파일에: 파일이 하나도 없으면 `PictureBody`(임시 그림), 미쿠 리그는 `RigBody`, `PictureMotion.At("stand", 0.3) == (0, 0)`, `At("walk", 0.2).OffsetY < 0`.

- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현.** `RigBody`는 `SkiaSurface`를 상속해 `OnPaint`에서 `player.Draw(canvas, Art)`, `Advance`에서 `Update(dt)`+`InvalidateVisual`. `ChibiView`는 쓰지 않는다(장 수 제한이 없고 `Stopwatch`를 쓴다). 읽기 실패는 모든 예외를 잡고 종류만 로그.
- [ ] **Step 4:** `dotnet test tests/AgentView.App.Tests` 통과.
- [ ] **Step 5: Commit** `feat: desktop actor bodies`

### Task 7: 창 윗변 읽기 (TA23-7)

**Files:**
- Create: `src/AgentView.App/Win32/WindowTops.cs`, `tests/AgentView.App.Tests/WindowTopsTests.cs`

**Interfaces:**
- Produces: `internal static IReadOnlyList<WindowRect> WindowTops.Read()`(앞→뒤), `internal static bool WindowTops.Counts(WindowFacts f)`, `record WindowFacts(bool Visible, bool Minimized, bool Cloaked, bool ToolWindow, uint ProcessId, string ClassName, int Width, int Height)`.

- [ ] **Step 1: 실패하는 테스트** — `Counts`가 보이는 보통 창은 참; 최소화·cloaked·도구 창·우리 프로세스·`Progman`·`WorkerW`·`Shell_TrayWnd`·폭 0은 각각 거짓(`[Theory]`).
- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현.** `EnumWindows` + `DwmGetWindowAttribute`(`DWMWA_CLOAKED` 14, `DWMWA_EXTENDED_FRAME_BOUNDS` 9). 읽기 API만 쓴다.
- [ ] **Step 4:** 통과. **Step 5: Commit** `feat: read window tops`

### Task 8: 창, 반복, 조작, 앱 연결 (TA23-8)

**Files:**
- Create: `src/AgentView.App/Desktop/{ActorWindow.cs, DesktopStage.cs, SpeechBubble.cs, IDesktopActions.cs}`, `tests/AgentView.App.Tests/DesktopStageTests.cs`
- Modify: `src/AgentView.App/App.xaml.cs`, `src/AgentView.App/Cards/CardBandWindow.cs`

**Interfaces:**
- Consumes: Task 3·4·6·7의 타입, `MenuModel.Build(.., new MenuContext(false, MenuSurface.Desktop, false))`, `DarkMenu.Apply`, `DragGesture.Exceeds`(`ui.json` `drag.threshold`).
- Produces:
```csharp
internal interface IDesktopActions { void Talk(string charId); void Pet(string charId); void Reply(string sid, string? aid, Point screenPx); void OpenTerminal(int pid); }
internal sealed class DesktopStage : IDisposable {
    DesktopStage(GameData data, UiText text, IClockSource clock, string assetsDir, IDesktopActions actions, IDesktopEnvironment env);
    void Apply(BandModel model);      // 배우 만들기·없애기·상황 갱신
    void Advance();                   // 타이머 1회
    void SetActive(bool on);          // 끄면 창과 타이머를 바로 없앤다
    IReadOnlyList<string> ActorKeys { get; }
}
internal interface IDesktopEnvironment { DesktopBounds Bounds(); double Dpr(); IReadOnlyList<WindowRect> Windows(); bool Fullscreen(); }
```
창: `WindowStyle=None`, `AllowsTransparency`, `Topmost`, `ShowInTaskbar=false`, `ShowActivated=false`, `WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE`. 위치는 `SetWindowPos`(`SwpNoActivate|SwpNoSize|SwpNoZOrder`), 발이 `BodyState`에 오게 한다. 말풍선은 몸 위(창에 그만큼 위 여백): 호출은 "?"·"!", 말·잡담은 글자(`BubbleMs`).

연결:
- `App.RefreshUi`에서 `_desktop.SetActive(_gateOpen && Settings.ExportDesktop)` 뒤 `Apply(model)`. `CloseGate`·`ExitApp`에서 `SetActive(false)`.
- 말 걸기·쓰다듬기: `RunCommand(new Command(CommandKinds.Talk|Pet, CharId))`, 성공하면 `Snapshot().LastReaction.LineKey`를 말풍선으로, 거절이면 `ResultText`.
- 잡담: `model.Chat`이 새 값이면 `CharA`에 말풍선. 두 배우가 `Resting`이고 같은 표면에서 `TalkDistance` 안이면 서로 보고 `Social(motions[chat.Kind])`.
- 좌클릭: 호출 중이면 `Reply`, 아니면 `Talk`. 끌기(임계 거리 초과): `Hold`/`Release`. 우클릭: 창을 `Activate()`한 뒤 메뉴(바깥 클릭에 닫히게).
- `CardBandWindow.Reply(sid, aid, Point? anchorPx = null)`: 카드를 `_cards.Members`에서 찾고(띠가 숨거나 접혀 있어도), 기준점이 있으면 응답 창을 그 옆에 둔다.
- 전체 화면이면 모든 창 `Hide`, 그리지 않는다. 표면과 전체 화면은 `SurfacePollMs`마다 본다.

- [ ] **Step 1: 실패하는 테스트** (STA, 가짜 `IClockSource`·`IDesktopEnvironment`·`IDesktopActions`)

```csharp
[Fact] public void One_window_per_roster_character_and_none_after_off()
{
    stage.SetActive(true); stage.Apply(Fx.Model(new[] { Fx.R("miku", 1), Fx.R("teto", 2) }));
    Assert.Equal(new[] { "miku", "teto" }, stage.ActorKeys.OrderBy(k => k));
    stage.SetActive(false);
    Assert.Empty(stage.ActorKeys);
}
```
같은 파일에: 전체 화면이면 창이 안 보이고 돌아오면 보임; 호출 배우의 좌클릭 처리 메서드가 `Reply(sid, ...)`를, 아니면 `Talk`을 부름; 6px 넘게 움직이면 클릭이 아니라 끌기; `ReplyAndMenuTests`에 `Members`에만 있는 카드로 응답 창이 열리는 테스트.

- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현.** 타이머는 `DispatcherTimer`(1000/`FramesPerSec` ms), dt는 `clock.MonoMs()` 차이(상한 0.1초).
- [ ] **Step 4:** 전체 빌드·테스트 통과.
- [ ] **Step 5: 실행 확인**(시험 프로필): 내보내기 켜기 → 걷기, 창 윗변 착지, 그 창을 옮기면 낙하, 끌기, 전체 화면 숨김, 끄기. 못 본 항목은 못 봤다고 보고한다.
- [ ] **Step 6: Commit** `feat: desktop mode windows and interaction`

### Task 9: 효과 그림과 소리 (TA23-9)

**Files:**
- Create: `src/AgentView.App/Desktop/ActorEffects.cs`, `src/AgentView.App/Sounds.cs`, `src/AgentView.Core/Desktop/{EffectTimeline.cs, CallSounds.cs}`, `tests/AgentView.Band.Tests/DesktopEffectTests.cs`, `tests/AgentView.App.Tests/EffectAssetTests.cs`
- Modify: `DesktopStage.cs`, `ActorWindow.cs`, `App.xaml.cs`, `tests/AgentView.Base.Tests/PolicyTests.cs`, `spec/F13-summary-bar.md`, `tech/04-F15-privacy.md`(TA15-1 ④), `docs/open_decisions.md`

**Interfaces:**
- Produces: `EffectTimeline.Frame(double tSec, int fps, int count, int loops)` → `int?`(끝나면 null); `EffectTimeline.Pat`/`Bonk`의 소리 시각 {0.25, 0.833}/{0.333}; `CallSounds.NewCalls(IEnumerable<string> callingSids)` → 새 호출이 있으면 true(첫 호출은 기준선이라 false); `ActorEffects.Load(string assetsDir)`; `Sounds(string assetsDir, Func<bool> enabled)`의 `Pat() Bonk() Received() Sent()`.

- [ ] **Step 1: 실패하는 테스트** — `Frame(0.25, 12, 7, 2) == 3`, `Frame(0.834, 12, 7, 2) == 3`, `Frame(1.2, 12, 7, 2) == null`, `Frame(0.334, 12, 14, 1) == 4`; `NewCalls`는 첫 번째 false, 새 sid true, 같은 sid false, 사라졌다 다시 오면 true; 저장소 `assets`에서 손 7장·방망이 14장·그림 2개, 빈 폴더에서 0이고 `Sounds`의 네 메서드가 예외 없음.
- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현.** 소리는 `System.Windows.Media.MediaPlayer`(mp3·wav), `Sounds.cs`만 쓴다. 정책 `NoSoundApis_TA15_1`은 그 파일만 뺀다. F13 문장은 "효과음과 알림음 말고는 소리를 재생하지 않으며, 설정으로 끌 수 있어야 한다"로 바꾼다. 효과 그림은 불투명한 첫 줄로 잰 머리 위에 겹친다.
- [ ] **Step 4:** 전체 통과. **Step 5: Commit** `feat: desktop effects and sounds`

### Task 10: 크레딧, 문서, 배포물, 화면 확인 (TA23-10, M26)

**Files:**
- Modify: `src/AgentView.Data/Default/credits.json`, `docs/reference/credits_draft.md`, `spec/F23-desktop-mode.md`, `tech/04-F23-desktop-mode.md`, `docs/open_decisions.md`, `README.md`

- [ ] **Step 1: 크레딧.** 두 파일의 footer에 같은 줄을 더한다(`Credits_TextIsCopiedVerbatimFromDraft`가 확인): nokorn(https://ko-fi.com/nokorn/shop), Sound Effects Factory(https://soundeffectsfactory.com), petpet 손(https://benisland.neocities.org/petpet/), 효과 그림 일부는 GPT 이미지 생성, Pixabay "Bonk Sound effect"(thecoolcookie17), SkiaSharp(MIT). 먼저 draft만 고쳐 테스트 실패를 보고 `credits.json`을 맞춘다.
- [ ] **Step 2: 문서.** F23 수용 기준을 설계대로(숙소 연출·통합 메뉴 항목·행동 데이터 `desktop.json`, "1.5차" → 첫 릴리즈), tech/04-F23을 실제 구조대로. `open_decisions.md` D44의 "커밋하지 않는다" 줄을 출처 확인·커밋 완료로 고친다. README에 `packages/`와 내보내기 토글.
- [ ] **Step 3:** `dotnet build`·`dotnet test` 전체, `powershell -NoProfile -File publish.ps1` → `publish/agentview/`에 `assets/`, `libSkiaSharp.dll`. 게시된 exe를 시험 프로필로 켜 캐릭터가 나오는지 본다.
- [ ] **Step 4: 화면 확인.** 배율 100%·150%에서 캐릭터 창(리그, 그림 한 장, 말풍선, 메뉴)을 캡처. 캐릭터 10개의 CPU를 1분 재서 보고(M26).
- [ ] **Step 5: Commit** `docs: desktop mode credits, specs and checks`
