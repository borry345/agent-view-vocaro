using System;
using System.Collections.Generic;

namespace AgentView.Core.Desktop;

/// <summary>F23: the surfaces characters can stand on, from the window list (front to back).</summary>
public static class SurfaceMap
{
    /// <summary>
    /// The floor (work area bottom) plus the parts of every window top that no window in front covers. A top with less than
    /// headroom above it (a maximized window) or narrower than minWidth is no surface.
    /// </summary>
    public static IReadOnlyList<Surface> Build(IReadOnlyList<WindowRect> frontToBack, DesktopBounds bounds, double headroom, double minWidth)
    {
        ArgumentNullException.ThrowIfNull(frontToBack);
        ArgumentNullException.ThrowIfNull(bounds);
        var surfaces = new List<Surface> { new(bounds.Left, bounds.Right, bounds.Bottom, 0) };
        for (int i = 0; i < frontToBack.Count; i++)
        {
            WindowRect w = frontToBack[i];
            if (w.Top - headroom < bounds.Top || w.Top >= bounds.Bottom)
            {
                continue;
            }

            var pieces = new List<(double L, double R)> { (Math.Max(w.Left, bounds.Left), Math.Min(w.Right, bounds.Right)) };
            for (int j = 0; j < i; j++)
            {
                WindowRect front = frontToBack[j];
                if (front.Top <= w.Top && w.Top < front.Bottom)
                {
                    pieces = Cut(pieces, front.Left, front.Right);
                }
            }

            foreach ((double l, double r) in pieces)
            {
                if (r - l >= minWidth)
                {
                    surfaces.Add(new Surface(l, r, w.Top, w.Id));
                }
            }
        }

        return surfaces;
    }

    private static List<(double L, double R)> Cut(List<(double L, double R)> pieces, double from, double to)
    {
        var left = new List<(double L, double R)>();
        foreach ((double l, double r) in pieces)
        {
            if (to <= l || from >= r)
            {
                left.Add((l, r));
                continue;
            }

            if (from > l)
            {
                left.Add((l, from));
            }

            if (to < r)
            {
                left.Add((to, r));
            }
        }

        return left;
    }
}
