using System;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R55: where the band window sits. Right edge only; the bottom edge is the saved value.</summary>
public static class BandPlacement
{
    /// <summary>
    /// The band rectangle: x on the right edge of the work area, bottom edge = <paramref name="bottom"/> clamped to
    /// [work top + height, work bottom]. Display only; the saved value stays as it is.
    /// </summary>
    public static Rect Place(double bottom, double width, double height, Rect workArea)
    {
        ArgumentNullException.ThrowIfNull(workArea);
        double max = workArea.Y + workArea.H;
        double min = Math.Min(workArea.Y + height, max);
        double clamped = Math.Min(max, Math.Max(min, bottom));
        return new Rect(workArea.X + workArea.W - width, clamped - height, width, height);
    }

    /// <summary>Default bottom edge: the bottom of the primary work area, just above the taskbar.</summary>
    public static double DefaultBottom(Rect primaryWorkArea)
    {
        ArgumentNullException.ThrowIfNull(primaryWorkArea);
        return primaryWorkArea.Y + primaryWorkArea.H;
    }
}
