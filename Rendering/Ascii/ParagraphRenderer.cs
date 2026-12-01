using System.Text;
using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class ParagraphRenderer : INodeRenderer
{
    public int Priority => 90;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "P";

    public void Render(INode node)
    {
        var sb = new StringBuilder("  ");

        foreach (var child in node.ChildNodes)
        {
            sb.Append(InlineMarkup.Render(child));
        }

        AnsiConsole.MarkupLine(sb.ToString());
        AnsiConsole.WriteLine();
    }
}
