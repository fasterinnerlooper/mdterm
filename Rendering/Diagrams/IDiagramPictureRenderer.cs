using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Rendering.Diagrams;

public interface IDiagramPictureRenderer
{
    /// <summary>How pictures are drawn; anything but symbols can't go through a pager.</summary>
    GraphicsProtocol Protocol { get; }

    /// <summary>
    /// Draws the source of a fenced code block tagged <paramref name="language"/> as raw terminal
    /// output within the given cell box, or returns null to fall back to text or source.
    /// </summary>
    string? Render(string language, string source, int maxColumns, int maxRows, ColorSystem colors);
}
