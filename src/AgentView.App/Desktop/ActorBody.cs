using System;
using System.IO;
using System.Windows;
using AgentView.Core.Logging;
using AgentView.Core.Types;
using ChibiRig;

namespace AgentView.App.Desktop;

/// <summary>
/// What one desktop character looks like. The files of assets/characters/&lt;id&gt;/&lt;skin&gt;/ are tried in order: rig\ (chibi-rig),
/// body.png, portrait.png, then a placeholder. The folder is user content, so nothing in it may take the app down.
/// </summary>
internal abstract class ActorBody
{
    internal abstract FrameworkElement Element { get; }

    internal abstract ActorLayout Layout { get; }

    /// <summary>Y of the top of the head in the window (DIP); effects and marks sit above it.</summary>
    internal virtual double HeadTop => Layout.Art.Y;

    /// <summary>Switches to a motion; the same motion keeps playing.</summary>
    internal abstract void Play(string motion);

    /// <summary>Starts the current motion again (a second pat while patted).</summary>
    internal abstract void Restart();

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

        return PictureBody.Load(dir, charId, gray, cfg);
    }
}
