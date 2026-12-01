using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class ParagraphRenderer : INodeRenderer
{
    private const string Indent = "  ";

    public int Priority => 90;

    private readonly InlineMarkupRenderer _inline;

    public ParagraphRenderer(InlineMarkupRenderer inline)
    {
        _inline = inline;
    }

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "P";

    public void Render(INode node)
    {
        // Soft line breaks arrive as '\n' in text nodes; keep continuation lines indented.
        var markup = _inline.RenderChildren(node).Trim('\n').Replace("\n", "\n" + Indent);
        AnsiConsole.MarkupLine(Indent + markup);
        AnsiConsole.WriteLine();
    }
}
