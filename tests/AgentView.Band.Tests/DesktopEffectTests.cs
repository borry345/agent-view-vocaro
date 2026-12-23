using System;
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

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.031, 1)]
    [InlineData(0.9, 29)]
    [InlineData(0.92, 0)]
    [InlineData(100.0, 0)]
    public void The_glowstick_pictures_repeat_from_the_first(double t, int expected) =>
        Assert.Equal(expected, EffectTimeline.Loop(t, 33, 30));

    [Fact]
    public void Without_pictures_nothing_loops() => Assert.Null(EffectTimeline.Loop(1, 33, 0));

    private static NoteSpot Floating(double t, int seed = 7) => Assert.Single(EffectTimeline.FloatNotes(t, seed, 6, 30, 24));

    [Fact]
    public void Humming_floats_one_note_at_a_time_from_the_bottom_up()
    {
        for (int cycle = 0; cycle < 5; cycle++)
        {
            double from = cycle * EffectTimeline.FloatSec;
            var path = Enumerable.Range(0, 100).Select(i => Floating(from + 0.0001 + (i / 100.0 * EffectTimeline.FloatSec))).ToList();

            Assert.Equal(0, path[0].Y, 1);
            Assert.All(path.Zip(path.Skip(1)), p => Assert.True(p.Second.Y < p.First.Y));
            Assert.InRange(path[^1].Y, -36, -35);
            Assert.Equal(0, path[0].Opacity, 2);
            Assert.Equal(1, path[40].Opacity);
            Assert.InRange(path[^1].Opacity, 0, 0.03);
            Assert.All(path, n => Assert.InRange(Math.Abs(n.X), 30 + (24 * 0.35) - 0.001, 30 + (24 * 0.85) + 0.001));
            Assert.Single(path.Select(n => (n.Picture, Math.Sign(n.X))).Distinct());
        }
    }

    [Fact]
    public void Floating_notes_change_side_and_colour_every_time()
    {
        var notes = Enumerable.Range(0, 12).Select(i => Floating((i + 0.5) * EffectTimeline.FloatSec)).ToList();

        Assert.All(notes.Zip(notes.Skip(1)), p => Assert.Equal(-Math.Sign(p.First.X), Math.Sign(p.Second.X)));
        Assert.All(notes.Zip(notes.Skip(1)), p => Assert.NotEqual(p.First.Picture, p.Second.Picture));
        Assert.All(notes, n => Assert.InRange(n.Picture, 0, 5));
    }

    [Fact]
    public void Singing_pops_notes_one_after_another_around_the_upper_half_of_the_head()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 4 }, new[] { 0.01, 0.24, 0.46, 0.7, 30 }
            .Select(t => EffectTimeline.PopNotes(t, 7, 6, 30, 24).Count));

        for (double t = 1; t < 20; t += 0.033)
        {
            IReadOnlyList<NoteSpot> notes = EffectTimeline.PopNotes(t, 7, 6, 30, 24);
            Assert.Equal(4, notes.Select(n => (n.Scale, n.Opacity, n.X)).Distinct().Count());
            Assert.All(notes, n =>
            {
                Assert.InRange(n.Picture, 0, 5);
                Assert.InRange(n.Scale, 0, 1.2);
                Assert.InRange(n.Opacity, 0, 1);

                // Back to where it popped up: it only rises while it fades.
                double y = n.Y + ((1 - n.Opacity) * 24 * 0.3);
                Assert.InRange(Math.Sqrt((n.X * n.X) + (y * y)), 30 + (24 * 0.5) - 0.001, 30 + (24 * 0.9) + 0.001);
                Assert.InRange(Math.Atan2(n.X, -y) * 180 / Math.PI, -80.001, 80.001);
            });
        }
    }

    [Fact]
    public void A_popped_note_overshoots_then_fades_and_the_next_is_elsewhere()
    {
        NoteSpot At(double p, int cycle = 0) => EffectTimeline.PopNotes((cycle + p) * EffectTimeline.PopSec, 7, 6, 30, 24)[0];

        Assert.Equal((0.0, 1.0), (At(0).Scale, At(0).Opacity));
        Assert.Equal(1.2, At(0.2).Scale, 3);
        Assert.Equal((1.0, 1.0), (At(0.5).Scale, At(0.5).Opacity));
        Assert.InRange(At(0.99).Opacity, 0, 0.03);

        var places = Enumerable.Range(0, 30).Select(c => At(0.5, c)).ToList();
        Assert.Equal(30, places.Select(n => n.X).Distinct().Count());
        Assert.Contains(places, n => n.X < -20);
        Assert.Contains(places, n => n.X > 20);
        Assert.Equal(6, places.Select(n => n.Picture).Distinct().Count());
    }

    [Fact]
    public void Notes_are_the_same_for_the_same_seed_only()
    {
        Assert.Equal(EffectTimeline.PopNotes(5, 1, 6, 30, 24), EffectTimeline.PopNotes(5, 1, 6, 30, 24));
        Assert.NotEqual(EffectTimeline.PopNotes(5, 1, 6, 30, 24), EffectTimeline.PopNotes(5, 2, 6, 30, 24));
        Assert.Equal(Floating(5, 1), Floating(5, 1));
        Assert.True(Enumerable.Range(0, 20).Select(seed => (Floating(5, seed).Picture, Math.Sign(Floating(5, seed).X))).Distinct().Count() > 3);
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
