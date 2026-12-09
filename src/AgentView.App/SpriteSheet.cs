using System;
using System.Collections.Generic;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>One pose row of a sheet (sheet.json "poses" entry).</summary>
internal sealed record PoseInfo(int Row, int Frames, int Fps, bool Loop);

/// <summary>A character (or null character) sprite sheet: frames of FrameWidth x FrameHeight, one row per pose.</summary>
internal sealed class SpriteSheet
{
    /// <summary>Creates a sheet over image with the given pose rows.</summary>
    public SpriteSheet(string key, ArtImage image, int frameWidth, int frameHeight, IReadOnlyDictionary<string, PoseInfo> poses,
                       bool isPlaceholder)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(poses);
        if (poses.Count == 0)
        {
            throw new ArgumentException("A sheet needs at least one pose.", nameof(poses));
        }

        Key = key;
        Image = image;
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        Poses = poses;
        IsPlaceholder = isPlaceholder;
    }

    /// <summary>Sheet key (char_id/skin_id).</summary>
    public string Key { get; }

    /// <summary>Sheet pixels.</summary>
    public ArtImage Image { get; }

    /// <summary>Frame width.</summary>
    public int FrameWidth { get; }

    /// <summary>Frame height.</summary>
    public int FrameHeight { get; }

    /// <summary>Pose rows by pose key.</summary>
    public IReadOnlyDictionary<string, PoseInfo> Poses { get; }

    /// <summary>True for a generated placeholder.</summary>
    public bool IsPlaceholder { get; }

    /// <summary>The pose key actually drawn for poseKey (poses.json fallback chain, see SpriteSheets.ResolvePose).</summary>
    public string Resolve(string poseKey, PosesConfig poses) => SpriteSheets.ResolvePose(poseKey, Poses, poses);

    /// <summary>Frame count of a resolved pose key.</summary>
    public int FrameCount(string resolvedKey) => Poses.TryGetValue(resolvedKey, out PoseInfo? p) ? Math.Max(1, p.Frames) : 1;

    /// <summary>Frame index to show at animation tick `tick` of a timer running at animationFps.</summary>
    public int FrameAt(string resolvedKey, long tick, int animationFps)
    {
        if (!Poses.TryGetValue(resolvedKey, out PoseInfo? p) || p.Frames <= 1)
        {
            return 0;
        }

        long step = tick * Math.Max(1, p.Fps) / Math.Max(1, animationFps);
        return p.Loop ? (int)(step % p.Frames) : (int)Math.Min(step, p.Frames - 1);
    }

    /// <summary>Draws one frame of resolvedKey with its top-left at (dx, dy).</summary>
    public void DrawFrame(ArtImage target, string resolvedKey, int frame, int dx, int dy)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!Poses.TryGetValue(resolvedKey, out PoseInfo? p))
        {
            return;
        }

        target.Blit(Image, frame * FrameWidth, p.Row * FrameHeight, FrameWidth, FrameHeight, dx, dy);
    }
}
