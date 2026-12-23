using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AgentView.App.Desktop;

/// <summary>The effect pictures of assets\effects\: pat hand, bat and glowstick frames, the notes, the "?" mark and the anger bolt.</summary>
internal sealed record ActorEffects(IReadOnlyList<ImageSource> Pat, IReadOnlyList<ImageSource> Bonk, IReadOnlyList<ImageSource> Glowstick,
    IReadOnlyList<ImageSource> Notes, ImageSource? Question, ImageSource? Bolt)
{
    internal static ActorEffects Load(string assetsDir)
    {
        string dir = Path.Combine(assetsDir, "effects");
        return new ActorEffects(
            Frames(Path.Combine(dir, "pat"), "hand_*.png"),
            Frames(Path.Combine(dir, "bonk"), "bat_*.png"),
            Frames(Path.Combine(dir, "glowstick"), "stick_*.png"),
            Frames(Path.Combine(dir, "notes"), "note_*.png"),
            Picture(Path.Combine(dir, "question_mark.png")),
            Picture(Path.Combine(dir, "lightning.png")));
    }

    private static IReadOnlyList<ImageSource> Frames(string dir, string pattern) =>
        Directory.Exists(dir)
            ? Directory.GetFiles(dir, pattern).OrderBy(f => f, StringComparer.Ordinal).Select(Picture).OfType<ImageSource>().ToList()
            : Array.Empty<ImageSource>();

    private static ImageSource? Picture(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
#pragma warning disable CA1031 // any bad picture file means "no picture"
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Core.Logging.AppLog.Write(Core.Logging.LogLevel.Warn, "desktop", "Effect did not load: " + ex.GetType().Name + ".");
            return null;
        }
    }
}
