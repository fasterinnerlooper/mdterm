using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MdTerm.Parsing;
using Spectre.Console.Rendering;

namespace MdTerm.Rendering.Diagrams;

/// <summary>
/// Renders <c>mermaid</c> code blocks as terminal text by piping them through merman-cli
/// (https://github.com/Latias94/merman), a browserless re-implementation of Mermaid.
/// merman picks between its canonical and compact layouts for the width it's given; when neither
/// fits, a left-right flowchart gets one more try top-down. Anything else stays as source.
/// </summary>
public sealed partial class MermanRenderer : IDiagramRenderer
{
    public const string Language = "mermaid";

    private const int MaxSourceBytes = 64 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>The diagram the probe asks merman-cli to draw.</summary>
    internal const string ProbeSource = "graph TD\nA-->B";

    private readonly Func<IEnumerable<string>, byte[]?, string?> _run;
    private readonly ToolCheck _check;

    /// <param name="run">Runs merman-cli with the given arguments and stdin; returns stdout, or null on a non-zero exit.</param>
    /// <param name="toolPath">Where merman-cli was found, for the warning.</param>
    /// <param name="diagnostics">Receives a one-time warning if the installed merman-cli can't take our options.</param>
    internal MermanRenderer(Func<IEnumerable<string>, byte[]?, string?> run, string toolPath = "merman-cli", TextWriter? diagnostics = null)
    {
        _run = run;
        // merman-cli is pre-1.0 and releases often, so a version floor would go stale; the probe
        // runs the real flags instead.
        _check = new ToolCheck(
            () => run(Arguments(40, unicode: false), new UTF8Encoding(false).GetBytes(ProbeSource)) is { } drawn
                  && drawn.Contains('A') && drawn.Contains('B'),
            () => run(["--version"], null),
            version =>
                $"mdterm: merman-cli {version} ({toolPath}) can't draw diagrams with the options mdterm uses; " +
                "showing diagram source. Install a newer release: cargo install merman-cli, or " +
                "https://github.com/Latias94/merman/releases",
            diagnostics);
    }

    /// <summary>Returns a renderer when merman-cli is on PATH, otherwise null.</summary>
    /// <param name="diagnostics">Receives a one-time warning if the installed merman-cli can't take our options.</param>
    public static MermanRenderer? TryCreate(TextWriter? diagnostics = null)
    {
        var path = ExternalTool.FindOnPath("merman-cli");
        return path == null
            ? null
            : new MermanRenderer((args, stdin) => ExternalTool.Run(path, args, stdin, Timeout), path, diagnostics);
    }

    public string? Render(string language, string source, int maxColumns, bool unicode)
    {
        if (!string.Equals(language, Language, StringComparison.OrdinalIgnoreCase)
            || maxColumns < 1 || string.IsNullOrWhiteSpace(source)
            || Encoding.UTF8.GetByteCount(source) > MaxSourceBytes)
            return null;

        if (!_check.Usable)
            return null;

        return RenderOnce(source, maxColumns, unicode)
               ?? (TryFlipToVertical(source) is { } vertical ? RenderOnce(vertical, maxColumns, unicode) : null);
    }

    /// <summary>
    /// Source goes in on stdin; only fixed flags are passed, and merman stays offline without
    /// --allow-network. "--ascii-overflow error" makes it exit non-zero rather than print
    /// something wider than asked for.
    /// </summary>
    internal static string[] Arguments(int maxColumns, bool unicode) =>
    [
        "render",
        "--format", unicode ? "unicode" : "ascii",
        "--ascii-max-width", maxColumns.ToString(CultureInfo.InvariantCulture),
        "--ascii-layout-profile", "auto",
        "--ascii-overflow", "error",
        "--ascii-color", "plain",
        "--ascii-trim-trailing-spaces",
        "--output", "-",
        "-"
    ];

    private string? RenderOnce(string source, int maxColumns, bool unicode)
    {
        var output = _run(Arguments(maxColumns, unicode), new UTF8Encoding(false).GetBytes(source));
        if (string.IsNullOrWhiteSpace(output))
            return null;

        // The parser has already sanitised the block, but the output is a second, independent
        // input to the terminal.
        var lines = ControlCharacterSanitizer.Sanitize(output.Replace("\r\n", "\n"))
            .TrimEnd('\n', ' ')
            .Split('\n')
            .Select(l => l.TrimEnd())
            .ToList();

        // merman enforces the width itself; this guards against a build that ignores the flag.
        return lines.Any(l => new Segment(l).CellCount() > maxColumns) ? null : string.Join('\n', lines);
    }

    /// <summary>
    /// Rewrites a <c>graph</c>/<c>flowchart</c> header's LR to TD (or RL to BT), or returns null
    /// when the diagram isn't a horizontal flowchart. Only the top-level direction changes;
    /// <c>direction</c> lines inside subgraphs are left alone.
    /// </summary>
    internal static string? TryFlipToVertical(string source)
    {
        var lines = source.Replace("\r\n", "\n").Split('\n');
        var i = 0;

        // Optional YAML front matter.
        if (lines.Length > 0 && lines[0].Trim() == "---")
        {
            var close = Array.FindIndex(lines, 1, l => l.Trim() == "---");
            if (close < 0)
                return null;
            i = close + 1;
        }

        // Blank lines, %% comments and %%{init}%% directives may precede the header.
        while (i < lines.Length && (string.IsNullOrWhiteSpace(lines[i]) || lines[i].TrimStart().StartsWith("%%", StringComparison.Ordinal)))
            i++;

        if (i == lines.Length)
            return null;

        var match = HorizontalHeader().Match(lines[i]);
        if (!match.Success)
            return null;

        var direction = match.Groups["dir"];
        var vertical = direction.Value == "LR" ? "TD" : "BT";
        lines[i] = lines[i][..direction.Index] + vertical + lines[i][(direction.Index + direction.Length)..];
        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"^\s*(?:graph|flowchart)\s+(?<dir>LR|RL)(?=\s*(?:;|$))")]
    private static partial Regex HorizontalHeader();
}
