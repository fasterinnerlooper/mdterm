using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Inline math (<c>$...$</c>), which Markdig emits as <c>span.math</c> wrapping <c>\( ... \)</c>.
/// Converted math is italic; unconvertible math keeps its LaTeX source and <c>$</c> delimiters, in grey.
/// </summary>
public sealed class InlineMathRenderer : IInlineRenderer
{
    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "SPAN" && el.ClassList.Contains(MathSource.MathClass);

    public string Render(INode node, Func<INode, string> renderChild)
    {
        var source = MathSource.Strip(node.TextContent);
        var unicode = LatexToUnicode.TryConvert(source);
        return unicode != null
            ? $"[italic]{unicode.Replace('\n', ' ').EscapeMarkup()}[/]"
            : $"[grey]${source.EscapeMarkup()}$[/]";
    }
}
