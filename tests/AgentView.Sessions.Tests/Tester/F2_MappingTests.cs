using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Assign;
using AgentView.Core.Sessions;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Sessions.Tests.Fx;

namespace AgentView.Sessions.Tests.Tester;

/// <summary>
/// G1 tester, F2: session to character and unit mapping. A small driver feeds SessionTracker changes into Assigner the way
/// Engine.Process does (Closed: OnClosed then FillVacancies; Opened: OnOpened(LiveNew)), so the F1/F2 interplay is checked
/// without the game layer.
/// </summary>
public sealed class F2_MappingTests
{
    private const string DirA = @"C:\g1\alpha";
    private const string DirB = @"C:\g1\beta";
    private const string DirC = @"C:\g1\gamma";

    private static readonly AssignableChar[] Three = { new("hatsune_miku", 1), new("kagamine_rin", 2), new("kagamine_len", 3) };

    /// <summary>Tracker plus Assigner with the Engine's change-handling order.</summary>
    private sealed class Rig
    {
        public Rig(IReadOnlyList<AssignableChar> roster, IReadOnlyList<Favorite>? favorites = null)
        {
            Tracker = Fx.Tracker();
            Assigner = new Assigner(roster, favorites ?? Array.Empty<Favorite>(), new Dictionary<string, string>());
        }

        public SessionTracker Tracker { get; }

        public Assigner Assigner { get; }

        public Dictionary<string, Assignment> Current { get; } = new(StringComparer.Ordinal);

        public List<Assignment> Replacements { get; } = new();

        public List<Release> Releases { get; } = new();

        public void Event(string ev, string sid, long ts, string? cwd = null, string? aid = null, string? tool = null) =>
            Apply(Tracker.Live(Ev(ev, sid, ts, aid, tool, cwd)));

        public void Tick(long ts) => Apply(Tracker.Tick(ts));

        public string? CharOf(string sid) => Current.TryGetValue(sid, out Assignment? a) ? a.CharId : "(none)";

        public int RealHolders(string charId) => Current.Values.Count(a => a.CharId == charId);

        private void Apply(IReadOnlyList<SessionChange> changes)
        {
            foreach (SessionChange change in changes)
            {
                if (change.Kind == ChangeKind.Opened)
                {
                    string cwd = Tracker.Session(change.Sid)?.Cwd ?? string.Empty;
                    Current[change.Sid] = Assigner.OnOpened(change.Sid, cwd, change.Ts, AssignOrigin.LiveNew);
                }
                else if (change.Kind == ChangeKind.Closed && change.Aid is null)
                {
                    Releases.Add(Assigner.OnClosed(change.Sid, change.Ts));
                    Current.Remove(change.Sid);
                    foreach (Assignment fill in Assigner.FillVacancies(change.Ts))
                    {
                        Current[fill.Sid] = fill;
                        Replacements.Add(fill);
                    }
                }
            }
        }
    }

    // ---- humming and bored sessions keep the character (release only at off duty) ----

