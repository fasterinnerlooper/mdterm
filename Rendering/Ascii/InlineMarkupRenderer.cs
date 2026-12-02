using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Converts inline HTML content (text, links, emphasis, code, ...) into Spectre.Console markup.
/// Shared by every block renderer so formatting survives inside lists, tables and quotes.
/// </summary>
public sealed class InlineMarkupRenderer
{
    private readonly IReadOnlyList<IInlineRenderer> _renderers;

    public InlineMarkupRenderer()
    {
        _renderers = new IInlineRenderer[]
        {
            new StrongRenderer(),
            new EmphasisRenderer(),
            new InlineCodeRenderer(),
            new StrikethroughRenderer()
        };
    }

    public static string ImagePlaceholder(string? alt)
        => $"[dim][[image{(string.IsNullOrEmpty(alt) ? "" : ": " + alt.EscapeMarkup())}]][/]";

    public string RenderChildren(INode node)
        => string.Concat(node.ChildNodes.Select(Render));

    public string Render(INode node)
    {
        if (node is IText textNode)
            return textNode.Text.EscapeMarkup();

        if (node is not IElement el)
            return "";

        switch (el.TagName)
        {
            case "A":
            {
                var linkText = RenderChildren(el);
                var href = el.GetAttribute("href");
                return string.IsNullOrEmpty(href)
                    ? linkText
                    : $"[link={href.EscapeMarkup()}][underline blue]{linkText}[/][/]";
            }
            case "BR":
                return "\n";
            case "IMG":
                return ImagePlaceholder(el.GetAttribute("alt"));
            case "INPUT" when string.Equals(el.GetAttribute("type"), "checkbox", StringComparison.OrdinalIgnoreCase):
                return el.HasAttribute("checked") ? "[green]☑[/]" : "☐";
        }

        var renderer = _renderers.FirstOrDefault(r => r.CanRender(el));
        return renderer != null
            ? renderer.Render(el, Render)
            : RenderChildren(el);
    }
}
