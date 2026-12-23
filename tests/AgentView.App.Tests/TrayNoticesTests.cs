using AgentView.Core.Types;
using Xunit;
using static AgentView.App.Tests.Fx;

namespace AgentView.App.Tests;

/// <summary>TA13-28: the tray icon badge while the band is hidden (warning over permission over asking); no notice is ever shown.</summary>
public sealed class TrayNoticesTests
{
    private static BandModel One(UnitState main, params (string Aid, int Number, UnitState State)[] subs) =>
        Model(new[] { R("hatsune_miku", 1) }, new[] { S("s1", main, null, subs) }, new[] { A("s1", "hatsune_miku") });

    private static BandModel Both() => Model(new[] { R("hatsune_miku", 1), R("kagamine_rin", 2) }, new[] { S("s1", UnitState.Asking), S("s2", UnitState.Permission) },
                                             new[] { A("s1", "hatsune_miku"), A("s2", "kagamine_rin") });

    [Fact]
    public void Badge_UsesTheR20BubbleOfTheMostUrgentState_OnlyWhileHidden()
    {
        Assert.Equal("!", TrayNotices.Badge(Both(), true, 0, Defaults.Ui));
        Assert.Equal("?", TrayNotices.Badge(One(UnitState.Asking), true, 0, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(One(UnitState.Working), true, 0, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(Both(), false, 0, Defaults.Ui));
    }

    [Fact]
    public void TA13_28_AnUnresolvedAppIssueOutranksWaitingUnits_OnlyWhileHidden()
    {
        Assert.Equal(TrayNotices.Warning, TrayNotices.Badge(Both(), true, 1, Defaults.Ui));
        Assert.Equal(TrayNotices.Warning, TrayNotices.Badge(One(UnitState.Working), true, 1, Defaults.Ui));
        Assert.Null(TrayNotices.Badge(Both(), false, 1, Defaults.Ui));
    }
}
