using System;

namespace AgentView.App;

/// <summary>
/// Room geometry in art pixels (TECH F13). Room = 48 px (wall 40 + floor 8) under a 24 px bubble strip.
/// </summary>
internal static class BandMetrics
{
    /// <summary>Bubble strip height above the room.</summary>
    public const int BubbleStrip = 24;

    /// <summary>Room height (wall + floor).</summary>
    public const int RoomHeight = 48;

    /// <summary>Total art height.</summary>
    public const int ArtHeight = BubbleStrip + RoomHeight;

    /// <summary>Floor strip height at the bottom of the room (overlay text line).</summary>
    public const int FloorHeight = 8;

    /// <summary>Top of the floor strip (feet line of bodies and floor furniture).</summary>
    public const int FloorTop = ArtHeight - FloorHeight;

    /// <summary>Left wall width.</summary>
    public const int LeftWall = 16;

    /// <summary>Width of one floor zone.</summary>
    public const int ZoneWidth = 40;

    /// <summary>Door width.</summary>
    public const int DoorWidth = 32;

    /// <summary>Right wall width.</summary>
    public const int RightWall = 16;

    /// <summary>Body frame size.</summary>
    public const int BodySize = 32;

    /// <summary>Floor furniture size.</summary>
    public const int FloorFurnitureWidth = 40;

    /// <summary>Floor furniture height.</summary>
    public const int FloorFurnitureHeight = 32;

    /// <summary>Wall furniture width.</summary>
    public const int WallFurnitureWidth = 32;

    /// <summary>Wall furniture height.</summary>
    public const int WallFurnitureHeight = 24;

    /// <summary>Art width for a grade with floorSlots zones: 16 + 40 x N + 32 + 16.</summary>
    public static int ArtWidth(int floorSlots) => LeftWall + (ZoneWidth * Math.Max(1, floorSlots)) + DoorWidth + RightWall;

    /// <summary>Left x of floor zone (1-based).</summary>
    public static int ZoneX(int zone) => LeftWall + (ZoneWidth * (zone - 1));

    /// <summary>Left x of the door.</summary>
    public static int DoorX(int floorSlots) => LeftWall + (ZoneWidth * Math.Max(1, floorSlots));

    /// <summary>Left x of wall slot (0-based): centred over the floor zone with the same index.</summary>
    public static int WallSlotX(int index) => LeftWall + (ZoneWidth * index) + ((ZoneWidth - WallFurnitureWidth) / 2);
}
