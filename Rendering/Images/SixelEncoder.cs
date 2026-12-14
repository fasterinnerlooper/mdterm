using System.Text;

namespace MdTerm.Rendering.Images;

/// <summary>
/// DEC Sixel encoder over a fixed palette: a 6x6x6 colour cube (entries 0-215) plus 16 greys
/// (216-231), with Floyd-Steinberg dithering. A fixed palette needs no per-image clustering and
/// fits the 256 colour registers Windows Terminal and xterm provide.
/// </summary>
public static class SixelEncoder
{
    private const int CubeEntries = 216;
    private const int Greys = 16;
    private static readonly int[][] Palette = BuildPalette();

    /// <summary>Encodes 8-bit RGBA pixels; pixels under half opacity are left transparent.</summary>
    public static string Encode(byte[] rgba, int width, int height)
    {
        var indices = Quantize(rgba, width, height);

        var used = new bool[Palette.Length];
        foreach (var i in indices)
        {
            if (i >= 0)
                used[i] = true;
        }

        // P2=1: zero bits stay transparent. "1;1 = square pixels (the default is 2:1 tall) plus the size.
        var sb = new StringBuilder("\u001bP0;1;0q\"1;1;").Append(width).Append(';').Append(height);
        for (var c = 0; c < Palette.Length; c++)
        {
            if (!used[c])
                continue;
            var p = Palette[c];
            sb.Append('#').Append(c).Append(";2;")
              .Append(Percent(p[0])).Append(';').Append(Percent(p[1])).Append(';').Append(Percent(p[2]));
        }

        var bits = new byte[width];
        var inBand = new bool[Palette.Length];
        for (var top = 0; top < height; top += 6)
        {
            if (top > 0)
                sb.Append('-');

            Array.Clear(inBand);
            var bandEnd = Math.Min(height, top + 6);
            for (var i = top * width; i < bandEnd * width; i++)
            {
                if (indices[i] >= 0)
                    inBand[indices[i]] = true;
            }

            var first = true;
            for (var c = 0; c < Palette.Length; c++)
            {
                if (!inBand[c])
                    continue;

                Array.Clear(bits);
                var last = -1;
                for (var y = top; y < bandEnd; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        if (indices[y * width + x] == c)
                        {
                            bits[x] |= (byte)(1 << (y - top));
                            last = Math.Max(last, x);
                        }
                    }
                }

                if (!first)
                    sb.Append('$'); // graphics carriage return: overlay the next colour on this band
                first = false;
                sb.Append('#').Append(c);
                AppendRuns(sb, bits, last + 1);
            }
        }

        return sb.Append("\u001b\\").ToString();
    }

    private static void AppendRuns(StringBuilder sb, byte[] bits, int length)
    {
        for (var x = 0; x < length;)
        {
            var run = 1;
            while (x + run < length && bits[x + run] == bits[x])
                run++;

            var ch = (char)('?' + bits[x]);
            if (run >= 4)
                sb.Append('!').Append(run).Append(ch);
            else
                sb.Append(ch, run);
            x += run;
        }
    }

    /// <summary>Palette index per pixel, or -1 for transparent.</summary>
    private static int[] Quantize(byte[] rgba, int width, int height)
    {
        var indices = new int[width * height];
        // Error carried to the current and next row, per channel, with one column of padding each side.
        var current = new float[(width + 2) * 3];
        var next = new float[(width + 2) * 3];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                if (rgba[i + 3] < 128)
                {
                    indices[y * width + x] = -1;
                    continue;
                }

                var e = (x + 1) * 3;
                var r = Math.Clamp(rgba[i] + current[e], 0, 255);
                var g = Math.Clamp(rgba[i + 1] + current[e + 1], 0, 255);
                var b = Math.Clamp(rgba[i + 2] + current[e + 2], 0, 255);

                var c = Nearest(r, g, b);
                indices[y * width + x] = c;

                Span<float> err = [r - Palette[c][0], g - Palette[c][1], b - Palette[c][2]];
                for (var k = 0; k < 3; k++)
                {
                    current[e + 3 + k] += err[k] * 7 / 16;
                    next[e - 3 + k] += err[k] * 3 / 16;
                    next[e + k] += err[k] * 5 / 16;
                    next[e + 3 + k] += err[k] * 1 / 16;
                }
            }

            (current, next) = (next, current);
            Array.Clear(next);
        }

        return indices;
    }

    private static int Nearest(float r, float g, float b)
    {
        int Level(float v) => (int)Math.Round(v / 51f, MidpointRounding.AwayFromZero);
        var cube = Level(r) * 36 + Level(g) * 6 + Level(b);

        var grey = (int)Math.Clamp(Math.Round((r + g + b) / 3 / 15f) - 1, 0, Greys - 1);
        var greyIndex = CubeEntries + grey;

        return Distance(cube, r, g, b) <= Distance(greyIndex, r, g, b) ? cube : greyIndex;
    }

    private static float Distance(int index, float r, float g, float b)
    {
        var p = Palette[index];
        float dr = r - p[0], dg = g - p[1], db = b - p[2];
        return dr * dr + dg * dg + db * db;
    }

    private static int[][] BuildPalette()
    {
        var palette = new int[CubeEntries + Greys][];
        for (var i = 0; i < CubeEntries; i++)
            palette[i] = [i / 36 * 51, i / 6 % 6 * 51, i % 6 * 51];
        // 15, 30, ... 240: the greys between the cube's own grey diagonal.
        for (var i = 0; i < Greys; i++)
        {
            var v = (i + 1) * 15;
            palette[CubeEntries + i] = [v, v, v];
        }
        return palette;
    }

    private static int Percent(int value) => (int)Math.Round(value * 100 / 255.0, MidpointRounding.AwayFromZero);
}
