using System;

namespace AgentView.App.Desktop;

/// <summary>How a single picture moves in place of rig animations: a bob (DIP, negative is up) and a tilt (degrees).</summary>
internal static class PictureMotion
{
    internal static (double OffsetY, double AngleDeg) At(string motion, double tSec) => motion switch
    {
        "walk" => (-Math.Abs(Math.Sin(tSec * Math.PI * 4)) * 6, 0),
        "carried" => (0, Math.Sin(tSec * Math.PI * 2.4) * 8),
        "wave" or "question" or "alert" => (0, Math.Sin(tSec * Math.PI * 3) * 6),
        "complete" or "react" or "greet" or "laugh" => (-Math.Abs(Math.Sin(tSec * Math.PI * 3)) * 10, 0),
        "pet" => (Math.Abs(Math.Sin(tSec * Math.PI * 12 / 7)) * 4, 0),
        "bonk" when tSec < 1 => (0, Math.Sin(tSec * Math.PI * 8) * 10 * (1 - tSec)),
        _ => (0, 0),
    };
}
