using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Spectre.Console;

namespace MdTerm.Rendering.Images;

/// <summary>
/// Renders local images by piping them through the chafa CLI (https://hpjansson.org/chafa/).
/// Uses Unicode symbols with SGR colours only, so the output survives <c>less -R</c> and capture.
/// </summary>
public sealed partial class ChafaImageRenderer : IImageRenderer
{
    /// <summary>
    /// 1.10.0 added <c>--polite</c> and <c>--animate</c>; 1.12.4 fixed reading stdin on Windows.
    /// Older builds (Ubuntu 22.04 ships 1.8.0) would fail every call, so they're treated as absent.
    /// </summary>
    public static readonly Version MinimumVersion = new(1, 12, 4);

    private const long MaxImageBytes = 32 * 1024 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _chafaPath;
    private readonly string _baseDirectory;
    private readonly TextWriter? _diagnostics;
    private readonly Lazy<bool> _usable;

    private ChafaImageRenderer(string chafaPath, string baseDirectory, TextWriter? diagnostics)
    {
        _chafaPath = chafaPath;
        _baseDirectory = baseDirectory;
        _diagnostics = diagnostics;
        // Checked on the first image rather than at startup, so documents without images don't pay for
        // an extra process launch.
        _usable = new Lazy<bool>(CheckVersion);
    }

    /// <summary>Returns a renderer when chafa is on PATH, otherwise null.</summary>
    /// <param name="diagnostics">Receives a one-time warning if the installed chafa is too old.</param>
    public static ChafaImageRenderer? TryCreate(string baseDirectory, TextWriter? diagnostics = null)
    {
        var chafa = FindOnPath("chafa");
        return chafa == null ? null : new ChafaImageRenderer(chafa, baseDirectory, diagnostics);
    }

    public string? Render(string source, int maxColumns, int maxRows, ColorSystem colors)
    {
        var path = ImageSource.ResolveLocalPath(source, _baseDirectory);
        if (path == null || maxColumns < 1 || maxRows < 1 || !_usable.Value)
            return null;

        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxImageBytes)
                return null;
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        // The image goes in on stdin: chafa doesn't honour "--", so a path argument starting with '-'
        // would be parsed as an option.
        var output = Run(
            // Short forms for -c and -s: older releases document only those.
            ["--format=symbols", "--polite=on", "--animate=off", "-c", ColorMode(colors),
             "-s", $"{maxColumns}x{maxRows}", "-"],
            bytes);
        return string.IsNullOrEmpty(output) ? null : output;
    }

    /// <summary>
    /// Matches chafa's palette to what Spectre detected; left to itself chafa emits 24-bit colour
    /// whenever output isn't a TTY, which is always the case here.
    /// </summary>
    public static string ColorMode(ColorSystem colors) => colors switch
    {
        ColorSystem.NoColors => "none",
        ColorSystem.Legacy => "8",
        ColorSystem.Standard => "16",
        ColorSystem.EightBit => "256",
        _ => "full"
    };

    public static Version? ParseVersion(string? versionOutput)
    {
        var match = VersionPattern().Match(versionOutput ?? "");
        return match.Success && Version.TryParse(match.Groups[1].Value, out var version) ? version : null;
    }

    [GeneratedRegex(@"Chafa version (\d+\.\d+\.\d+)")]
    private static partial Regex VersionPattern();

    private bool CheckVersion()
    {
        var version = ParseVersion(Run(["--version"], stdin: null));
        if (version != null && version >= MinimumVersion)
            return true;

        _diagnostics?.WriteLine(
            $"mdterm: chafa {version?.ToString() ?? "(unknown version)"} is too old to render images; " +
            $"{MinimumVersion} or later is needed. Showing image placeholders.");
        return false;
    }

    /// <summary>Runs chafa and returns stdout, or null on failure, non-zero exit or timeout.</summary>
    private string? Run(IEnumerable<string> args, byte[]? stdin)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _chafaPath,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        try
        {
            using var proc = Process.Start(psi);
            if (proc == null)
                return null;

            // Drain both pipes while writing stdin so a large image can't deadlock on a full buffer.
            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();
            try
            {
                using var input = proc.StandardInput.BaseStream;
                if (stdin != null)
                    input.Write(stdin);
            }
            catch (IOException)
            {
                // chafa rejected the input and closed stdin early; the exit code tells us.
            }

            if (!proc.WaitForExit(Timeout))
            {
                try { proc.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return null;
            }

            Task.WaitAll(stdout, stderr);
            return proc.ExitCode == 0 ? stdout.Result : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static string? FindOnPath(string name)
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE")
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [""];

        foreach (var dir in dirs)
        {
            foreach (var ext in extensions)
            {
                var candidate = Path.Combine(dir.Trim('"'), name + ext);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }
}
