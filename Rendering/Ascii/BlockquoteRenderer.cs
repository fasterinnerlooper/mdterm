using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class BlockquoteRenderer : INodeRenderer
{
    public int Priority => 70;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "BLOCKQUOTE";

    public void Render(INode node)
    {
        var lines = node.TextContent.Trim().Split('\n');
        foreach (var line in lines)
        {
            AnsiConsole.MarkupLine($"[dim]│ {line.TrimEnd('\r').EscapeMarkup()}[/]");
        }

        AnsiConsole.WriteLine();
    }
}
