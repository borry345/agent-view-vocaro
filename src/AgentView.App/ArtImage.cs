using System;

namespace AgentView.App;

/// <summary>
/// Art-resolution pixel buffer in premultiplied BGRA32 (uint 0xAARRGGBB, the memory layout of WPF Pbgra32). Drawing works
/// without WPF so composition and placeholder generation are testable without a window.
/// </summary>
internal sealed class ArtImage
{
    /// <summary>Creates a transparent image.</summary>
    public ArtImage(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image size must be positive.");
        }

        Width = width;
        Height = height;
        Pixels = new uint[width * height];
    }

    /// <summary>Width in art pixels.</summary>
    public int Width { get; }

    /// <summary>Height in art pixels.</summary>
    public int Height { get; }

    /// <summary>Row-major pixels.</summary>
    public uint[] Pixels { get; }

    /// <summary>Opaque colour from RGB.</summary>
    public static uint Rgb(int r, int g, int b) => 0xFF000000u | ((uint)(r & 0xFF) << 16) | ((uint)(g & 0xFF) << 8) | (uint)(b & 0xFF);

    /// <summary>Pixel at (x, y), transparent outside.</summary>
    public uint Get(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? 0u : Pixels[(y * Width) + x];

    /// <summary>Clears to transparent.</summary>
    public void Clear() => Array.Clear(Pixels);

    /// <summary>Fills a clipped rectangle with an opaque or premultiplied colour (alpha-over).</summary>
    public void Fill(int x, int y, int w, int h, uint color)
    {
        int x0 = Math.Max(0, x);
        int y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w);
        int y1 = Math.Min(Height, y + h);
        for (int yy = y0; yy < y1; yy++)
        {
            int row = yy * Width;
            for (int xx = x0; xx < x1; xx++)
            {
                Pixels[row + xx] = Over(color, Pixels[row + xx]);
            }
        }
    }

    /// <summary>Draws a 1 px rectangle outline.</summary>
    public void Outline(int x, int y, int w, int h, uint color)
    {
        Fill(x, y, w, 1, color);
        Fill(x, y + h - 1, w, 1, color);
        Fill(x, y, 1, h, color);
        Fill(x + w - 1, y, 1, h, color);
    }

    /// <summary>Alpha-over copy of the (sx, sy, w, h) region of src to (dx, dy), clipped.</summary>
    public void Blit(ArtImage src, int sx, int sy, int w, int h, int dx, int dy)
    {
        ArgumentNullException.ThrowIfNull(src);
        for (int yy = 0; yy < h; yy++)
        {
            int ty = dy + yy;
            int fy = sy + yy;
            if (ty < 0 || ty >= Height || fy < 0 || fy >= src.Height)
            {
                continue;
            }

            for (int xx = 0; xx < w; xx++)
            {
                int tx = dx + xx;
                int fx = sx + xx;
                if (tx < 0 || tx >= Width || fx < 0 || fx >= src.Width)
                {
                    continue;
                }

                uint s = src.Pixels[(fy * src.Width) + fx];
                if (s >> 24 == 0)
                {
                    continue;
                }

                int i = (ty * Width) + tx;
                Pixels[i] = Over(s, Pixels[i]);
            }
        }
    }

    /// <summary>Premultiplied source-over.</summary>
    public static uint Over(uint src, uint dst)
    {
        uint a = src >> 24;
        if (a == 255)
        {
            return src;
        }

        if (a == 0)
        {
            return dst;
        }

        uint inv = 255 - a;
        uint result = 0;
        for (int shift = 0; shift < 32; shift += 8)
        {
            uint s = (src >> shift) & 0xFF;
            uint d = (dst >> shift) & 0xFF;
            uint c = Math.Min(255u, s + ((d * inv) / 255));
            result |= c << shift;
        }

        return result;
    }
}
