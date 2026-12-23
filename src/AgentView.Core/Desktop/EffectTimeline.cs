using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentView.Core.Desktop;

/// <summary>Which effect picture is on screen, and when its sound is due, in seconds from the start of the rig motion.</summary>
public static class EffectTimeline
{
    /// <summary>The moments the pet motion squashes the head: two each time it is played, and it is played twice.</summary>
    public static readonly IReadOnlyList<double> PatSounds = new[] { 0.1875, 0.625, 1.0625, 1.5 };

    /// <summary>The moment the bonk motion is hit.</summary>
    public static readonly IReadOnlyList<double> BonkSounds = new[] { 0.333 };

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

    /// <summary>How many of the sound times lie in (fromSec, toSec].</summary>
    public static int Hits(IReadOnlyList<double> times, double fromSec, double toSec) => times.Count(t => t > fromSec && t <= toSec);
}
