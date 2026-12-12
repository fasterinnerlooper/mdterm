namespace MdTerm.Rendering.Images;

/// <summary>The size an image is drawn at, in cells and in pixels.</summary>
public readonly record struct ImageFit(int Columns, int Rows, int PixelWidth, int PixelHeight);

/// <summary>A terminal character cell in pixels.</summary>
public readonly record struct CellSize(int Width, int Height)
{
    /// <summary>
    /// The virtual VT340 cell Windows Terminal draws Sixel on (scaled to the real font), and a
    /// typical 1:2 monospace cell for sizing Kitty and iTerm2 pictures when the real one is unknown.
    /// </summary>
    public static readonly CellSize Default = new(10, 20);
}

public static class ImageGeometry
{
    /// <inheritdoc cref="Fit(int, int, int, int, CellSize)"/>
    public static ImageFit Fit(int width, int height, int maxColumns, int maxRows)
        => Fit(width, height, maxColumns, maxRows, CellSize.Default);

    /// <summary>
    /// Scales a <paramref name="width"/> x <paramref name="height"/> pixel image into the cell box,
    /// keeping its aspect ratio and never enlarging it. Cell counts round up so the block reserved
    /// for the picture always covers it.
    /// </summary>
    public static ImageFit Fit(int width, int height, int maxColumns, int maxRows, CellSize cell)
    {
        var scale = Math.Min(1.0, Math.Min(
            (double)maxColumns * cell.Width / width,
            (double)maxRows * cell.Height / height));
        var pw = Math.Max(1, (int)Math.Round(width * scale));
        var ph = Math.Max(1, (int)Math.Round(height * scale));
        var cols = Math.Min(maxColumns, (pw + cell.Width - 1) / cell.Width);
        var rows = Math.Min(maxRows, (ph + cell.Height - 1) / cell.Height);
        return new ImageFit(cols, rows, pw, ph);
    }
}
