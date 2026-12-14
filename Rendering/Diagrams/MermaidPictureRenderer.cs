using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Rendering.Diagrams;

/// <summary>
/// Draws <c>mermaid</c> code blocks as pictures: merman-cli rasterises the source to PNG, and chafa
/// draws the PNG as symbols, sixel or kitty graphics. Source and PNG both travel over stdin, so the
/// document never names a file either tool opens.
/// </summary>
public sealed class MermaidPictureRenderer : IDiagramPictureRenderer
{
    /// <summary>The cell size chafa assumes for pixel output when it can't ask the terminal.</summary>
    internal const int CellWidthPixels = 10;
    internal const int CellHeightPixels = 20;

    private const int RasterScale = 2;
    private const int MaxSourceBytes = 64 * 1024;
    private const int TimeoutMilliseconds = 5000;
    private static readonly byte[] PngSignature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly Func<IEnumerable<string>, byte[]?, byte[]?> _merman;
    private readonly IRasterRenderer _raster;
    private readonly ToolCheck _check;

    /// <param name="merman">Runs merman-cli with the given arguments and stdin; returns stdout, or null on a non-zero exit.</param>
    /// <param name="raster">Draws the PNG (chafa).</param>
    /// <param name="protocol">How the PNG is drawn.</param>
    /// <param name="toolPath">Where merman-cli was found, for the warning.</param>
    /// <param name="diagnostics">Receives a one-time warning if the installed merman-cli can't take our options.</param>
    internal MermaidPictureRenderer(Func<IEnumerable<string>, byte[]?, byte[]?> merman, IRasterRenderer raster, GraphicsProtocol protocol,
        string toolPath = "merman-cli", TextWriter? diagnostics = null)
    {
        _merman = merman;
        _raster = raster;
        Protocol = protocol;
        // Separate from MermanRenderer's check: a build can draw text but lack the PNG flags.
        _check = new ToolCheck(
            () => IsPng(merman(Arguments(40, 20), new UTF8Encoding(false).GetBytes(MermanRenderer.ProbeSource))),
            () => merman(["--version"], null) is { } version ? Encoding.UTF8.GetString(version) : null,
            version =>
                $"mdterm: merman-cli {version} ({toolPath}) can't draw diagram pictures with the options mdterm uses; " +
                "drawing diagrams as text. Install a newer release: cargo install merman-cli, or " +
                "https://github.com/Latias94/merman/releases",
            diagnostics);
    }

    public GraphicsProtocol Protocol { get; }

    /// <summary>Returns a renderer when merman-cli is on PATH, otherwise null.</summary>
    /// <param name="diagnostics">Receives a one-time warning if the installed merman-cli can't take our options.</param>
    public static MermaidPictureRenderer? TryCreate(IRasterRenderer raster, GraphicsProtocol protocol, TextWriter? diagnostics = null)
    {
        var path = ExternalTool.FindOnPath("merman-cli");
        return path == null
            ? null
            : new MermaidPictureRenderer(
                (args, stdin) => ExternalTool.RunBytes(path, args, stdin, TimeSpan.FromMilliseconds(TimeoutMilliseconds + 1000)),
                raster, protocol, path, diagnostics);
    }

    public string? Render(string language, string source, int maxColumns, int maxRows, ColorSystem colors)
    {
        if (!string.Equals(language, MermanRenderer.Language, StringComparison.OrdinalIgnoreCase)
            || maxColumns < 1 || maxRows < 1 || string.IsNullOrWhiteSpace(source)
            || Encoding.UTF8.GetByteCount(source) > MaxSourceBytes)
            return null;

        if (!_check.Usable)
            return null;

        var png = _merman(Arguments(maxColumns, maxRows), new UTF8Encoding(false).GetBytes(source));
        return IsPng(png) ? _raster.Render(png, maxColumns, maxRows, colors, Protocol) : null;
    }

    /// <summary>
    /// Rasterises at no more than the size the picture will be shown, so resvg scales from vectors
    /// rather than chafa from pixels: the fit limits apply before --scale, so 2x renders small
    /// diagrams sharper instead of leaving chafa to blow them up. Only fixed flags: no
    /// --allow-network, no icon packs, no files. A white canvas, because merman's default is
    /// transparent and its black strokes vanish on a dark terminal.
    /// </summary>
    internal static string[] Arguments(int maxColumns, int maxRows) =>
    [
        "render",
        "--format", "png",
        "--resource-profile", "constrained",
        "--operation-timeout-ms", TimeoutMilliseconds.ToString(CultureInfo.InvariantCulture),
        "--background", "white",
        "--scale", RasterScale.ToString(CultureInfo.InvariantCulture),
        "--raster-fit-width", (maxColumns * CellWidthPixels / RasterScale).ToString(CultureInfo.InvariantCulture),
        "--raster-fit-height", (maxRows * CellHeightPixels / RasterScale).ToString(CultureInfo.InvariantCulture),
        "--quiet",
        "--output", "-",
        "-"
    ];

    private static bool IsPng([NotNullWhen(true)] byte[]? bytes) => bytes != null && bytes.AsSpan().StartsWith(PngSignature);
}
