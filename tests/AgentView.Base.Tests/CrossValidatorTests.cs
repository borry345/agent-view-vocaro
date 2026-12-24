using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Types;
using AgentView.Data;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>R13 cross validation on typed data (TA4-1, TA17-2, R13 items "_basic").</summary>
public sealed class CrossValidatorTests
{
    private static readonly GameData Data = TestSupport.Defaults();

    private static DataIssue Only(GameData data)
    {
        return Assert.Single(CrossValidator.Validate(data));
    }

    [Fact]
    public void Defaults_PassCrossValidation_TA20_3()
    {
        Assert.Empty(CrossValidator.Validate(Data));
    }

    [Fact]
    public void Items_BasicRow_IsRejected()
    {
        var items = Data.Items.Items.Append(new ItemDef("_basic", "item.baguette.name", 50, "items/basic.png")).ToList();
        DataIssue issue = Only(Data with { Items = Data.Items with { Items = items } });
        Assert.Equal(new DataIssue(DataFiles.Items, "/items/3/id", null), issue);
    }

    [Fact]
    public void Characters_DuplicateId_TA4_1()
    {
        var chars = Data.Characters.Characters.ToList();
        chars[1] = chars[1] with { Id = "hatsune_miku" };
        DataIssue issue = CrossValidator.Validate(Data with { Characters = Data.Characters with { Characters = chars } }).First();
        Assert.Equal(new DataIssue(DataFiles.Characters, "/characters/1/id", null), issue);
    }

    [Fact]
    public void Characters_DefaultSkinMissing_TA4_1()
    {
        var chars = Data.Characters.Characters.ToList();
        chars[0] = chars[0] with { DefaultSkin = "summer" };
        DataIssue issue = Only(Data with { Characters = Data.Characters with { Characters = chars } });
        Assert.Equal(new DataIssue(DataFiles.Characters, "/characters/0/default_skin", null), issue);
    }

    [Fact]
    public void Characters_CreditGroupMissing_TA4_1()
    {
        var chars = Data.Characters.Characters.ToList();
        chars[6] = chars[6] with { CreditGroup = "unknown_holder" };
        DataIssue issue = Only(Data with { Characters = Data.Characters with { Characters = chars } });
        Assert.Equal(new DataIssue(DataFiles.Characters, "/characters/6/credit_group", DataFiles.Credits), issue);
    }

    [Fact]
    public void Credits_GroupWithoutCharacter_IsReportedWithPeer()
    {
        var groups = Data.Credits.Groups.ToList();
        groups[0] = groups[0] with { Characters = groups[0].Characters.Where(c => c != "kagamine_rin").ToList() };
        DataIssue issue = Only(Data with { Credits = Data.Credits with { Groups = groups } });
        Assert.Equal(new DataIssue(DataFiles.Characters, "/characters/1/credit_group", DataFiles.Credits), issue);
    }

    [Fact]
    public void Timing_HummingNotShorterThanT()
    {
        DataIssue issue = Only(Data with { Timing = Data.Timing with { HummingMin = 180 } });
        Assert.Equal(new DataIssue(DataFiles.Timing, "/humming_min", null), issue);
    }

    [Fact]
    public void Timing_TNotShorterThanRetention()
    {
        DataIssue issue = Only(Data with { Timing = Data.Timing with { OffDutyThresholdMin = 7 * 24 * 60 } });
        Assert.Equal(new DataIssue(DataFiles.Timing, "/off_duty_threshold_min", null), issue);
    }

