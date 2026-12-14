using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Renders &lt;blockquote&gt; and GitHub-style alerts (<c>&gt; [!NOTE]</c>, which Markdig emits as
/// <c>div.markdown-alert</c>) with a coloured bar down the left edge.
/// </summary>
public sealed class BlockquoteRenderer : INodeRenderer
{
    private const string AlertClass = "markdown-alert";
    private const string AlertTitleClass = "markdown-alert-title";

    public int Priority => 88;

    private readonly InlineMarkupRenderer _inline;
    private readonly ListRenderer _lists;

    public BlockquoteRenderer(InlineMarkupRenderer inline, ListRenderer lists)
    {
        _inline = inline;
        _lists = lists;
    }

    public bool CanRender(INode node)
        => node is IElement el && (el.TagName == "BLOCKQUOTE" || IsAlert(el));

    public void Render(INode node)
    {
        foreach (var line in BuildLines((IElement)node, prefix: "  "))
            AnsiConsole.MarkupLine(line);

        AnsiConsole.WriteLine();
    }

    private List<string> BuildLines(IElement quote, string prefix)
    {
        var color = IsAlert(quote) ? AlertColor(quote) : "grey";
        var bar = $"{prefix}[{color}]│[/] ";
        var lines = new List<string>();

        foreach (var child in quote.Children)
        {
            if (lines.Count > 0)
                lines.Add(bar.TrimEnd());

            if (child.ClassList.Contains(AlertTitleClass))
            {
                lines.Add($"{bar}[bold {color}]{child.TextContent.Trim().EscapeMarkup()}[/]");
            }
            else if (child.TagName == "BLOCKQUOTE" || IsAlert(child))
            {
                lines.AddRange(BuildLines(child, bar));
            }
            else if (ListRenderer.IsList(child))
            {
                // Drop only the list's base indent; deeper levels keep theirs.
                lines.AddRange(_lists.BuildLines(child, depth: 0).Select(l => bar + l[ListRenderer.BaseIndent..]));
            }
            else if (DisplayMathRenderer.IsDisplayMath(child))
            {
                lines.AddRange(DisplayMathRenderer.BuildLines(child).Select(l => $"{bar}  {l}"));
            }
            else if (child.TagName == "PRE")
            {
                lines.AddRange(child.TextContent.TrimEnd('\n').Split('\n')
                    .Select(l => $"{bar}[dim]{l.EscapeMarkup()}[/]"));
            }
            else
            {
                lines.AddRange(MarkupLines.Split(_inline.RenderChildren(child).Trim('\n'))
                    .Select(l => bar + l));
            }
        }

        return lines;
    }

    private static bool IsAlert(IElement el)
        => el.TagName == "DIV" && el.ClassList.Contains(AlertClass);

    private static string AlertColor(IElement el)
    {
        if (el.ClassList.Contains("markdown-alert-tip")) return "green";
        if (el.ClassList.Contains("markdown-alert-important")) return "mediumpurple";
        if (el.ClassList.Contains("markdown-alert-warning")) return "yellow";
        if (el.ClassList.Contains("markdown-alert-caution")) return "red";
        return "blue";
    }
}
