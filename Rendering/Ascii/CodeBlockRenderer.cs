using AngleSharp.Dom;
using MdTerm.Rendering.Diagrams;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class CodeBlockRenderer : INodeRenderer
{
    private const string LanguagePrefix = "language-";
    private const string MermaidClass = "mermaid";

    // Rounded border plus one column of padding on each side.
    private const int PanelChrome = 4;

    // Pictures are indented like standalone images and capped so a tall diagram can't fill pages.
    private const string PictureIndent = "  ";
    private const int MaxPictureRows = 40;

    private readonly IDiagramRenderer? _diagrams;
    private readonly IDiagramPictureRenderer? _pictures;

    /// <param name="diagrams">Draws diagram blocks (e.g. mermaid) as text; null shows every block as source.</param>
    /// <param name="pictures">Draws diagram blocks as pictures, ahead of <paramref name="diagrams"/>.</param>
    public CodeBlockRenderer(IDiagramRenderer? diagrams = null, IDiagramPictureRenderer? pictures = null)
    {
        _diagrams = diagrams;
        _pictures = pictures;
    }

    public int Priority => 85;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "PRE";

    public void Render(INode node)
    {
        var el = (IElement)node;
        var language = el.QuerySelector("code")?.ClassList
            .FirstOrDefault(c => c.StartsWith(LanguagePrefix, StringComparison.Ordinal))?
            .Substring(LanguagePrefix.Length)
            // Markdig's diagram extension emits ```mermaid as <pre class="mermaid"> with no <code>.
            ?? (el.ClassList.Contains(MermaidClass) ? MermaidClass : null);
        var title = string.IsNullOrEmpty(language) ? "Code" : language;
        var source = el.TextContent.TrimEnd('\n');

        var profile = AnsiConsole.Console.Profile;
        if (!string.IsNullOrEmpty(language) && _pictures != null)
        {
            var picture = _pictures.Render(language, source, Math.Max(1, profile.Width - PictureIndent.Length),
                MaxPictureRows, profile.Capabilities.ColorSystem);
            if (picture != null)
            {
                WritePicture(title, picture);
                return;
            }
        }

        var diagram = string.IsNullOrEmpty(language)
            ? null
            : _diagrams?.Render(language, source, profile.Width - PanelChrome, profile.Capabilities.Unicode);

        // Text, not the Panel(string) overload: that one parses its argument as markup,
        // so code containing '[' would be mangled or throw.
        var panel = new Panel(new Text(diagram ?? source))
            .Border(BoxBorder.Rounded)
            .BorderStyle("grey")
            .Header($"[bold white on grey19] {title.EscapeMarkup()} [/]")
            .Padding(1, 0);
        AnsiConsole.Write(panel);
        AnsiConsole.WriteLine();
    }

    private static void WritePicture(string title, string picture)
    {
        // A panel can't hold raw chafa output (Spectre would measure the escapes as text), so the
        // picture goes straight to the writer under the same header the panel would have.
        var console = AnsiConsole.Console;
        console.MarkupLine($"[bold white on grey19] {title.EscapeMarkup()} [/]");

        var writer = console.Profile.Out.Writer;
        foreach (var line in picture.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
        {
            writer.Write(PictureIndent);
            writer.Write(line);
            writer.Write(Environment.NewLine);
        }
        writer.Flush();
        console.WriteLine();
    }
}
