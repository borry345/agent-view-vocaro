using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentView.Core.Desktop;

/// <summary>Which effect picture is on screen, and when its sound is due, in seconds from the start of the rig motion.</summary>
public static class EffectTimeline
{
    /// <summary>The two moments the pet motion squashes the head.</summary>
    public static readonly IReadOnlyList<double> PatSounds = new[] { 0.25, 0.833 };

    /// <summary>The moment the bonk motion is hit.</summary>
    public static readonly IReadOnlyList<double> BonkSounds = new[] { 0.333 };

    /// <summary>Picture index at tSec, or null once the pictures were played loops times.</summary>
    public static int? Frame(double tSec, int fps, int count, int loops)
    {
        int index = (int)Math.Floor((tSec * fps) + 1e-6);
        return count <= 0 || index < 0 || index >= count * loops ? null : index % count;
    }

    /// <summary>How many of the sound times lie in (fromSec, toSec].</summary>
    public static int Hits(IReadOnlyList<double> times, double fromSec, double toSec) => times.Count(t => t > fromSec && t <= toSec);
}
