using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AgentView.App.Cards;

/// <summary>
/// Temporary portraits for the review phase: two reference images from the sibling asset-sample folder are used as card and
/// peek portraits (not copied into the repository or the distribution). Without the folder the callers keep the color disc.
/// </summary>
internal static class PortraitImages
{
    private static readonly string[] Files = { "G41_S.png", "Galil_S.png" };
    private static readonly Dictionary<string, Brush?> Cache = new(StringComparer.Ordinal);
    private static string? _dir;
    private static bool _searched;

    internal static Brush? For(string? charId, bool gray)
    {
        int hash = 0;
        foreach (char c in charId ?? string.Empty)
        {
            hash = unchecked((hash * 31) + c);
        }

        string file = Files[(int)((uint)hash % Files.Length)];
        string key = file + (gray ? "|gray" : string.Empty);
        if (Cache.TryGetValue(key, out Brush? cached))
        {
            return cached;
        }

        Brush? made = Load(file, gray);
        Cache[key] = made;
        return made;
    }

    private static Brush? Load(string file, bool gray)
    {
        try
        {
            string? dir = Directory();
            if (dir is null)
            {
                return null;
            }

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(Path.Combine(dir, file));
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
