namespace MdTerm.Rendering.Images;

/// <summary>
/// Picks a native graphics protocol from environment variables alone. No terminal query (DA1,
/// XTGETTCAP): reading the reply from stdin could swallow keys typed ahead, and a terminal that
/// never answers would stall every run until a timeout. Unknown terminals get chafa instead.
/// </summary>
public static class ImageProtocolDetector
{
    public const string OverrideVariable = "MDTERM_IMAGE_PROTOCOL";

    /// <param name="windowsTerminal">
    /// Finds the Windows Terminal hosting this console (null when there is none), for when its
    /// environment variables are missing. Only called on Windows, so pass null elsewhere.
    /// </param>
    public static ImageProtocol Detect(Func<string, string?> env, TextWriter? diagnostics = null, Func<WindowsTerminalHost?>? windowsTerminal = null)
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
        return FindWindowsTerminal(env, windowsTerminal) is { SupportsSixel: true }
            ? ImageProtocol.Sixel
            : ImageProtocol.None;
    }

    /// <summary>
    /// The Windows Terminal this process runs in, or null. <c>WT_SESSION</c> alone isn't enough: it is
    /// missing when Windows Terminal is the default terminal application, and inherited by other
    /// terminals started from one (which set <c>TERM_PROGRAM</c>).
    /// </summary>
    public static WindowsTerminalHost? FindWindowsTerminal(Func<string, string?> env, Func<WindowsTerminalHost?>? probe)
    {
        if (!string.IsNullOrEmpty(env("TERM_PROGRAM")))
            return null;

        // The host window also gives the version, so ask even when WT_SESSION already says yes.
        if (probe?.Invoke() is { } host)
            return host;

        return string.IsNullOrEmpty(env("WT_SESSION")) ? null : new WindowsTerminalHost(null);
    }
}
