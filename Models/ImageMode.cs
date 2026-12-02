namespace MdTerm.Models;

public enum ImageMode
{
    /// <summary>Render images when chafa is on PATH and output is a terminal.</summary>
    Auto,
    /// <summary>Render images whenever chafa is available, even when output is redirected.</summary>
    On,
    /// <summary>Always show placeholders.</summary>
    Off
}
