using System.Collections;

namespace MdTerm.Rendering.Images;

/// <summary>How chafa draws a picture.</summary>
public enum GraphicsProtocol
{
    /// <summary>Unicode block symbols with SGR colour: works everywhere, survives <c>less -R</c>.</summary>
    Symbols,
    /// <summary>DEC sixel graphics (Windows Terminal 1.22+, foot, WezTerm, mlterm, xterm -ti vt340).</summary>
    Sixels,
    /// <summary>Kitty graphics protocol (kitty, Ghostty).</summary>
    Kitty
}

public static class TerminalGraphics
{
    /// <summary>Forces a protocol: <c>symbols</c>, <c>sixels</c> or <c>kitty</c>.</summary>
    public const string OverrideVariable = "MDTERM_GRAPHICS";

    /// <summary>
    /// Picks a pixel protocol from the environment, or null when the terminal isn't known to draw
    /// one. No terminal query: a DA1 round trip needs raw console input, and chafa doesn't probe once
    /// its output is a pipe. Symbols only when forced: at 80 columns they turn diagram labels to mush.
    /// </summary>
    public static GraphicsProtocol? Detect(IDictionary environment)
    {
        string Get(string name) => environment[name] as string ?? "";

        var forced = Get(OverrideVariable).Trim().ToLowerInvariant();
        switch (forced)
        {
            case "symbols": return GraphicsProtocol.Symbols;
            case "sixel" or "sixels": return GraphicsProtocol.Sixels;
            case "kitty": return GraphicsProtocol.Kitty;
        }

        var term = Get("TERM").ToLowerInvariant();
        var program = Get("TERM_PROGRAM").ToLowerInvariant();

        // Multiplexers inherit the outer terminal's variables but drop graphics without passthrough.
        if (Get("TMUX").Length > 0 || term.StartsWith("screen", StringComparison.Ordinal)
            || term.StartsWith("tmux", StringComparison.Ordinal))
            return null;

        if (term == "xterm-kitty" || Get("KITTY_WINDOW_ID").Length > 0
            || term == "xterm-ghostty" || program == "ghostty")
            return GraphicsProtocol.Kitty;

        // Windows Terminal draws sixel from 1.22; older builds swallow the sequence and leave a gap.
        if (Get("WT_SESSION").Length > 0 || program == "wezterm"
            || term.StartsWith("foot", StringComparison.Ordinal) || term.StartsWith("mlterm", StringComparison.Ordinal)
            || term.Contains("sixel", StringComparison.Ordinal))
            return GraphicsProtocol.Sixels;

        return null;
    }
}
