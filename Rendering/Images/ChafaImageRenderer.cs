using System.Text;
using System.Text.RegularExpressions;
using Spectre.Console;

namespace MdTerm.Rendering.Images;

/// <summary>
/// Renders local images by piping them through the chafa CLI (https://hpjansson.org/chafa/).
/// Uses Unicode symbols with SGR colours only, so the output survives <c>less -R</c> and capture.
/// </summary>
public sealed partial class ChafaImageRenderer : IImageRenderer, IRasterRenderer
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
        var chafa = ExternalTool.FindOnPath("chafa");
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

        return Render(bytes, maxColumns, maxRows, colors, GraphicsProtocol.Symbols);
    }

    public string? Render(byte[] image, int maxColumns, int maxRows, ColorSystem colors, GraphicsProtocol protocol)
    {
        if (image.Length == 0 || image.Length > MaxImageBytes || maxColumns < 1 || maxRows < 1 || !_usable.Value)
            return null;

        // The image goes in on stdin: chafa doesn't honour "--", so a path argument starting with '-'
        // would be parsed as an option. No --probe: it's 1.14+, and chafa doesn't probe a pipe anyway,
        // so pixel formats assume 10x20-pixel cells (Windows Terminal's virtual cell for sixel).
        string[] args = protocol switch
        {
            GraphicsProtocol.Sixels => ["--format=sixels", "--polite=on", "--animate=off", "-s", $"{maxColumns}x{maxRows}", "-"],
            GraphicsProtocol.Kitty => ["--format=kitty", "--polite=on", "--animate=off", "-s", $"{maxColumns}x{maxRows}", "-"],
            // Short forms for -c and -s: older releases document only those.
            _ => ["--format=symbols", "--polite=on", "--animate=off", "-c", ColorMode(colors), "-s", $"{maxColumns}x{maxRows}", "-"]
        };

        var output = Run(args, image);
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
        => ExternalTool.Run(_chafaPath, args, stdin, Timeout);
}
