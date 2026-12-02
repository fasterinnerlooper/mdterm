using MdTerm.Models;
using MdTerm.Rendering.Ascii;
using MdTerm.Rendering.Images;

namespace MdTerm.Rendering;

public static class RendererFactory
{
    /// <param name="images">Renders standalone images; null keeps every image as a placeholder.</param>
    public static IDocumentRenderer Create(RenderMode mode, IImageRenderer? images = null) => mode switch
    {
        RenderMode.Ascii => CreateAscii(images),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported render mode.")
    };

    private static IDocumentRenderer CreateAscii(IImageRenderer? images)
    {
        var inline = new InlineMarkupRenderer();
        var lists = new ListRenderer(inline);

        var renderers = new List<INodeRenderer>
        {
            new HeadingRenderer(),
            new BlockquoteRenderer(inline, lists),
            new ParagraphRenderer(inline),
            new CodeBlockRenderer(),
            lists,
            new TableRenderer(inline),
            new HorizontalRuleRenderer(),
            new TextRenderer()
        };

        if (images != null)
            renderers.Add(new ImageParagraphRenderer(images));

        return new AsciiDocumentRenderer(renderers);
    }
}
