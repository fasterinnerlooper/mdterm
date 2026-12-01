using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class InlineCodeRenderer : IInlineRenderer
{
    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "CODE";

    public string Render(INode node, Func<INode, string> renderChild)
        => $"[yellow on grey15]{node.TextContent.EscapeMarkup()}[/]";
}
