using System;
using System.Collections.Generic;

namespace AgentView.Core.Desktop;

public enum BodyMode
{
    Standing,
    Walking,
    Falling,
    Held,
}

/// <summary>
/// Where one character's feet are (screen pixels) and what moves them. OnId is the surface it stands on; FloorOnly makes a
/// fall ignore windows until it lands.
/// </summary>
public sealed record BodyState(double X, double Y, BodyMode Mode, long OnId, double VelocityY, bool FacingLeft, double? TargetX, bool FloorOnly);

/// <summary>Speeds in pixels per second (the App applies the display scale).</summary>
public sealed record PhysicsConfig(double Gravity, double MaxFall, double WalkSpeed);

/// <summary>F23: gravity, walking and dragging. Pure: every call returns the next state.</summary>
public static class BodyPhysics
{
    public static BodyState Step(BodyState body, IReadOnlyList<Surface> surfaces, DesktopBounds bounds, PhysicsConfig cfg, double dtSec)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(cfg);
        return body.Mode switch
        {
            BodyMode.Held => body,
            BodyMode.Falling => Fall(body, surfaces, bounds, cfg, dtSec),
            _ => OnGround(body, surfaces, bounds, cfg, dtSec),
        };
    }

    public static BodyState Hold(BodyState body, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body with { X = x, Y = y, Mode = BodyMode.Held, OnId = 0, VelocityY = 0, TargetX = null, FloorOnly = false };
    }

    public static BodyState Release(BodyState body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body with { Mode = BodyMode.Falling, VelocityY = 0, TargetX = null };
    }

    public static BodyState WalkTo(BodyState body, double targetX)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Mode is BodyMode.Standing or BodyMode.Walking
            ? body with { Mode = BodyMode.Walking, TargetX = targetX, FacingLeft = targetX < body.X }
            : body;
    }

    public static BodyState DropToFloor(BodyState body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body with { Mode = BodyMode.Falling, OnId = 0, VelocityY = 0, TargetX = null, FloorOnly = true };
    }

    private static BodyState Fall(BodyState body, IReadOnlyList<Surface> surfaces, DesktopBounds bounds, PhysicsConfig cfg, double dtSec)
    {
        double x = Math.Clamp(body.X, bounds.Left, bounds.Right);
        double speed = Math.Min(body.VelocityY + (cfg.Gravity * dtSec), cfg.MaxFall);
        double y = body.Y + (speed * dtSec);
        Surface? land = null;
        foreach (Surface s in surfaces)
        {
            if ((!body.FloorOnly || s.OwnerId == 0) && x >= s.Left && x <= s.Right && s.Y >= body.Y - 0.5 && s.Y <= y
                && (land is null || s.Y < land.Y))
            {
                land = s;
            }
        }

        if (land is null && y >= bounds.Bottom)
        {
            land = new Surface(bounds.Left, bounds.Right, bounds.Bottom, 0);
        }

        return land is null
            ? body with { X = x, Y = y, VelocityY = speed }
            : body with { X = x, Y = land.Y, Mode = BodyMode.Standing, OnId = land.OwnerId, VelocityY = 0, TargetX = null, FloorOnly = false };
    }

    private static BodyState OnGround(BodyState body, IReadOnlyList<Surface> surfaces, DesktopBounds bounds, PhysicsConfig cfg, double dtSec)
    {
        // The taskbar can grow or move: a body under the new floor is put on it instead of falling forever.
        if (body.OnId == 0 && body.Y > bounds.Bottom)
        {
            body = body with { Y = bounds.Bottom };
        }

        Surface? under = null;
        foreach (Surface s in surfaces)
        {
            if (s.OwnerId == body.OnId && Math.Abs(s.Y - body.Y) <= 1 && body.X >= s.Left && body.X <= s.Right)
            {
                under = s;
                break;
            }
        }

        if (under is null)
        {
            return body with { Mode = BodyMode.Falling, OnId = 0, VelocityY = 0, TargetX = null };
        }

        if (body.Mode != BodyMode.Walking || body.TargetX is not double target)
        {
            return body with { Y = under.Y, Mode = BodyMode.Standing, TargetX = null };
        }

        int direction = target < body.X ? -1 : 1;
        double x = body.X + (direction * cfg.WalkSpeed * dtSec);
        bool arrived = direction < 0 ? x <= target : x >= target;
        if (arrived)
        {
            x = target;
        }

        double min = Math.Max(under.Left, bounds.Left);
        double max = Math.Min(under.Right, bounds.Right);
        if (x < min || x > max)
        {
            return body with { X = Math.Clamp(x, min, max), Y = under.Y, Mode = BodyMode.Standing, TargetX = null, FacingLeft = direction > 0 };
        }

        return arrived
            ? body with { X = x, Y = under.Y, Mode = BodyMode.Standing, TargetX = null, FacingLeft = direction < 0 }
            : body with { X = x, Y = under.Y, FacingLeft = direction < 0 };
    }
}
