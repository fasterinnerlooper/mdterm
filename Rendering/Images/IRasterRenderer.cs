using Spectre.Console;

namespace MdTerm.Rendering.Images;

/// <summary>Draws image bytes (PNG, JPEG, …) as terminal output.</summary>
public interface IRasterRenderer
{
    /// <summary>
    /// Returns terminal output no larger than the given cell box, or null when the image can't be drawn.
    /// Symbols output is SGR-coloured text; sixel and kitty output are graphics escape sequences.
    /// </summary>
    string? Render(byte[] image, int maxColumns, int maxRows, ColorSystem colors, GraphicsProtocol protocol);
}
