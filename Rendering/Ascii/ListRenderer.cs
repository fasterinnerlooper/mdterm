using System.Globalization;
using System.Text;
using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class ListRenderer : INodeRenderer
{
    public int Priority => 80;

    private readonly InlineMarkupRenderer _inline;

    public ListRenderer(InlineMarkupRenderer inline)
    {
        _inline = inline;
    }

    public bool CanRender(INode node)
        => node is IElement el && IsList(el);

    public void Render(INode node)
    {
        foreach (var line in BuildLines((IElement)node, depth: 0))
            AnsiConsole.MarkupLine(line);

        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Builds one markup line per rendered row. Only direct &lt;li&gt; children are visited;
    /// nested lists recurse with a deeper indent instead of being flattened into the parent.
    /// </summary>
    public IReadOnlyList<string> BuildLines(IElement list, int depth)
    {
        var lines = new List<string>();
        var ordered = list.TagName == "OL";
        var number = ordered && int.TryParse(list.GetAttribute("start"), out var start) ? start : 1;
        var indent = new string(' ', 2 + depth * 2);

        foreach (var li in list.Children.Where(c => c.TagName == "LI"))
        {
            var isTask = li.ClassList.Contains("task-list-item");
            string marker;
            int markerWidth;
            if (isTask)
            {
                // The checkbox <input> renders inline and takes the bullet's place.
                marker = "";
                markerWidth = 2;
            }
            else if (ordered)
            {
                marker = $"[cyan]{number}.[/] ";
                markerWidth = number.ToString(CultureInfo.InvariantCulture).Length + 2;
            }
            else
            {
                marker = "[cyan]*[/] ";
                markerWidth = 2;
            }

            var continuation = indent + new string(' ', markerWidth);
            var text = new StringBuilder();
            var itemEmitted = false;

            void Flush()
            {
                var content = text.ToString().Trim();
                text.Clear();
                if (content.Length == 0)
                    return;

                foreach (var part in MarkupLines.Split(content))
                {
                    lines.Add((itemEmitted ? continuation : indent + marker) + part.Trim());
                    itemEmitted = true;
                }
            }

            foreach (var child in li.ChildNodes)
            {
                if (child is IElement childEl && IsList(childEl))
                {
                    Flush();
                    if (!itemEmitted)
                    {
                        lines.Add(indent + marker.TrimEnd());
                        itemEmitted = true;
                    }
                    lines.AddRange(BuildLines(childEl, depth + 1));
                }
                else if (child is IElement pre && pre.TagName == "PRE")
                {
                    // A fenced code block keeps its own line breaks and indentation, under the item text.
                    Flush();
                    if (!itemEmitted)
                    {
                        lines.Add(indent + marker.TrimEnd());
                        itemEmitted = true;
                    }
                    lines.AddRange(pre.TextContent.Replace("\r\n", "\n").TrimEnd('\n').Split('\n')
                        .Select(l => $"{continuation}[dim]{l.EscapeMarkup()}[/]"));
                }
                else if (child is IElement math && DisplayMathRenderer.IsDisplayMath(math))
                {
                    Flush();
                    if (!itemEmitted)
                    {
                        lines.Add(indent + marker.TrimEnd());
                        itemEmitted = true;
                    }
                    lines.AddRange(DisplayMathRenderer.BuildLines(math).Select(l => $"{continuation}  {l}"));
                }
                else if (child is IElement p && p.TagName == "P")
                {
                    // Loose list items wrap content in <p>; separate paragraphs with a line break.
                    if (text.ToString().Trim().Length > 0)
                        text.Append('\n');
                    text.Append(_inline.RenderChildren(p).Trim('\n'));
                }
                else
                {
                    text.Append(_inline.Render(child));
                }
            }

            Flush();
            if (!itemEmitted)
                lines.Add(indent + marker.TrimEnd());

            number++;
        }

        return lines;
    }

    private static bool IsList(IElement el)
        => el.TagName == "UL" || el.TagName == "OL";
}
