using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AgentView.Core.Game;
using AgentView.Core.Io;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests.Tester;

/// <summary>F11 chronicle (TA11-*): Chronicle, SubtitleQueue, ChronicleRules and the Engine's public paths. Files live in temp directories only.</summary>
public sealed class F11_ChronicleTests
{
    private static readonly IReadOnlyDictionary<string, object> None = new Dictionary<string, object>();

    private static string Template(string typeName) =>
        G4.Str(Fx.Defaults.Chronicle.Templates[typeName]); // chronicle.json templates -> strings.ko.json chronicle.*

    private static string MikuName => G4.Str("char.hatsune_miku.name");

    private static IEnumerable<(ChronicleType Type, string? Char, Dictionary<string, object> Params, string Expected)> AllTypes()
    {
        yield return (ChronicleType.Join, "hatsune_miku", new(), Template("join").Replace("{char}", MikuName, StringComparison.Ordinal));
        yield return (ChronicleType.Recruit, "hatsune_miku", new(), Template("recruit").Replace("{char}", MikuName, StringComparison.Ordinal));
        yield return (ChronicleType.DormUpgrade, null, new() { ["grade"] = 2 }, Template("dorm_upgrade").Replace("{grade}", "2", StringComparison.Ordinal));
        yield return (ChronicleType.FurnitureBuy, null, new() { ["furniture"] = "sofa" },
                      Template("furniture_buy").Replace("{furniture}", G4.Str("furniture.sofa.name"), StringComparison.Ordinal));
        yield return (ChronicleType.AffectionStageUp, "hatsune_miku", new() { ["stage"] = 3 },
                      Template("affection_stage_up").Replace("{char}", MikuName, StringComparison.Ordinal).Replace("{stage}", "3", StringComparison.Ordinal));
        yield return (ChronicleType.SessionStart, "hatsune_miku", new() { [Chronicle.ParamSid] = "A" }, Template("session_start").Replace("{char}", MikuName, StringComparison.Ordinal));
        yield return (ChronicleType.SessionEnd, "hatsune_miku", new() { [Chronicle.ParamSid] = "A" }, Template("session_end").Replace("{char}", MikuName, StringComparison.Ordinal));
        yield return (ChronicleType.FirstWait, "hatsune_miku", new() { [Chronicle.ParamSid] = "A" }, Template("first_wait").Replace("{char}", MikuName, StringComparison.Ordinal));
        yield return (ChronicleType.AbsenceSummary, null, new() { ["count"] = 3, ["amount"] = 42 },
                      Template("absence_summary").Replace("{count}", "3", StringComparison.Ordinal).Replace("{amount}", "42", StringComparison.Ordinal));
        yield return (ChronicleType.Rename, "hatsune_miku", new() { [Chronicle.ParamName] = "Neo", [Chronicle.ParamCharName] = "Old" },
                      Template("rename").Replace("{char}", "Old", StringComparison.Ordinal).Replace("{name}", "Neo", StringComparison.Ordinal));
    }

    [Fact]
    public void TA11_1_EveryEventType_AppendsOneLineAndShowsOneSubtitle_TextFromTheDataTemplate()
    {
        Assert.Equal(Enum.GetValues<ChronicleType>().Length, AllTypes().Count());
        foreach ((ChronicleType type, string? charId, Dictionary<string, object> parameters, string expected) in AllTypes())
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("chronicle.jsonl");
            var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);

            chronicle.Record(type, G4.T0 + 1, charId, parameters);

            JsonElement line = Assert.Single(G4.Lines(path));
            Assert.Equal(Chronicle.TypeName(type), line.GetProperty("type").GetString());
            Assert.Equal(expected, line.GetProperty("text").GetString());
            Assert.Equal(expected, chronicle.Subtitles.Current);
            Assert.DoesNotContain("{", expected, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TA11_4_SentenceComesFromTheDataTemplate_ReplacingItChangesTheSentence()
    {
        var strings = new Dictionary<string, string>(Fx.Defaults.Strings.Strings) { ["chronicle.join"] = "TEMPLATE-X {char} / {char}" };
        GameData data = Fx.Defaults with { Strings = Fx.Defaults.Strings with { Strings = strings } };
        using var dir = new TempDirectory();
        var chronicle = new Chronicle(data, G4.Save(), dir.Combine("chronicle.jsonl"));

        chronicle.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None);

        Assert.Equal("TEMPLATE-X " + MikuName + " / " + MikuName, chronicle.Subtitles.Current);
    }

