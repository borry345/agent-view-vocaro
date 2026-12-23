using System;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class RosterTests
{
    [Fact]
    public void Orphan_IsFlaggedOnly_KeptInSave_ExcludedFromAssignable_R14()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kiritan", "kagamine_rin");
        var roster = new Roster(Fx.Data, save);

        Assert.True(roster.IsOrphan("kiritan"));
        Assert.False(roster.IsOrphan("hatsune_miku"));
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, roster.Members().Select(m => m.CharId));
        Assert.Equal(new[] { "hatsune_miku", "kiritan", "kagamine_rin" }, roster.Members(includeOrphans: true).Select(m => m.CharId));
        Assert.True(roster.Members(includeOrphans: true).Single(m => m.CharId == "kiritan").IsOrphan);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, roster.Assignable().Select(a => a.CharId));
        Assert.Equal(2, roster.ActiveCount());
        Assert.Equal(3, save.Roster.Count);
    }

    [Fact]
    public void Candidates_ArePoolMinusRoster_InPoolOrder()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_len");
        var roster = new Roster(Fx.Data, save);

        Assert.Equal(new[] { "kagamine_rin", "megurine_luka", "kaito", "meiko", "kasane_teto", "akita_neru", "otomachi_una", "adachi_rei" }, roster.Candidates());
    }

    [Fact]
    public void Candidates_KeepOnlyRecruitableCharacters_MembersStay()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        var roster = new Roster(Fx.Data, save, new[] { "hatsune_miku", "kasane_teto", "adachi_rei" });

        Assert.Equal(new[] { "kasane_teto", "adachi_rei" }, roster.Candidates());
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, roster.Members().Select(m => m.CharId));
    }

    [Fact]
    public void Add_AppendsWithNextJoinSeqAndDefaultSkin_RejectsDuplicateAndUnknown()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku");
        var roster = new Roster(Fx.Data, save);

        roster.Add("kagamine_rin", Fx.T0 + 1);

        SaveRosterMember rin = save.Roster.Single(m => m.CharId == "kagamine_rin");
        Assert.Equal(2, rin.JoinSeq);
        Assert.Equal("default", rin.SkinId);
        Assert.Null(rin.DisplayName);
        Assert.Throws<InvalidOperationException>(() => roster.Add("kagamine_rin", Fx.T0));
        Assert.Throws<InvalidOperationException>(() => roster.Add("zundamon", Fx.T0));
    }

    [Fact]
    public void DisplayName_UsesRenameThenPoolString()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        save.Roster[1].DisplayName = "Rinny";
        var roster = new Roster(Fx.Data, save);

        Assert.Equal(Fx.Str("char.hatsune_miku.name"), roster.DisplayNameOf("hatsune_miku"));
        Assert.Equal("Rinny", roster.DisplayNameOf("kagamine_rin"));
    }
}
