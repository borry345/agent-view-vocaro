using System;
using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.Game.Tests;

public sealed class ChatterTests
{
    private static ChatLine? FireOnce(Chatter chatter, IReadOnlyList<string> visible, Func<string, int>? stageOf = null)
    {
        chatter.Tick(0, visible, stageOf);
        return chatter.Tick(chatter.NextAtMono!.Value, visible, stageOf);
    }

    [Fact]
    public void Intervals_StayInRange_TA10_1()
    {
        var chatter = new Chatter(Fx.Data.Chatter, new Random(7));
        long mono = 0;
        chatter.Tick(mono, new[] { "hatsune_miku" });
        for (int i = 0; i < 1_000; i++)
        {
            long next = chatter.NextAtMono!.Value;
            Assert.InRange(next - mono, 120_000, 360_000);
            Assert.Null(chatter.Tick(next - 1, new[] { "hatsune_miku" }));
            mono = next;
            chatter.Tick(mono, new[] { "hatsune_miku" });
        }
    }

    [Fact]
    public void OneVisibleCharacter_SoloOnly_NoneMeansNoChat_TA10_2()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            ChatLine? line = FireOnce(new Chatter(Fx.Data.Chatter, new Random(seed)), new[] { "hatsune_miku", "hatsune_miku" });
            Assert.NotNull(line);
            Assert.Equal("solo", line!.Kind);
            Assert.Equal("hatsune_miku", line.CharA);
            Assert.Null(line.CharB);
        }

        Assert.Null(FireOnce(new Chatter(Fx.Data.Chatter, new Random(1)), Array.Empty<string>()));
    }

    [Fact]
    public void TwoOrMore_PicksTwoDistinctParticipants_NonSoloLine()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            ChatLine? line = FireOnce(new Chatter(Fx.Data.Chatter, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin", "kagamine_len" });
            Assert.NotNull(line);
            Assert.NotEqual("solo", line!.Kind);
            Assert.NotNull(line.CharB);
            Assert.NotEqual(line.CharA, line.CharB);
        }
    }

    [Fact]
    public void MinStageLines_NeedEveryParticipantStage()
    {
        var picked = new HashSet<string>();
        for (int seed = 0; seed < 300; seed++)
        {
            ChatLine? low = FireOnce(new Chatter(Fx.Data.Chatter, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 1);
            Assert.NotEqual("praise/heart", low!.Kind + "/" + low.Icon);
            ChatLine? high = FireOnce(new Chatter(Fx.Data.Chatter, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" }, _ => 3);
            picked.Add(high!.Kind + "/" + high.Icon);
        }

        Assert.Contains("praise/heart", picked);
    }

    [Fact]
    public void TheAnswer_IsOneOfTheReplies_AndASoloLineHasNone_F10()
    {
        ChatterLine prank = Assert.Single(Fx.Data.Chatter.Lines, l => l.Kind == "prank");
        Assert.Equal(new[] { "anger", "dizzy", "grin", "sweat" }, prank.Reply!);
        ChatterConfig only = Fx.Data.Chatter with { Lines = new[] { prank, Fx.Data.Chatter.Lines.Single(l => l.Kind == "solo") } };
        var answers = new HashSet<string?>();
        for (int seed = 0; seed < 200; seed++)
        {
            answers.Add(FireOnce(new Chatter(only, new Random(seed)), new[] { "hatsune_miku", "kagamine_rin" })!.Reply);
            Assert.Null(FireOnce(new Chatter(only, new Random(seed)), new[] { "hatsune_miku" })!.Reply);
        }

        Assert.Equal(prank.Reply!.Order(), answers.Order());
    }

    [Fact]
    public void Chatter_ChangesNoGauge_TA10_3()
    {
        SaveModel save = Fx.Save(0, "hatsune_miku", "kagamine_rin");
        var sim = new CharacterSim(Fx.Data, save);
        save.Characters["hatsune_miku"].Affection = 321;
        save.Characters["kagamine_rin"].GResetSimMs = 42;
        string before = string.Join(";", save.Characters.Select(p => p.Key + ":" + p.Value.Mood + "," + p.Value.Affection + "," + p.Value.GResetSimMs));

        var chatter = new Chatter(Fx.Data.Chatter, new Random(3));
        int lines = 0;
        for (long mono = 0; mono < 100 * Fx.Hour; mono += 30 * Fx.Sec)
        {
            if (chatter.Tick(mono, new[] { "hatsune_miku", "kagamine_rin" }, sim.StageOf) is not null)
            {
                lines++;
            }
        }

        string after = string.Join(";", save.Characters.Select(p => p.Key + ":" + p.Value.Mood + "," + p.Value.Affection + "," + p.Value.GResetSimMs));
        Assert.True(lines > 100);
        Assert.Equal(before, after);
    }
}
