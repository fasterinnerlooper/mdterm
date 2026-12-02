using MdTerm.Models;
using MdTerm.Parsing;
using MdTerm.Rendering;
using MdTerm.Rendering.Images;
using Spectre.Console;
using Spectre.Console.Testing;

namespace MdTerm.Tests;

internal static class RenderHelper
{
    public static async Task<string> RenderAsync(string markdown, IImageRenderer? images = null)
    {
        var parsed = await new HtmlMarkdownParser().ParseAsync(markdown);
        var console = new TestConsole().Width(200);
        var previous = AnsiConsole.Console;
        AnsiConsole.Console = console;
        try
        {
            RendererFactory.Create(RenderMode.Ascii, images).RenderBody(parsed.Document);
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
