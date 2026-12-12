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
            // No default on Windows: more.com mangles UTF-8 and colour, less isn't installed by
            // default, and the terminal's scrollback does the job instead.
            if (OperatingSystem.IsWindows())
                return null;
            (name, args) = ("less", "");
        }
        else
        {
            configured = configured.Trim();
            if (configured.Length == 0 || configured == "cat")
                return null;

            (name, args) = SplitPagerCommand(configured, File.Exists);
        }

        // An explicit path (absolute, or relative like ./pager) is the user's own choice in their
        // environment, not something a document or directory can plant; honour it as given.
        if (Path.IsPathRooted(name) || name.Contains(Path.DirectorySeparatorChar) || name.Contains(Path.AltDirectorySeparatorChar))
            return new PagerCommand(Path.GetFullPath(name), args);

        var resolved = FindOnPath(name, pathVariable);
        return resolved == null ? null : new PagerCommand(resolved, args);
    }

    /// <summary>
    /// Environment variables to set for the pager. Only <c>less</c> needs any, and each is set only
    /// when the user hasn't configured it: an explicit <c>LESS</c> must not cost them the charset fix.
    /// </summary>
    internal static Dictionary<string, string> PagerEnvironment(string pagerPath, Func<string, string?> getEnv)
    {
        var env = new Dictionary<string, string>();
        if (!Path.GetFileNameWithoutExtension(pagerPath).Equals("less", StringComparison.OrdinalIgnoreCase))
            return env;

        // less strips ANSI colours unless told otherwise.
        if (getEnv("LESS") == null)
            env["LESS"] = "-R";

        // Without a UTF-8 locale (e.g. Git for Windows' less launched from PowerShell), less treats
        // input as a single-byte charset and box-drawing characters come out as mojibake like "ÔöÇ".
        if (getEnv("LESSCHARSET") == null && getEnv("LESSCHARDEF") == null)
            env["LESSCHARSET"] = "utf-8";

        return env;
    }

    /// <summary>
    /// Splits a pager command line into program and arguments. Handles a quoted program path
    /// ("C:\Program Files\...\less.exe" -R) and an unquoted one containing spaces, which is
    /// common on Windows (C:\Program Files\Git\usr\bin\less.exe -R).
    /// </summary>
    internal static (string Pager, string Args) SplitPagerCommand(string command, Func<string, bool> fileExists)
    {
        if (command[0] == '"')
        {
            var close = command.IndexOf('"', 1);
            if (close > 0)
                return (command[1..close], command[(close + 1)..].Trim());
        }

        // Longest prefix, ending at a space, that names an existing file.
        for (var end = command.Length; end > 0; end = command.LastIndexOf(' ', end - 1))
        {
            var candidate = command[..end];
            if (fileExists(candidate) || fileExists(candidate + ".exe"))
                return (candidate, command[end..].Trim());
        }

        var split = command.IndexOf(' ');
        return split < 0
            ? (command, "")
            : (command[..split], command[(split + 1)..].TrimStart());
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
