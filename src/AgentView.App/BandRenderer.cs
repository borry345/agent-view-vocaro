using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// Paints the bitmap part of a BandScene at art resolution: room (side walls, back wall, floor, door), furniture, bodies with
/// their current animation frame and the sub unit number badges. Text (overlay, bubbles, HUD, captions) is drawn by
/// BandWindow as WPF text on top. Pixels outside the room stay transparent (click-through plan 1, M7).
/// </summary>
internal static class BandRenderer
{
    private static readonly uint WallColor = ArtImage.Rgb(0xE8, 0xDF, 0xD0);
    private static readonly uint WallTrim = ArtImage.Rgb(0xC9, 0xBC, 0xA6);
    private static readonly uint SideWall = ArtImage.Rgb(0x8A, 0x7A, 0x66);
    private static readonly uint FloorColor = ArtImage.Rgb(0xB0, 0x86, 0x5A);
    private static readonly uint FloorLine = ArtImage.Rgb(0x96, 0x6F, 0x48);
    private static readonly uint DoorColor = ArtImage.Rgb(0x7A, 0x52, 0x34);
    private static readonly uint DoorKnob = ArtImage.Rgb(0xE0, 0xC0, 0x40);
    private static readonly uint BadgeBack = ArtImage.Rgb(0x30, 0x30, 0x38);
    private static readonly uint BadgeInk = ArtImage.Rgb(0xFF, 0xFF, 0xFF);

    /// <summary>
    /// Renders scene into target (resized by the caller to scene.ArtWidth x ArtHeight). Returns the frame count of every
    /// drawn pose (input of AnimationGate).
    /// </summary>
    public static IReadOnlyList<int> Render(ArtImage target, BandScene scene, SpriteSheets sprites, PosesConfig poses, long tick,
                                            int animationFps)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(sprites);
        ArgumentNullException.ThrowIfNull(poses);
        target.Clear();
        DrawRoom(target, scene.FloorSlots);
        foreach (SceneFurniture f in scene.Furniture)
        {
            ArtImage? image = sprites.Furniture(f.DefId);
            if (image is not null)
            {
                target.Blit(image, 0, 0, image.Width, image.Height, f.X, f.Y);
            }
        }

        var frames = new List<int>(scene.Bodies.Count);
        foreach (SceneBody b in scene.Bodies)
        {
            SpriteSheet sheet = sprites.For(b.Placement.CharId, b.SkinId);
            string pose = sheet.Resolve(b.Pose, poses);
            frames.Add(sheet.FrameCount(pose));
            sheet.DrawFrame(target, pose, sheet.FrameAt(pose, tick, animationFps), b.X, b.Y);
            if (b.Badge is string badge)
            {
                int w = PixelFont.Measure(badge, 1) + 2;
                int bx = b.X + BandMetrics.BodySize - w - 2;
                target.Fill(bx, b.Y, w, PixelFont.GlyphHeight + 2, BadgeBack);
                PixelFont.Draw(target, badge, bx + 1, b.Y + 1, 1, BadgeInk);
            }
        }

        return frames;
    }

    private static void DrawRoom(ArtImage t, int floorSlots)
    {
        int width = BandMetrics.ArtWidth(floorSlots);
        int top = BandMetrics.BubbleStrip;
        t.Fill(0, top, width, BandMetrics.RoomHeight, WallColor);
        t.Fill(0, top, width, 2, WallTrim);
        t.Fill(0, top, BandMetrics.LeftWall, BandMetrics.RoomHeight, SideWall);
        t.Fill(width - BandMetrics.RightWall, top, BandMetrics.RightWall, BandMetrics.RoomHeight, SideWall);
        t.Fill(BandMetrics.LeftWall, BandMetrics.FloorTop, width - BandMetrics.LeftWall - BandMetrics.RightWall, BandMetrics.FloorHeight, FloorColor);
        for (int x = BandMetrics.LeftWall; x < width - BandMetrics.RightWall; x += 8)
        {
            t.Fill(x, BandMetrics.FloorTop, 1, BandMetrics.FloorHeight, FloorLine);
        }

        int doorX = BandMetrics.DoorX(floorSlots);
        t.Fill(doorX + 2, top + 6, BandMetrics.DoorWidth - 4, BandMetrics.FloorTop - top - 6, DoorColor);
        t.Fill(doorX + BandMetrics.DoorWidth - 9, top + 24, 3, 3, DoorKnob);
    }
}
