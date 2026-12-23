using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class ChronicleRulesTests
{
    private static readonly Assignment Real = new("s", "hatsune_miku", Fx.T0, 2, null);
    private static readonly Assignment NullChar = new("s", null, Fx.T0, 1, null);

    private static SessionChange Change(ChangeKind kind, string? aid = null) => new(kind, "s", aid, Fx.T0);

    [Fact]
    public void NullCharacter_NeverEligible_TA11_2()
    {
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.Opened), NullChar));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.Closed), NullChar));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.FirstWait), NullChar));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.Opened), null));
    }

    [Fact]
    public void MainOnly_RealOnly_SessionKindsOnly()
    {
        Assert.True(ChronicleRules.ChronicleEligible(Change(ChangeKind.Opened), Real));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.FirstWait, "a1"), Real));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.TurnEnd), Real));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.UnitAdded, "a1"), Real));
    }

    [Fact]
    public void WithLink_EndNeedsRecordedStart_FirstWaitOncePerAssignSeq()
    {
        var fresh = new SessionLink("hatsune_miku", 2, Fx.T0, null, false, false, "c:\\w");
        var started = fresh with { StartRecorded = true };
        var waited = started with { FirstWaitRecorded = true };
        var oldRound = waited with { AssignSeq = 1 };

        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.Closed), Real, fresh));
        Assert.True(ChronicleRules.ChronicleEligible(Change(ChangeKind.Closed), Real, started));
        Assert.True(ChronicleRules.ChronicleEligible(Change(ChangeKind.FirstWait), Real, started));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.FirstWait), Real, waited));
        Assert.True(ChronicleRules.ChronicleEligible(Change(ChangeKind.FirstWait), Real, oldRound));
        Assert.False(ChronicleRules.ChronicleEligible(Change(ChangeKind.Opened), Real, started));
        Assert.True(ChronicleRules.ChronicleEligible(Change(ChangeKind.Opened), Real, oldRound));
    }
}
