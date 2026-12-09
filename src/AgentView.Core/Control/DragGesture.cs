using System;
using AgentView.Core.Types;

namespace AgentView.Core.Control;

/// <summary>R52: when a press turns into a drag. The dorm window, the desktop and the band share it.</summary>
public static class DragGesture
{
    /// <summary>True when the straight-line distance between the press and now is above the threshold.</summary>
    public static bool Exceeds(PointD press, PointD now, double threshold)
    {
        ArgumentNullException.ThrowIfNull(press);
        ArgumentNullException.ThrowIfNull(now);
        double dx = now.X - press.X;
        double dy = now.Y - press.Y;
        return (dx * dx) + (dy * dy) > threshold * threshold;
    }
}
