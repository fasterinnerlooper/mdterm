namespace MdTerm.Rendering.Images;

public interface IImageRenderer
{
    /// <summary>
    /// Renders the image referenced by <paramref name="source"/> (an <c>img</c> <c>src</c> value)
    /// as ANSI text no larger than the given cell box, or returns null when it can't be rendered.
    /// </summary>
    string? Render(string source, int maxColumns, int maxRows);
}
