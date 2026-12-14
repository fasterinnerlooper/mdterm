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
            new InlineMathRenderer(),
            new StrikethroughRenderer()
        };
    }

    public static string ImagePlaceholder(string? alt)
        => $"[dim][[image{(string.IsNullOrEmpty(alt) ? "" : ": " + alt.EscapeMarkup())}]][/]";

    /// <summary>Wraps already-escaped markup in a hyperlink when <paramref name="href"/> is safe to click.</summary>
    public static string Link(string? href, string markup)
        => IsHyperlinkable(href) ? $"[link={href!.EscapeMarkup()}][underline blue]{markup}[/][/]" : markup;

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
                return Link(el.GetAttribute("href"), RenderChildren(el));
            case "BR":
                // Markdig writes a hard break as "<br />\n"; that newline is already in the next text node.
                return el.NextSibling is IText next && next.Data.StartsWith('\n') ? "" : "\n";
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

    /// <summary>
    /// Only web and mail links become terminal (OSC 8) hyperlinks. Others (file:, javascript:, custom
    /// URL handlers, relative paths) would hand a click from an untrusted document to the OS.
    /// </summary>
    private static bool IsHyperlinkable(string? href)
        => Uri.TryCreate(href, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);
}
