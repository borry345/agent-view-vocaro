using System;
using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AgentView.App.Cards;

/// <summary>
/// Card, peek and shop portraits. A character's own assets/characters/&lt;id&gt;/&lt;skin&gt;/portrait.png wins; without one the
/// shared assets/characters/base portrait is shown, and without that the callers keep the color disc.
/// </summary>
internal static class PortraitImages
{
    // Brushes are frozen, so any UI thread (tests run several) may share them; the dictionary must allow that.
    private static readonly ConcurrentDictionary<string, Brush?> Cache = new(StringComparer.Ordinal);

    /// <summary>The character's own portrait (assets/characters/&lt;id&gt;/&lt;skin&gt;/portrait.png under baseDir), or null.</summary>
    internal static Brush? Real(string baseDir, string? charId, string skinId, bool gray)
    {
        if (string.IsNullOrEmpty(charId))
        {
            return null;
        }

        string path = Path.Combine(baseDir, "assets", "characters", charId, string.IsNullOrEmpty(skinId) ? "default" : skinId, "portrait.png");
        return File.Exists(path) ? Cached(path, gray) : null;
    }

    internal static Brush? For(string? charId, bool gray, string skinId = "default") =>
        Of(AppContext.BaseDirectory, charId, skinId, gray);

    /// <summary>The character's portrait under baseDir, else the base one, or null.</summary>
    internal static Brush? Of(string baseDir, string? charId, string skinId, bool gray) =>
        Real(baseDir, charId, skinId, gray) ?? Real(baseDir, "base", "default", gray);

    private static Brush? Cached(string path, bool gray)
    {
        string key = path + (gray ? "|gray" : string.Empty);
        return Cache.GetOrAdd(key, _ => Load(path, gray));
    }

    private static Brush? Load(string path, bool gray)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            BitmapSource source = bmp;
            if (gray)
            {
                var converted = new FormatConvertedBitmap(bmp, PixelFormats.Gray8, null, 0);
                converted.Freeze();
                source = converted;
            }

            var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
            brush.Freeze();
            return brush;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
