using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AgentView.Core.Types;
using AgentView.Data;
using AgentView.TestKit;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>Data keys of the summary bar bundle: timing, null tint, band layout and badge rules (F20, TA13-22, TA20-6~8).</summary>
public sealed class BaseDataTests
{
    private static readonly GameData Data = TestSupport.Defaults();

    [Fact]
    public void Timing_CarriesTheBandKeys()
    {
        TimingConfig t = Data.Timing;
        Assert.Equal(10, t.OffDutyCardMin);
        Assert.Equal(15, t.PeekPeriodSec);
        Assert.InRange(t.PeekShowSec, 1, t.PeekPeriodSec - 1);
        Assert.Equal(30, t.ResponseWindowSec);
        Assert.True(t.CompleteEffectSec > 0);
        Assert.True(t.HandshakeWaitSec > t.Poll.EventsSec);
        Assert.True(t.ActivityMatchSec > t.Poll.EventsSec);
        Assert.True(t.Save.RetrySec > 0);
    }

    [Fact]
    public void Timing_WaitsNotAboveTheEventPoll_AreRejected_TA20_8()
    {
        TimingConfig t = Data.Timing;
        DataIssue handshake = Assert.Single(CrossValidator.Validate(Data with { Timing = t with { HandshakeWaitSec = t.Poll.EventsSec } }));
        Assert.Equal("/handshake_wait_sec", handshake.FirstErrorPath);
        DataIssue activity = Assert.Single(CrossValidator.Validate(Data with { Timing = t with { ActivityMatchSec = t.Poll.EventsSec } }));
        Assert.Equal("/activity_match_sec", activity.FirstErrorPath);
        DataIssue peek = Assert.Single(CrossValidator.Validate(Data with { Timing = t with { PeekShowSec = t.PeekPeriodSec } }));
        Assert.Equal("/peek_show_sec", peek.FirstErrorPath);
    }

    [Fact]
    public void NullCharacterTint_IsRequired_TA20_8()
    {
        Assert.StartsWith("#", Data.Characters.NullCharacter.Tint);
        JsonNode doc = DataFiles.ReadDefaultNode(DataFiles.Characters);
        doc["null_character"]!.AsObject().Remove("tint");
        Assert.NotEmpty(SchemaValidator.Validate(DataFiles.Characters, doc));
    }

    [Fact]
    public void Ui_CarriesTheBandLayout()
    {
        BandLayoutConfig layout = Data.Ui.Layout;
        Assert.Equal(70, layout.AvatarSize);
        Assert.Equal(152, layout.CardWidth);
        Assert.True(layout.CardHeight > layout.AvatarSize);
        Assert.True(layout.RowHeight > 0 && layout.HudRowHeight > 0 && layout.BadgeSize > 0 && layout.GaugeWidth > 0);
        Assert.InRange(layout.OffDutyAlpha, 0.1, 0.9);
        Assert.StartsWith("#", layout.GaugeColor);
        Assert.True(Data.Ui.Band!.HandleWidth > 0 && Data.Ui.Band.HandleHeight > 0 && Data.Ui.Band.StowAnimMs > 0);
        Assert.True(Data.Ui.Peek!.SlideMs > 0 && Data.Ui.Peek.MaxBubbleWidth > 0);
        Assert.True(Data.Ui.Drag!.Threshold > 0);
    }

    [Fact]
    public void Badges_DefaultRulesFollowTheFixedPriority_TA13_22()
    {
        string[] expected =
        {
            "badge_permission", "badge_asking", "badge_error", "badge_unplugged", "badge_off_duty", "badge_subagent_wait",
            "badge_working", "badge_complete", "badge_humming", "badge_bored", "badge_idle",
        };
        Assert.Equal(expected, Data.Badges.Rules.Select(r => r.Icon));
        Assert.True(Data.Badges.Rules[^1].When.IsEmpty);
        Assert.All(Data.Badges.Rules, r => Assert.NotEmpty(r.Placeholder));
        Assert.Equal("dot_calling", Data.Badges.Dots["calling"]);
        Assert.Equal(4, Data.Badges.Dots.Count);
    }

    [Fact]
    public void Badges_ConditionOnTheLastRule_FallsBackToTheBuiltin_TA20_6()
    {
        using var temp = new TempDirectory();
        JsonNode doc = DataFiles.ReadDefaultNode(DataFiles.Badges);
        doc["rules"]![0]!["icon"] = "my_permission";
        File.WriteAllText(Path.Combine(temp.Path, DataFiles.Badges), doc.ToJsonString());
        Assert.Equal("my_permission", GameDataLoader.Load(temp.Path).Data.Badges.Rules[0].Icon);

        doc["rules"]![10]!["when"]!["state"] = "bored";
        File.WriteAllText(Path.Combine(temp.Path, DataFiles.Badges), doc.ToJsonString());
        var (data, issues) = GameDataLoader.Load(temp.Path);
        Assert.Equal("badge_permission", data.Badges.Rules[0].Icon);
        Assert.Equal(DataFiles.Badges, Assert.Single(issues).FileName);
    }
}
