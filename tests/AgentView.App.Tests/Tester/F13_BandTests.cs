using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using AgentView.Core.Game;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests.Tester;

/// <summary>
/// F13 band UI, logic only (no window): BodyLayout, Bubbles, BandScene, TrayNotices, UnitMenuModel. Expected bubbles come from
/// ui.json (key "bubble.*"), state names from strings.ko.json ("state.*"), pose keys from poses.json ("states", "actions").
/// Click-through, DPI fractions, real tray/balloon display and the mutex are not testable here (M7, M16, M20, M21).
/// </summary>
public sealed class F13_BandTests
{
    private static readonly UiText Text = new(Defaults.Strings);

    private static string DataFile(string name) => Path.Combine(RepoRoot(), "src", "AgentView.Data", "Default", name);

    private static JsonElement Json(string name) => JsonDocument.Parse(File.ReadAllText(DataFile(name))).RootElement.Clone();

    private static BandScene Build(BandModel model, bool overlay = true, GameData? data = null) =>
        BandScene.Build(model, data ?? Defaults, Text, overlay, null, null);

    private static IReadOnlyList<FurnitureView> Furn(params (string Iid, string Def, int Idx)[] items) =>
        items.Select(i => F(i.Iid, i.Def, i.Idx)).ToList();

    private static BandModel One(UnitState state, string? cwd = null, IReadOnlyList<FurnitureView>? furniture = null) =>
        Model(new[] { R("miku", 1) }, new[] { S("s1", state, cwd) }, new[] { A("s1", "miku") }, furniture: furniture);

    // ---- States, bubbles, positions (TA13-3..7, R20) --------------------------------------------------------------

    [Theory]
    [InlineData(UnitState.Working, "working")]
    [InlineData(UnitState.Asking, "asking")]
    [InlineData(UnitState.Permission, "permission")]
    [InlineData(UnitState.Humming, "humming")]
    [InlineData(UnitState.Bored, "bored")]
    public void TA13_States_SceneBubbleAndPoseFollowTheDataFiles(UnitState state, string id)
    {
        JsonElement ui = Json("ui.json").GetProperty("bubble"); // ui.json bubble.<state>
        string? expectedBubble = ui.GetProperty(id).ValueKind == JsonValueKind.Null ? null : ui.GetProperty(id).GetString();
        string expectedPose = Json("poses.json").GetProperty("states").GetProperty(id).GetString()!; // poses.json states.<state>
        string expectedStateText = Json("strings.ko.json").GetProperty("strings").GetProperty("state." + id).GetString()!; // strings state.<state>

        SceneBody body = Assert.Single(Build(One(state, @"C:\src\alpha")).Bodies);

        Assert.Equal(expectedBubble, body.Bubble);
        Assert.Equal(expectedPose, body.Pose);
        Assert.Equal("alpha · " + expectedStateText, body.Overlay); // strings ui.overlay.format
    }

    [Fact]
    public void TA13_3_AskingAndPermission_StandAtTheDoorWithDistinctBubbles_WorkingHasNone()
    {
        BandScene asking = Build(One(UnitState.Asking));
        BandScene permission = Build(One(UnitState.Permission));
        BandScene working = Build(One(UnitState.Working));
        int doorX = BandMetrics.DoorX(asking.FloorSlots);

        Assert.True(asking.Bodies[0].X >= doorX);
        Assert.True(permission.Bodies[0].X >= doorX);
        Assert.Equal("?", asking.Bodies[0].Bubble);
        Assert.Equal("!", permission.Bodies[0].Bubble);
        Assert.NotEqual(asking.Bodies[0].Bubble, permission.Bodies[0].Bubble);
        Assert.Null(working.Bodies[0].Bubble);
        Assert.True(working.Bodies[0].X < doorX);
    }

    [Fact]
    public void TA13_Working_SitsAtTheDeskZone_HummingSitsWithTheHumPose()
    {
        SceneBody working = Build(One(UnitState.Working)).Bodies[0];
        SceneBody humming = Build(One(UnitState.Humming)).Bodies[0];

        Assert.Equal(BandMetrics.ZoneX(1), working.X - 4); // default desk in zone 1
        Assert.Equal("work", working.Pose);
        Assert.Equal("~♪", humming.Bubble);
        Assert.Equal("hum", humming.Pose);
    }

