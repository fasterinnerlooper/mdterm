using Spectre.Console;

namespace MdTerm.Cli;

public static class HelpWriter
{
    public static void ShowHelp()
    {
        AnsiConsole.MarkupLine("[bold]mdterm[/] - Markdown terminal renderer");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]Usage:[/] mdterm [[options]] [[<file> | -]]");
        AnsiConsole.MarkupLine("       Reads stdin when <file> is - or omitted with stdin piped in.");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]Options:[/]");
        AnsiConsole.MarkupLine("  --help, -h          Show this help");
        AnsiConsole.MarkupLine("  --version, -v       Show version information");
        AnsiConsole.MarkupLine("  --list-styles       List available rendering styles");
        AnsiConsole.MarkupLine("  --mode <style>      Set rendering style (ascii)");
        AnsiConsole.MarkupLine("  --no-pager          Write directly to stdout instead of a pager");
        AnsiConsole.MarkupLine("  --images <when>     Render local images with chafa: auto, on, off (default: auto)");
        AnsiConsole.MarkupLine("  --diagrams <when>   Draw mermaid blocks with merman-cli: auto, on, off (default: auto)");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]Environment:[/]");
        AnsiConsole.MarkupLine("  MDTERM_PAGER, PAGER Pager command (default: less -R; none on Windows)");
        AnsiConsole.MarkupLine("  MDTERM_DEBUG        Show stack traces for internal errors");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]Examples:[/]");
        AnsiConsole.MarkupLine("  mdterm document.md");
        AnsiConsole.MarkupLine("  mdterm --mode ascii document.md");
        AnsiConsole.MarkupLine("  git show main:README.md | mdterm");
    }

    public static void ShowVersion(Type programType)
    {
        var version = programType.Assembly.GetName().Version;
        AnsiConsole.MarkupLine($"[bold]mdterm[/] version {version}");
    }

    public static void ListStyles()
    {
        AnsiConsole.MarkupLine("[bold]Available rendering styles:[/]");
        AnsiConsole.MarkupLine("  [cyan]ascii[/] - ASCII-art using Spectre.Console markup");
    }
}
