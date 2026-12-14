using Spectre.Console;

namespace MdTerm.Rendering.Images;

/// <summary>
/// Renders local images by piping them through the chafa CLI (https://hpjansson.org/chafa/).
/// Document images use Unicode symbols with SGR colours only, so the output survives <c>less -R</c>
/// and capture; sixel and kitty output is for <see cref="IRasterRenderer"/> callers that ask for it.
/// </summary>
public sealed class ChafaImageRenderer : IImageRenderer, IRasterRenderer
{
    /// <summary>A 1×1 opaque red PNG the probe feeds chafa.</summary>
    internal static readonly byte[] ProbeImage = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==");

    private const long MaxImageBytes = 32 * 1024 * 1024;
    private const string PlaceholderFallback = "showing image placeholders";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly Func<IEnumerable<string>, byte[]?, string?> _run;
    private readonly string _baseDirectory;
    private readonly ToolCheck _check;

    /// <param name="run">Runs chafa with the given arguments and stdin; returns stdout, or null on failure.</param>
    /// <param name="toolPath">Where chafa was found, for the warning.</param>
    /// <param name="diagnostics">Receives a one-time warning if the installed chafa can't take our options.</param>
    /// <param name="protocol">The output format the probe checks; the one <see cref="IRasterRenderer"/> callers will ask for.</param>
    /// <param name="fallback">What the user gets instead, for the warning.</param>
    internal ChafaImageRenderer(Func<IEnumerable<string>, byte[]?, string?> run, string toolPath, string baseDirectory, TextWriter? diagnostics,
        GraphicsProtocol protocol = GraphicsProtocol.Symbols, string fallback = PlaceholderFallback)
    {
        _run = run;
        _baseDirectory = baseDirectory;
        // The probe sends a real image through stdin with the real flags, so it catches what the old
        // version floor did (1.10.0 added --polite and --animate; before 1.12.4 chafa couldn't read
        // stdin on Windows; Ubuntu 22.04 ships 1.8.0) and any flag a future release drops.
        _check = new ToolCheck(
            () => !string.IsNullOrEmpty(run(Arguments(4, 2, ColorSystem.TrueColor, protocol), ProbeImage)),
            () => run(["--version"], null),
            version =>
                $"mdterm: chafa {version} ({toolPath}) can't render images with the options mdterm uses; " +
                $"{fallback}. Install chafa 1.12.4 or later: winget install hpjansson.Chafa, " +
                "brew install chafa, or https://hpjansson.org/chafa/download/ (distro packages may be older).",
            diagnostics);
    }

    /// <summary>Returns a renderer when chafa is on PATH, otherwise null.</summary>
    /// <param name="diagnostics">Receives a one-time warning if the installed chafa can't take our options.</param>
    /// <param name="protocol">The output format the probe checks.</param>
    /// <param name="fallback">What the user gets instead, for the warning.</param>
    public static ChafaImageRenderer? TryCreate(string baseDirectory, TextWriter? diagnostics = null,
        GraphicsProtocol protocol = GraphicsProtocol.Symbols, string fallback = PlaceholderFallback)
    {
        var chafa = ExternalTool.FindOnPath("chafa");
        return chafa == null
            ? null
            : new ChafaImageRenderer((args, stdin) => ExternalTool.Run(chafa, args, stdin, Timeout), chafa, baseDirectory, diagnostics, protocol, fallback);
    }

    public ImagePicture? Render(string source, int maxColumns, int maxRows, ColorSystem colors)
    {
        var path = ImageSource.ResolveLocalPath(source, _baseDirectory);
        if (path == null || maxColumns < 1 || maxRows < 1 || !_check.Usable)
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

        return Render(bytes, maxColumns, maxRows, colors, GraphicsProtocol.Symbols) is { } text ? new ImagePicture(text) : null;
    }

    public string? Render(byte[] image, int maxColumns, int maxRows, ColorSystem colors, GraphicsProtocol protocol)
    {
        if (image.Length == 0 || image.Length > MaxImageBytes || maxColumns < 1 || maxRows < 1 || !_check.Usable)
            return null;

        var output = _run(Arguments(maxColumns, maxRows, colors, protocol), image);
        return string.IsNullOrEmpty(output) ? null : output;
    }

    /// <summary>
    /// The image goes in on stdin: chafa doesn't honour "--", so a path argument starting with '-'
    /// would be parsed as an option. No --probe: it's 1.14+, and chafa doesn't probe a pipe anyway,
    /// so pixel formats assume 10x20-pixel cells (Windows Terminal's virtual cell for sixel).
    /// Short forms for -c and -s: older releases document only those.
    /// </summary>
    internal static string[] Arguments(int maxColumns, int maxRows, ColorSystem colors, GraphicsProtocol protocol = GraphicsProtocol.Symbols) =>
        protocol switch
        {
            GraphicsProtocol.Sixels => ["--format=sixels", "--polite=on", "--animate=off", "-s", $"{maxColumns}x{maxRows}", "-"],
            GraphicsProtocol.Kitty => ["--format=kitty", "--polite=on", "--animate=off", "-s", $"{maxColumns}x{maxRows}", "-"],
            _ => ["--format=symbols", "--polite=on", "--animate=off", "-c", ColorMode(colors), "-s", $"{maxColumns}x{maxRows}", "-"]
        };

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
}
