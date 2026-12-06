namespace MdTerm.Models;

public enum DiagramMode
{
    /// <summary>Render diagrams when merman-cli is on PATH and output is a terminal.</summary>
    Auto,
    /// <summary>Render diagrams whenever merman-cli is available, even when output is redirected.</summary>
    On,
    /// <summary>Always show the diagram source.</summary>
    Off
}
