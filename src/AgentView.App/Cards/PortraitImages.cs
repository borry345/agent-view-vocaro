using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AgentView.App.Cards;

/// <summary>
/// Card, peek and shop portraits. A character's own assets/characters/&lt;id&gt;/&lt;skin&gt;/portrait.png wins; until it exists the
/// cards use the temporary review images of the sibling asset-sample folder (not copied into the repository or the
/// distribution), and without that folder the callers keep the color disc.
/// </summary>
internal static class PortraitImages
{
    private static readonly string[] Files = { "G41_S.png", "Galil_S.png" };
    private static readonly Dictionary<string, Brush?> Cache = new(StringComparer.Ordinal);
    private static string? _dir;
    private static bool _searched;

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

    internal static Brush? For(string? charId, bool gray, string skinId = "default")
    {
        Brush? real = Real(AppContext.BaseDirectory, charId, skinId, gray);
        if (real is not null)
        {
            return real;
        }

        int hash = 0;
        foreach (char c in charId ?? string.Empty)
        {
            hash = unchecked((hash * 31) + c);
        }

        string? dir = Directory();
        return dir is null ? null : Cached(Path.Combine(dir, Files[(int)((uint)hash % Files.Length)]), gray);
    }

    private static Brush? Cached(string path, bool gray)
    {
        string key = path + (gray ? "|gray" : string.Empty);
        if (Cache.TryGetValue(key, out Brush? cached))
        {
            return cached;
        }

        Brush? made = Load(path, gray);
        Cache[key] = made;
        return made;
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

    private static string? Directory()
    {
        if (_searched)
        {
            return _dir;
        }

        _searched = true;
        string? d = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && d is not null; i++)
        {
            string candidate = Path.Combine(d, "asset-sample", "gfl1-sd-sample");
            if (System.IO.Directory.Exists(candidate))
            {
                _dir = candidate;
                break;
            }

            d = Path.GetDirectoryName(d);
        }

        return _dir;
    }
}
