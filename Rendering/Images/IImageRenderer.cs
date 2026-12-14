using Spectre.Console;

namespace MdTerm.Rendering.Images;

public interface IImageRenderer
{
    /// <summary>
    /// Renders the image referenced by <paramref name="source"/> (an <c>img</c> <c>src</c> value)
    /// no larger than the given cell box, using at most <paramref name="colors"/> for text output,
    /// or returns null when it can't be rendered.
    /// </summary>
    ImagePicture? Render(string source, int maxColumns, int maxRows, ColorSystem colors);
}
