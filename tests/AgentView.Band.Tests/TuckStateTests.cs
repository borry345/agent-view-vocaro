using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>R38: tucking away cards; keys are char_id for real characters and sid for null cards; release rules.</summary>
public sealed class TuckStateTests
{
    private static BandCards Members(params SessionCard[] cards) =>
        new(cards, 0, new HudModel(0, 0, 0, 0, false), Members: cards);

    private static SessionCard Calling(SessionCard c) => c with { Calling = true };

    [Fact]
    public void Tuck_and_untuck_report_whether_anything_changed()
    {
        var t = new TuckState();
        Assert.True(t.Tuck("mikku"));
        Assert.False(t.Tuck("mikku"));
        Assert.True(t.Untuck("mikku"));
        Assert.False(t.Untuck("mikku"));
    }

    [Fact]
    public void Clear_releases_everything()
    {
        var t = new TuckState();
        t.Tuck("a");
        t.Tuck("sid1", isNullSid: true);
        t.Clear();
        Assert.Empty(t.Keys);
    }

    [Fact]
    public void Save_round_trip_keeps_chars_and_null_sids_apart()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        t.Tuck("sid1", isNullSid: true);
        TuckState back = TuckState.FromSave(t.ToSave());
        Assert.Equal(new[] { "mikku", "sid1" }, back.Keys.OrderBy(k => k).ToArray());
        SaveTucked s = back.ToSave();
        Assert.Equal(new[] { "mikku" }, s.Chars);
        Assert.Equal(new[] { "sid1" }, s.NullSids);
    }

    [Fact]
    public void PruneNullSids_drops_loaded_null_sids_without_a_card_and_keeps_chars()
    {
        TuckState t = TuckState.FromSave(new SaveTucked { Chars = { "mikku" }, NullSids = { "gone", "s1" } });
        SessionCard open = Card("s1", UnitState.Working, isNull: true);
        Assert.True(t.PruneNullSids(Members(open)));
        Assert.Equal(new[] { "mikku", "s1" }, t.Keys.OrderBy(k => k).ToArray());
        Assert.False(t.PruneNullSids(Members(open)));
    }

    [Fact]
    public void Calling_turning_true_releases()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        SessionCard before = Card("s1", UnitState.Working, charId: "mikku");
        SessionCard after = Calling(Card("s1", UnitState.Asking, charId: "mikku"));
        Assert.Equal(new[] { "mikku" }, t.AutoRelease(Members(before), Members(after)));
        Assert.Empty(t.Keys);
    }

    [Fact]
    public void Staying_calling_does_not_release_again()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        SessionCard c = Calling(Card("s1", UnitState.Asking, charId: "mikku"));
        Assert.Empty(t.AutoRelease(Members(c), Members(c)));
        Assert.Contains("mikku", t.Keys);
    }

    [Fact]
    public void Session_closing_releases_for_both_off_duty_and_gone()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        SessionCard open = Card("s1", UnitState.Working, charId: "mikku");
        Assert.Equal(new[] { "mikku" }, t.AutoRelease(Members(open), Members(Card("s1", UnitState.OffDuty, charId: "mikku"))));

        t.Tuck("mikku");
        Assert.Equal(new[] { "mikku" }, t.AutoRelease(Members(open), Members()));
    }

    [Fact]
    public void Idle_card_getting_a_session_releases()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        SessionCard idle = Card(null, null, charId: "mikku");
        Assert.Equal(new[] { "mikku" }, t.AutoRelease(Members(idle), Members(Card("s1", UnitState.Working, charId: "mikku"))));
    }

    [Fact]
    public void Tucked_idle_card_that_stays_idle_stays_tucked()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        SessionCard idle = Card(null, null, charId: "mikku");
        Assert.Empty(t.AutoRelease(Members(idle), Members(idle)));
        Assert.Contains("mikku", t.Keys);
    }

    [Fact]
    public void Null_card_becoming_a_real_character_moves_the_tuck_to_the_char_id_without_releasing()
    {
        var t = new TuckState();
        t.Tuck("s1", isNullSid: true);
        SessionCard nul = Card("s1", UnitState.Working, isNull: true);
        SessionCard real = Card("s1", UnitState.Working, charId: "kagamine_rin");
        Assert.Empty(t.AutoRelease(Members(nul), Members(real)));
        Assert.Equal(new[] { "kagamine_rin" }, t.Keys.ToArray());
        Assert.Equal(new[] { "kagamine_rin" }, t.ToSave().Chars);
        Assert.Empty(t.ToSave().NullSids);
    }

    [Fact]
    public void Without_members_nothing_is_released()
    {
        var t = new TuckState();
        t.Tuck("mikku");
        Assert.Empty(t.AutoRelease(new BandCards(new List<SessionCard>(), 0, new HudModel(0, 0, 0, 0, false)),
                                   new BandCards(new List<SessionCard>(), 0, new HudModel(0, 0, 0, 0, false))));
        Assert.Contains("mikku", t.Keys);
    }
}
