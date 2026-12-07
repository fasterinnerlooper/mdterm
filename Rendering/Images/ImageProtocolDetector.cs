namespace MdTerm.Rendering.Images;

/// <summary>
/// Picks a native graphics protocol from environment variables alone. No terminal query (DA1,
/// XTGETTCAP): reading the reply from stdin could swallow keys typed ahead, and a terminal that
/// never answers would stall every run until a timeout. Unknown terminals get chafa instead.
/// </summary>
public static class ImageProtocolDetector
{
    public const string OverrideVariable = "MDTERM_IMAGE_PROTOCOL";

    public static ImageProtocol Detect(Func<string, string?> env, TextWriter? diagnostics = null)
    {
        var forced = env(OverrideVariable)?.Trim().ToLowerInvariant();
        switch (forced)
        {
            case null or "" or "auto":
                break;
            case "kitty":
                return ImageProtocol.Kitty;
            case "iterm" or "iterm2":
                return ImageProtocol.ITerm;
            case "sixel":
                return ImageProtocol.Sixel;
            case "chafa" or "none":
                return ImageProtocol.None;
            default:
                diagnostics?.WriteLine(
                    $"mdterm: ignoring {OverrideVariable}={env(OverrideVariable)}; expected kitty, iterm, sixel, chafa or auto.");
                break;
        }

        var term = env("TERM") ?? "";
        var program = env("TERM_PROGRAM") ?? "";

        // tmux and screen inherit the outer terminal's variables but drop graphics sequences unless
        // passthrough is set up, which can't be seen from here.
        if (!string.IsNullOrEmpty(env("TMUX")) || !string.IsNullOrEmpty(env("STY"))
            || term.StartsWith("tmux", StringComparison.Ordinal) || term.StartsWith("screen", StringComparison.Ordinal))
            return ImageProtocol.None;

        if (!string.IsNullOrEmpty(env("KITTY_WINDOW_ID"))
            || term is "xterm-kitty" or "xterm-ghostty"
            || program.Equals("ghostty", StringComparison.OrdinalIgnoreCase))
            return ImageProtocol.Kitty;

        // WezTerm speaks kitty graphics only with enable_kitty_graphics set; iTerm2 images always.
        if (program is "iTerm.app" or "WezTerm")
            return ImageProtocol.ITerm;

        // Checked last: WT_SESSION is inherited by any terminal launched from Windows Terminal.
        if (IsWindowsTerminal(env))
            return ImageProtocol.Sixel;

        return ImageProtocol.None;
    }

    /// <summary>Windows Terminal itself, not another terminal started from it.</summary>
    public static bool IsWindowsTerminal(Func<string, string?> env)
        => !string.IsNullOrEmpty(env("WT_SESSION")) && string.IsNullOrEmpty(env("TERM_PROGRAM"));
}
