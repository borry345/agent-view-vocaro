using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentView.Core.Desktop;

/// <summary>One note on screen: which picture, its centre from the centre of the head (DIP, y down), its scale and opacity.</summary>
public readonly record struct NoteSpot(int Picture, double X, double Y, double Scale, double Opacity);

/// <summary>Which effect picture is on screen, and when its sound is due, in seconds from the start of the rig motion.</summary>
public static class EffectTimeline
{
    /// <summary>The moments the pet motion squashes the head: two each time it is played, and it is played twice.</summary>
    public static readonly IReadOnlyList<double> PatSounds = new[] { 0.1875, 0.625, 1.0625, 1.5 };

    /// <summary>The moment the bonk motion is hit.</summary>
    public static readonly IReadOnlyList<double> BonkSounds = new[] { 0.333 };

    /// <summary>The most notes on screen at once.</summary>
    public const int NoteSlots = 4;

    /// <summary>How long one note is on screen (seconds).</summary>
    public const double FloatSec = 1.8;

    /// <summary>How long one note of a popping slot is on screen (seconds).</summary>
    public const double PopSec = 0.9;

    /// <summary>How far to the side of straight up a note pops (degrees).</summary>
    public const double PopArc = 80;

    private static readonly IReadOnlyList<int> EveryBolt = new[] { 0, 1, 2, 3, 4 };

    /// <summary>
    /// Which of the five places around the head (0 left .. 4 right) show a lightning bolt: all of them when furious, one or
    /// two now and then when only annoyed.
    /// </summary>
    public static IReadOnlyList<int> AngerBolts(bool furious, long ms)
    {
        if (furious)
        {
            return EveryBolt;
        }

        // A 700 ms beat: bolts for the first 450 ms, then a pause; the places move from beat to beat.
        long beat = ms / 700;
        if (ms % 700 >= 450)
        {
            return Array.Empty<int>();
        }

        int first = (int)(beat * 3 % 5);
        return beat % 2 == 0 ? new[] { first } : new[] { first, (first + 2) % 5 };
    }

    /// <summary>Picture index at tSec, or null once the pictures were played loops times.</summary>
    public static int? Frame(double tSec, int fps, int count, int loops)
    {
        int index = (int)Math.Floor((tSec * fps) + 1e-6);
        return count <= 0 || index < 0 || index >= count * loops ? null : index % count;
    }

    /// <summary>Picture index at tSec of pictures that repeat for as long as the motion plays, or null without pictures.</summary>
    public static int? Loop(double tSec, int fps, int count) =>
        count <= 0 ? null : (int)((long)Math.Floor((tSec * fps) + 1e-6) % count);

    /// <summary>
    /// Humming: one note at a time rises beside the head with a little sway, on the other side and in the next colour each
    /// time. The seed picks the first side and colour.
    /// </summary>
    public static IReadOnlyList<NoteSpot> FloatNotes(double tSec, int seed, int pictures, double headRadius, double size)
    {
        int cycle = (int)(tSec / FloatSec);
        double p = (tSec / FloatSec) - cycle;
        int first = (int)(Chance(seed, 0, 0, 0) * pictures);
        int side = (cycle + (Chance(seed, 0, 0, 1) < 0.5 ? 0 : 1)) % 2 == 0 ? -1 : 1;
        double x = (side * (headRadius + (size * 0.6))) + (Math.Sin(p * Math.PI * 2) * size * 0.25);
        double opacity = Math.Min(1, Math.Min(p / 0.15, (1 - p) / 0.4));
        return new[] { new NoteSpot((first + cycle) % pictures, x, -p * size * 1.5, 1, opacity) };
    }

    /// <summary>Singing: notes pop up around the upper half of the head one after another, each time in another place and colour.</summary>
    public static IReadOnlyList<NoteSpot> PopNotes(double tSec, int seed, int pictures, double headRadius, double size)
    {
        var notes = new List<NoteSpot>(NoteSlots);
        for (int slot = 0; slot < NoteSlots; slot++)
        {
            double t = (tSec / PopSec) - ((double)slot / NoteSlots);
            if (t < 0)
            {
                break;
            }

            int cycle = (int)t;
            double p = t - cycle;
            double angle = ((Chance(seed, slot, cycle, 0) * 2) - 1) * PopArc * Math.PI / 180;
            double reach = headRadius + (size * (0.5 + (0.4 * Chance(seed, slot, cycle, 1))));
            double scale = p < 0.2 ? p / 0.2 * 1.2 : p < 0.3 ? 1.2 - ((p - 0.2) / 0.1 * 0.2) : 1;
            double fade = Math.Max(0, (p - 0.6) / 0.4);
            notes.Add(new NoteSpot((int)(Chance(seed, slot, cycle, 2) * pictures), Math.Sin(angle) * reach,
                (-Math.Cos(angle) * reach) - (fade * size * 0.3), scale, 1 - fade));
        }

        return notes;
    }

    /// <summary>How many of the sound times lie in (fromSec, toSec].</summary>
    public static int Hits(IReadOnlyList<double> times, double fromSec, double toSec) => times.Count(t => t > fromSec && t <= toSec);

    /// <summary>A number in [0, 1) that looks random but is always the same for the same note; salt tells its uses apart.</summary>
    private static double Chance(int seed, int slot, int cycle, int salt)
    {
        unchecked
        {
            uint h = (uint)seed;
            foreach (int part in new[] { slot, cycle, salt })
            {
                h = (h ^ (uint)part) * 0x9E3779B1;
                h = (h ^ (h >> 15)) * 0x85EBCA77;
                h ^= h >> 13;
            }

            return h / 4294967296.0;
        }
    }
}
