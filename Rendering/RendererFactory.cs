using MdTerm.Models;
using MdTerm.Rendering.Ascii;

namespace MdTerm.Rendering;

public static class RendererFactory
{
    public static IDocumentRenderer Create(RenderMode mode) => mode switch
    {
        RenderMode.Ascii => CreateAscii(),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported render mode.")
    };

    private static IDocumentRenderer CreateAscii()
    {
        var inline = new InlineMarkupRenderer();
        var lists = new ListRenderer(inline);

        return new AsciiDocumentRenderer(new INodeRenderer[]
        {
            new HeadingRenderer(),
            new BlockquoteRenderer(inline, lists),
            new ParagraphRenderer(inline),
            new CodeBlockRenderer(),
            lists,
            new TableRenderer(inline),
            new HorizontalRuleRenderer(),
            new TextRenderer()
        });
    }
}
