using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>F13 card members (R37), card state and order (R21), badge (R40), label (R41), tree rows (R39), calling target (R47/R50), HUD.</summary>
public sealed class SessionCardsTests
{
    private const long Now = 100_000;

    private static BandCards Build(BandModel m, CardContext? ctx = null) => SessionCards.Build(m, Now, Cfg, ctx ?? Ctx());

    // --- R37 members ---

    [Fact]
    public void Open_session_with_a_real_character_is_one_session_card()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working, title: "Fix", cwd: @"C:\work\proj", pid: 77) },
                            new[] { Assign("s1", "mikku") }, new[] { Rost("mikku", skin: "summer") });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.Equal(CardKind.Session, c.Kind);
        Assert.Equal("s1", c.Sid);
        Assert.Equal("mikku", c.CharId);
        Assert.False(c.IsNull);
        Assert.Equal(UnitState.Working, c.State);
        Assert.Equal("badge_working", c.BadgeKey);
        Assert.Equal("Fix", c.Label);
        Assert.Equal("proj", c.FolderLabel);
        Assert.Equal(77, c.HostPid);
        Assert.Equal(new PortraitRef("mikku", "summer", false), c.Portrait);
        Assert.False(c.Translucent);
    }

    [Fact]
    public void Null_session_is_a_gray_card_with_the_same_label_rule()
    {
        BandModel m = Model(new[] { Session("0123456789ab", UnitState.Working) }, new[] { Assign("0123456789ab", null) });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.True(c.IsNull);
        Assert.Null(c.CharId);
        Assert.True(c.Portrait.GrayTint);
        Assert.Equal("01234567", c.Label);
    }

    [Fact]
    public void Folder_label_source_uses_the_folder()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working, title: "Fix", cwd: @"C:\work\proj") }, new[] { Assign("s1", "mikku") },
                            new[] { Rost("mikku") });
        Assert.Equal("proj", Assert.Single(Build(m, Ctx(label: LabelSource.Folder)).Visible).Label);
    }

    [Fact]
    public void Recently_closed_session_is_a_translucent_off_duty_card_and_unplugged_has_its_badge()
    {
        var closed = new[]
        {
            new ClosedSessionView("c1", "mikku", @"C:\a\b", 5000),
            new ClosedSessionView("c2", "kagamine_rin", null, 6000, ExitCause.Unplugged),
        };
        BandModel m = Model(roster: new[] { Rost("mikku"), Rost("kagamine_rin", 2) }, closed: closed);
        BandCards cards = Build(m);
        SessionCard c1 = cards.Visible.Single(c => c.Sid == "c1");
        SessionCard c2 = cards.Visible.Single(c => c.Sid == "c2");
        Assert.Equal(UnitState.OffDuty, c1.State);
        Assert.True(c1.Translucent);
        Assert.Equal("badge_off_duty", c1.BadgeKey);
        Assert.Equal("badge_unplugged", c2.BadgeKey);
        Assert.Equal(5000, c1.StateSinceMs);
    }

    [Fact]
    public void Closed_view_of_a_session_that_opened_again_is_not_drawn_twice()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") },
                            new[] { new ClosedSessionView("s1", "mikku", null, 5000) });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.Equal(UnitState.Working, c.State);
    }

    [Fact]
    public void Resting_cards_only_when_everyone_and_not_orphan_not_on_leave_and_without_a_card()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working) }, new[] { Assign("s1", "mikku") },
                            new[] { Rost("mikku", 1), Rost("kagamine_rin", 2, name: "린"), Rost("kagamine_len", 3), Rost("old", 4, orphan: true), Rost("leave", 5) },
                            onLeave: new[] { "leave" });
        Assert.Single(Build(m).Visible);
        List<SessionCard> all = Build(m, Ctx(BarScope.Everyone)).Visible.ToList();
        Assert.Equal(new[] { "mikku", "kagamine_rin", "kagamine_len" }, all.Select(c => c.CharId!).ToArray());
        SessionCard rin = all.Single(c => c.CharId == "kagamine_rin");
        Assert.Equal(CardKind.Idle, rin.Kind);
        Assert.Null(rin.State);
        Assert.Equal("badge_idle", rin.BadgeKey);
        Assert.Equal("린", rin.Label);
    }

    [Fact]
    public void Character_with_a_closed_card_has_no_resting_card_too()
    {
        BandModel m = Model(roster: new[] { Rost("mikku") }, closed: new[] { new ClosedSessionView("c1", "mikku", null, 5000) });
        SessionCard c = Assert.Single(Build(m, Ctx(BarScope.Everyone)).Visible);
        Assert.Equal(CardKind.Session, c.Kind);
    }

    [Fact]
    public void On_leave_character_keeps_the_card_of_a_running_session()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") },
                            onLeave: new[] { "mikku" });
        Assert.Single(Build(m).Visible);
    }

    [Fact]
    public void Onboarding_exception_shows_the_first_roster_resting_card_whatever_the_scope()
    {
        BandModel m = Model(roster: new[] { Rost("kagamine_rin", 2), Rost("mikku", 1) });
        SessionCard c = Assert.Single(Build(m, Ctx(onboarding: true)).Visible);
        Assert.Equal("mikku", c.CharId);
        Assert.Equal(CardKind.Idle, c.Kind);
        Assert.Empty(Build(m).Visible);
    }

    [Fact]
    public void Nothing_to_show_leaves_only_the_hud()
    {
        BandCards cards = Build(Model(balance: 42));
        Assert.Empty(cards.Visible);
        Assert.Equal(42, cards.Hud.Balance);
        Assert.Equal(0, cards.OverflowCount);
    }

    // --- R21 state and order ---

    [Fact]
    public void Any_unit_in_permission_makes_the_card_permission_and_calling_with_that_unit_as_target()
    {
        var subs = new[] { Sub("s1", "a1", 2, UnitState.Working), Sub("s1", "a2", 3, UnitState.Permission, since: 2000) };
        BandModel m = Model(new[] { Session("s1", UnitState.Working, subs: subs) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.Equal(UnitState.Permission, c.State);
        Assert.True(c.Calling);
        Assert.Equal("a2", c.CallAid);
        Assert.Equal(2000, c.CallSinceMs);
        Assert.Equal(2000, c.StateSinceMs);
        Assert.Equal("badge_permission", c.BadgeKey);
    }

    [Fact]
    public void Main_asking_is_calling_with_the_main_unit_as_target()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Asking) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.Equal(UnitState.Asking, c.State);
        Assert.True(c.Calling);
        Assert.Null(c.CallAid);
        Assert.Equal(1000, c.CallSinceMs);
        Assert.Equal(1000, c.StateSinceMs);
    }

    [Fact]
    public void Call_target_is_the_longest_waiting_then_main_then_lowest_number()
    {
        var subs = new[] { Sub("s1", "a2", 3, UnitState.Permission, since: 500), Sub("s1", "a1", 2, UnitState.Permission, since: 500) };
        BandModel m = Model(new[] { Session("s1", UnitState.Asking, since: 500, subs: subs) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") });
        Assert.Null(Assert.Single(Build(m).Visible).CallAid);

        var subs2 = new[] { Sub("s1", "a2", 3, UnitState.Permission, since: 500), Sub("s1", "a1", 2, UnitState.Permission, since: 500) };
        BandModel m2 = Model(new[] { Session("s1", UnitState.Working, subs: subs2) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") });
        Assert.Equal("a1", Assert.Single(Build(m2).Visible).CallAid);
    }

    [Fact]
    public void Humming_main_with_a_working_unit_shows_working()
    {
        var subs = new[] { Sub("s1", "a1", 2, UnitState.Working) };
        BandModel m = Model(new[] { Session("s1", UnitState.Humming, shown: UnitState.Working, subs: subs) }, new[] { Assign("s1", "mikku") },
                            new[] { Rost("mikku") });
        Assert.Equal(UnitState.Working, Assert.Single(Build(m).Visible).State);
    }

    [Fact]
    public void Cards_are_ordered_calling_first_then_by_stay()
    {
        BandModel m = Model(
            new[] { Session("w2", UnitState.Working, since: 900), Session("p", UnitState.Permission), Session("w1", UnitState.Working, since: 100) },
            new[] { Assign("w2", "a"), Assign("p", "b"), Assign("w1", "c") }, new[] { Rost("a"), Rost("b", 2), Rost("c", 3) });
        Assert.Equal(new[] { "p", "w1", "w2" }, Build(m).Visible.Select(c => c.Sid!).ToArray());
    }

    // --- R40 badge and effect ---

    [Fact]
    public void Complete_effect_gives_the_complete_badge_until_it_runs_out_or_the_state_changes()
    {
        var fx = new SessionEffect("s1", new CardEffect("complete", 90_000, 110_000, 1000));
        BandModel m = Model(new[] { Session("s1", UnitState.Humming) }, new[] { Assign("s1", "mikku") }, new[] { Rost("mikku") }, effects: new[] { fx });
        SessionCard c = Assert.Single(Build(m).Visible);
        Assert.Equal("badge_complete", c.BadgeKey);
        Assert.NotNull(c.Effect);

        var expired = new SessionEffect("s1", new CardEffect("complete", 80_000, 99_999, 1000));
        Assert.Equal("badge_humming", Assert.Single(Build(m with { Effects = new[] { expired } }).Visible).BadgeKey);

        var stale = new SessionEffect("s1", new CardEffect("complete", 90_000, 110_000, 500));
        Assert.Equal("badge_humming", Assert.Single(Build(m with { Effects = new[] { stale } }).Visible).BadgeKey);
    }

    [Fact]
    public void Error_and_subagent_wait_flags_reach_the_badge()
    {
        BandModel err = Model(new[] { Session("s1", UnitState.Working, error: true) }, new[] { Assign("s1", "m") }, new[] { Rost("m") });
        Assert.Equal("badge_error", Assert.Single(Build(err).Visible).BadgeKey);
        BandModel wait = Model(new[] { Session("s1", UnitState.Working, wait: true) }, new[] { Assign("s1", "m") }, new[] { Rost("m") });
        Assert.Equal("badge_subagent_wait", Assert.Single(Build(wait).Visible).BadgeKey);
    }

    // --- R50 gauge ---

    [Fact]
    public void Deadline_of_the_call_target_is_carried_while_it_is_in_the_future()
    {
        var subs = new[] { Sub("s1", "a1", 2, UnitState.Permission) };
        BandModel m = Model(new[] { Session("s1", UnitState.Working, subs: subs) }, new[] { Assign("s1", "m") }, new[] { Rost("m") });
        var future = new Dictionary<string, long> { ["s1|a1"] = Now + 5000 };
        Assert.Equal(Now + 5000, Assert.Single(Build(m, Ctx(deadlines: future)).Visible).DecisionDeadlineMs);
        var past = new Dictionary<string, long> { ["s1|a1"] = Now };
        Assert.Null(Assert.Single(Build(m, Ctx(deadlines: past)).Visible).DecisionDeadlineMs);
        var other = new Dictionary<string, long> { ["s1|"] = Now + 5000 };
        Assert.Null(Assert.Single(Build(m, Ctx(deadlines: other)).Visible).DecisionDeadlineMs);
    }

    // --- R39 rows ---

    [Fact]
    public void Tree_rows_are_live_units_then_done_rows_with_dots_and_labels()
    {
        var subs = new[]
        {
            Sub("s1", "a1", 2, UnitState.Working, type: "Explore", tool: "Grep"),
            Sub("s1", "a2", 3, UnitState.Permission, type: null),
            Sub("s1", "a3", 4, UnitState.Working, type: "Plan", error: true),
        };
        var done = new[] { new DoneSubagentView("a9", 5, "Review") };
        BandModel m = Model(new[] { Session("s1", UnitState.Working, subs: subs, done: done) }, new[] { Assign("s1", "m") }, new[] { Rost("m") });
        IReadOnlyList<SubagentRow> rows = Assert.Single(Build(m).Visible).Rows;
        Assert.Equal(new[] { "a1", "a2", "a3", "a9" }, rows.Select(r => r.Aid).ToArray());
        Assert.Equal(new[] { RowDot.Working, RowDot.Calling, RowDot.Error, RowDot.Done }, rows.Select(r => r.Dot).ToArray());
        Assert.Equal(new[] { false, true, false, false }, rows.Select(r => r.Calling).ToArray());
        Assert.Equal("Explore · Grep", rows[0].Label);
        Assert.Equal("하위 3", rows[1].Label);
        Assert.Equal("Plan", rows[2].Label);
        Assert.Equal("Review", rows[3].Label);
        Assert.Equal(5, rows[3].UnitNumber);
    }

    // --- R38 tuck ---

    [Fact]
    public void Tucked_cards_leave_visible_but_count_in_the_hud_and_stay_in_members()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working), Session("s2", UnitState.Working, since: 2000) },
                            new[] { Assign("s1", "mikku"), Assign("s2", null) }, new[] { Rost("mikku") });
        BandCards cards = Build(m, Ctx(tucked: new HashSet<string> { "mikku" }));
        Assert.Equal(new[] { "s2" }, cards.Visible.Select(c => c.Sid!).ToArray());
        Assert.Equal(1, cards.Hud.TuckedCount);
        Assert.Equal(2, cards.Members!.Count);

        BandCards byNullSid = Build(m, Ctx(tucked: new HashSet<string> { "s2" }));
        Assert.Equal(new[] { "s1" }, byNullSid.Visible.Select(c => c.Sid!).ToArray());
    }

    [Fact]
    public void Tucked_resting_card_outside_the_members_is_not_counted()
    {
        BandModel m = Model(roster: new[] { Rost("mikku") });
        Assert.Equal(0, Build(m, Ctx(BarScope.SessionsOnly, tucked: new HashSet<string> { "mikku" })).Hud.TuckedCount);
        Assert.Equal(1, Build(m, Ctx(BarScope.Everyone, tucked: new HashSet<string> { "mikku" })).Hud.TuckedCount);
    }

    // --- R55 overflow, HUD ---

    [Fact]
    public void Height_limit_moves_the_rest_into_overflow_with_state_counts_in_order()
    {
        var sessions = new List<SessionView>();
        var assigns = new List<Assignment>();
        for (int i = 0; i < 4; i++)
        {
            sessions.Add(Session("s" + i, i == 3 ? UnitState.Humming : UnitState.Working, since: 100 + i));
            assigns.Add(Assign("s" + i, "c" + i));
        }

        BandModel m = Model(sessions, assigns, new[] { Rost("c0"), Rost("c1", 2), Rost("c2", 3), Rost("c3", 4), Rost("idle", 5) });
        BandCards cards = Build(m, Ctx(BarScope.Everyone, height: 225));
        Assert.Single(cards.Visible);
        Assert.Equal(4, cards.OverflowCount);
        Assert.Equal(new[] { ("working", 2), ("humming", 1), ("idle", 1) },
                     cards.OverflowStates!.Select(p => (p.Key, p.Value)).ToArray());
        Assert.Equal(5, cards.Members!.Count);
        Assert.NotNull(cards.Stack);
    }

    [Fact]
    public void Hud_counts_calls_warnings_and_lock_over_every_member()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Asking), Session("s2", UnitState.Working) },
                            new[] { Assign("s1", "a"), Assign("s2", "b") }, new[] { Rost("a"), Rost("b", 2) }, balance: 1240);
        BandCards cards = Build(m, Ctx(issues: 2) with { Locked = true });
        Assert.Equal(new HudModel(1240, 1, 2, 0, true), cards.Hud);
    }

    [Fact]
    public void Hud_rows_make_room_for_warning_and_tucked_lines()
    {
        BandModel m = Model(new[] { Session("s1", UnitState.Working) }, new[] { Assign("s1", "a") }, new[] { Rost("a") });
        Assert.Equal(3, Build(m).Stack!.HudRows);
        Assert.Equal(4, Build(m, Ctx(issues: 1)).Stack!.HudRows);
        Assert.Equal(5, Build(m, Ctx(issues: 1, tucked: new HashSet<string> { "a" })).Stack!.HudRows);
    }
}
