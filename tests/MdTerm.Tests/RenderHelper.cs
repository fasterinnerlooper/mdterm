using MdTerm.Models;
using MdTerm.Parsing;
using MdTerm.Rendering;
using Spectre.Console;
using Spectre.Console.Testing;

namespace MdTerm.Tests;

internal static class RenderHelper
{
    /// <param name="ansi">Emit ANSI styling and OSC 8 hyperlinks, as a real terminal would get.</param>
    public static async Task<string> RenderAsync(string markdown, bool ansi = false)
    {
        var parsed = await new HtmlMarkdownParser().ParseAsync(markdown);
        var console = new TestConsole().Width(200);
        if (ansi)
        {
            console.EmitAnsiSequences();
            console.Profile.Capabilities.Links = true;
        }
        var previous = AnsiConsole.Console;
        AnsiConsole.Console = console;
        try
        {
            RendererFactory.Create(RenderMode.Ascii).RenderBody(parsed.Document);
        }
        finally
        {
            AnsiConsole.Console = previous;
        }

        return console.Output;
    }

    public static string[] Lines(string output)
        => output.Replace("\r", "").Split('\n');
}
