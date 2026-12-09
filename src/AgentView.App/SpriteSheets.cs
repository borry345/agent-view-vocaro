using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AgentView.Core.Logging;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// Sprite loader (F13 sprite layout): assets/characters/&lt;char_id&gt;/&lt;skin_id&gt;/sheet.png + sheet.json, the null
/// character under assets/characters/_null/default/, furniture under assets/&lt;furniture.sprite&gt;. When a PNG or its
/// metadata is missing or unusable, a placeholder is generated: a per-character solid body with the initial, one frame
/// per poses.required key (null character = grey silhouette, same keys). Placeholder use is logged once at startup.
/// </summary>
internal sealed class SpriteSheets
{
    /// <summary>Character folder name of the null character.</summary>
    public const string NullCharFolder = "_null";

    /// <summary>Frame size of character sheets.</summary>
    public const int FrameSize = 32;

    private const string LogCategory = "Ui";

    private readonly string _assetsDir;
    private readonly GameData _data;
    private readonly Dictionary<string, SpriteSheet> _sheets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ArtImage> _furniture = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _placeholders = new(StringComparer.Ordinal);

    /// <summary>Creates the loader; assetsDir is the assets folder next to the exe.</summary>
    public SpriteSheets(string assetsDir, GameData data)
    {
        _assetsDir = assetsDir ?? throw new ArgumentNullException(nameof(assetsDir));
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    /// <summary>Keys (char/skin or furniture id) that use generated placeholders so far.</summary>
    public IReadOnlyCollection<string> PlaceholderKeys => _placeholders;

    /// <summary>
    /// The pose actually drawn for key: follow poses.json "fallback" from key until a pose the sheet has (cycles stop the
    /// walk); if the chain ends without one, the first poses.required key the sheet has, else the sheet's first key in
    /// ordinal order.
    /// </summary>
    public static string ResolvePose(string key, IReadOnlyDictionary<string, PoseInfo> available, PosesConfig poses)
    {
        ArgumentNullException.ThrowIfNull(available);
        ArgumentNullException.ThrowIfNull(poses);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        string? current = key;
        while (current is not null && visited.Add(current))
        {
            if (available.ContainsKey(current))
            {
                return current;
            }

            current = poses.Fallback.TryGetValue(current, out string? next) ? next : null;
        }

        foreach (string required in poses.Required)
        {
            if (available.ContainsKey(required))
            {
                return required;
            }
        }

        return available.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
    }

    /// <summary>Deterministic placeholder colour of a character id (FNV-1a hue).</summary>
    public static uint ColorFor(string charId)
    {
        uint hash = 2166136261;
        foreach (char c in charId)
        {
            hash = (hash ^ c) * 16777619;
        }

        return Hsv(hash % 360, 0.55, 0.85);
    }

    /// <summary>
    /// Generates a placeholder sheet with one 32x32 frame per poses.required key (row order = Required order). nullChar draws
    /// the grey silhouette without an initial.
    /// </summary>
    public static SpriteSheet MakePlaceholder(string key, string? charId, PosesConfig poses, bool nullChar)
    {
        ArgumentNullException.ThrowIfNull(poses);
        List<string> keys = poses.Required.Distinct(StringComparer.Ordinal).ToList();
        if (keys.Count == 0)
        {
            keys.Add("rest");
        }

        var image = new ArtImage(FrameSize, FrameSize * keys.Count);
        var rows = new Dictionary<string, PoseInfo>(StringComparer.Ordinal);
        uint body = nullChar ? ArtImage.Rgb(0x70, 0x70, 0x78) : ColorFor(charId ?? key);
        uint head = nullChar ? ArtImage.Rgb(0x90, 0x90, 0x98) : Lighten(body);
        uint ink = nullChar ? ArtImage.Rgb(0x50, 0x50, 0x58) : ArtImage.Rgb(0x20, 0x20, 0x28);
        string initial = nullChar || string.IsNullOrEmpty(charId) ? string.Empty : charId[..1];
        for (int i = 0; i < keys.Count; i++)
        {
            rows[keys[i]] = new PoseInfo(i, 1, 1, true);
            DrawPlaceholderFrame(image, i * FrameSize, keys[i], body, head, ink, initial);
        }

        return new SpriteSheet(key, image, FrameSize, FrameSize, rows, true);
    }

    /// <summary>Generated furniture placeholder sized by slot type (floor 40x32, wall 32x24) and tinted by kind.</summary>
    public static ArtImage MakeFurniturePlaceholder(FurnitureDef def)
    {
        ArgumentNullException.ThrowIfNull(def);
        bool wall = def.Slot == "wall";
        var image = new ArtImage(wall ? BandMetrics.WallFurnitureWidth : BandMetrics.FloorFurnitureWidth,
                                 wall ? BandMetrics.WallFurnitureHeight : BandMetrics.FloorFurnitureHeight);
        uint color = def.Kind switch
        {
            "desk" => ArtImage.Rgb(0x9C, 0x6B, 0x3C),
            "bed" => ArtImage.Rgb(0x5B, 0x7F, 0xC4),
            "sofa" => ArtImage.Rgb(0xC4, 0x5B, 0x6E),
            _ => ArtImage.Rgb(0x5E, 0x9E, 0x5A),
        };
        uint dark = Darken(color);
        switch (def.Kind)
        {
            case "desk":
                image.Fill(2, 12, 36, 4, color);
                image.Fill(4, 16, 3, 16, dark);
                image.Fill(33, 16, 3, 16, dark);
                break;
            case "bed":
                image.Fill(1, 20, 38, 8, color);
                image.Fill(1, 14, 4, 18, dark);
                image.Fill(5, 17, 8, 3, ArtImage.Rgb(0xF0, 0xF0, 0xF0));
                image.Fill(1, 28, 38, 4, dark);
                break;
            case "sofa":
                image.Fill(2, 16, 36, 10, color);
                image.Fill(2, 10, 36, 6, dark);
                image.Fill(4, 26, 3, 6, dark);
                image.Fill(33, 26, 3, 6, dark);
                break;
            default:
                if (wall)
                {
                    image.Fill(2, 2, image.Width - 4, image.Height - 4, color);
                    image.Outline(2, 2, image.Width - 4, image.Height - 4, dark);
                }
                else
                {
                    image.Fill(14, 24, 12, 8, dark);
                    image.Fill(12, 8, 16, 16, color);
                }

                break;
        }

        return image;
    }

    /// <summary>Sheet for a roster character's skin (charId null = the null character). Cached; placeholders on failure.</summary>
    public SpriteSheet For(string? charId, string skinId)
    {
        string folder = charId ?? NullCharFolder;
        string skin = string.IsNullOrEmpty(skinId) ? "default" : skinId;
        string key = folder + "/" + skin;
        if (_sheets.TryGetValue(key, out SpriteSheet? cached))
        {
            return cached;
        }

        SpriteSheet? loaded = TryLoad(key, Path.Combine(_assetsDir, "characters", folder, skin));
        if (loaded is null)
        {
            _placeholders.Add(key);
            loaded = MakePlaceholder(key, charId, _data.Poses, charId is null);
        }

        _sheets[key] = loaded;
        return loaded;
    }

    /// <summary>Furniture image for a furniture definition id, or null for an unknown id.</summary>
    public ArtImage? Furniture(string defId)
    {
        if (_furniture.TryGetValue(defId, out ArtImage? cached))
        {
            return cached;
        }

        FurnitureDef? def = _data.Furniture.Furniture.FirstOrDefault(f => f.Id == defId);
        if (def is null)
        {
            return null;
        }

        ArtImage? image = TryReadPng(Path.Combine(_assetsDir, def.Sprite.Replace('/', Path.DirectorySeparatorChar)));
        if (image is null)
        {
            _placeholders.Add("furniture/" + def.Id);
            image = MakeFurniturePlaceholder(def);
        }

        _furniture[defId] = image;
        return image;
    }

    /// <summary>Loads every pool character, the null character and every furniture once and logs placeholder use (counts only).</summary>
    public void Preload()
    {
        foreach (CharacterDef c in _data.Characters.Characters)
        {
            For(c.Id, c.DefaultSkin);
        }

        For(null, _data.Characters.NullCharacter.DefaultSkin);
        foreach (FurnitureDef f in _data.Furniture.Furniture)
        {
            Furniture(f.Id);
        }

        AppLog.Write(LogLevel.Info, LogCategory, _placeholders.Count == 0
            ? "Sprites loaded from assets; no placeholders."
            : "Sprite placeholders in use: " + _placeholders.Count + " of " + (_sheets.Count + _furniture.Count) + " sprites.");
    }

    /// <summary>Decodes a PNG into premultiplied BGRA32, or null when the file is missing or unreadable.</summary>
    public static ArtImage? TryReadPng(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(path);
            BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];
            var converted = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
            var image = new ArtImage(converted.PixelWidth, converted.PixelHeight);
            var buffer = new int[image.Pixels.Length];
            converted.CopyPixels(buffer, image.Width * 4, 0);
            Buffer.BlockCopy(buffer, 0, image.Pixels, 0, buffer.Length * 4);
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException or ArgumentException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Sprite image unreadable: " + ex.Message);
            return null;
        }
    }

    /// <summary>Parses sheet.json text into (frame_w, frame_h, poses), or null when it is not usable.</summary>
    public static (int FrameWidth, int FrameHeight, IReadOnlyDictionary<string, PoseInfo> Poses)? ParseSheetJson(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            int fw = root.GetProperty("frame_w").GetInt32();
            int fh = root.GetProperty("frame_h").GetInt32();
            var poses = new Dictionary<string, PoseInfo>(StringComparer.Ordinal);
            foreach (JsonProperty p in root.GetProperty("poses").EnumerateObject())
            {
                JsonElement v = p.Value;
                bool loop = !v.TryGetProperty("loop", out JsonElement l) || l.ValueKind != JsonValueKind.False;
                poses[p.Name] = new PoseInfo(v.GetProperty("row").GetInt32(), Math.Max(1, v.GetProperty("frames").GetInt32()),
                                             v.TryGetProperty("fps", out JsonElement f) ? Math.Max(1, f.GetInt32()) : 1, loop);
            }

            if (fw <= 0 || fh <= 0 || poses.Count == 0)
            {
                return null;
            }

            return (fw, fh, poses);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private SpriteSheet? TryLoad(string key, string dir)
    {
        string png = Path.Combine(dir, "sheet.png");
        string meta = Path.Combine(dir, "sheet.json");
        if (!File.Exists(png) || !File.Exists(meta))
        {
            return null;
        }

        string json;
        try
        {
            json = File.ReadAllText(meta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Sprite metadata unreadable: " + ex.Message);
            return null;
        }

        var parsed = ParseSheetJson(json);
        ArtImage? image = TryReadPng(png);
        if (parsed is null || image is null)
        {
            return null;
        }

        (int fw, int fh, IReadOnlyDictionary<string, PoseInfo> poses) = parsed.Value;
        if (_data.Poses.Required.Any(r => !poses.ContainsKey(r)))
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Sprite sheet lacks a required pose; using a placeholder.");
            return null;
        }

        return new SpriteSheet(key, image, fw, fh, poses, false);
    }

    private static void DrawPlaceholderFrame(ArtImage image, int top, string pose, uint body, uint head, uint ink, string initial)
    {
        switch (pose)
        {
            case "rest":
                image.Fill(3, top + 20, 26, 10, body);
                image.Fill(3, top + 20, 8, 10, head);
                break;
            case "react":
                image.Fill(9, top + 10, 14, 20, body);
                image.Fill(9, top + 2, 14, 9, head);
                image.Fill(5, top + 4, 3, 8, body);
                image.Fill(24, top + 4, 3, 8, body);
                break;
            case "work":
                image.Fill(9, top + 12, 14, 18, body);
                image.Fill(9, top + 4, 14, 9, head);
                image.Fill(22, top + 16, 6, 3, body);
                break;
            default:
                image.Fill(9, top + 10, 14, 20, body);
                image.Fill(9, top + 2, 14, 9, head);
                break;
        }

        if (initial.Length > 0 && PixelFont.Has(initial[0]))
        {
            int y = pose == "rest" ? top + 22 : top + 16;
            int x = pose == "rest" ? 16 : 13;
            PixelFont.Draw(image, initial, x, y, 2, ink);
        }
    }

    private static uint Lighten(uint c) => Mix(c, 0xFFFFFFFFu);

    private static uint Darken(uint c) => Mix(c, 0xFF000000u);

    private static uint Mix(uint a, uint b)
    {
        int r = (int)((((a >> 16) & 0xFF) + ((b >> 16) & 0xFF)) / 2);
        int g = (int)((((a >> 8) & 0xFF) + ((b >> 8) & 0xFF)) / 2);
        int bl = (int)(((a & 0xFF) + (b & 0xFF)) / 2);
        return ArtImage.Rgb(r, g, bl);
    }

    private static uint Hsv(double h, double s, double v)
    {
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60 % 2) - 1));
        double m = v - c;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return ArtImage.Rgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }
}
