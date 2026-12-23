using System.Collections.Generic;
using System.Linq;
using AgentView.Core.Desktop;
using AgentView.Core.Types;
using Xunit;
using static AgentView.Band.Tests.BandTestKit;

namespace AgentView.Band.Tests;

/// <summary>TA23-9: effect frames in step with the rig motions, and when a notification sound is due.</summary>
public sealed class DesktopEffectTests
{
    [Theory]
    [InlineData(0.0, 7, 2, 0)]
    [InlineData(0.25, 7, 2, 3)]
    [InlineData(0.834, 7, 2, 3)]
    [InlineData(1.2, 7, 2, -1)]
    [InlineData(0.334, 14, 1, 4)]
    [InlineData(1.17, 14, 1, -1)]
    public void Frame_at_12_fps(double t, int count, int loops, int expected) =>
        Assert.Equal(expected, EffectTimeline.Frame(t, 12, count, loops) ?? -1);

    [Fact]
    public void Every_pat_sounds_at_the_picture_with_the_hand_lowest()
    {
        Assert.Equal(new[] { 0.1875, 0.625, 1.0625, 1.5 }, EffectTimeline.PatSounds);
        Assert.All(EffectTimeline.PatSounds, t => Assert.Equal(3, EffectTimeline.Frame(t, 16, 7, 4)));
    }

    [Fact]
    public void A_sound_time_is_hit_once()
    {
        Assert.Equal(0, EffectTimeline.Hits(EffectTimeline.PatSounds, -1, 0.18));
        Assert.Equal(1, EffectTimeline.Hits(EffectTimeline.PatSounds, 0.18, 0.2));
        Assert.Equal(0, EffectTimeline.Hits(EffectTimeline.PatSounds, 0.2, 0.3));
        Assert.Equal(1, EffectTimeline.Hits(EffectTimeline.PatSounds, 0.6, 0.64));
        Assert.Equal(1, EffectTimeline.Hits(EffectTimeline.BonkSounds, 0.3, 0.34));
    }

    private static (bool Received, bool Sent) See(SoundCues cues, IReadOnlyList<SessionEffect>? effects = null, params SessionView[] sessions) =>
        cues.Observe(Model(sessions, effects: effects));

    [Fact]
    public void The_first_look_is_silent_even_with_calls()
    {
        Assert.Equal((false, false), See(new SoundCues(), null, Session("s1", UnitState.Asking)));
    }

    [Fact]
    public void A_new_call_is_received_and_the_answer_is_sent()
    {
        var cues = new SoundCues();
        See(cues, null, Session("s1", UnitState.Working));

        Assert.Equal((true, false), See(cues, null, Session("s1", UnitState.Permission)));
        Assert.Equal((false, false), See(cues, null, Session("s1", UnitState.Permission)));
        Assert.Equal((false, true), See(cues, null, Session("s1", UnitState.Working)));
        Assert.Equal((false, false), See(cues, null, Session("s1", UnitState.Working)));
    }

    [Fact]
    public void A_completion_is_received_once_and_a_new_prompt_is_sent()
    {
        var cues = new SoundCues();
        See(cues, null, Session("s1", UnitState.Working));
        var done = new[] { new SessionEffect("s1", new CardEffect("complete", 10, 99, 0)) };

        Assert.Equal((true, false), See(cues, done, Session("s1", UnitState.Humming)));
        Assert.Equal((false, false), See(cues, done, Session("s1", UnitState.Humming)));
        Assert.Equal((false, true), See(cues, null, Session("s1", UnitState.Working)));
    }

    [Fact]
    public void A_new_session_is_not_a_sent_message()
    {
        var cues = new SoundCues();
        See(cues);
        Assert.Equal((false, false), See(cues, null, Session("s9", UnitState.Working)));
    }

    [Fact]
    public void Angry_shows_a_burst_of_bolts_all_at_once()
    {
        for (long ms = 0; ms < 3000; ms += 100)
        {
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, EffectTimeline.AngerBolts(furious: true, ms));
        }
    }

    [Fact]
    public void Annoyed_shows_one_or_two_bolts_now_and_then()
    {
        var seen = Enumerable.Range(0, 100).Select(i => EffectTimeline.AngerBolts(furious: false, i * 60L)).ToList();

        Assert.Equal(new[] { 0, 1, 2 }, seen.Select(s => s.Count).Distinct().OrderBy(n => n));
        Assert.All(seen, s => Assert.All(s, slot => Assert.InRange(slot, 0, 4)));
        Assert.True(seen.SelectMany(s => s).Distinct().Count() >= 4);
    }
}
