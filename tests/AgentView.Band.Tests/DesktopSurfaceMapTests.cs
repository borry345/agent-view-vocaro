using System.Linq;
using AgentView.Core.Desktop;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>TA23-3: the walking surfaces are the work area bottom and the uncovered parts of window top edges.</summary>
public sealed class DesktopSurfaceMapTests
{
    private static readonly DesktopBounds Bounds = new(0, 0, 1920, 1040);

    [Fact]
    public void The_floor_is_always_there()
    {
        Surface floor = Assert.Single(SurfaceMap.Build(System.Array.Empty<WindowRect>(), Bounds, 150, 40));
        Assert.Equal(new Surface(0, 1920, 1040, 0), floor);
    }

    [Fact]
    public void Maximized_window_top_is_not_a_surface() =>
        Assert.Single(SurfaceMap.Build(new[] { new WindowRect(7, 0, 0, 1920, 1040) }, Bounds, 150, 40));

    [Fact]
    public void Covered_part_of_a_window_top_is_cut()
    {
        var s = SurfaceMap.Build(new[] { new WindowRect(1, 400, 300, 600, 900), new WindowRect(2, 200, 500, 900, 900) }, Bounds, 150, 40);
        Assert.Equal(new[] { (200d, 400d), (600d, 900d) }, s.Where(x => x.OwnerId == 2).Select(x => (x.Left, x.Right)).OrderBy(x => x.Item1));
    }

    [Fact]
    public void Pieces_outside_the_work_area_or_too_narrow_are_dropped()
    {
        var s = SurfaceMap.Build(
            new[] { new WindowRect(1, -300, 400, 100, 900), new WindowRect(2, 500, 400, 530, 900), new WindowRect(3, 900, 1040, 1200, 1100) },
            Bounds, 150, 40);
        Assert.Equal((0d, 100d), s.Where(x => x.OwnerId == 1).Select(x => (x.Left, x.Right)).Single());
        Assert.DoesNotContain(s, x => x.OwnerId == 2 || x.OwnerId == 3);
    }
}
