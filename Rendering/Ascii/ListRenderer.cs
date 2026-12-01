using System.Text;
using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class ListRenderer : INodeRenderer
{
    public int Priority => 80;

    public bool CanRender(INode node)
        => node is IElement el && IsList(el);

    public void Render(INode node)
    {
        RenderList((IElement)node, depth: 0);
        AnsiConsole.WriteLine();
    }

    private static bool IsList(IElement el)
        => el.TagName == "UL" || el.TagName == "OL";

    private static void RenderList(IElement list, int depth)
    {
        var isOrdered = list.TagName == "OL";
        var number = isOrdered && int.TryParse(list.GetAttribute("start"), out var start) ? start : 1;
        var indent = new string(' ', 2 + 2 * depth);

        foreach (var li in list.Children.Where(c => c.TagName == "LI"))
        {
            var sb = new StringBuilder();
            foreach (var child in li.ChildNodes)
            {
                if (child is IElement childEl && IsList(childEl))
                    continue;
                sb.Append(InlineMarkup.Render(child));
            }

            // Collapse the newlines Markdig emits between block children (e.g. <p> in loose lists).
            var text = sb.ToString().Replace("\r", "").Replace('\n', ' ').Trim();
            var marker = isOrdered ? $"[cyan]{number}[/]." : "[cyan]*[/]";
            AnsiConsole.MarkupLine($"{indent}{marker} {text}");
            number++;

            foreach (var nested in li.Children.Where(IsList))
                RenderList(nested, depth + 1);
        }
    }
}
