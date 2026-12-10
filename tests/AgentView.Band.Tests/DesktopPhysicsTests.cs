using AgentView.Core.Desktop;
using Xunit;

namespace AgentView.Band.Tests;

/// <summary>TA23-3: gravity, standing on surfaces, walking and dragging.</summary>
public sealed class DesktopPhysicsTests
{
    private static readonly DesktopBounds Bounds = new(0, 0, 1920, 1040);
    private static readonly PhysicsConfig Cfg = new(1600, 1200, 60);
    private static readonly Surface[] Floor = { new(0, 1920, 1040, 0) };
    private static readonly Surface[] WithWindow = { new(0, 1920, 1040, 0), new(100, 500, 600, 5) };

    private static BodyState Falling(double x, double y) => new(x, y, BodyMode.Falling, 0, 0, false, null, false);

    private static BodyState Settle(BodyState b, Surface[] surfaces)
    {
        for (int i = 0; i < 300 && b.Mode is BodyMode.Falling or BodyMode.Walking; i++)
        {
            b = BodyPhysics.Step(b, surfaces, Bounds, Cfg, 1.0 / 30);
        }

        return b;
    }

    [Fact]
    public void Falls_and_lands_on_the_highest_surface_below()
    {
        BodyState b = Settle(Falling(300, 100), WithWindow);
        Assert.Equal((BodyMode.Standing, 600d, 5L), (b.Mode, b.Y, b.OnId));
    }

    [Fact]
    public void Falls_when_its_window_moves()
    {
        BodyState b = Settle(Falling(300, 100), WithWindow);
        b = BodyPhysics.Step(b, new[] { Floor[0], new Surface(100, 500, 610, 5) }, Bounds, Cfg, 1.0 / 30);
        Assert.Equal(BodyMode.Falling, b.Mode);
        Assert.Equal(1040, Settle(BodyPhysics.Step(b, Floor, Bounds, Cfg, 1.0 / 30), Floor).Y);
    }

    [Fact]
    public void Walking_turns_back_at_the_screen_edge()
    {
        BodyState b = BodyPhysics.WalkTo(Settle(Falling(1900, 1000), Floor), 3000);
        b = Settle(b, Floor);
        Assert.Equal((BodyMode.Standing, 1920d, true), (b.Mode, b.X, b.FacingLeft));
    }

    [Fact]
    public void Walking_stops_at_the_target()
    {
        BodyState b = Settle(BodyPhysics.WalkTo(Settle(Falling(300, 1000), Floor), 200), Floor);
        Assert.Equal((BodyMode.Standing, 200d, true, (double?)null), (b.Mode, b.X, b.FacingLeft, b.TargetX));
    }

    [Fact]
    public void DropToFloor_passes_through_windows()
    {
        BodyState b = Settle(BodyPhysics.DropToFloor(Settle(Falling(300, 100), WithWindow)), WithWindow);
        Assert.Equal((BodyMode.Standing, 1040d, 0L, false), (b.Mode, b.Y, b.OnId, b.FloorOnly));
    }

    [Fact]
    public void Held_body_ignores_gravity_and_falls_after_release()
    {
        BodyState held = BodyPhysics.Hold(Falling(10, 10), 700, 200);
        Assert.Equal(held, BodyPhysics.Step(held, Floor, Bounds, Cfg, 1));
        Assert.Equal(BodyMode.Falling, BodyPhysics.Release(held).Mode);
    }

    [Fact]
    public void A_body_below_a_raised_floor_is_put_on_it()
    {
        BodyState b = new(300, 1080, BodyMode.Standing, 0, 0, false, null, false);
        Assert.Equal(1040, BodyPhysics.Step(b, Floor, Bounds, Cfg, 1.0 / 30).Y);
    }
}
