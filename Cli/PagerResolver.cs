namespace MdTerm.Cli;

public sealed record PagerCommand(string FileName, string Arguments);

/// <summary>
/// Resolves the pager to an absolute path by searching <c>PATH</c> only.
/// <para>
/// Handing a bare name to <see cref="System.Diagnostics.Process"/> is unsafe: .NET on Unix checks the
/// current directory before <c>PATH</c>, and Windows <c>CreateProcess</c> does too (unless
/// <c>NoDefaultCurrentDirectoryInExePath</c> is set). Running <c>mdterm README.md</c> inside a cloned
/// repository would then execute a planted <c>less</c> or <c>more.exe</c>.
/// </para>
/// </summary>
public static class PagerResolver
{
    // CreateProcess runs only these directly; .bat/.cmd would be routed through cmd.exe.
    private static readonly string[] WindowsExtensions = [".com", ".exe"];

    /// <summary>MDTERM_PAGER, then PAGER, then the platform default. An empty value (or "cat") disables paging.</summary>
    public static PagerCommand? Resolve()
        => Resolve(
            Environment.GetEnvironmentVariable("MDTERM_PAGER") ?? Environment.GetEnvironmentVariable("PAGER"),
            Environment.GetEnvironmentVariable("PATH"));

    /// <param name="configured">The user's pager setting, or null for the platform default.</param>
    /// <param name="pathVariable">The PATH value to search.</param>
    /// <returns>The pager to start, or null when paging is disabled or the pager can't be found.</returns>
    public static PagerCommand? Resolve(string? configured, string? pathVariable)
    {
        string name, args;
        if (configured == null)
        {
            // Windows ships more.com, not more.exe.
            (name, args) = OperatingSystem.IsWindows() ? ("more.com", "") : ("less", "");
        }
        else
        {
            configured = configured.Trim();
            if (configured.Length == 0 || configured == "cat")
                return null;

            var split = configured.IndexOf(' ');
            (name, args) = split < 0
                ? (configured, "")
                : (configured[..split], configured[(split + 1)..].TrimStart());
        }

        // An explicit path (absolute, or relative like ./pager) is the user's own choice in their
        // environment, not something a document or directory can plant; honour it as given.
        if (Path.IsPathRooted(name) || name.Contains(Path.DirectorySeparatorChar) || name.Contains(Path.AltDirectorySeparatorChar))
            return new PagerCommand(Path.GetFullPath(name), args);

        var resolved = FindOnPath(name, pathVariable);
        return resolved == null ? null : new PagerCommand(resolved, args);
    }

    private static string? FindOnPath(string name, string? pathVariable)
    {
        if (string.IsNullOrEmpty(pathVariable))
            return null;

        var candidates = OperatingSystem.IsWindows() && !Path.HasExtension(name)
            ? WindowsExtensions.Select(ext => name + ext).ToArray()
            : [name];

        foreach (var dir in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // Relative entries ("." or "bin") resolve against the current directory: the very thing to avoid.
            if (!Path.IsPathFullyQualified(dir))
                continue;

            foreach (var candidate in candidates)
            {
                var path = Path.Combine(dir, candidate);
                if (IsExecutableFile(path))
                    return path;
            }
        }

        return null;
    }

    private static bool IsExecutableFile(string path)
    {
        if (!File.Exists(path))
            return false;

        if (OperatingSystem.IsWindows())
            return true;

        const UnixFileMode anyExecute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        return (File.GetUnixFileMode(path) & anyExecute) != 0;
    }
}