    [Fact]
    public void TA13_Bored_RestsOnTheBedZoneWithTheEllipsisBubble()
    {
        SceneBody bored = Build(One(UnitState.Bored)).Bodies[0];

        Assert.Equal("…", bored.Bubble);
        Assert.Equal(BandMetrics.ZoneX(4), bored.X - 4); // default bed in zone 4 (floor index 3)
        Assert.Equal("rest", bored.Pose);
    }

    [Fact]
    public void TA13_UnassignedBody_AndAClosedMainBody_RestOnTheBedWithoutBubble()
    {
        BandModel unassigned = Model(new[] { R("miku", 1) });
        BandModel closed = Model(new[] { R("miku", 1) }, new[] { S("s1", UnitState.OffDuty) }, new[] { A("s1", "miku") });

        foreach (BandModel model in new[] { unassigned, closed })
        {
            SceneBody body = Assert.Single(Build(model).Bodies);
            Assert.Equal(BandMetrics.ZoneX(4), body.X - 4);
            Assert.Null(body.Bubble);
            Assert.Equal("sleep", body.Pose); // furniture.json bed_basic pose
        }
    }

    [Fact]
    public void TA13_RestWithoutRestFurniture_FallsBackToTheWalkPose_ResolvedToAFloorOrRestPose()
    {
        BandModel model = One(UnitState.Bored, furniture: Furn(("i1", "desk_basic", 0)));

        SceneBody body = Build(model).Bodies[0];

        Assert.Equal(BodyLayout.FloorRestPoseKey, body.Pose);
        var onlyRequired = Defaults.Poses.Required.Select((k, i) => (k, i)).ToDictionary(p => p.k, p => new PoseInfo(p.i, 1, 1, true));
        Assert.Equal("rest", SpriteSheets.ResolvePose(body.Pose, onlyRequired, Defaults.Poses));
    }

    [Fact]
    public void TA13_PoseKeysAreReadFromDataNotCode()
    {
        PosesConfig poses = Defaults.Poses with { States = new Dictionary<string, string>(Defaults.Poses.States) { ["working"] = "typing" } };
        GameData data = Defaults with { Poses = poses };

        Assert.Equal("typing", Build(One(UnitState.Working), data: data).Bodies[0].Pose);
        Assert.Equal("work", Build(One(UnitState.Working)).Bodies[0].Pose);
    }

    [Fact]
    public void TA13_SpriteSetContract_FourRequiredPoses_EveryDataKeyReachesOne_NoPartComposition()
    {
        PosesConfig poses = Defaults.Poses;
        Assert.True(poses.Required.Count >= 4);
        Assert.Equal(new[] { "react", "rest", "wait", "work" }, poses.Required.OrderBy(k => k, StringComparer.Ordinal));
        var onlyRequired = poses.Required.Select((k, i) => (k, i)).ToDictionary(p => p.k, p => new PoseInfo(p.i, 1, 1, true));
        foreach (string key in poses.States.Values.Concat(poses.Actions.Values).Concat(poses.Reactions.Values))
        {
            Assert.Contains(SpriteSheets.ResolvePose(key, onlyRequired, poses), poses.Required);
        }

        // A character is described by one sheet per skin (character folder), never by parts.
        string characters = File.ReadAllText(DataFile("characters.json"));
        Assert.DoesNotMatch(new Regex("\"(parts|layers|hair|outfit|accessor)", RegexOptions.IgnoreCase), characters);
    }

    // ---- Overlay (TA13-12..14) ------------------------------------------------------------------------------------

