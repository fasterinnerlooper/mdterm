using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class HorizontalRuleRenderer : INodeRenderer
{
    public int Priority => 70;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "HR";

    public void Render(INode node)
    {
        AnsiConsole.Write(new Rule().RuleStyle("grey"));
        AnsiConsole.WriteLine();
    }
}
