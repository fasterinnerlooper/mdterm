using AngleSharp.Dom;

namespace MdTerm.Rendering.Ascii;

public sealed class StrikethroughRenderer : IInlineRenderer
{
    public bool CanRender(INode node)
        => node is IElement el && (el.TagName == "DEL" || el.TagName == "S");

    public string Render(INode node, Func<INode, string> renderChild)
    {
        var content = string.Concat(node.ChildNodes.Select(renderChild));
        return $"[strikethrough]{content}[/]";
    }
}