    [Fact]
    public void TA11_2_ChronicleFileIsSeparateFromTheSaveFile()
    {
        using var dir = new TempDirectory();
        var paths = G4.PathsIn(dir);

        Assert.NotEqual(paths.SavePath, paths.ChroniclePath);
        Assert.Equal("chronicle.jsonl", Path.GetFileName(paths.ChroniclePath));
        Assert.Equal("save.json", Path.GetFileName(paths.SavePath));
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"), paths: paths);
        rig.Open("A", G4.T0 + G4.Sec);
        Assert.True(File.Exists(paths.ChroniclePath));
        Assert.False(File.Exists(paths.SavePath));
    }

    [Fact]
    public void TA11_3_AccumulatedLogSurvivesRestart_NewInstanceAppends_NothingIsRewritten()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var first = new Chronicle(Fx.Defaults, G4.Save(), path);
        first.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None);
        first.Record(ChronicleType.Recruit, G4.T0 + 1, "hatsune_miku", None);
        byte[] before = File.ReadAllBytes(path);

        var second = new Chronicle(Fx.Defaults, G4.Save(), path);
        second.Record(ChronicleType.DormUpgrade, G4.T0 + 2, null, new Dictionary<string, object> { ["grade"] = 2 });

        byte[] after = File.ReadAllBytes(path);
        Assert.True(after.Length > before.Length);
        Assert.True(after.Take(before.Length).SequenceEqual(before));
        Assert.Equal(new[] { "join", "recruit", "dorm_upgrade" }, G4.Types(path));
    }

    [Fact]
    public void TA11_3_RestartOfTheWholeEngine_KeepsEarlierLines_AndCrashReplayDoesNotDuplicate()
    {
        using var dir = new TempDirectory();
        Paths paths = G4.PathsIn(dir);
        SaveModel save = G4.Save(0, "hatsune_miku");
        using (var rig = new G4Rig(save, paths: paths))
        {
            rig.Open("A", G4.T0 + G4.Sec);
        }

        // A second Engine over the same paths: the same session_start key (sid|type|ts) is ignored when replayed.
        var chronicle = new Chronicle(Fx.Defaults, save, paths.ChroniclePath);
        chronicle.Record(ChronicleType.SessionStart, G4.T0 + G4.Sec, "hatsune_miku", new Dictionary<string, object> { [Chronicle.ParamSid] = "A" });
        chronicle.Record(ChronicleType.SessionEnd, G4.T0 + (2 * G4.Sec), "hatsune_miku", new Dictionary<string, object> { [Chronicle.ParamSid] = "A" });

        Assert.Equal(new[] { "session_start", "session_end" }, G4.Types(paths.ChroniclePath));
        Assert.Equal(new[] { Template("session_end").Replace("{char}", MikuName, StringComparison.Ordinal) }, chronicle.Subtitles.Pending);
    }

    [Fact]
    public void TA11_3_Rotation_MovesTheFileAside_NeverDeletesAnyLine()
    {
        GameData data = Fx.Defaults with { Chronicle = Fx.Defaults.Chronicle with { RotateBytes = 400 } };
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(data, G4.Save(), path);

        for (int i = 0; i < 12; i++)
        {
            chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + (i * 1_000), null, new Dictionary<string, object> { ["grade"] = i + 2 });
        }

        string[] files = Directory.GetFiles(dir.Path, "chronicle*.jsonl");
        Assert.True(files.Length >= 2);
        int total = files.Sum(f => File.ReadAllLines(f).Count(l => l.Length > 0));
        Assert.Equal(12, total);
        var grades = files.SelectMany(G4.Lines).Select(l => l.GetProperty("params").GetProperty("grade").GetInt32()).OrderBy(g => g).ToList();
        Assert.Equal(Enumerable.Range(2, 12), grades);
    }

    [Fact]
    public void TA11_9_LineGameDay_IsFloorOfElapsedDaysPlusOne_FromTheEventTime()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);
        long dayMs = Fx.Defaults.Timing.GameDayHours * G4.Hour;

        chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + dayMs - 1, null, new Dictionary<string, object> { ["grade"] = 2 });
        chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + dayMs, null, new Dictionary<string, object> { ["grade"] = 3 });
        chronicle.Record(ChronicleType.DormUpgrade, G4.T0 - G4.Hour, null, new Dictionary<string, object> { ["grade"] = 4 });

        Assert.Equal(new long[] { 1, 2, 1 }, G4.Lines(path).Select(l => l.GetProperty("day").GetInt64()));
    }

    [Fact]
    public void Baseline7_AppendIoFailure_IsLoggedAndSwallowed_ForAnUnwritablePath()
    {
        using var logDir = new TempDirectory();
        AppLog.Init(logDir.Combine("logs"), new FakeClock(G4.T0));
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        Directory.CreateDirectory(path); // a directory where the file should be: open for append fails
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);

        Exception? thrown = Record.Exception(() => chronicle.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None));

        Assert.Null(thrown);
        string log = File.ReadAllText(Path.Combine(logDir.Path, "logs", AppLog.FileName));
        Assert.Contains("Chronicle append failed", log, StringComparison.Ordinal);
        Assert.DoesNotContain(dir.Path, log, StringComparison.OrdinalIgnoreCase); // CODING_GUIDE 5/6: no paths in the log
    }

    [Fact]
    public void Baseline7_AppendIoFailure_FromALockedFile_IsSwallowed_AndTheNextEventWritesAfterTheLockIsGone()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        File.WriteAllText(path, string.Empty);
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(Record.Exception(() => chronicle.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None)));
        }

        chronicle.Record(ChronicleType.Recruit, G4.T0 + 1, "hatsune_miku", None);
        Assert.Contains("recruit", G4.Types(path));
    }

    [Fact]
    public void Baseline7_UnreadableTailAtStartup_StartsWithoutThrowing_AndTheNewLineIsAppended()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        File.WriteAllText(path, "{\"key\":\"x|join|1\"}\n{ torn line\n", new UTF8Encoding(false));

        Chronicle? chronicle = null;
        Assert.Null(Record.Exception(() => chronicle = new Chronicle(Fx.Defaults, G4.Save(), path)));
        chronicle!.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None);

        string[] all = File.ReadAllLines(path);
        Assert.Equal(3, all.Length);
        Assert.Equal("join", JsonDocument.Parse(all[^1]).RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void Observation_TornLastLineWithoutNewline_NextRecordShouldStartOnItsOwnLine()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        File.WriteAllText(path, "{\"key\":\"x|join|1\"}\n{ torn line", new UTF8Encoding(false));
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);

        chronicle.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None);

        string[] raw = File.ReadAllLines(path);
        Assert.Equal(3, raw.Length);
        Assert.Equal("{\"key\":\"x|join|1\"}", raw[0]);
        Assert.Equal("{ torn line", raw[1]);
        Assert.Equal("join", G4.Lines(path).Last().GetProperty("type").GetString());
    }

    [Fact]
    public void TA11_8_SubtitlesShowOneAtATime_ForTheDataDisplaySeconds_AndAllLinesAreLogged()
    {
        Assert.Equal(4, Fx.Defaults.Chronicle.Subtitle.DisplaySec);
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);
        for (int i = 0; i < 3; i++)
        {
            chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + i, null, new Dictionary<string, object> { ["grade"] = i + 2 });
        }

        IReadOnlyList<string> texts = chronicle.Subtitles.Pending.ToList();
        chronicle.Subtitles.Tick(10_000);
        Assert.Equal(texts[0], chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(13_999);
        Assert.Equal(texts[0], chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(14_000);
        Assert.Equal(texts[1], chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(17_999);
        Assert.Equal(texts[1], chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(18_000);
        Assert.Equal(texts[2], chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(22_000);
        Assert.Null(chronicle.Subtitles.Current);
        Assert.Equal(3, G4.Lines(path).Count);
    }

    [Fact]
    public void TA11_8_DisplaySecondsComeFromData()
    {
        GameData data = Fx.Defaults with { Chronicle = Fx.Defaults.Chronicle with { Subtitle = Fx.Defaults.Chronicle.Subtitle with { DisplaySec = 9 } } };
        using var dir = new TempDirectory();
        var chronicle = new Chronicle(data, G4.Save(), dir.Combine("chronicle.jsonl"));
        chronicle.Record(ChronicleType.Join, G4.T0, "hatsune_miku", None);
        chronicle.Record(ChronicleType.Recruit, G4.T0 + 1, "hatsune_miku", None);
        string first = chronicle.Subtitles.Current!;

        chronicle.Subtitles.Tick(0);
        chronicle.Subtitles.Tick(8_999);
        Assert.Equal(first, chronicle.Subtitles.Current);
        chronicle.Subtitles.Tick(9_000);
        Assert.NotEqual(first, chronicle.Subtitles.Current);
    }

    [Theory]
    [InlineData(5, 5, 0)]
    [InlineData(6, 4, 2)]
    [InlineData(9, 4, 5)]
    public void TA11_9_QueueOverflow_MergesIntoOneMoreEntry_AndTheLogKeepsEveryLine(int events, int shown, int more)
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("chronicle.jsonl");
        var chronicle = new Chronicle(Fx.Defaults, G4.Save(), path);

        for (int i = 0; i < events; i++)
        {
            chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + i, null, new Dictionary<string, object> { ["grade"] = i + 2 });
        }

        IReadOnlyList<string> pending = chronicle.Subtitles.Pending;
        Assert.Equal(events, G4.Lines(path).Count);
        Assert.Equal(Fx.Defaults.Chronicle.Subtitle.QueueMax, pending.Count);
        string expectedMore = G4.Str(Fx.Defaults.Chronicle.Subtitle.MoreKey).Replace("{count}", more.ToString(), StringComparison.Ordinal);
        if (more == 0)
        {
            Assert.DoesNotContain(expectedMore, pending);
        }
        else
        {
            Assert.Equal(expectedMore, pending[^1]);
        }

        Assert.Equal(shown, pending.Count(t => t.Contains("등급", StringComparison.Ordinal)));
    }

    [Fact]
    public void TA11_9_QueueMaxComesFromData()
    {
        GameData data = Fx.Defaults with { Chronicle = Fx.Defaults.Chronicle with { Subtitle = Fx.Defaults.Chronicle.Subtitle with { QueueMax = 2 } } };
        using var dir = new TempDirectory();
        var chronicle = new Chronicle(data, G4.Save(), dir.Combine("chronicle.jsonl"));

        for (int i = 0; i < 4; i++)
        {
            chronicle.Record(ChronicleType.DormUpgrade, G4.T0 + i, null, new Dictionary<string, object> { ["grade"] = i + 2 });
        }

        Assert.Equal(2, chronicle.Subtitles.Pending.Count);
        Assert.Equal(G4.Str("subtitle.more").Replace("{count}", "3", StringComparison.Ordinal), chronicle.Subtitles.Pending[1]);
    }

    [Fact]
    public void Eligibility_MainUnitOnly_RealCharacterOnly_ThreeKinds()
    {
        var real = new Assignment("A", "hatsune_miku", 0, 1, null);
        var nul = new Assignment("A", null, 0, 1, null);
        foreach (ChangeKind kind in Enum.GetValues<ChangeKind>())
        {
            bool recordable = kind is ChangeKind.Opened or ChangeKind.Closed or ChangeKind.FirstWait;
            Assert.Equal(recordable, ChronicleRules.ChronicleEligible(new SessionChange(kind, "A", null, 1), real));
            Assert.False(ChronicleRules.ChronicleEligible(new SessionChange(kind, "A", "sub1", 1), real)); // sub-agent
            Assert.False(ChronicleRules.ChronicleEligible(new SessionChange(kind, "A", null, 1), nul)); // null character
            Assert.False(ChronicleRules.ChronicleEligible(new SessionChange(kind, "A", null, 1), null)); // no assignment
        }
    }

    [Fact]
    public void Eligibility_RoundFlags_StartOncePerRound_EndOnlyAfterStart_FirstWaitOncePerRound()
    {
        var a = new Assignment("A", "hatsune_miku", 0, 2, null);
        var opened = new SessionChange(ChangeKind.Opened, "A", null, 1);
        var closed = new SessionChange(ChangeKind.Closed, "A", null, 1);
        var wait = new SessionChange(ChangeKind.FirstWait, "A", null, 1);
        SessionLink Link(int seq, bool start, bool firstWait, string charId = "hatsune_miku") => new(charId, seq, 0, null, start, firstWait, "k");

        Assert.True(ChronicleRules.ChronicleEligible(opened, a, null));
        Assert.True(ChronicleRules.ChronicleEligible(opened, a, Link(2, false, false)));
        Assert.False(ChronicleRules.ChronicleEligible(opened, a, Link(2, true, false)));
        Assert.True(ChronicleRules.ChronicleEligible(opened, a, Link(1, true, true))); // another round counts as absent

        Assert.False(ChronicleRules.ChronicleEligible(closed, a, null));
        Assert.False(ChronicleRules.ChronicleEligible(closed, a, Link(2, false, false)));
        Assert.True(ChronicleRules.ChronicleEligible(closed, a, Link(2, true, false)));
        Assert.False(ChronicleRules.ChronicleEligible(closed, a, Link(1, true, false))); // start belonged to an earlier round
        Assert.False(ChronicleRules.ChronicleEligible(closed, a, Link(2, true, false, "kagamine_rin"))); // link of another character

        Assert.True(ChronicleRules.ChronicleEligible(wait, a, null));
        Assert.True(ChronicleRules.ChronicleEligible(wait, a, Link(2, true, false)));
        Assert.False(ChronicleRules.ChronicleEligible(wait, a, Link(2, true, true)));
        Assert.True(ChronicleRules.ChronicleEligible(wait, a, Link(1, true, true)));
    }

    [Fact]
    public void TA11_6_SubAgentStartAndStop_AreNotRecorded_OnlyTheMainSessionIs()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Event("SubagentStart", "A", G4.T0 + (2 * G4.Sec), aid: "sub1");
        rig.Event("SubagentStop", "A", G4.T0 + (3 * G4.Sec), aid: "sub1");
        Assert.Equal(new[] { "session_start" }, rig.ChronicleTypes());

        rig.Event("SessionEnd", "A", G4.T0 + (4 * G4.Sec));

        Assert.Equal(new[] { "session_start", "session_end" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_5_EventsOutsideTheList_AreNotRecorded_PermissionBoredAndTurnEndWriteNothing()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Event("Stop", "A", G4.T0 + (2 * G4.Sec));
        rig.Engine.Tick(G4.T0 + (2 * G4.Hour), 2 * G4.Hour); // humming/bored transitions over time
        rig.Engine.Command(new Command("talk", CharId: "hatsune_miku"));
        rig.Engine.Command(new Command("favorite", CharId: "hatsune_miku"));

        Assert.All(rig.ChronicleTypes(), t => Assert.Contains(t, new[]
        {
            "join", "recruit", "dorm_upgrade", "furniture_buy", "affection_stage_up", "session_start", "session_end", "first_wait",
            "absence_summary", "rename",
        }));
        Assert.Equal(new[] { "session_start" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_11_NullCharacterSession_RecordsNeitherStartNorEndNorFirstWait()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Open("B", G4.T0 + (2 * G4.Sec), @"D:\repo\beta");
        rig.Event("PermissionRequest", "B", G4.T0 + (3 * G4.Sec), tool: "Bash");
        rig.Event("SessionEnd", "B", G4.T0 + (4 * G4.Sec));

        Assert.Equal(new[] { "session_start" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_10_NullSessionReplacedByARealCharacter_RecordsSessionStartAtTheReplacement()
    {
        using var rig = new G4Rig(G4.Save(100_000, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Open("B", G4.T0 + (2 * G4.Sec), @"D:\repo\beta");
        long at = G4.T0 + (10 * G4.Sec);
        rig.Engine.Tick(at, 10 * G4.Sec);

        TxResult recruit = rig.Engine.Command(new Command("recruit", TargetId: "kagamine_rin"));

        Assert.True(recruit.Ok);
        JsonElement start = G4.Lines(rig.ChroniclePath).Last(l => l.GetProperty("type").GetString() == "session_start");
        Assert.Equal("kagamine_rin", start.GetProperty("char").GetString());
        Assert.Equal(at, start.GetProperty("ts").GetInt64());
        Assert.Equal(new[] { "session_start", "recruit", "session_start" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_12_SameSessionIdReopenedAfterClose_RecordsSessionStartAgain_AndFirstWaitAgain()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Event("PermissionRequest", "A", G4.T0 + (2 * G4.Sec), tool: "Bash");
        rig.Event("PermissionRequest", "A", G4.T0 + (3 * G4.Sec), tool: "Bash");
        rig.Event("SessionEnd", "A", G4.T0 + (4 * G4.Sec));

        rig.Open("A", G4.T0 + (5 * G4.Sec));
        rig.Event("PermissionRequest", "A", G4.T0 + (6 * G4.Sec), tool: "Bash");

        Assert.Equal(new[] { "session_start", "first_wait", "session_end", "session_start", "first_wait" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_17_FirstWait_OncePerRound_OnlyForARealCharacter()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        for (int i = 2; i < 8; i++)
        {
            rig.Event(i % 2 == 0 ? "PermissionRequest" : "PostToolUse", "A", G4.T0 + (i * G4.Sec), tool: "Bash");
        }

        Assert.Equal(new[] { "session_start", "first_wait" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_16_Join_OnlyAtOnboarding_ThenRecruitNeverJoin()
    {
        var save = new SaveModel();
        using var rig = new G4Rig(save);
        rig.Engine.CompleteOnboarding(G4.T0);
        rig.Engine.CompleteOnboarding(G4.T0 + 1);
        Assert.Equal(new[] { "join" }, rig.ChronicleTypes());
        Assert.Equal(new[] { "hatsune_miku" }, G4.Lines(rig.ChroniclePath).Select(l => l.GetProperty("char").GetString()));

        save.Economy.Balance = 100_000;
        Assert.True(rig.Engine.Command(new Command("recruit", TargetId: "kagamine_rin")).Ok);

        Assert.Equal(new[] { "join", "recruit" }, rig.ChronicleTypes());
    }

    [Fact]
    public void TA11_1_ShopPurchaseAndFavorite_RecordFurnitureBuy_FavoriteAloneRecordsNothing()
    {
        using var rig = new G4Rig(G4.Save(5_000, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);

        Assert.True(rig.Engine.Command(new Command("buy_furniture", TargetId: "sofa")).Ok);
        Assert.True(rig.Engine.Command(new Command("favorite", CharId: "hatsune_miku")).Ok);

        JsonElement line = Assert.Single(G4.Lines(rig.ChroniclePath));
        Assert.Equal("furniture_buy", line.GetProperty("type").GetString());
        Assert.Equal("sofa", line.GetProperty("params").GetProperty("furniture").GetString());
        Assert.Equal(Template("furniture_buy").Replace("{furniture}", G4.Str("furniture.sofa.name"), StringComparison.Ordinal),
                     line.GetProperty("text").GetString());
    }

    [Fact]
    public void R12_LinesNeverContainTheFolderPathOrSessionId()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("SECRET-SID-1", G4.T0 + G4.Sec, @"C:\Users\someone\secret-project");
        rig.Event("PermissionRequest", "SECRET-SID-1", G4.T0 + (2 * G4.Sec), tool: "Bash");
        rig.Event("SessionEnd", "SECRET-SID-1", G4.T0 + (3 * G4.Sec));

        string all = File.ReadAllText(rig.ChroniclePath);

        Assert.DoesNotContain("secret-project", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("someone", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(G4.Lines(rig.ChroniclePath), l => l.GetProperty("params").EnumerateObject().Any(p => p.Name == Chronicle.ParamSid));
    }

    [Fact]
    public void TA11_14_Catchup_StartedAndEndedWhileOff_IsOneAbsenceSummary_NoIndividualStartEnd()
    {
        using var dir = new TempDirectory();
        Paths paths = G4.PathsIn(dir);
        SaveModel save = G4.Save(0, "hatsune_miku");
        var events = new G4Events();
        events.Pending.Add(G4.Ev("UserPromptSubmit", "OFF1", G4.T0 + G4.Hour, cwd: @"C:\work\alpha"));
        events.Pending.Add(G4.Ev("SessionEnd", "OFF1", G4.T0 + (2 * G4.Hour)));
        events.Pending.Add(G4.Ev("UserPromptSubmit", "OFF2", G4.T0 + (3 * G4.Hour), cwd: @"C:\work\beta"));
        events.Pending.Add(G4.Ev("SessionEnd", "OFF2", G4.T0 + (4 * G4.Hour)));
        using var rig = new G4Rig(save, paths: paths, events: events);

        rig.Engine.Startup(G4.T0 + (6 * G4.Hour));

        JsonElement only = Assert.Single(G4.Lines(rig.ChroniclePath));
        Assert.Equal("absence_summary", only.GetProperty("type").GetString());
        Assert.Equal(2, only.GetProperty("params").GetProperty("count").GetInt32());
    }

    [Fact]
    public void TA11_15_Catchup_SessionStartedBeforeShutdownAndEndedWhileOff_RecordsSessionEndAtItsOwnTime()
    {
        using var dir = new TempDirectory();
        Paths paths = G4.PathsIn(dir);
        SaveModel save = G4.Save(0, "hatsune_miku");
        using (var first = new G4Rig(save, paths: paths))
        {
            first.Engine.Tick(G4.T0, 0);
            first.Open("A", G4.T0 + (11 * G4.Hour));
        }

        // Started 11 h in, ended 13 h in (day 2; under the 3 h off-duty threshold so the explicit end event is the close).
        long endTs = G4.T0 + (13 * G4.Hour);
        var events = new G4Events();
        events.Replay.Add(G4.Ev("UserPromptSubmit", "A", G4.T0 + (11 * G4.Hour), cwd: @"C:\work\alpha"));
        events.Pending.Add(G4.Ev("SessionEnd", "A", endTs));
        save.Ingest.EventCursor = events.Cursor; // the state-only replay runs only up to a saved cursor
        using var rig = new G4Rig(save, paths: paths, events: events);

        rig.Engine.Startup(G4.T0 + (20 * G4.Hour));

        List<JsonElement> lines = G4.Lines(paths.ChroniclePath);
        JsonElement end = lines.Single(l => l.GetProperty("type").GetString() == "session_end");
        Assert.Equal(endTs, end.GetProperty("ts").GetInt64());
        Assert.Equal(2, end.GetProperty("day").GetInt64());
        Assert.Equal(new[] { "session_start", "session_end" }, G4.Types(paths.ChroniclePath));
        Assert.DoesNotContain("absence_summary", lines.Select(l => l.GetProperty("type").GetString()));
    }

    [Fact]
    public void TA11_7_NoChronicleViewUiAndNoDashboardInTheApp()
    {
        // Static scan: no window/xaml for the chronicle view and no dashboard in the app project (1st release).
        string app = Path.Combine(Fx.RepoRoot(), "src", "AgentView.App");
        var files = Directory.EnumerateFiles(app, "*.*", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(p => p.EndsWith(".xaml", StringComparison.Ordinal) || p.EndsWith(".cs", StringComparison.Ordinal))
            .ToList();

        Assert.DoesNotContain(files, p => Path.GetFileName(p).Contains("Chronicle", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(files, p => Path.GetFileName(p).Contains("Dashboard", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(files.Where(p => p.EndsWith(".xaml", StringComparison.Ordinal)),
                              p => File.ReadAllText(p).Contains("chronicle", StringComparison.OrdinalIgnoreCase));
    }
}
