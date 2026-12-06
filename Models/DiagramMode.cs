namespace MdTerm.Models;

public enum DiagramMode
{
    /// <summary>Render diagrams when merman-cli is on PATH and output is a terminal.</summary>
    Auto,
    /// <summary>Render diagrams whenever merman-cli is available, even when output is redirected.</summary>
    On,
    /// <summary>Always show the diagram source.</summary>
    Off,
    /// <summary>
    /// Draw diagrams as pictures with merman-cli and chafa, as sixel or kitty graphics where the
    /// terminal is known to draw them; otherwise, and whenever that fails, as text, then source.
    /// </summary>
    Graphics
}