    [Fact]
    public void Timing_DedupeWindowBelowOneDay()
    {
        DataIssue issue = Only(Data with { Timing = Data.Timing with { Ingest = Data.Timing.Ingest with { DedupeWindowDays = 0 } } });
        Assert.Equal(new DataIssue(DataFiles.Timing, "/ingest/dedupe_window_days", null), issue);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Timing_DetectionPollOutsideTwoToFive_TA17_2(int seconds)
    {
        PollConfig poll = Data.Timing.Poll;
        Assert.Equal("/poll/events_sec", Only(Data with { Timing = Data.Timing with { Poll = poll with { EventsSec = seconds } } }).FirstErrorPath);
        Assert.Equal("/poll/transcripts_sec", Only(Data with { Timing = Data.Timing with { Poll = poll with { TranscriptsSec = seconds } } }).FirstErrorPath);
        Assert.Equal("/poll/dir_mtime_sec", Only(Data with { Timing = Data.Timing with { Poll = poll with { DirMtimeSec = seconds } } }).FirstErrorPath);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Timing_DetectionPollBoundaries_Pass(int seconds)
    {
        PollConfig poll = Data.Timing.Poll with { EventsSec = seconds, TranscriptsSec = seconds, DirMtimeSec = seconds };
        Assert.Empty(CrossValidator.Validate(Data with { Timing = Data.Timing with { Poll = poll } }));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Affection_PetHighStageMinWithinStageCount(int value, bool valid)
    {
        IReadOnlyList<DataIssue> issues = CrossValidator.Validate(Data with { Affection = Data.Affection with { PetHighStageMin = value } });
        if (valid)
        {
            Assert.Empty(issues);
        }
        else
        {
            Assert.Equal(new DataIssue(DataFiles.Affection, "/pet_high_stage_min", null), Assert.Single(issues));
        }
    }

    [Fact]
    public void Affection_ThresholdsMustIncrease()
    {
        var thresholds = new List<double> { 0, 100, 100, 600, 1000, 1500 };
        DataIssue issue = Only(Data with { Affection = Data.Affection with { StageThresholds = thresholds } });
        Assert.Equal("/stage_thresholds/2", issue.FirstErrorPath);
    }

    [Fact]
    public void Economy_CostBandsMustBeContiguous()
    {
        var bands = new List<CostBand> { new(2, 2, 0), new(4, 5, 1500), new(6, 10, 4000) };
        DataIssue issue = Only(Data with { Economy = Data.Economy with { Recruit = Data.Economy.Recruit with { CostBands = bands } } });
        Assert.Equal(new DataIssue(DataFiles.Economy, "/recruit/cost_bands/1", null), issue);
    }

    [Fact]
    public void Dorm_FirstGradeCapAtLeastTwo_AndNonDecreasing()
    {
        var grades = Data.Dorm.Grades.ToList();
        grades[0] = grades[0] with { CharCap = 1 };
        Assert.Equal("/grades/0/char_cap", Only(Data with { Dorm = Data.Dorm with { Grades = grades } }).FirstErrorPath);

        grades = Data.Dorm.Grades.ToList();
        grades[3] = grades[3] with { CharCap = 3 };
        Assert.Equal("/grades/3/char_cap", Only(Data with { Dorm = Data.Dorm with { Grades = grades } }).FirstErrorPath);
    }

    [Fact]
    public void Strings_ReferencedKeyMissing_ReportsReferencingFileWithPeer()
    {
        var strings = Data.Strings.Strings.Where(kv => kv.Key != "item.negi.name").ToDictionary(kv => kv.Key, kv => kv.Value);
        DataIssue issue = Only(Data with { Strings = Data.Strings with { Strings = strings } });
        Assert.Equal(new DataIssue(DataFiles.Items, "/items/2/name_key", DataFiles.Strings), issue);
    }

    [Fact]
    public void Strings_RequiredStateNameMissing()
    {
        var strings = Data.Strings.Strings.Where(kv => kv.Key != "state.bored").ToDictionary(kv => kv.Key, kv => kv.Value);
        Assert.Equal(new DataIssue(DataFiles.Strings, "/strings/state.bored", null), Only(Data with { Strings = Data.Strings with { Strings = strings } }));
    }

    private static GameData WithChatterLine(int index, ChatterLine line)
    {
        var lines = Data.Chatter.Lines.ToList();
        lines[index] = line;
        return Data with { Chatter = Data.Chatter with { Lines = lines } };
    }

    [Fact]
    public void Chatter_UnknownEmote_ReportsEmotesPeer_F10()
    {
        ChatterLine line = Data.Chatter.Lines[0];
        Assert.Equal(new DataIssue(DataFiles.Chatter, "/lines/0/icon", DataFiles.Emotes), Only(WithChatterLine(0, line with { Icon = "zzz" })));
        Assert.Equal(new DataIssue(DataFiles.Chatter, "/lines/0/reply/1", DataFiles.Emotes),
            Only(WithChatterLine(0, line with { Reply = new[] { "smile", "zzz" } })));
    }

    [Fact]
    public void Chatter_OnlyASoloLineGoesWithoutAReply_F10()
    {
        var missing = new DataIssue(DataFiles.Chatter, "/lines/0/reply", null);
        ChatterLine line = Data.Chatter.Lines[0];
        Assert.Equal(missing, Only(WithChatterLine(0, line with { Reply = null })));
        Assert.Equal(missing, Only(WithChatterLine(0, line with { Reply = Array.Empty<string>() })));

        int solo = Data.Chatter.Lines.Count - 1;
        Assert.Equal(new DataIssue(DataFiles.Chatter, "/lines/" + solo + "/reply", null),
            Only(WithChatterLine(solo, Data.Chatter.Lines[solo] with { Reply = new[] { "smile" } })));
    }

    [Fact]
    public void Dialogue_UnknownEmote_ReportsEmotesPeer_F9()
    {
        var lines = Data.Dialogue.Sets["default"].ToList();
        lines[2] = lines[2] with { Icons = new[] { "grin", "zzz" } };
        var sets = new Dictionary<string, IReadOnlyList<DialogueLine>> { ["default"] = lines };
        Assert.Equal(new DataIssue(DataFiles.Dialogue, "/sets/default/2/icons/1", DataFiles.Emotes),
            Only(Data with { Dialogue = Data.Dialogue with { Sets = sets } }));
    }

    [Fact]
    public void Poses_FallbackCycle_IsRejected()
    {
        var fallback = Data.Poses.Fallback.ToDictionary(kv => kv.Key, kv => kv.Value);
        fallback["sit"] = "hum";
        IReadOnlyList<DataIssue> issues = CrossValidator.Validate(Data with { Poses = Data.Poses with { Fallback = fallback } });
        Assert.Contains(new DataIssue(DataFiles.Poses, "/fallback/sit", null), issues);
    }

    [Fact]
    public void Furniture_UnknownPose_ReportsPosesPeer()
    {
        var rows = Data.Furniture.Furniture.ToList();
        rows[3] = rows[3] with { Pose = "lounge" };
        Assert.Equal(new DataIssue(DataFiles.Furniture, "/furniture/3/pose", DataFiles.Poses), Only(Data with { Furniture = Data.Furniture with { Furniture = rows } }));
    }

    [Fact]
    public void Ui_DefaultSortMustBeListed()
    {
        Assert.Equal("/default_sort", Only(Data with { Ui = Data.Ui with { DefaultSort = "random" } }).FirstErrorPath);
    }
}
