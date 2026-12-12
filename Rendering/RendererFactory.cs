using MdTerm.Models;
using MdTerm.Rendering.Ascii;
using MdTerm.Rendering.Diagrams;
using MdTerm.Rendering.Images;

namespace MdTerm.Rendering;

public static class RendererFactory
{
    /// <param name="images">Renders standalone images; null keeps every image as a placeholder.</param>
    /// <param name="diagrams">Draws diagram code blocks; null keeps every block as source.</param>
    public static IDocumentRenderer Create(RenderMode mode, IImageRenderer? images = null, IDiagramRenderer? diagrams = null) => mode switch
    {
        RenderMode.Ascii => CreateAscii(images, diagrams),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported render mode.")
    };

    private static IDocumentRenderer CreateAscii(IImageRenderer? images, IDiagramRenderer? diagrams)
    {
        var inline = new InlineMarkupRenderer();
        var lists = new ListRenderer(inline);

        var renderers = new List<INodeRenderer>
        {
            new HeadingRenderer(),
            new BlockquoteRenderer(inline, lists),
            new ParagraphRenderer(inline),
            new CodeBlockRenderer(diagrams),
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
