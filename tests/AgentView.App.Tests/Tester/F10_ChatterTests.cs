using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.App.Tests.Tester;

/// <summary>F10 abstract chatter (TA10-*): Chatter public surface plus Engine.Snapshot().Chat. Expected rows come from chatter.json.</summary>
public sealed class F10_ChatterTests
{
    private static readonly string[] ChatKinds = { "chat", "praise", "prank" };

    private static ChatterConfig Cfg => Fx.Defaults.Chatter;

    private static ChatLine DrawDue(Chatter chatter, IReadOnlyList<string> people, Func<string, int>? stage = null)
    {
        Assert.Null(chatter.Tick(0, people, stage));
        long due = chatter.NextAtMono!.Value;
        Assert.Null(chatter.Tick(due - 1, people, stage));
        ChatLine? line = chatter.Tick(due, people, stage);
        Assert.NotNull(line);
        return line!;
    }

    [Fact]
    public void TA10_1_TwoCharacters_GetAnEmoteAndAnAnswer_FromDataRows()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            ChatLine line = DrawDue(new Chatter(Cfg, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 3);

            Assert.Contains(line.Kind, ChatKinds);
            Assert.NotNull(line.CharB);
            Assert.NotEqual(line.CharA, line.CharB);
            Assert.Contains(line.CharA, new[] { "hatsune_miku", "kagamine_rin" });
            Assert.Contains(line.CharB!, new[] { "hatsune_miku", "kagamine_rin" });
            Assert.False(string.IsNullOrEmpty(line.Icon));
            Assert.Contains(Cfg.Lines, r => r.Kind == line.Kind && r.Icon == line.Icon && r.Reply!.Contains(line.Reply));
            Assert.False(string.IsNullOrWhiteSpace(Fx.Defaults.Emotes.Emotes[line.Icon]));
            Assert.False(string.IsNullOrWhiteSpace(Fx.Defaults.Emotes.Emotes[line.Reply!]));
        }
    }

    [Fact]
    public void TA10_1_AllThreeKindsAppearInTheData_AndAreReachable()
    {
        var kinds = new HashSet<string>();
        for (int seed = 0; seed < 300; seed++)
        {
            kinds.Add(DrawDue(new Chatter(Cfg, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 3).Kind);
        }

        Assert.Equal(ChatKinds.OrderBy(k => k), kinds.OrderBy(k => k));
    }

    [Fact]
    public void TA10_1_Interval_FirstChatIsDueInsideTheDataRange_NotBefore()
    {
        long min = Cfg.IntervalSec[0] * 1_000L;
        long max = Cfg.IntervalSec[1] * 1_000L;
        for (int seed = 0; seed < 200; seed++)
        {
            var chatter = new Chatter(Cfg, new Random(seed));
            chatter.Tick(5_000, new[] { "hatsune_miku", "kagamine_rin" });
            long delay = chatter.NextAtMono!.Value - 5_000;

            Assert.InRange(delay, min, max);
            Assert.Null(chatter.Tick(5_000 + min - 1, new[] { "hatsune_miku", "kagamine_rin" }));
        }
    }

    [Fact]
    public void TA10_1_AfterAChat_TheNextOneIsRescheduledInsideTheRange()
    {
        var chatter = new Chatter(Cfg, new Random(7));
        long min = Cfg.IntervalSec[0] * 1_000L;
        long max = Cfg.IntervalSec[1] * 1_000L;
        chatter.Tick(0, new[] { "hatsune_miku", "kagamine_rin" });
        long now = chatter.NextAtMono!.Value;
        for (int i = 0; i < 20; i++)
        {
            Assert.NotNull(chatter.Tick(now, new[] { "hatsune_miku", "kagamine_rin" }, _ => 3));
            long gap = chatter.NextAtMono!.Value - now;
            Assert.InRange(gap, min, max);
            now = chatter.NextAtMono.Value;
        }
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(600, 600)]
    public void TA10_5_ChangingTheIntervalData_ChangesTheChatFrequency(int sec, int sec2)
    {
        ChatterConfig cfg = Cfg with { IntervalSec = new[] { sec, sec2 } };
        var chatter = new Chatter(cfg, new Random(3));
        chatter.Tick(0, new[] { "hatsune_miku", "kagamine_rin" });

        Assert.Equal(sec * 1_000L, chatter.NextAtMono);
        Assert.Null(chatter.Tick((sec * 1_000L) - 1, new[] { "hatsune_miku", "kagamine_rin" }, _ => 3));
        Assert.NotNull(chatter.Tick(sec * 1_000L, new[] { "hatsune_miku", "kagamine_rin" }, _ => 3));
    }

    [Fact]
    public void TA10_5_ShorterIntervalData_GivesMoreChatsInTheSameWindow()
    {
        int CountIn(int sec)
        {
            var chatter = new Chatter(Cfg with { IntervalSec = new[] { sec, sec } }, new Random(1));
            int n = 0;
            for (long t = 0; t <= 3_600_000; t += 1_000)
            {
                if (chatter.Tick(t, new[] { "hatsune_miku", "kagamine_rin" }, _ => 3) is not null)
                {
                    n++;
                }
            }

            return n;
        }

        Assert.True(CountIn(60) > CountIn(240));
    }

    [Theory]
    [InlineData("hatsune_miku")]
    [InlineData("hatsune_miku", "hatsune_miku")]
    [InlineData("hatsune_miku", "", "hatsune_miku")]
    public void TA10_4_OneDistinctCharacter_MonologueNotDialogue(params string[] visible)
    {
        for (int seed = 0; seed < 50; seed++)
        {
            ChatLine line = DrawDue(new Chatter(Cfg, new Random(seed)), visible);

            Assert.Equal("solo", line.Kind);
            Assert.Equal("hatsune_miku", line.CharA);
            Assert.Null(line.CharB);
            Assert.Null(line.Reply);
            Assert.Contains(Cfg.Lines, r => r.Kind == "solo" && r.Icon == line.Icon);
        }
    }

    [Fact]
    public void TA10_4_NoCharacter_NoChat()
    {
        var chatter = new Chatter(Cfg, new Random(1));
        chatter.Tick(0, Array.Empty<string>());
        Assert.Null(chatter.Tick(chatter.NextAtMono!.Value, Array.Empty<string>()));
    }

    [Fact]
    public void TA10_6_EveryLineComesFromADataRow_AndRowsWithAMinStageAreGated()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            ChatLine low = DrawDue(new Chatter(Cfg, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 2);
            Assert.NotEqual(("praise", "heart"), (low.Kind, low.Icon));
            ChatLine none = DrawDue(new Chatter(Cfg, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" });
            Assert.NotEqual(("praise", "heart"), (none.Kind, none.Icon));
        }

        bool seen = false;
        for (int seed = 0; seed < 300 && !seen; seed++)
        {
            ChatLine high = DrawDue(new Chatter(Cfg, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 3);
            seen = (high.Kind, high.Icon) == ("praise", "heart");
        }

        Assert.True(seen);
    }

    [Fact]
    public void TA10_6_DataOnlyDefinesTheLines_ReplacingTheRowsReplacesTheOutput()
    {
        ChatterConfig only = Cfg with
        {
            Lines = new[] { new ChatterLine("chat", "star", new[] { "ok" }, null), new ChatterLine("solo", "yum", null, null) },
        };
        for (int seed = 0; seed < 50; seed++)
        {
            ChatLine pair = DrawDue(new Chatter(only, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" });
            ChatLine solo = DrawDue(new Chatter(only, new Random(seed)), new[] { "hatsune_miku" });
            Assert.Equal(("chat", "star", "ok"), (pair.Kind, pair.Icon, pair.Reply));
            Assert.Equal(("solo", "yum", null), (solo.Kind, solo.Icon, solo.Reply));
        }
    }

    [Fact]
    public void TA10_6_EveryDataRowHasExistingEmotes()
    {
        Assert.NotEmpty(Cfg.Lines);
        foreach (ChatterLine row in Cfg.Lines)
        {
            foreach (string name in (row.Reply ?? Array.Empty<string>()).Append(row.Icon))
            {
                Assert.True(Fx.Defaults.Emotes.Emotes.TryGetValue(name, out string? glyph), name);
                Assert.False(string.IsNullOrWhiteSpace(glyph));
            }
        }
    }

    [Fact]
    public void TA10_3_EngineChat_LeavesAffectionAndMoodUntouched_ComparedWithARunWithoutAnyChat()
    {
        // Control run: identical inputs, but chatter.json has no rows, so no chat can ever be produced.
        GameData silent = Fx.Defaults with { Chatter = Cfg with { Lines = Array.Empty<ChatterLine>() } };
        using var talking = new G4Rig(G4.Save(0, "hatsune_miku", "kagamine_rin"));
        using var control = new G4Rig(G4.Save(0, "hatsune_miku", "kagamine_rin"), silent);
        talking.Open("A", G4.T0 + G4.Sec);
        control.Open("A", G4.T0 + G4.Sec);
        bool sawChat = false;
        for (long t = 0; t <= 2_000_000; t += 5_000)
        {
            talking.Engine.Tick(G4.T0 + t, t);
            control.Engine.Tick(G4.T0 + t, t);
            sawChat |= talking.Engine.Snapshot().Chat is not null;
            Assert.Null(control.Engine.Snapshot().Chat);
        }

        Assert.True(sawChat);
        foreach (string id in new[] { "hatsune_miku", "kagamine_rin" })
        {
            Assert.Equal(control.Save.Characters[id].Affection, talking.Save.Characters[id].Affection);
            Assert.Equal(control.Save.Characters[id].Mood, talking.Save.Characters[id].Mood);
        }
    }

    [Fact]
    public void TA10_2_WorkingAndRestingCharactersAreBothChatPartners()
    {
        // miku works (session A), rin has no session (resting); the only possible pair is {miku, rin}.
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku", "kagamine_rin"));
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Engine.Tick(G4.T0, 0);
        long mono = 400 * G4.Sec;
        rig.Engine.Tick(G4.T0 + mono, mono);

        ChatLine chat = rig.Engine.Snapshot().Chat!;

        Assert.NotNull(chat);
        Assert.Equal(new[] { "hatsune_miku", "kagamine_rin" }, new[] { chat.CharA, chat.CharB! }.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(UnitState.Working, rig.Engine.Snapshot().Sessions.Single().MainState);
    }

    [Fact]
    public void TA10_4_EngineWithOneCharacterWhoHasSeveralUnits_ShowsAMonologue()
    {
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Event("SubagentStart", "A", G4.T0 + (2 * G4.Sec), aid: "sub1");
        long mono = 400 * G4.Sec;
        rig.Engine.Tick(G4.T0 + mono, mono);

        BandModel model = rig.Engine.Snapshot();

        Assert.Equal(2, model.Sessions.Single().Units.Count);
        Assert.Equal("solo", model.Chat!.Kind);
        Assert.Null(model.Chat.CharB);
    }

    [Fact]
    public void TA10_1_NullCharacterSession_IsNotAChatPartner()
    {
        // One real character plus a null-character session: still a single real person, so only a monologue.
        using var rig = new G4Rig(G4.Save(0, "hatsune_miku"));
        rig.Engine.Tick(G4.T0, 0);
        rig.Open("A", G4.T0 + G4.Sec);
        rig.Open("B", G4.T0 + (2 * G4.Sec), @"D:\repo\beta");
        long mono = 400 * G4.Sec;
        rig.Engine.Tick(G4.T0 + mono, mono);

        Assert.Null(rig.Engine.Snapshot().Assignments.Single(a => a.Sid == "B").CharId);
        Assert.Equal("solo", rig.Engine.Snapshot().Chat!.Kind);
    }

    [Fact]
    public void TA10_7_SourceCode_HasNoLlmOrNetworkClient()
    {
        // Static scan of src/**/*.cs: no HTTP client types and no LLM vendor endpoints (the check "no LLM line generation").
        var pattern = new Regex(@"HttpClient|WebClient|HttpWebRequest|System\.Net\.Http|api\.anthropic|openai", RegexOptions.IgnoreCase);
        string src = Path.Combine(Fx.RepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(p => pattern.IsMatch(File.ReadAllText(p)))
            .Select(p => Path.GetRelativePath(src, p))
            .ToList();

        Assert.Empty(hits);
    }
}