    [Fact]
    public void HummingAndBoredSessions_KeepTheirCharacter_NewSessionBecomesNull_UntilOffDuty_ThenOldestNullIsFilled()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "A", T0, DirA);
        rig.Event("Stop", "A", T0 + Sec);
        Assert.Equal("hatsune_miku", rig.CharOf("A"));

        // Humming (< 1 h): a new session cannot take the character.
        rig.Event("PreToolUse", "B", T0 + 10 * Min, DirB);
        Assert.Null(rig.CharOf("B"));

        // Bored (> 1 h): still held.
        rig.Tick(T0 + Sec + Hum + Min);
        Assert.Equal(UnitState.Bored, rig.Tracker.MainState("A"));
        rig.Event("PreToolUse", "C", T0 + Sec + Hum + 2 * Min, DirC);
        Assert.Equal("hatsune_miku", rig.CharOf("A"));
        Assert.Null(rig.CharOf("C"));
        Assert.Empty(rig.Replacements);

        // Keep B and C alive so only A reaches T, then A's off-duty hands miku to the oldest null session (B), at A's close time.
        rig.Event("PreToolUse", "B", T0 + Sec + T - Min, DirB);
        rig.Event("PreToolUse", "C", T0 + Sec + T - Min, DirC);
        rig.Tick(T0 + Sec + T);

        Assert.Equal("hatsune_miku", rig.CharOf("B"));
        Assert.Null(rig.CharOf("C"));
        Assignment replaced = Assert.Single(rig.Replacements);
        Assert.Equal("B", replaced.Sid);
        Assert.Equal(T0 + Sec + T, replaced.AssignedAtMs);
        Assert.Equal(T0 + Sec + T, replaced.CutAtMs);
    }

    [Fact]
    public void AbandonedAsking_HoldsTheCharacterUntilT_ThenReleasesIt()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "A", T0, DirA);
        rig.Tracker.LiveSig(Sig(SignalKind.AskOpen, "A", T0 + Min, reference: "q"));
        rig.Event("PreToolUse", "B", T0 + 2 * Min, DirB);
        Assert.Null(rig.CharOf("B"));

        rig.Tick(T0 + Min + T - 1);
        Assert.Equal("hatsune_miku", rig.CharOf("A"));

        // B stays alive by activity, A is closed at its last event + T.
        rig.Event("PreToolUse", "B", T0 + Min + T - Sec, DirB);
        rig.Tick(T0 + Min + T);
        Assert.Equal("(none)", rig.CharOf("A"));
        Assert.Equal("hatsune_miku", rig.CharOf("B"));
        Assert.Equal(T0 + Min + T, Assert.Single(rig.Replacements).AssignedAtMs);
    }

    // ---- /clear: SessionEnd frees the character at once, the new session id is a new session ----

    [Fact]
    public void SessionEndForClear_FreesCharacterAtOnce_NewSessionIdInSameFolder_GetsThatFolderRegular()
    {
        var rig = new Rig(Three);
        rig.Event("PreToolUse", "x", T0, DirC);
        rig.Event("PreToolUse", "s1", T0 + Sec, DirA);
        rig.Event("PreToolUse", "y", T0 + 2 * Sec, DirB);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin", "kagamine_len" }, new[] { rig.CharOf("x"), rig.CharOf("s1"), rig.CharOf("y") });

        // x leaves: miku is free. s1 is /cleared: rin is free, and rin becomes the regular of DirA at that moment.
        rig.Event("SessionEnd", "x", T0 + Min);
        rig.Event("SessionEnd", "s1", T0 + 2 * Min);
        rig.Event("PreToolUse", "s2", T0 + 2 * Min, DirA);

        // Join order alone would pick miku; the folder regular (rin) wins, so the old session did not hold rin for an hour.
        Assert.Equal("kagamine_rin", rig.CharOf("s2"));
        Assert.Equal("(none)", rig.CharOf("s1"));
        Assert.Equal(DirA, rig.Tracker.Session("s2")!.Cwd);
    }

    [Fact]
    public void ReopenedSessionId_AfterOffDuty_AppliesRulesAgain_RegularFirst_NewAssignSeq_NoCut()
    {
        var rig = new Rig(Three);
        rig.Event("PreToolUse", "x", T0, DirC);
        rig.Event("PreToolUse", "s1", T0 + Sec, DirA);
        Assert.Equal("kagamine_rin", rig.CharOf("s1"));
        int firstSeq = rig.Current["s1"].AssignSeq;
        rig.Event("SessionEnd", "x", T0 + Min);
        rig.Event("SessionEnd", "s1", T0 + 2 * Min);

        rig.Event("PreToolUse", "s1", T0 + 3 * Min);

        Assignment again = rig.Current["s1"];
        Assert.Equal("kagamine_rin", again.CharId);
        Assert.Equal(firstSeq + 1, again.AssignSeq);
        Assert.Null(again.CutAtMs);
        Assert.Equal(T0 + 3 * Min, again.AssignedAtMs);
    }

    // ---- unit numbers ----

    [Fact]
    public void UnitNumbers_AreSmallestFreePerSession_AndIndependentBetweenSessions()
    {
        var rig = new Rig(Three);
        rig.Event("PreToolUse", "s1", T0, DirA);
        rig.Event("PreToolUse", "s2", T0 + Sec, DirB);
        rig.Event("SubagentStart", "s1", T0 + 2 * Sec, aid: "a1");
        rig.Event("SubagentStart", "s1", T0 + 3 * Sec, aid: "a2");
        rig.Event("SubagentStart", "s1", T0 + 4 * Sec, aid: "a3");
        rig.Event("SubagentStart", "s2", T0 + 5 * Sec, aid: "b1");

        Assert.Equal(new[] { 2, 3, 4 }, new[] { "a1", "a2", "a3" }.Select(a => rig.Tracker.Sub("s1", a)!.UnitNumber).ToArray());
        Assert.Equal(2, rig.Tracker.Sub("s2", "b1")!.UnitNumber);
        Assert.Equal(1, rig.Tracker.Session("s1")!.Units[0].UnitNumber);
        Assert.Null(rig.Tracker.Session("s1")!.Units[0].Aid);

        // Freeing the middle number makes the next sub-agent reuse it (smallest free), and s2 is untouched.
        rig.Event("SubagentStop", "s1", T0 + 6 * Sec, aid: "a2");
        rig.Event("SubagentStart", "s1", T0 + 7 * Sec, aid: "a4");
        Assert.Equal(3, rig.Tracker.Sub("s1", "a4")!.UnitNumber);
        Assert.Equal(2, rig.Tracker.Sub("s2", "b1")!.UnitNumber);
    }

    [Fact]
    public void NullSession_SubagentsAppearAsNumberedUnits_AndVanishAtOffDuty()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "real", T0, DirA);
        rig.Event("PreToolUse", "ghost", T0 + Sec, DirB);
        Assert.Null(rig.CharOf("ghost"));

        rig.Event("SubagentStart", "ghost", T0 + 2 * Sec, aid: "g1");
        rig.Event("SubagentStart", "ghost", T0 + 3 * Sec, aid: "g2");
        Assert.Equal(new[] { 1, 2, 3 }, rig.Tracker.Session("ghost")!.Units.Select(u => u.UnitNumber).ToArray());

        IReadOnlyList<SessionChange> end = rig.Tracker.Live(Ev("SessionEnd", "ghost", T0 + Min));

        Assert.Equal(2, end.Count(c => c.Kind == ChangeKind.UnitRemoved));
        Assert.Null(rig.Tracker.Session("ghost"));
    }

    // ---- null replacement ----

    [Fact]
    public void RealCharacterHolderCountNeverExceedsOne_AndNullCountIsExactlyTheOverflow_Randomised()
    {
        var rig = new Rig(Three);
        var random = new Random(20261109);
        var open = new List<string>();
        long ts = T0;
        int next = 0;
        for (int step = 0; step < 400; step++)
        {
            ts += Sec;
            bool openNew = open.Count == 0 || (open.Count < 9 && random.Next(100) < 55);
            if (openNew)
            {
                string sid = "r" + next++;
                rig.Event("PreToolUse", sid, ts, new[] { DirA, DirB, DirC }[random.Next(3)]);
                open.Add(sid);
            }
            else
            {
                string sid = open[random.Next(open.Count)];
                rig.Event("SessionEnd", sid, ts);
                open.Remove(sid);
            }

            foreach (string c in new[] { "hatsune_miku", "kagamine_rin", "kagamine_len" })
            {
                Assert.True(rig.RealHolders(c) <= 1, "step " + step + ": " + c + " holds " + rig.RealHolders(c));
            }

            int real = rig.Current.Values.Count(a => a.CharId is not null);
            Assert.Equal(open.Count, rig.Current.Count);
            Assert.Equal(Math.Min(open.Count, 3), real);
        }
    }

    [Fact]
    public void ManyNullSessions_AreUnlimited_AndAreFilledOldestFirst_OneAtATime()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        for (int i = 0; i < 40; i++)
        {
            rig.Event("PreToolUse", "n" + i, T0 + (i * Sec), DirA);
        }

        Assert.Equal("hatsune_miku", rig.CharOf("n0"));
        Assert.Equal(39, Enumerable.Range(1, 39).Count(i => rig.CharOf("n" + i) == null));

        // Each holder ends in turn: the character moves to the next-oldest null session, never skipping one.
        for (int i = 0; i < 39; i++)
        {
            rig.Event("SessionEnd", "n" + i, T0 + (100 * Sec) + (i * Sec));
            Assert.Equal("hatsune_miku", rig.CharOf("n" + (i + 1)));
            Assert.Equal(i + 1, rig.Replacements.Count);
            Assert.Equal("n" + (i + 1), rig.Replacements[^1].Sid);
        }
    }

    [Fact]
    public void CharacterFreedAtTheSameInstantAsANewSessionStart_OldestNullWins_NewSessionStaysNull()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "A", T0, DirA);
        rig.Event("PreToolUse", "C", T0 + Sec, DirB);
        long ts = T0 + Min;

        // Stable ts ordering in the engine puts these two in this order; the new session D arrives first at the same ms.
        rig.Event("PreToolUse", "D", ts, DirC);
        rig.Event("SessionEnd", "A", ts);

        Assert.Equal("hatsune_miku", rig.CharOf("C"));
        Assert.Null(rig.CharOf("D"));
    }

    [Fact]
    public void NullSessionClosing_DoesNotWriteRegular_ReplacedSessionClosing_WritesTheRealCharacter()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "real", T0, DirA);
        rig.Event("PreToolUse", "ghost", T0 + Sec, DirB);
        rig.Event("PreToolUse", "ghost2", T0 + 2 * Sec, DirC);

        // ghost2 ends while still null: the release names no regular key.
        rig.Event("SessionEnd", "ghost2", T0 + Min);
        Release nullRelease = rig.Releases.Single(r => r.Sid == "ghost2");
        Assert.Null(nullRelease.CharId);
        Assert.Null(nullRelease.RegularCwdKey);

        // real ends, ghost is replaced by miku; when ghost ends it holds miku, so DirB's regular becomes miku.
        rig.Event("SessionEnd", "real", T0 + 2 * Min);
        Assert.Equal("hatsune_miku", rig.CharOf("ghost"));
        rig.Event("SessionEnd", "ghost", T0 + 3 * Min);
        Release replacedRelease = rig.Releases.Single(r => r.Sid == "ghost");
        Assert.Equal("hatsune_miku", replacedRelease.CharId);
        Assert.Equal(FolderKeys.CwdKey(DirB), replacedRelease.RegularCwdKey);
    }

    [Fact]
    public void ReplacementCut_DropsMessagesBeforeTheReplacement_KeepsFromTheCutOn_UntilClose()
    {
        var rig = new Rig(new AssignableChar[] { new("hatsune_miku", 1) });
        rig.Event("PreToolUse", "real", T0, DirA);
        rig.Event("PreToolUse", "ghost", T0 + Sec, DirB);
        long cut = T0 + Min;
        Assert.False(rig.Assigner.IsReal("ghost", T0 + 30 * Sec));

        rig.Event("SessionEnd", "real", cut);

        Assert.False(rig.Assigner.IsReal("ghost", cut - 1));
        Assert.True(rig.Assigner.IsReal("ghost", cut));
        Assert.True(rig.Assigner.IsReal("ghost", cut + Hour));
        rig.Event("SessionEnd", "ghost", cut + 5 * Min);
        Assert.True(rig.Assigner.IsReal("ghost", cut + 5 * Min));
        Assert.False(rig.Assigner.IsReal("ghost", cut + 5 * Min + 1));
    }

    [Fact]
    public void FavoriteOrRegularChoiceOnlyDecidesWhichFreeCharacter_NotWhichNullSessionIsServed()
    {
        // Three real characters are busy with x, y, z; n1 (older) and n2 are null. rin (favourite) frees first.
        var rig = new Rig(Three, new[] { new Favorite("kagamine_rin", 50) });
        rig.Event("PreToolUse", "x", T0, DirA);
        rig.Event("PreToolUse", "y", T0 + Sec, DirB);
        rig.Event("PreToolUse", "z", T0 + 2 * Sec, DirC);
        rig.Event("PreToolUse", "n1", T0 + 3 * Sec, DirA);
        rig.Event("PreToolUse", "n2", T0 + 4 * Sec, DirA);
        string whoHoldsRin = rig.Current.Single(p => p.Value.CharId == "kagamine_rin").Key;

        rig.Event("SessionEnd", whoHoldsRin, T0 + Min);

        Assert.Equal("kagamine_rin", rig.CharOf("n1"));
        Assert.Null(rig.CharOf("n2"));
    }
}
