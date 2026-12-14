namespace MdTerm.Rendering.Images;

public static class ImageScaler
{
    /// <summary>
    /// Resizes 8-bit RGBA pixels by area averaging (each output pixel is the coverage-weighted mean of
    /// the input pixels under it), weighting colour by alpha so transparent pixels don't darken edges.
    /// </summary>
    public static byte[] Resize(byte[] rgba, int width, int height, int newWidth, int newHeight)
    {
        if (newWidth == width && newHeight == height)
            return rgba;

        var output = new byte[newWidth * newHeight * 4];
        var sx = (double)width / newWidth;
        var sy = (double)height / newHeight;

        for (var y = 0; y < newHeight; y++)
        {
            var y0 = y * sy;
            var y1 = y0 + sy;
            for (var x = 0; x < newWidth; x++)
            {
                var x0 = x * sx;
                var x1 = x0 + sx;
                double r = 0, g = 0, b = 0, a = 0, area = 0;

                for (var iy = (int)y0; iy < Math.Min(height, (int)Math.Ceiling(y1)); iy++)
                {
                    var wy = Math.Min(y1, iy + 1) - Math.Max(y0, iy);
                    for (var ix = (int)x0; ix < Math.Min(width, (int)Math.Ceiling(x1)); ix++)
                    {
                        var w = wy * (Math.Min(x1, ix + 1) - Math.Max(x0, ix));
                        var i = (iy * width + ix) * 4;
                        var wa = w * rgba[i + 3];
                        r += rgba[i] * wa;
                        g += rgba[i + 1] * wa;
                        b += rgba[i + 2] * wa;
                        a += wa;
                        area += w;
                    }
                }

                var o = (y * newWidth + x) * 4;
                if (a > 0)
                {
                    output[o] = Round(r / a);
                    output[o + 1] = Round(g / a);
                    output[o + 2] = Round(b / a);
                }
                output[o + 3] = area > 0 ? Round(a / area) : (byte)0;
            }
        }

        return output;
    }

    private static byte Round(double value)
        => (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
}
