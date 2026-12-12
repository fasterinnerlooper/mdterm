using Spectre.Console;
using StbImageSharp;

namespace MdTerm.Rendering.Images;

/// <summary>
/// Draws local images with a terminal graphics protocol (Kitty, iTerm2 or Sixel), handing anything it
/// can't draw to <c>fallback</c> (chafa, or null for a placeholder). Only bytes read from the image
/// file, or pixels decoded from them, go into the escape sequences: never document text.
/// </summary>
public sealed class NativeImageRenderer : IImageRenderer
{
    private const long MaxImageBytes = 32 * 1024 * 1024;
    // Decoded RGBA is 4 bytes a pixel: a small, highly compressed PNG can claim gigabytes.
    private const long MaxPixels = 25_000_000;

    private readonly ImageProtocol _protocol;
    private readonly string _baseDirectory;
    private readonly IImageRenderer? _fallback;
    private readonly Func<int?> _terminalRows;
    private readonly CellSize _cell;

    /// <param name="terminalRows">Current terminal height, or null when unknown.</param>
    /// <param name="cell">The terminal's cell size; see <see cref="TerminalCellSize"/>.</param>
    public NativeImageRenderer(ImageProtocol protocol, string baseDirectory, IImageRenderer? fallback, Func<int?> terminalRows, CellSize? cell = null)
    {
        if (protocol == ImageProtocol.None)
            throw new ArgumentOutOfRangeException(nameof(protocol));
        _protocol = protocol;
        _baseDirectory = baseDirectory;
        _fallback = fallback;
        _terminalRows = terminalRows;
        _cell = cell ?? CellSize.Default;
    }

    /// <summary>True once any image went out as a graphics sequence, which a pager can't show.</summary>
    public bool DrewNative { get; private set; }

    public ImagePicture? Render(string source, int maxColumns, int maxRows, ColorSystem colors)
    {
        // Never taller than the screen less one row: reserving more would scroll the block's top away
        // before the picture is drawn. On tall windows the caller's cap (24, there for chafa's text
        // output) is lifted to leave 5 rows for the caption and what follows, because a picture that
        // fills the screen is scrolled partly off by the very next lines.
        if (_terminalRows() is { } height and > 1)
            maxRows = Math.Max(Math.Min(maxRows, height - 1), height - 5);

        var picture = maxColumns < 1 || maxRows < 1 ? null : TryDraw(source, maxColumns, maxRows);
        if (picture == null)
            return _fallback?.Render(source, maxColumns, maxRows, colors);

        DrewNative = true;
        return picture;
    }

    private ImagePicture? TryDraw(string source, int maxColumns, int maxRows)
    {
        var path = ImageSource.ResolveLocalPath(source, _baseDirectory);
        if (path == null)
            return null;

        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxImageBytes)
                return null;
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var info = ImageInfo.FromStream(new MemoryStream(bytes));
        if (info is not { Width: > 0, Height: > 0 } size || (long)size.Width * size.Height > MaxPixels)
            return null;

        var fit = ImageGeometry.Fit(size.Width, size.Height, maxColumns, maxRows, _cell);
        var text = _protocol switch
        {
            // PNG, JPEG and GIF go through untouched; iTerm2 and WezTerm decode them natively.
            ImageProtocol.ITerm when IsPng(bytes) || IsJpeg(bytes) || IsGif(bytes)
                => ITermEncoder.Encode(bytes, fit.Columns, fit.Rows),
            ImageProtocol.ITerm => null,
            ImageProtocol.Kitty when IsPng(bytes) => KittyEncoder.EncodePng(bytes, fit.Columns, fit.Rows),
            ImageProtocol.Kitty => Decode(bytes, fit) is { } px
                ? KittyEncoder.EncodeRgba(px, fit.PixelWidth, fit.PixelHeight, fit.Columns, fit.Rows)
                : null,
            ImageProtocol.Sixel => Decode(bytes, fit) is { } px
                ? SixelEncoder.Encode(px, fit.PixelWidth, fit.PixelHeight)
                : null,
            _ => null
        };

        return text == null ? null : new ImagePicture(text, fit.Rows);
    }

    /// <summary>RGBA pixels scaled to the fitted size, or null if the file doesn't decode.</summary>
    private static byte[]? Decode(byte[] bytes, ImageFit fit)
    {
        ImageResult image;
        try
        {
            image = ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // stb reports corrupt or unsupported data with a bare Exception.
            return null;
        }

        return ImageScaler.Resize(image.Data, image.Width, image.Height, fit.PixelWidth, fit.PixelHeight);
    }

    private static bool IsPng(byte[] b) => b.AsSpan().StartsWith((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
    private static bool IsJpeg(byte[] b) => b.AsSpan().StartsWith((byte[])[0xFF, 0xD8, 0xFF]);
    private static bool IsGif(byte[] b) => b.AsSpan().StartsWith("GIF8"u8);
}