    [Fact]
    public void TA13_Overlay_ShowsOnlyTheLastFolderElementAndTheDataStateName_NeverTheFullPath()
    {
        BandModel model = One(UnitState.Permission, @"C:\Users\someone\projects\deep\alpha-app\");

        string overlay = Build(model).Bodies[0].Overlay!;

        Assert.Equal("alpha-app · 허락해 주세요", overlay); // strings state.permission
        Assert.DoesNotContain("someone", overlay);
        Assert.DoesNotContain("\\", overlay);
    }

    [Fact]
    public void TA13_Overlay_Off_HidesRealBodiesText_ButTheNullNameStays()
    {
        BandModel model = Model(new[] { R("miku", 1) }, new[] { S("s1", UnitState.Working, @"C:\a\alpha"), S("n1", UnitState.Asking, @"D:\b\beta") },
                                new[] { A("s1", "miku"), A("n1", null, 5) });

        BandScene off = Build(model, overlay: false);
        BandScene on = Build(model, overlay: true);

        Assert.Null(off.Bodies.Single(b => !b.IsNull).Overlay);
        Assert.Equal("(미배정)", off.Bodies.Single(b => b.IsNull).Overlay); // strings null.name
        Assert.Equal("(미배정) beta · 질문 있어요", on.Bodies.Single(b => b.IsNull).Overlay);
    }

    [Fact]
    public void TA13_NullCharacter_FollowsTheSameStateRulesAsARealOne_AndHasNoBodyWithoutSessions()
    {
        foreach (UnitState state in new[] { UnitState.Working, UnitState.Asking, UnitState.Permission, UnitState.Humming, UnitState.Bored })
        {
            SceneBody real = Build(One(state)).Bodies[0];
            BandModel nullModel = Model(Array.Empty<RosterEntry>(), new[] { S("n1", state) }, new[] { A("n1", null, 5) });
            SceneBody nul = Build(nullModel).Bodies.Single(b => b.IsNull);

            Assert.Equal(real.Bubble, nul.Bubble);
            Assert.Equal(real.Pose, nul.Pose);
        }

        Assert.DoesNotContain(Build(Model(new[] { R("miku", 1) })).Bodies, b => b.IsNull);
    }

    [Fact]
    public void TA13_NullSubAgent_ShowsNumberBadge_RealMainHasNone()
    {
        BandModel model = Model(new[] { R("miku", 1) },
                                new[] { S("n1", UnitState.Working, null, ("ag", 2, UnitState.Working)), S("s1", UnitState.Working) },
                                new[] { A("n1", null, 5), A("s1", "miku") });

        BandScene scene = Build(model);

        SceneBody sub = scene.Bodies.Single(b => b.IsNull && b.Placement.UnitNumber == 2);
        Assert.Equal("2", sub.Badge);
        Assert.Null(scene.Bodies.Single(b => !b.IsNull).Badge);
        Assert.Null(scene.Bodies.Single(b => b.IsNull && b.Placement.UnitNumber == 1).Badge);
    }

    // ---- Favorite slot (baseline 9, TA13-15..) -------------------------------------------------------------------

    // Desk only in zone 2 (floor index 1) and a bed in zone 4: the favorite slot (zone 1) then has no desk.
    private static readonly IReadOnlyList<FurnitureView> DeskInZone2 = Furn(("i1", "desk_basic", 1), ("i2", "bed_basic", 3));

    [Fact]
    public void Baseline9_FavoriteSlot_MostRecentFavoritesMainWorking_TakesZone1_SittingOnTheFloorWhenZone1HasNoDesk()
    {
        BandModel model = Model(new[] { R("miku", 1), R("rin", 2) },
                                new[] { S("s1", UnitState.Working), S("s2", UnitState.Working) },
                                new[] { A("s1", "miku"), A("s2", "rin") }, favorites: new[] { "rin", "miku" }, furniture: DeskInZone2);

        IReadOnlyList<BodyPlacement> placed = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortFavoriteAffection, Defaults.Furniture.Furniture, Defaults.Poses);

        BodyPlacement rin = placed.Single(p => p.CharId == "rin");
        BodyPlacement miku = placed.Single(p => p.CharId == "miku");
        Assert.Equal(1, rin.Zone);
        Assert.Equal(Defaults.Poses.Actions["floor_work"], rin.PoseKey); // poses.json actions.floor_work
        Assert.Equal(2, miku.Zone);
        Assert.Equal("work", miku.PoseKey);
    }

    [Theory]
    [InlineData(UnitState.Bored)]
    [InlineData(UnitState.Asking)]
    [InlineData(UnitState.Permission)]
    [InlineData(UnitState.OffDuty)]
    public void Baseline9_FavoriteSlot_StatusPositionWins_NoSlotWhenTheFavoriteIsNotWorkingOrHumming(UnitState state)
    {
        BandModel model = Model(new[] { R("miku", 1), R("rin", 2) },
                                new[] { S("s1", state), S("s2", UnitState.Working) },
                                new[] { A("s1", "miku"), A("s2", "rin") }, favorites: new[] { "miku" }, furniture: DeskInZone2);

        IReadOnlyList<BodyPlacement> placed = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortFavoriteAffection, Defaults.Furniture.Furniture, Defaults.Poses);

