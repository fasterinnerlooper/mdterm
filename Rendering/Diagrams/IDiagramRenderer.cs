namespace MdTerm.Rendering.Diagrams;

public interface IDiagramRenderer
{
    /// <summary>
    /// Renders the source of a fenced code block tagged <paramref name="language"/> as plain text
    /// no wider than <paramref name="maxColumns"/>, or returns null to show the source instead.
    /// </summary>
    /// <param name="unicode">Box-drawing characters are allowed; otherwise ASCII only.</param>
    string? Render(string language, string source, int maxColumns, bool unicode);
}
