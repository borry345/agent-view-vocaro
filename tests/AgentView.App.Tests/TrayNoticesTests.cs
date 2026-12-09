using System.Collections.Generic;
using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>TA13-3 logic part: one notice per unit and waiting state while hidden, badge from the R20 table.</summary>
public sealed class TrayNoticesTests
{
    private static BandModel One(UnitState main, params (string Aid, int Number, UnitState State)[] subs) =>
        Model(new[] { R("miku", 1) }, new[] { S("s1", main, null, subs) }, new[] { A("s1", "miku") });

    [Fact]
    public void TA13_3_PermissionWhileHidden_NotifiesOnce()
    {
        var notices = new TrayNotices();
        notices.Update(One(UnitState.Working), bandHidden: true);

        IReadOnlyList<TrayNotice> first = notices.Update(One(UnitState.Permission), bandHidden: true);
        IReadOnlyList<TrayNotice> second = notices.Update(One(UnitState.Permission), bandHidden: true);

        TrayNotice notice = Assert.Single(first);
        Assert.Equal(new TrayNotice("s1", null, "miku", 1, UnitState.Permission), notice);
        Assert.Empty(second);
    }

    [Fact]
    public void LeavingAndReenteringTheState_NotifiesAgain_AndAskingIsSeparateFromPermission()
    {
        var notices = new TrayNotices();
        notices.Update(One(UnitState.Asking), true);
        notices.Update(One(UnitState.Working), true);

        Assert.Single(notices.Update(One(UnitState.Asking), true));
        Assert.Single(notices.Update(One(UnitState.Permission), true));
    }

    [Fact]
    public void WaitingSeenWhileVisible_IsNotNotifiedAfterHiding()
    {
        var notices = new TrayNotices();

        Assert.Empty(notices.Update(One(UnitState.Asking), bandHidden: false));
        Assert.Empty(notices.Update(One(UnitState.Asking), bandHidden: true));
    }

    [Fact]
    public void SubUnits_AreNotifiedWithTheirNumber()
    {
        var notices = new TrayNotices();
        notices.Update(One(UnitState.Working, ("a1", 2, UnitState.Working)), true);

        TrayNotice notice = Assert.Single(notices.Update(One(UnitState.Working, ("a1", 2, UnitState.Asking)), true));

        Assert.Equal(2, notice.UnitNumber);
        Assert.Equal("a1", notice.Aid);
    }

    [Fact]
    public void Badge_UsesTheR20BubbleOfTheMostUrgentState_OnlyWhileHidden()
    {
        BandModel both = Model(new[] { R("miku", 1), R("rin", 2) }, new[] { S("s1", UnitState.Asking), S("s2", UnitState.Permission) },
                               new[] { A("s1", "miku"), A("s2", "rin") });

        Assert.Equal("!", TrayNotices.Badge(both, true, Defaults.Ui));
        Assert.Equal("?", TrayNotices.Badge(One(UnitState.Asking), true, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(One(UnitState.Working), true, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(both, false, Defaults.Ui));
    }
}
