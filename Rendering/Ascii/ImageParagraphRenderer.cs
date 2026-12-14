using AngleSharp.Dom;
using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Renders paragraphs that contain only images (e.g. <c>![diagram](diagram.png)</c> on its own line),
/// optionally each wrapped in a link (<c>[![badge](b.png)](https://…)</c>), as pictures.
/// Images mixed with text stay inline placeholders via <see cref="InlineMarkupRenderer"/>.
/// </summary>
public sealed class ImageParagraphRenderer : INodeRenderer
{
    private const string Indent = "  ";
    private const int MaxRows = 24;

    private readonly IImageRenderer _images;

    public ImageParagraphRenderer(IImageRenderer images)
    {
        _images = images;
    }

    // Ahead of ParagraphRenderer (90).
    public int Priority => 95;

    public bool CanRender(INode node)
        => node is IElement { TagName: "P" } el && ContainsOnlyImages(el, allowLinks: true);

    public void Render(INode node)
    {
        foreach (var child in ((IElement)node).Children)
        {
            switch (child.TagName)
            {
                case "IMG":
                    RenderImage(child, href: null);
                    break;
                case "A":
                    foreach (var img in child.Children.Where(c => c.TagName == "IMG"))
                        RenderImage(img, child.GetAttribute("href"));
                    break;
            }
        }

        AnsiConsole.Console.WriteLine();
    }

    /// <summary>
    /// The line under a drawn picture, like a figcaption: an arrow pointing back up at it, then its
    /// description and link target. A picture can't carry an OSC 8 hyperlink or be read by a screen
    /// reader, so this line does both jobs a browser gives the image itself. Null when there's nothing to say.
    /// </summary>
    internal static string? Caption(string? alt, string? title, string? href)
    {
        var text = Collapse(alt) ?? Collapse(title);
        var linked = !string.IsNullOrWhiteSpace(href);
        if (text == null && !linked)
            return null;

        var arrow = AnsiConsole.Console.Profile.Capabilities.Unicode ? "↑" : "^";
        var caption = text == null ? $"[dim]{arrow}[/]" : $"[dim]{arrow}[/] [dim italic]{text.EscapeMarkup()}[/]";
        if (!linked)
            return caption;

        // Only the target carries the hyperlink, so the label reads as plain text.
        var label = text == null ? "image links to" : "· links to";
        return $"{caption} [dim]{label}[/] {InlineMarkupRenderer.Link(href, href!.EscapeMarkup())}";
    }

    private static string? Collapse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>True when <paramref name="el"/> holds at least one image and nothing but images, line
    /// breaks, whitespace and (when allowed) links that themselves hold only images.</summary>
    private static bool ContainsOnlyImages(IElement el, bool allowLinks)
    {
        var sawImage = false;
        foreach (var child in el.ChildNodes)
        {
            switch (child)
            {
                case IElement { TagName: "IMG" }:
                    sawImage = true;
                    break;
                case IElement { TagName: "A" } link when allowLinks && ContainsOnlyImages(link, allowLinks: false):
                    sawImage = true;
                    break;
                case IElement { TagName: "BR" }:
                    break;
                case IText text when string.IsNullOrWhiteSpace(text.Text):
                    break;
                default:
                    return false;
            }
        }

        return sawImage;
    }

    /// <summary>
    /// Newlines first, so the terminal scrolls room for the picture and the output keeps one line per
    /// row (the pager's fits-on-screen check counts them). Then back up to the block's top, draw with
    /// the cursor saved (protocols disagree on where they leave it) and continue below the block.
    /// </summary>
    private static void WriteGraphics(TextWriter writer, ImagePicture picture)
    {
        var rows = picture.ReservedRows;
        for (var i = 0; i < rows; i++)
            writer.Write(Environment.NewLine);
        writer.Write($"\u001b[{rows}A{Indent}\u001b7");
        writer.Write(picture.Text);
        writer.Write($"\u001b8\u001b[{rows}B\r");
    }

    private void RenderImage(IElement img, string? href)
    {
        var console = AnsiConsole.Console;
        var maxColumns = Math.Max(1, console.Profile.Width - Indent.Length);

        var src = img.GetAttribute("src");
        var picture = string.IsNullOrEmpty(src)
            ? null
            : _images.Render(src, maxColumns, MaxRows, console.Profile.Capabilities.ColorSystem);

        if (picture == null)
        {
            var placeholder = InlineMarkupRenderer.ImagePlaceholder(img.GetAttribute("alt"));
            console.MarkupLine(Indent + (href == null ? placeholder : InlineMarkupRenderer.Link(href, placeholder)));
            return;
        }

        // Raw escape sequences; bypass Spectre's markup and width handling.
        var writer = console.Profile.Out.Writer;
        if (picture.IsGraphics)
        {
            WriteGraphics(writer, picture);
        }
        else
        {
            foreach (var line in picture.Text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
            {
                writer.Write(Indent);
                writer.Write(line);
                writer.Write(Environment.NewLine);
            }
        }
        writer.Flush();

        if (Caption(img.GetAttribute("alt"), img.GetAttribute("title"), href) is { } caption)
            console.MarkupLine(Indent + caption);
    }
}
