using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>Converts inline DOM content into Spectre markup. Shared by paragraph and list rendering.</summary>
internal static class InlineMarkup
{
    private static readonly IInlineRenderer[] InlineRenderers =
    {
        new StrongRenderer(),
        new EmphasisRenderer(),
        new InlineCodeRenderer()
    };

    public static string Render(INode node)
    {
        if (node is IText textNode)
            return textNode.Text.EscapeMarkup();

        if (node is not IElement el)
            return "";

        if (el.TagName == "A")
        {
            var linkText = el.TextContent.EscapeMarkup();
            var href = el.GetAttribute("href") ?? "";
            return $"[link={href.EscapeMarkup()}][underline blue]{linkText}[/][/]";
        }

        if (el.TagName == "IMG")
        {
            var alt = (el.GetAttribute("alt") ?? "").EscapeMarkup();
            return $"[dim][[image: {alt}]][/]";
        }

        var renderer = InlineRenderers.FirstOrDefault(r => r.CanRender(el));
        if (renderer != null)
            return renderer.Render(el, Render);

        return string.Concat(el.ChildNodes.Select(Render));
    }
}