        BodyPlacement miku = placed.Single(p => p.CharId == "miku");
        BodyPlacement rin = placed.Single(p => p.CharId == "rin");
        Assert.NotEqual(1, miku.Zone);
        Assert.Equal(state is UnitState.Asking or UnitState.Permission ? BodyLayout.DoorZone(GradeOf1()) : 4, miku.Zone);
        Assert.Equal(2, rin.Zone); // an ordinary worker takes the desk zone, not the slot
        Assert.Equal("work", rin.PoseKey);
    }

    [Fact]
    public void Baseline9_FavoriteSlot_OnlyTheMostRecentFavorite_AnOlderFavoriteWorkingDoesNotTakeIt()
    {
        BandModel model = Model(new[] { R("miku", 1), R("rin", 2) },
                                new[] { S("s1", UnitState.Working), S("s2", UnitState.Bored) },
                                new[] { A("s1", "miku"), A("s2", "rin") }, favorites: new[] { "rin", "miku" }, furniture: DeskInZone2);

        IReadOnlyList<BodyPlacement> placed = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortFavoriteAffection, Defaults.Furniture.Furniture, Defaults.Poses);

        Assert.Equal(2, placed.Single(p => p.CharId == "miku").Zone); // desk zone, not the slot
        Assert.Equal(4, placed.Single(p => p.CharId == "rin").Zone);
    }

    [Fact]
    public void Baseline9_FavoriteSlot_OnlyUnitNumberOne_TheFavoritesSubAgentNeverTakesIt()
    {
        BandModel model = Model(new[] { R("miku", 1) },
                                new[] { S("s1", UnitState.Bored, null, ("ag", 2, UnitState.Working)) },
                                new[] { A("s1", "miku") }, favorites: new[] { "miku" }, furniture: DeskInZone2);

        IReadOnlyList<BodyPlacement> placed = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortFavoriteAffection, Defaults.Furniture.Furniture, Defaults.Poses);

        BodyPlacement main = placed.Single(p => p.UnitNumber == 1);
        BodyPlacement sub = placed.Single(p => p.UnitNumber == 2);
        Assert.Equal(4, main.Zone);
        Assert.Equal(2, sub.Zone);
    }

    [Fact]
    public void Baseline9_FavoriteHumming_TakesTheSlotWithTheHumPose_EvenWithoutADeskThere()
    {
        BandModel model = Model(new[] { R("miku", 1) }, new[] { S("s1", UnitState.Humming) }, new[] { A("s1", "miku") },
                                favorites: new[] { "miku" }, furniture: DeskInZone2);

        BodyPlacement p = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortFavoriteAffection, Defaults.Furniture.Furniture, Defaults.Poses).Single();

        Assert.Equal(1, p.Zone);
        Assert.Equal(Defaults.Poses.States["humming"], p.PoseKey);
    }

    [Fact]
    public void Baseline9_Engine_FavoriteCommandMakesTheLatestFavoriteTheSlotOwner()
    {
        using var rig = new G4Rig(G4.Save(100_000, "miku", "rin"));
        rig.Engine.Tick(G4.T0, 0);
        Assert.True(rig.Engine.Command(new Command("favorite", CharId: "miku")).Ok);
        Assert.True(rig.Engine.Command(new Command("favorite", CharId: "rin")).Ok);
        Assert.Equal("rin", rig.Engine.Snapshot().FavoriteOrder[0]);
    }

    // ---- Ordering (TA13-17..19) ------------------------------------------------------------------------------------

    private static DormGrade GradeOf1() => Grade(1);

    private static IReadOnlyList<string> RestingOrder(string sort, IReadOnlyList<string>? favorites = null)
    {
        // Four characters with no sessions: all rest, so the placement order is the plain sort order.
        var roster = new[] { R("c1", 1), R("c2", 2), R("c3", 3), R("c4", 4) };
        var chars = new[] { C("c1", "b", 1), C("c2", "A", 2), C("c3", "가", 3), C("c4", "a", 1) };
        BandModel model = Model(roster, characters: chars, favorites: favorites, sortKey: sort);
        return BodyLayout.PlaceBodies(model, GradeOf1(), sort, Defaults.Furniture.Furniture, Defaults.Poses).Select(p => p.CharId!).ToList();
    }

    [Fact]
    public void TA13_Sort_DefaultIsStageDescendingThenJoinOrder()
    {
        Assert.Equal(new[] { "c3", "c2", "c1", "c4" }, RestingOrder(BodyLayout.SortFavoriteAffection)); // stages 3,2,1,1
    }

    [Fact]
    public void TA13_Sort_FavoritesComeFirstInLatestFirstOrder_ThenTheRestByStage()
    {
        Assert.Equal(new[] { "c4", "c1", "c3", "c2" }, RestingOrder(BodyLayout.SortFavoriteAffection, new[] { "c4", "c1" }));
    }

    [Fact]
    public void TA13_Sort_JoinOrderIgnoresStage()
    {
        Assert.Equal(new[] { "c1", "c2", "c3", "c4" }, RestingOrder(BodyLayout.SortJoinOrder));
    }

    [Fact]
    public void TA13_Sort_NameIsDisplayNameInCodePointOrder()
    {
        Assert.Equal(new[] { "c2", "c4", "c1", "c3" }, RestingOrder(BodyLayout.SortName)); // "A" < "a" < "b" < "가"
    }

    [Fact]
    public void TA13_Sort_NameTreatsComposedAndDecomposedHangulAsEqual_TiesByJoinOrder()
    {
        string composed = "가";
        string decomposed = composed.Normalize(System.Text.NormalizationForm.FormD);
        Assert.NotEqual(composed, decomposed);
        var roster = new[] { R("c1", 1), R("c2", 2), R("c3", 3) };
        var chars = new[] { C("c1", "나", 1), C("c2", decomposed, 1), C("c3", composed, 1) };
        BandModel model = Model(roster, characters: chars, sortKey: BodyLayout.SortName);

        var order = BodyLayout.PlaceBodies(model, GradeOf1(), BodyLayout.SortName, Defaults.Furniture.Furniture, Defaults.Poses).Select(p => p.CharId).ToList();

        Assert.Equal(new[] { "c2", "c3", "c1" }, order);
    }

    [Theory]
    [InlineData(BodyLayout.SortJoinOrder)]
    [InlineData(BodyLayout.SortName)]
    public void TA13_Sort_FavoriteSlotStaysFirst_OnlyTheRestFollowTheChosenSort(string sort)
    {
        var roster = new[] { R("c1", 1), R("c2", 2), R("c3", 3) };
        var chars = new[] { C("c1", "a", 1), C("c2", "b", 1), C("c3", "z", 1) };
        BandModel model = Model(roster, new[] { S("s1", UnitState.Working), S("s2", UnitState.Working), S("s3", UnitState.Working) },
                                new[] { A("s1", "c1"), A("s2", "c2"), A("s3", "c3") }, favorites: new[] { "c3" }, characters: chars, sortKey: sort);

        var order = BodyLayout.PlaceBodies(model, GradeOf1(), sort, Defaults.Furniture.Furniture, Defaults.Poses).Select(p => p.CharId).ToList();

        Assert.Equal(new[] { "c3", "c1", "c2" }, order);
    }

    [Fact]
    public void TA13_Sort_ListIsDataAndMatchesTheLayoutKeys_LabelsExist()
    {
        Assert.Equal(new[] { BodyLayout.SortFavoriteAffection, BodyLayout.SortJoinOrder, BodyLayout.SortName }, Defaults.Ui.SortKeys.Select(k => k.Id));
        Assert.Equal(BodyLayout.SortFavoriteAffection, Defaults.Ui.DefaultSort);
        Assert.All(Defaults.Ui.SortKeys, k => Assert.True(Defaults.Strings.Strings.ContainsKey(k.LabelKey)));
    }

    [Fact]
    public void Baseline12_SortChoice_IsReadFromTheSaveSettingsTheAppWritesDirectly()
    {
        var save = G4.Save(0, "miku");
        using var rig = new G4Rig(save);
        Assert.Equal("favorite_affection", rig.Engine.Snapshot().SortKey);

        save.Settings.SortKey = "name"; // the App edits Settings in place (no Engine command exists for it)
        Assert.Equal("name", rig.Engine.Snapshot().SortKey);
        save.Settings.Tooltip = false;
        Assert.False(save.Settings.Tooltip);
        Assert.DoesNotContain(Enum.GetNames<ChronicleType>(), n => n.Contains("Sort", StringComparison.Ordinal));
    }

    // ---- Overflow and priority (TA13-21) ---------------------------------------------------------------------------

    [Fact]
    public void TA13_Overflow_PriorityIsMainsThenSubsThenFavoriteIdleThenSortThenNull_AndPlusNCountsTheRest()
    {
        var roster = Enumerable.Range(1, 6).Select(i => R("c" + i, i)).ToArray();
        var sessions = new[]
        {
            S("s5", UnitState.Working),
            S("s6", UnitState.Working, null, ("ag", 2, UnitState.Working)),
            S("n1", UnitState.Working),
        };
        var assignments = new[] { A("s5", "c5"), A("s6", "c6"), A("n1", null, 5) };
        BandModel model = Model(roster, sessions, assignments, favorites: new[] { "c3" });

        BandScene scene = Build(model);

        // Order: mains c5, c6 -> sub c6#2 -> idle favorite c3 | cut: c1, c2, c4 (idle) and the null main.
        Assert.Equal(new[] { "c5", "c6", "c6", "c3" }, scene.Bodies.Select(b => b.Placement.CharId));
        Assert.Equal(new[] { 1, 1, 2, 1 }, scene.Bodies.Select(b => b.Placement.UnitNumber));
        Assert.Equal(4, scene.Overflow);
        Assert.Equal("+4", Text.Format(UiKeys.BandOverflow, ("count", scene.Overflow.ToString())));
        Assert.DoesNotContain(scene.Bodies, b => b.IsNull);
    }

    [Fact]
    public void TA13_Overflow_NullBodiesAreCutBeforeRealOnes_AndShowOnlyWhenThereIsRoom()
    {
        var roster = new[] { R("c1", 1), R("c2", 2) };
        BandModel model = Model(roster, new[] { S("n1", UnitState.Working) }, new[] { A("n1", null, 5) });

        BandScene scene = Build(model);

        Assert.Equal(new[] { "c1", "c2", null }, scene.Bodies.Select(b => b.Placement.CharId));
        Assert.Equal(0, scene.Overflow);
        BandModel crowded = Model(new[] { R("c1", 1), R("c2", 2), R("c3", 3), R("c4", 4) }, new[] { S("n1", UnitState.Working) }, new[] { A("n1", null, 5) });
        BandScene cut = Build(crowded);
        Assert.Equal(1, cut.Overflow);
        Assert.DoesNotContain(cut.Bodies, b => b.IsNull);
    }

    [Fact]
    public void TA13_NoDragReorder_AndNoSound_StaticScanOfTheAppSources()
    {
        string app = Path.Combine(Fx.RepoRoot(), "src", "AgentView.App");
        var sources = Directory.EnumerateFiles(app, "*.*", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(p => p.EndsWith(".cs", StringComparison.Ordinal) || p.EndsWith(".xaml", StringComparison.Ordinal))
            .ToList();
        var drag = new Regex(@"DoDragDrop|AllowDrop|DragEnter|DragOver|\bDrop\s*=", RegexOptions.None);
        var sound = new Regex(@"SoundPlayer|MediaPlayer|MediaElement|System\.Media|SystemSounds|Console\.Beep|NAudio|PlaySound|winmm|MessageBeep", RegexOptions.None);

        Assert.DoesNotContain(sources, p => drag.IsMatch(File.ReadAllText(p)));
        Assert.DoesNotContain(sources, p => sound.IsMatch(File.ReadAllText(p)));
    }

    [Fact]
    public void TA13_EntryPoints_ShopUpgradeRecruitSettingsBalance_HaveTextsAndWindows()
    {
        foreach (string key in new[] { UiKeys.TrayShop, UiKeys.TrayDorm, UiKeys.TrayRecruit, UiKeys.TraySettings, UiKeys.TrayHideBand, UiKeys.TrayShowBand, UiKeys.HudGameDay })
        {
            Assert.True(Text.Has(key), key);
        }

        Assert.NotNull(typeof(ShopWindow));
        Assert.NotNull(typeof(SettingsWindow));
        Assert.NotNull(typeof(UnitMenu));
        Assert.NotNull(typeof(InstallGuideWindow));
    }

    // ---- Caption ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Subtitles_Show_TheCurrentSubtitleFirst_ElseTheChatLineText_ElseNothing()
    {
        BandModel plain = Model(new[] { R("miku", 1), R("rin", 2) });
        var chat = new ChatLine("chat", "note", "chatter.chat.1", "miku", "rin");

        Assert.Null(Build(plain).Caption);
        Assert.Equal(Defaults.Strings.Strings["chatter.chat.1"], Build(plain with { Chat = chat }).Caption);
        Assert.Equal("자막", Build(plain with { Chat = chat, Subtitles = new[] { "자막" } }).Caption);
    }

    // ---- Off-duty overlay through the Engine (baseline 4) --------------------------------------------------------------

    private static string? MikuOverlay(G4Rig rig, GameData? data = null) =>
        Build(rig.Engine.Snapshot(), data: data).Bodies.Single(b => b.Placement.CharId == "miku").Overlay;

    [Fact]
    public void Baseline4_ClosedBody_ShowsFolderAndOffDutyForTheDataMinutes_ThenTheOverlayIsGone()
    {
        Assert.Equal(10, Defaults.Timing.OffDutyOverlayMin); // timing.json off_duty_overlay_min
        using var rig = new G4Rig(G4.Save(0, "miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec, @"C:\work\alpha");
        long end = G4.T0 + (2 * G4.Sec);
        rig.Event("SessionEnd", "A", end);

        string expected = "alpha · " + G4.Str("state.off_duty");
        Assert.Equal(expected, MikuOverlay(rig));
        Assert.Equal("퇴근", G4.Str("state.off_duty"));

        long n = Defaults.Timing.OffDutyOverlayMin * G4.Min;
        rig.Engine.Tick(end + n - 1, 1);
        Assert.Equal(expected, MikuOverlay(rig));
        rig.Engine.Tick(end + n, 2);
        Assert.Null(MikuOverlay(rig));
    }

    [Fact]
    public void Baseline4_OverlayMinutesComeFromData()
    {
        GameData data = Defaults with { Timing = Defaults.Timing with { OffDutyOverlayMin = 2 } };
        using var rig = new G4Rig(G4.Save(0, "miku"), data);
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        long end = G4.T0 + (2 * G4.Sec);
        rig.Event("SessionEnd", "A", end);

        rig.Engine.Tick(end + (2 * G4.Min) - 1, 1);
        Assert.NotNull(MikuOverlay(rig, data));
        rig.Engine.Tick(end + (2 * G4.Min), 2);
        Assert.Null(MikuOverlay(rig, data));
    }

    [Fact]
    public void Baseline4_RecentlyClosed_IsNotInTheSave_NoOverlayAfterARestartOverTheSameSave()
    {
        var save = G4.Save(0, "miku");
        using var dir = new AgentView.TestKit.TempDirectory();
        var paths = G4.PathsIn(dir);
        using (var rig = new G4Rig(save, paths: paths))
        {
            rig.Engine.Tick(G4.T0, 0);
            rig.Open("A", G4.T0 + G4.Sec);
            rig.Event("SessionEnd", "A", G4.T0 + (2 * G4.Sec));
            Assert.Single(rig.Engine.Snapshot().RecentlyClosed!);
        }

        using var restarted = new G4Rig(save, paths: paths);
        restarted.Engine.Tick(G4.T0 + (3 * G4.Sec), 0);

        Assert.Empty(restarted.Engine.Snapshot().RecentlyClosed!);
        Assert.Null(MikuOverlay(restarted));
        Assert.DoesNotContain(typeof(SaveModel).GetProperties(), p => p.Name.Contains("RecentlyClosed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Baseline4_NewSessionOfTheSameCharacter_ReplacesTheOffDutyLabel()
    {
        using var rig = new G4Rig(G4.Save(0, "miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec, @"C:\work\alpha");
        rig.Event("SessionEnd", "A", G4.T0 + (2 * G4.Sec));
        rig.Open("B", G4.T0 + (3 * G4.Sec), @"C:\work\beta");

        Assert.Equal("beta · " + G4.Str("state.working"), MikuOverlay(rig));
    }

    // ---- Engine states into the scene (end to end, no window) --------------------------------------------------------

    [Fact]
    public void EndToEnd_PermissionRequestShowsTheExclamationAtTheDoor_PostToolUseClearsIt()
    {
        using var rig = new G4Rig(new SaveModel());
        rig.Engine.CompleteOnboarding(G4.T0); // gives miku and the default desk and bed
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Event("PermissionRequest", "A", G4.T0 + (2 * G4.Sec), tool: "Bash");

        SceneBody waiting = Build(rig.Engine.Snapshot()).Bodies.Single();
        Assert.Equal("!", waiting.Bubble);
        Assert.True(waiting.X >= BandMetrics.DoorX(Build(rig.Engine.Snapshot()).FloorSlots));

        rig.Event("PostToolUse", "A", G4.T0 + (3 * G4.Sec), tool: "Bash");
        SceneBody back = Build(rig.Engine.Snapshot()).Bodies.Single();
        Assert.Null(back.Bubble);
        Assert.Equal("work", back.Pose);
    }

    // ---- Tray (TA13-2, logic part) -----------------------------------------------------------------------------------

    [Fact]
    public void Tray_WhileHidden_TheBadgeStaysForEveryUpdate_AndIsGoneOnceTheBandIsShownAgain()
    {
        var notices = new TrayNotices();
        BandModel waiting = Model(new[] { R("miku", 1) }, new[] { S("s1", UnitState.Asking, @"C:\secret\proj") }, new[] { A("s1", "miku") });

        Assert.Single(notices.Update(waiting, bandHidden: true));
        Assert.Empty(notices.Update(waiting, bandHidden: true)); // notified once per entry
        Assert.Equal("?", TrayNotices.Badge(waiting, true, Defaults.Ui)); // but the badge persists while hidden
        Assert.Equal("?", TrayNotices.Badge(waiting, true, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(waiting, false, Defaults.Ui));
    }

    [Fact]
    public void Tray_NoticeCarriesNoFolderNameOrPath()
    {
        Assert.DoesNotContain(typeof(TrayNotice).GetProperties(), p => p.Name.Contains("Cwd", StringComparison.OrdinalIgnoreCase)
                                                                      || p.Name.Contains("Folder", StringComparison.OrdinalIgnoreCase)
                                                                      || p.Name.Contains("Path", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Tray_PermissionOutranksAskingInTheBadge()
    {
        BandModel both = Model(new[] { R("miku", 1), R("rin", 2) },
                               new[] { S("s1", UnitState.Asking), S("s2", UnitState.Permission) },
                               new[] { A("s1", "miku"), A("s2", "rin") });

        Assert.Equal("!", TrayNotices.Badge(both, true, Defaults.Ui));
    }

    // ---- Unit menu (TA13-9/10) -----------------------------------------------------------------------------------------

    [Fact]
    public void Menu_SixEntriesInSpecOrder_CheerOnlyForAWorkingUnit()
    {
        using var rig = new G4Rig(G4.Save(1_000, "miku", "rin"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        BandModel model = rig.Engine.Snapshot();
        BandScene scene = Build(model);

        IReadOnlyList<MenuEntry> working = UnitMenuModel.Build(scene.Bodies.Single(b => b.Placement.CharId == "miku").Placement, model, Defaults, rig.Engine.Preview, Text);
        IReadOnlyList<MenuEntry> resting = UnitMenuModel.Build(scene.Bodies.Single(b => b.Placement.CharId == "rin").Placement, model, Defaults, rig.Engine.Preview, Text);

        MenuAction[] order = { MenuAction.Snack, MenuAction.Rename, MenuAction.Favorite, MenuAction.Pet, MenuAction.Gift, MenuAction.Cheer };
        Assert.Equal(order, working.Select(e => e.Action));
        Assert.Equal(order, resting.Select(e => e.Action));
        Assert.True(working.Single(e => e.Action == MenuAction.Cheer).State.Enabled);
        MenuEntry restCheer = resting.Single(e => e.Action == MenuAction.Cheer);
        Assert.False(restCheer.State.Enabled);
        Assert.False(string.IsNullOrEmpty(restCheer.State.Tooltip));
    }

    [Fact]
    public void Menu_NullCharacterBody_HasNoMenuModel()
    {
        BandModel model = Model(new[] { R("miku", 1) }, new[] { S("n1", UnitState.Working) }, new[] { A("n1", null, 5) });
        SceneBody nul = Build(model).Bodies.Single(b => b.IsNull);

        Assert.Throws<ArgumentException>(() => UnitMenuModel.Build(nul.Placement, model, Defaults, _ => new TxResult(true, null, 0), Text));
        Assert.False(BandScene.OpensMenu(nul));
        Assert.Null(BandScene.LeftClickCommand(nul));
    }

    [Fact]
    public void Menu_LeftClickOnARealBody_IsTalkImmediately()
    {
        SceneBody miku = Build(One(UnitState.Working)).Bodies[0];

        Assert.Equal(new Command(CommandKinds.Talk, "miku"), BandScene.LeftClickCommand(miku));
    }
}
