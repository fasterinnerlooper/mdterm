using MdTerm.Models;
using MdTerm.Rendering.Ascii;

namespace MdTerm.Rendering;

public static class RendererFactory
{
    public static IDocumentRenderer Create(RenderMode mode) => mode switch
    {
        RenderMode.Ascii => new AsciiDocumentRenderer(new INodeRenderer[]
        {
            new HeadingRenderer(),
            new ParagraphRenderer(),
            new CodeBlockRenderer(),
            new ListRenderer(),
            new TableRenderer(),
            new BlockquoteRenderer(),
            new HorizontalRuleRenderer(),
            new TextRenderer()
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported render mode.")
    };
}
