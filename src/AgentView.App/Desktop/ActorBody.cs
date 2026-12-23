using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using ChibiRig;

namespace AgentView.App.Desktop;

/// <summary>
/// What one desktop character looks like. The files of assets/characters/&lt;id&gt;/&lt;skin&gt;/ are tried in order: rig\ (chibi-rig),
/// body.png, portrait.png, then the shared characters\base body, then a placeholder. The folder is user content, so nothing in it may take the app down.
/// </summary>
internal abstract class ActorBody
{
    internal abstract FrameworkElement Element { get; }

    internal abstract ActorLayout Layout { get; }

    /// <summary>Y of the top of the head in the window (DIP); effects and marks sit above it.</summary>
    internal virtual double HeadTop => Layout.Art.Y;

    /// <summary>How far the current motion is lowered onto the surface (DIP); the head comes down with it.</summary>
    internal virtual double Sunk => 0;

    /// <summary>How far the head is below its standing height in the current motion (DIP): the lowering and the posture.</summary>
    internal virtual double HeadDrop => Sunk;

    /// <summary>The motions the files offer (developer mode lists them); a picture has none.</summary>
    internal virtual IReadOnlyList<string> Motions => Array.Empty<string>();

    /// <summary>Switches to a motion; the same motion keeps playing.</summary>
    internal abstract void Play(string motion);

    /// <summary>Puts an expression over a motion that has none of its own; null takes it off. A picture has no expressions.</summary>
    internal virtual void Face(string? value)
    {
    }

    /// <summary>Starts the current motion again (a second pat while patted).</summary>
    internal abstract void Restart();

    /// <summary>Plays a motion that comes to an end once more; a loop just goes on.</summary>
    internal virtual void Repeat()
    {
    }

    internal abstract void Advance(double dtSec, bool faceLeft);

    internal static ActorBody Load(string assetsDir, string? charId, string skinId, bool gray, DesktopConfig cfg)
    {
        string? dir = charId is null ? null : Path.Combine(assetsDir, "characters", charId, string.IsNullOrEmpty(skinId) ? "default" : skinId);
        if (dir is not null && File.Exists(Path.Combine(dir, "rig", "character.json")))
        {
            try
            {
                return new RigBody(CharacterIO.Load(Path.Combine(dir, "rig")), cfg);
            }
#pragma warning disable CA1031 // any failure of user content falls back to the picture
            catch (Exception ex)
#pragma warning restore CA1031
            {
                AppLog.Write(LogLevel.Warn, "desktop", "Rig did not load: " + ex.GetType().Name + ".");
            }
        }

        return PictureBody.Open(dir, Path.Combine(assetsDir, "characters", "base", "default"), charId, gray, cfg);
    }
}
