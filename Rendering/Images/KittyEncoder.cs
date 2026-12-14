using System.IO.Compression;
using System.Text;

namespace MdTerm.Rendering.Images;

/// <summary>Kitty graphics protocol: https://sw.kovidgoyal.net/kitty/graphics-protocol/</summary>
public static class KittyEncoder
{
    // The protocol caps each escape's payload at 4096 bytes of base64.
    private const int ChunkSize = 4096;

    /// <summary>Sends PNG file bytes as they are (f=100); the terminal decodes them.</summary>
    public static string EncodePng(byte[] png, int columns, int rows)
        => Encode($"a=T,f=100,{Placement(columns, rows)}", png);

    /// <summary>Sends decoded 8-bit RGBA pixels, zlib-compressed (f=32, o=z).</summary>
    public static string EncodeRgba(byte[] rgba, int width, int height, int columns, int rows)
    {
        var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            z.Write(rgba);
        return Encode($"a=T,f=32,s={width},v={height},o=z,{Placement(columns, rows)}", compressed.ToArray());
    }

    // c/r: stretch into exactly the reserved cell block. C=1: leave the cursor where it was.
    // q=2: no OK/error replies, which the terminal would otherwise type into our stdin.
    private static string Placement(int columns, int rows) => $"c={columns},r={rows},C=1,q=2";

    private static string Encode(string control, byte[] payload)
    {
        var data = Convert.ToBase64String(payload);
        var sb = new StringBuilder(data.Length + (data.Length / ChunkSize + 1) * 16 + control.Length);
        if (data.Length <= ChunkSize)
            return sb.Append("\u001b_G").Append(control).Append(';').Append(data).Append("\u001b\\").ToString();

        for (var offset = 0; offset < data.Length; offset += ChunkSize)
        {
            var last = offset + ChunkSize >= data.Length;
            sb.Append("\u001b_G");
            if (offset == 0)
                sb.Append(control).Append(',');
            sb.Append(last ? "m=0" : "m=1").Append(';')
              .Append(data, offset, Math.Min(ChunkSize, data.Length - offset))
              .Append("\u001b\\");
        }
        return sb.ToString();
    }
}
