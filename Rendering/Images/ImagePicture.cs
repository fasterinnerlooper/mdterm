namespace MdTerm.Rendering.Images;

/// <summary>A rendered image.</summary>
/// <param name="Text">
/// Lines of ANSI text (chafa) when <paramref name="ReservedRows"/> is 0; otherwise a single terminal
/// graphics escape sequence that paints a block of that many rows from the cursor without moving it.
/// </param>
/// <param name="ReservedRows">Rows the graphics sequence covers; 0 for line-based text.</param>
public sealed record ImagePicture(string Text, int ReservedRows = 0)
{
    public bool IsGraphics => ReservedRows > 0;
}
