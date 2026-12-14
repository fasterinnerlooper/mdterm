using MdTerm.Models;
using MdTerm.Rendering.Ascii;
using MdTerm.Rendering.Diagrams;
using MdTerm.Rendering.Images;

namespace MdTerm.Rendering;

public static class RendererFactory
{
    /// <param name="images">Renders standalone images; null keeps every image as a placeholder.</param>
    /// <param name="diagrams">Draws diagram code blocks as text; null keeps every block as source.</param>
    /// <param name="pictures">Draws diagram code blocks as pictures, falling back to <paramref name="diagrams"/>.</param>
    public static IDocumentRenderer Create(RenderMode mode, IImageRenderer? images = null, IDiagramRenderer? diagrams = null,
        IDiagramPictureRenderer? pictures = null) => mode switch
        {
            RenderMode.Ascii => CreateAscii(images, diagrams, pictures),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported render mode.")
        };

    private static IDocumentRenderer CreateAscii(IImageRenderer? images, IDiagramRenderer? diagrams, IDiagramPictureRenderer? pictures)
    {
        var inline = new InlineMarkupRenderer();
        var lists = new ListRenderer(inline);

        var renderers = new List<INodeRenderer>
        {
            new HeadingRenderer(),
            new BlockquoteRenderer(inline, lists),
            new ParagraphRenderer(inline),
            new CodeBlockRenderer(diagrams, pictures),
            new DisplayMathRenderer(),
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
