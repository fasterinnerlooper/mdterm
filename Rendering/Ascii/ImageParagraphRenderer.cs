using AngleSharp.Dom;
using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Renders paragraphs that contain only images (e.g. <c>![diagram](diagram.png)</c> on its own line)
/// as pictures. Images mixed with text stay inline placeholders via <see cref="InlineMarkupRenderer"/>.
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
    {
        if (node is not IElement { TagName: "P" } el)
            return false;

        var sawImage = false;
        foreach (var child in el.ChildNodes)
        {
            switch (child)
            {
                case IElement { TagName: "IMG" }:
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

    public void Render(INode node)
    {
        var console = AnsiConsole.Console;
        var maxColumns = Math.Max(1, console.Profile.Width - Indent.Length);

        foreach (var img in ((IElement)node).Children.Where(c => c.TagName == "IMG"))
        {
            var src = img.GetAttribute("src");
            var picture = string.IsNullOrEmpty(src)
                ? null
                : _images.Render(src, maxColumns, MaxRows, console.Profile.Capabilities.ColorSystem);

            if (picture == null)
            {
                console.MarkupLine(Indent + InlineMarkupRenderer.ImagePlaceholder(img.GetAttribute("alt")));
                continue;
            }

            // chafa output is raw ANSI; bypass Spectre's markup and width handling.
            var writer = console.Profile.Out.Writer;
            foreach (var line in picture.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
            {
                writer.Write(Indent);
                writer.Write(line);
                writer.Write(Environment.NewLine);
            }
            writer.Flush();
        }

        console.WriteLine();
    }
}
