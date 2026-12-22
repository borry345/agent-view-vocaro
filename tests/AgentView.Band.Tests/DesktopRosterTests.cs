using System.Linq;
using AgentView.Core.Desktop;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>TA23-4: which characters are on the desktop and in what situation, from the cards of the bar.</summary>
public sealed class DesktopRosterTests
{
    private static SessionCard Null(string sid, UnitState state) => Card(sid, state, isNull: true, charId: null) with { Calling = state is UnitState.Asking or UnitState.Permission };

    [Fact]
    public void Temporary_actor_only_while_an_unassigned_session_calls()
    {
        Assert.Empty(ActorRoster.From(new[] { Null("s1", UnitState.Working) }));
        ActorInput a = Assert.Single(ActorRoster.From(new[] { Null("s1", UnitState.Asking) }));
        Assert.Equal(("sid:s1", (string?)null, Situation.Asking), (a.Key, a.CharId, a.Situation));
    }

    [Fact]
    public void A_cheer_from_the_desktop_goes_to_the_main_unit_of_the_session()
    {
        BandModel model = Model() with { Assignments = new[] { new Assignment("s1", "mikku", 0, 3, null) } };
        Command? cheer = DesktopCommands.Cheer(model, "s1");
        Assert.Equal((AgentView.Core.Game.CommandKinds.Cheer, "s1#m3"), (cheer!.Kind, cheer.TargetId));
        Assert.Null(DesktopCommands.Cheer(model, "s2"));
    }

    [Fact]
    public void Permission_wins_over_working_for_one_character()
    {
        ActorInput a = Assert.Single(ActorRoster.From(new[] { Card("s1", UnitState.Working), Card("s2", UnitState.Permission) with { HostPid = 7 } }));
        Assert.Equal(("mikku", Situation.Permission, "s2", (int?)7), (a.Key, a.Situation, a.Sid, a.HostPid));
    }

    [Theory]
    [InlineData(UnitState.Working, Situation.Working)]
    [InlineData(UnitState.Asking, Situation.Asking)]
    [InlineData(UnitState.Humming, Situation.Rest)]
    [InlineData(UnitState.Bored, Situation.Rest)]
    [InlineData(UnitState.OffDuty, Situation.Rest)]
    public void Card_state_gives_the_situation(UnitState state, Situation expected) =>
        Assert.Equal(expected, ActorRoster.From(new[] { Card("s1", state) }).Single().Situation);

    [Fact]
    public void Resting_card_and_completion_effect()
    {
        Assert.Equal(Situation.Rest, ActorRoster.From(new[] { Card(null, null) }).Single().Situation);
        SessionCard done = Card("s1", UnitState.Humming) with { Effect = new CardEffect("complete", 0, 99, 0) };
        Assert.Equal(Situation.Complete, ActorRoster.From(new[] { done }).Single().Situation);
    }
}
