using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests;

/// <summary>F2 priority, null character, single holder invariant, FillVacancies, cut_at_ms by origin (R5), resume, regulars.</summary>
public sealed class AssignerTests
{
    private const string DirA = @"C:\work\alpha";
    private const string DirB = @"C:\work\beta";
    private const string DirC = @"C:\work\gamma";

    private static readonly AssignableChar[] Roster3 =
    {
        new("hatsune_miku", 1), new("kagamine_rin", 2), new("kagamine_len", 3),
    };

    private static Assigner Make(IReadOnlyList<AssignableChar>? roster = null, IReadOnlyList<Favorite>? favorites = null,
                                 IReadOnlyDictionary<string, string>? regulars = null) =>
        new(roster ?? Roster3, favorites ?? Array.Empty<Favorite>(), regulars ?? new Dictionary<string, string>());

    // ---- priority (SPEC F2 143) ----

    [Fact]
    public void Priority_FavoriteThenRegularThenJoinOrderThenNull()
    {
        var regulars = new Dictionary<string, string> { [FolderKeys.CwdKey(DirA)] = "kagamine_len" };
        Assigner assigner = Make(new AssignableChar[] { new("hatsune_miku", 1), new("kagamine_rin", 2), new("kagamine_len", 3) },
                                 new[] { new Favorite("kagamine_rin", 100) }, regulars);

        Assert.Equal("kagamine_rin", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("kagamine_len", assigner.OnOpened("s2", DirA, T0 + 1, AssignOrigin.LiveNew).CharId);
        Assert.Equal("hatsune_miku", assigner.OnOpened("s3", DirA, T0 + 2, AssignOrigin.LiveNew).CharId);
        Assert.Null(assigner.OnOpened("s4", DirA, T0 + 3, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void Favorites_MostRecentFirst()
    {
        Assigner assigner = Make(favorites: new[] { new Favorite("hatsune_miku", 10), new Favorite("kagamine_len", 30), new Favorite("kagamine_rin", 20) });

        Assert.Equal("kagamine_len", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("kagamine_rin", assigner.OnOpened("s2", DirB, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("hatsune_miku", assigner.OnOpened("s3", DirC, T0, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void Favorite_BeatsFolderRegular()
    {
        var regulars = new Dictionary<string, string> { [FolderKeys.CwdKey(DirA)] = "kagamine_len" };
        Assigner assigner = Make(favorites: new[] { new Favorite("kagamine_rin", 5) }, regulars: regulars);

        Assert.Equal("kagamine_rin", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void Favorites_ReadLive_FromCallerList()
    {
        var favorites = new List<Favorite>();
        Assigner assigner = Make(favorites: favorites);
        favorites.Add(new Favorite("kagamine_len", 1));

        Assert.Equal("kagamine_len", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void Idle_ByJoinOrder_NotListOrder()
    {
        Assigner assigner = Make(new AssignableChar[] { new("kagamine_len", 3), new("kagamine_rin", 2), new("hatsune_miku", 1) });

        Assert.Equal("hatsune_miku", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("kagamine_rin", assigner.OnOpened("s2", DirB, T0, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void SameFolder_SecondSessionSkipsHeldRegular()
    {
        var regulars = new Dictionary<string, string> { [FolderKeys.CwdKey(DirA)] = "kagamine_len" };
        Assigner assigner = Make(regulars: regulars);

        Assert.Equal("kagamine_len", assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("hatsune_miku", assigner.OnOpened("s2", DirA + @"\", T0 + 1, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void RealCharacter_ServesAtMostOneSession_NullUnlimited_TA2_2()
    {
        Assigner assigner = Make();
        var holders = new List<string?>();
        for (int i = 0; i < 8; i++)
        {
            holders.Add(assigner.OnOpened("s" + i, DirA, T0 + i, AssignOrigin.LiveNew).CharId);
        }

        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin", "kagamine_len" }, holders.Where(h => h != null));
        Assert.Equal(5, holders.Count(h => h == null));
    }

    [Fact]
    public void OrphanedHolder_KeepsSession_ButIsNotReassigned()
    {
        Assigner assigner = Make();
        assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);
        assigner.SetAssignable(new AssignableChar[] { new("kagamine_rin", 2) });

        Assert.True(assigner.IsReal("s1", T0 + 1));
        assigner.OnClosed("s1", T0 + 2);
        Assert.Equal("kagamine_rin", assigner.OnOpened("s2", DirA, T0 + 3, AssignOrigin.LiveNew).CharId);
        Assert.Null(assigner.OnOpened("s3", DirB, T0 + 4, AssignOrigin.LiveNew).CharId);
    }

    // ---- FillVacancies ----

    [Fact]
    public void FillVacancies_OldestNullFirst_NewSeqAndCutAtReplacementTime()
    {
        Assigner assigner = Make(new AssignableChar[] { new("hatsune_miku", 1) });
        assigner.OnOpened("a", DirA, T0, AssignOrigin.LiveNew);
        Assignment b = assigner.OnOpened("b", DirB, T0 + 10, AssignOrigin.LiveNew);
        Assignment c = assigner.OnOpened("c", DirC, T0 + 20, AssignOrigin.LiveNew);
        Assert.Null(b.CharId);
        Assert.Null(c.CharId);

        assigner.OnClosed("a", T0 + 100);
        IReadOnlyList<Assignment> filled = assigner.FillVacancies(T0 + 100);

        Assignment replaced = Assert.Single(filled);
        Assert.Equal(new Assignment("b", "hatsune_miku", T0 + 100, b.AssignSeq + 1, T0 + 100), replaced);
        Assert.False(assigner.IsReal("c", T0 + 200));
    }

    [Fact]
    public void FillVacancies_NoFreeCharacter_ReturnsEmpty()
    {
        Assigner assigner = Make(new AssignableChar[] { new("hatsune_miku", 1) });
        assigner.OnOpened("a", DirA, T0, AssignOrigin.LiveNew);
        assigner.OnOpened("b", DirB, T0, AssignOrigin.LiveNew);

        Assert.Empty(assigner.FillVacancies(T0 + 1));
    }

    [Fact]
    public void FillVacancies_RosterGrowth_UsesPriorityForWhichCharacter()
    {
        Assigner assigner = Make(Array.Empty<AssignableChar>());
        assigner.OnOpened("a", DirA, T0, AssignOrigin.LiveNew);

        assigner.SetAssignable(new AssignableChar[] { new("kagamine_rin", 2), new("hatsune_miku", 1) });
        IReadOnlyList<Assignment> filled = assigner.FillVacancies(T0 + 5);

        Assert.Equal("hatsune_miku", Assert.Single(filled).CharId);
    }

    // ---- cut_at_ms by origin (K1, R5) ----

    [Fact]
    public void CutAt_LiveNew_IsNull_CreditsFromFirstRecord()
    {
        Assigner assigner = Make();
        Assignment a = assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);

        Assert.Null(a.CutAtMs);
        Assert.True(assigner.IsReal("s1", T0 - Hour));
    }

    [Fact]
    public void CutAt_StartupInflight_IsAssignTime()
    {
        Assigner assigner = Make();
        Assignment a = assigner.OnOpened("s1", DirA, T0, AssignOrigin.StartupInflight);

        Assert.Equal(T0, a.CutAtMs);
        Assert.False(assigner.IsReal("s1", T0 - 1));
        Assert.True(assigner.IsReal("s1", T0));
    }

    [Fact]
    public void CutAt_Reopen_IsAssignTime()
    {
        Assigner assigner = Make();

        Assert.Equal(T0, assigner.OnOpened("s1", DirA, T0, AssignOrigin.Reopen).CutAtMs);
    }

    [Fact]
    public void ReassignAfterOffDuty_NewAssignSeq_CutNull()
    {
        Assigner assigner = Make();
        Assignment first = assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);
        assigner.OnClosed("s1", T0 + Hour);

        Assignment second = assigner.OnOpened("s1", DirA, T0 + 2 * Hour, AssignOrigin.LiveNew);

        Assert.Equal(first.AssignSeq + 1, second.AssignSeq);
        Assert.Null(second.CutAtMs);
        Assert.NotEqual(UnitIds.MainInstanceId("s1", first.AssignSeq), UnitIds.MainInstanceId("s1", second.AssignSeq));
    }

    [Fact]
    public void Resumed_KeepsStoredCharacterAndSeq_CutAtResumeTime_TA2_8()
    {
        Assigner assigner = Make(favorites: new[] { new Favorite("kagamine_len", 9) });
        var link = new SessionLink("kagamine_rin", 4, T0 - Hour, null, true, true, FolderKeys.CwdKey(DirA));
        assigner.RestoreLinks(new Dictionary<string, SessionLink> { ["s1"] = link });

        // Another session opened during catch-up cannot take the restored character.
        Assert.Equal("kagamine_len", assigner.OnOpened("s2", DirB, T0, AssignOrigin.LiveNew).CharId);
        Assert.Equal("hatsune_miku", assigner.OnOpened("s3", DirC, T0, AssignOrigin.LiveNew).CharId);

        Assignment resumed = assigner.OnOpened("s1", DirA, T0 + 5, AssignOrigin.Resumed);

        Assert.Equal(new Assignment("s1", "kagamine_rin", T0 - Hour, 4, T0 + 5), resumed);
        Assert.False(assigner.IsReal("s1", T0 + 4));
        Assert.True(assigner.IsReal("s1", T0 + 5));
    }

    [Fact]
    public void Resumed_WithoutLink_BehavesLikeStartupInflight()
    {
        Assigner assigner = Make();

        Assignment a = assigner.OnOpened("s1", DirA, T0, AssignOrigin.Resumed);

        Assert.Equal(new Assignment("s1", "hatsune_miku", T0, 1, T0), a);
    }

    [Fact]
    public void RestoredLink_ClosedDuringCatchup_UpdatesRegular_AndContinuesSeq()
    {
        Assigner assigner = Make();
        var link = new SessionLink("kagamine_len", 2, T0 - Hour, null, true, false, FolderKeys.CwdKey(DirA));
        assigner.RestoreLinks(new Dictionary<string, SessionLink> { ["s1"] = link });

        Release release = assigner.OnClosed("s1", T0);

        Assert.Equal(new Release("s1", "kagamine_len", 2, T0, FolderKeys.CwdKey(DirA)), release);
        Assert.Equal("kagamine_len", assigner.OnOpened("s9", DirA, T0 + 1, AssignOrigin.LiveNew).CharId);
        Assert.Equal(3, assigner.OnOpened("s1", DirB, T0 + 2, AssignOrigin.LiveNew).AssignSeq);
    }

    // ---- IsReal ----

    [Fact]
    public void IsReal_NullSession_False_UnknownSession_False()
    {
        Assigner assigner = Make(Array.Empty<AssignableChar>());
        assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);

        Assert.False(assigner.IsReal("s1", T0 + 1));
        Assert.False(assigner.IsReal("nobody", T0 + 1));
    }

    [Fact]
    public void IsReal_ClosedSession_OnlyUpToCloseTime()
    {
        Assigner assigner = Make();
        assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);
        assigner.OnClosed("s1", T0 + Hour);

        Assert.True(assigner.IsReal("s1", T0 + Hour));
        Assert.False(assigner.IsReal("s1", T0 + Hour + 1));
    }

    // ---- regulars (SPEC F2 172, TA2-5) ----

    [Fact]
    public void Regular_UpdatedOnlyAtClose_WhenFinalHolderIsReal_TA2_5()
    {
        const string DirD = @"C:\work\delta";
        var regulars = new Dictionary<string, string> { [FolderKeys.CwdKey(DirD)] = "kagamine_rin" };
        Assigner assigner = Make(new AssignableChar[] { new("hatsune_miku", 1), new("kagamine_rin", 2) }, regulars: regulars);
        assigner.OnOpened("x", DirB, T0, AssignOrigin.LiveNew);
        assigner.OnOpened("y", DirC, T0, AssignOrigin.LiveNew);
        Assert.Null(assigner.OnOpened("nullThenMiku", DirA, T0 + 1, AssignOrigin.LiveNew).CharId);
        Assert.Null(assigner.OnOpened("nullForever", DirD, T0 + 2, AssignOrigin.LiveNew).CharId);

        assigner.OnClosed("x", T0 + 10);
        Assert.Equal("hatsune_miku", Assert.Single(assigner.FillVacancies(T0 + 10)).CharId);
        Release replaced = assigner.OnClosed("nullThenMiku", T0 + 20);
        Release nullEnded = assigner.OnClosed("nullForever", T0 + 21);
        assigner.OnClosed("y", T0 + 30);

        Assert.Equal("hatsune_miku", replaced.CharId);
        Assert.Null(nullEnded.CharId);
        // Both characters are free now; the folder regulars decide.
        Assert.Equal("hatsune_miku", assigner.OnOpened("n1", DirA, T0 + 40, AssignOrigin.LiveNew).CharId);
        assigner.OnClosed("n1", T0 + 41);
        Assert.Equal("kagamine_rin", assigner.OnOpened("n2", DirD, T0 + 42, AssignOrigin.LiveNew).CharId);
    }

    [Fact]
    public void Regular_NotWrittenBeforeClose()
    {
        Assigner assigner = Make(new AssignableChar[] { new("hatsune_miku", 1), new("kagamine_rin", 2) });
        assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);            // miku, open
        assigner.OnOpened("s2", DirB, T0, AssignOrigin.LiveNew);            // rin
        assigner.OnClosed("s2", T0 + 1);                                    // DirB regular = rin

        // DirA has no regular yet (s1 still open): a DirA session gets rin by join order, not because of a regular.
        Assert.Equal("kagamine_rin", assigner.OnOpened("s3", DirA, T0 + 2, AssignOrigin.LiveNew).CharId);
        assigner.OnClosed("s1", T0 + 3);                                    // DirA regular = miku
        assigner.OnClosed("s3", T0 + 4);                                    // DirA regular = rin (last close wins)
        Assert.Equal("kagamine_rin", assigner.OnOpened("s4", DirA, T0 + 5, AssignOrigin.LiveNew).CharId);
    }

    // ---- contract errors ----

    [Fact]
    public void OnOpened_AlreadyOpen_Throws_OnClosed_NotOpen_Throws()
    {
        Assigner assigner = Make();
        assigner.OnOpened("s1", DirA, T0, AssignOrigin.LiveNew);

        Assert.Throws<InvalidOperationException>(() => assigner.OnOpened("s1", DirA, T0 + 1, AssignOrigin.LiveNew));
        Assert.Throws<InvalidOperationException>(() => assigner.OnClosed("s2", T0 + 1));
    }
}
