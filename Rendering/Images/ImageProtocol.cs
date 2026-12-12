namespace MdTerm.Rendering.Images;

/// <summary>A terminal graphics protocol mdterm can emit itself.</summary>
public enum ImageProtocol
{
    /// <summary>No native protocol: chafa's text output, or placeholders without it.</summary>
    None,
    /// <summary>Kitty graphics protocol (kitty, Ghostty).</summary>
    Kitty,
    /// <summary>iTerm2 inline images (iTerm2, WezTerm).</summary>
    ITerm,
    /// <summary>DEC Sixel (Windows Terminal 1.22+).</summary>
    Sixel
}
