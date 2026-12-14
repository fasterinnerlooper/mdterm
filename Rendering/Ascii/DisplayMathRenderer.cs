using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Display math (<c>$$...$$</c>), which Markdig emits as <c>div.math</c> wrapping <c>\[ ... \]</c>.
/// Drawn as its own indented block: italic Unicode, or the grey LaTeX source when it can't be converted.
/// </summary>
public sealed class DisplayMathRenderer : INodeRenderer
{
    private const string Indent = "    ";

    public int Priority => 87;

    public bool CanRender(INode node) => IsDisplayMath(node);

    public static bool IsDisplayMath(INode node)
        => node is IElement el && el.TagName == "DIV" && el.ClassList.Contains(MathSource.MathClass);

    public void Render(INode node)
    {
        foreach (var line in BuildLines((IElement)node))
            AnsiConsole.MarkupLine(Indent + line);
        AnsiConsole.WriteLine();
    }

    /// <summary>One markup line per output line, unindented.</summary>
    public static IEnumerable<string> BuildLines(IElement math)
    {
        var source = MathSource.Strip(math.TextContent);
        var unicode = LatexToUnicode.TryConvert(source);
        return unicode != null
            ? unicode.Split('\n').Select(l => $"[italic]{l.EscapeMarkup()}[/]")
            : source.Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .Select(l => $"[grey]{l.EscapeMarkup()}[/]");
    }
}
