using System.Collections.Generic;
using AgentView.Core.Layout;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>R57 peek alert: target, others count, period shown/hidden, response window and fullscreen rules.</summary>
public sealed class PeekModelTests
{
    private static readonly PeekConfig Cfg = new(15, 4);
    private const long T0 = 1_000_000;

    private static SessionCard Calling(string sid, UnitState state, long callSince, string? aid = null, bool isNull = false, string label = "L") =>
        Card(sid, state, callSince, isNull: isNull) with { Calling = true, CallAid = aid, CallSinceMs = callSince, Label = label };

    private static PeekClock Clock(long? t0 = T0, bool stowed = true, bool hidden = false, bool response = false, bool fullscreen = false) =>
        new(t0, stowed, hidden, response, fullscreen);

    private static readonly SessionCard Ask = Calling("s1", UnitState.Asking, 500, label: "Fix bug");

    [Fact]
    public void No_alert_unless_stowed_visible_and_someone_is_calling()
    {
        Assert.Null(PeekModel.Build(new[] { Ask }, Clock(stowed: false), T0, Cfg));
        Assert.Null(PeekModel.Build(new[] { Ask }, Clock(hidden: true), T0, Cfg));
        Assert.Null(PeekModel.Build(new[] { Card("s1", UnitState.Working) }, Clock(), T0, Cfg));
        Assert.Null(PeekModel.Build(new List<SessionCard>(), Clock(), T0, Cfg));
    }

    [Fact]
    public void Target_is_the_longest_waiting_and_others_are_counted()
    {
        SessionCard later = Calling("s2", UnitState.Permission, 900, aid: "a1");
        PeekView v = PeekModel.Build(new[] { later, Ask }, Clock(), T0, Cfg)!;
        Assert.Equal("s1", v.Sid);
        Assert.Equal("Fix bug", v.Label);
        Assert.Equal(1, v.OthersCount);
        Assert.Equal("ask", v.IconKey);
        Assert.Null(v.CallAid);
    }

    [Fact]
    public void Permission_target_uses_the_permission_icon_and_its_call_aid()
    {
        PeekView v = PeekModel.Build(new[] { Calling("s2", UnitState.Permission, 100, aid: "a1") }, Clock(), T0, Cfg)!;
        Assert.Equal("permission", v.IconKey);
        Assert.Equal("a1", v.CallAid);
        Assert.Equal(0, v.OthersCount);
    }

    [Fact]
    public void Equal_wait_falls_back_to_card_order_permission_then_real_then_null()
    {
        SessionCard ask = Calling("a", UnitState.Asking, 100);
        SessionCard perm = Calling("b", UnitState.Permission, 100);
        Assert.Equal("b", PeekModel.Build(new[] { ask, perm }, Clock(), T0, Cfg)!.Sid);
        SessionCard nul = Calling("a", UnitState.Asking, 100, isNull: true);
        SessionCard real = Calling("z", UnitState.Asking, 100);
        Assert.Equal("z", PeekModel.Build(new[] { nul, real }, Clock(), T0, Cfg)!.Sid);
    }

    [Theory]
    [InlineData(0, true, 4000)]
    [InlineData(3999, true, 4000)]
    [InlineData(4000, false, 15000)]
    [InlineData(14999, false, 15000)]
    [InlineData(15000, true, 19000)]
    [InlineData(31000, true, 34000)]
    [InlineData(36000, false, 45000)]
    public void Shown_during_the_first_seconds_of_each_period_and_next_change_is_the_boundary(long elapsed, bool shown, long boundary)
    {
        PeekView v = PeekModel.Build(new[] { Ask }, Clock(), T0 + elapsed, Cfg)!;
        Assert.Equal(shown, v.Shown);
        Assert.Equal(T0 + boundary, v.NextChangeMs);
    }

    [Fact]
    public void Open_response_window_keeps_it_out_and_fullscreen_skips_the_show()
    {
        Assert.True(PeekModel.Build(new[] { Ask }, Clock(response: true), T0 + 8000, Cfg)!.Shown);
        Assert.False(PeekModel.Build(new[] { Ask }, Clock(fullscreen: true), T0 + 1000, Cfg)!.Shown);
    }

    [Fact]
    public void Unknown_t0_starts_the_period_now()
    {
        PeekView v = PeekModel.Build(new[] { Ask }, Clock(t0: null), T0, Cfg)!;
        Assert.True(v.Shown);
        Assert.Equal(T0 + 4000, v.NextChangeMs);
    }
}
