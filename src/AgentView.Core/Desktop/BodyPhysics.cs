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
public sealed record BodyState(double X, double Y, BodyMode Mode, long OnId, double VelocityY, bool FacingLeft, double? TargetX, bool FloorOnly,
                               double VelocityX = 0);

/// <summary>
/// Speeds in pixels per second (the App applies the display scale). Bounce is the part of the speed kept off a wall or the
/// ceiling; Height keeps a thrown body's head under the top of the screen.
/// </summary>
public sealed record PhysicsConfig(double Gravity, double MaxFall, double WalkSpeed, double Bounce = 0, double Height = 0);

/// <summary>F23: gravity, walking, dragging and throwing. Pure: every call returns the next state.</summary>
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
        return body with { X = x, Y = y, Mode = BodyMode.Held, OnId = 0, VelocityY = 0, VelocityX = 0, TargetX = null, FloorOnly = false };
    }

    /// <summary>Lets go with the speed of the hand; none just drops it.</summary>
    public static BodyState Release(BodyState body, double velocityX = 0, double velocityY = 0)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body with
        {
            Mode = BodyMode.Falling,
            VelocityX = velocityX,
            VelocityY = velocityY,
            TargetX = null,
            FacingLeft = velocityX == 0 ? body.FacingLeft : velocityX < 0,
        };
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
        double vx = body.VelocityX;
        double x = body.X + (vx * dtSec);
        if (x < bounds.Left || x > bounds.Right)
        {
            x = Math.Clamp(x, bounds.Left, bounds.Right);
            vx = -vx * cfg.Bounce;
        }

        double speed = Math.Min(body.VelocityY + (cfg.Gravity * dtSec), cfg.MaxFall);
        double y = body.Y + (speed * dtSec);
        double ceiling = bounds.Top + cfg.Height;
        if (speed < 0 && y < ceiling)
        {
            y = Math.Min(body.Y, ceiling);
            speed = -speed * cfg.Bounce;
        }

        Surface? land = null;
        foreach (Surface s in surfaces)
        {
            if (speed >= 0 && (!body.FloorOnly || s.OwnerId == 0) && x >= s.Left && x <= s.Right && s.Y >= body.Y - 0.5 && s.Y <= y
                && (land is null || s.Y < land.Y))
            {
                land = s;
            }
        }

        if (land is null && speed >= 0 && y >= bounds.Bottom)
        {
            land = new Surface(bounds.Left, bounds.Right, bounds.Bottom, 0);
        }

        return land is null
            ? body with { X = x, Y = y, VelocityX = vx, VelocityY = speed }
            : body with { X = x, Y = land.Y, Mode = BodyMode.Standing, OnId = land.OwnerId, VelocityX = 0, VelocityY = 0, TargetX = null, FloorOnly = false };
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
