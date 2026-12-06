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

    private readonly IDiagramRenderer? _diagrams;

    /// <param name="diagrams">Draws diagram blocks (e.g. mermaid); null shows every block as source.</param>
    public CodeBlockRenderer(IDiagramRenderer? diagrams = null)
    {
        _diagrams = diagrams;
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
}
