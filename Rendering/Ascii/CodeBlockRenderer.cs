using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class CodeBlockRenderer : INodeRenderer
{
    private const string LanguagePrefix = "language-";

    public int Priority => 85;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "PRE";

    public void Render(INode node)
    {
        var el = (IElement)node;
        var language = el.QuerySelector("code")?.ClassList
            .FirstOrDefault(c => c.StartsWith(LanguagePrefix, StringComparison.Ordinal))?
            .Substring(LanguagePrefix.Length);
        var title = string.IsNullOrEmpty(language) ? "Code" : language;

        // Text, not the Panel(string) overload: that one parses its argument as markup,
        // so code containing '[' would be mangled or throw.
        var panel = new Panel(new Text(el.TextContent.TrimEnd('\n')))
            .Border(BoxBorder.Rounded)
            .BorderStyle("grey")
            .Header($"[bold white on grey19] {title.EscapeMarkup()} [/]")
            .Padding(1, 0);
        AnsiConsole.Write(panel);
        AnsiConsole.WriteLine();
    }
}
