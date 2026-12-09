using System;
using System.Collections.Generic;

namespace AgentView.App;

/// <summary>Tiny 3x5 bitmap font (digits, A-Z, + ? !) for placeholder initials and unit number badges.</summary>
internal static class PixelFont
{
    /// <summary>Glyph width in font pixels.</summary>
    public const int GlyphWidth = 3;

    /// <summary>Glyph height in font pixels.</summary>
    public const int GlyphHeight = 5;

    private static readonly Dictionary<char, string> Glyphs = new()
    {
        ['0'] = "####.##.##.####", ['1'] = ".#.##..#..#.###", ['2'] = "###..#####..###", ['3'] = "###..####..####",
        ['4'] = "#.##.####..#..#", ['5'] = "####..###..####", ['6'] = "####..####.####", ['7'] = "###..#..#.#..#.",
        ['8'] = "####.#####.####", ['9'] = "####.####..####", ['A'] = ".#.#.#####.##.#", ['B'] = "##.#.###.#.###.",
        ['C'] = ".###..#..#...##", ['D'] = "##.#.##.##.###.", ['E'] = "####..##.#..###", ['F'] = "####..##.#..#..",
        ['G'] = ".###..#.##.#.##", ['H'] = "#.##.#####.##.#", ['I'] = "###.#..#..#.###", ['J'] = "..#..#..##.#.#.",
        ['K'] = "#.##.###.#.##.#", ['L'] = "#..#..#..#..###", ['M'] = "#.########.##.#", ['N'] = "##.#.##.##.##.#",
        ['O'] = ".#.#.##.##.#.#.", ['P'] = "##.#.###.#..#..", ['Q'] = ".#.#.##.###..##", ['R'] = "##.#.###.#.##.#",
        ['S'] = ".###...#...###.", ['T'] = "###.#..#..#..#.", ['U'] = "#.##.##.##.####", ['V'] = "#.##.##.##.#.#.",
        ['W'] = "#.##.########.#", ['X'] = "#.##.#.#.#.##.#", ['Y'] = "#.##.#.#..#..#.", ['Z'] = "###..#.#.#..###",
        ['+'] = "....#.###.#....", ['?'] = "##...#.#.....#.", ['!'] = ".#..#..#.....#.",
    };

    /// <summary>True when the font has a glyph for c (case-insensitive letters).</summary>
    public static bool Has(char c) => Glyphs.ContainsKey(char.ToUpperInvariant(c));

    /// <summary>Width in art pixels of text drawn at scale (1 px gap between glyphs).</summary>
    public static int Measure(string text, int scale) =>
        text.Length == 0 ? 0 : ((text.Length * (GlyphWidth + 1)) - 1) * Math.Max(1, scale);

    /// <summary>Draws text at (x, y) with each font pixel as a scale x scale square; unknown characters are skipped.</summary>
    public static void Draw(ArtImage target, string text, int x, int y, int scale, uint color)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(text);
        scale = Math.Max(1, scale);
        int cx = x;
        foreach (char raw in text)
        {
            if (Glyphs.TryGetValue(char.ToUpperInvariant(raw), out string? bits))
            {
                string padded = bits.PadRight(GlyphWidth * GlyphHeight, '.');
                for (int i = 0; i < GlyphWidth * GlyphHeight; i++)
                {
                    if (padded[i] == '#')
                    {
                        target.Fill(cx + ((i % GlyphWidth) * scale), y + ((i / GlyphWidth) * scale), scale, scale, color);
                    }
                }
            }

            cx += (GlyphWidth + 1) * scale;
        }
    }
}
