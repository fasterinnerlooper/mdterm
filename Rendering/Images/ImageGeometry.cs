namespace MdTerm.Rendering.Images;

/// <summary>The size an image is drawn at, in cells and in pixels.</summary>
public readonly record struct ImageFit(int Columns, int Rows, int PixelWidth, int PixelHeight);

public static class ImageGeometry
{
    /// <summary>
    /// Assumed cell size in pixels. Windows Terminal draws Sixel on exactly this virtual VT340 cell
    /// and scales to the real font; elsewhere it's close to a typical 1:2 monospace cell. Asking the
    /// terminal (CSI 16 t) would need a reply read from stdin; see <see cref="ImageProtocolDetector"/>.
    /// </summary>
    public const int CellWidth = 10;
    public const int CellHeight = 20;

    /// <summary>
    /// Scales a <paramref name="width"/> x <paramref name="height"/> pixel image into the cell box,
    /// keeping its aspect ratio and never enlarging it. Cell counts round up so the block reserved
    /// for the picture always covers it.
    /// </summary>
    public static ImageFit Fit(int width, int height, int maxColumns, int maxRows)
    {
        var scale = Math.Min(1.0, Math.Min(
            (double)maxColumns * CellWidth / width,
            (double)maxRows * CellHeight / height));
        var pw = Math.Max(1, (int)Math.Round(width * scale));
        var ph = Math.Max(1, (int)Math.Round(height * scale));
        var cols = Math.Min(maxColumns, (pw + CellWidth - 1) / CellWidth);
        var rows = Math.Min(maxRows, (ph + CellHeight - 1) / CellHeight);
        return new ImageFit(cols, rows, pw, ph);
    }
}
