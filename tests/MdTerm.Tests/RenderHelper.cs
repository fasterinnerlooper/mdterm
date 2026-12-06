using MdTerm.Models;
using MdTerm.Parsing;
using MdTerm.Rendering;
using MdTerm.Rendering.Diagrams;
using MdTerm.Rendering.Images;
using Spectre.Console;
using Spectre.Console.Testing;

namespace MdTerm.Tests;

internal static class RenderHelper
{
    /// <param name="ansi">Emit ANSI styling and OSC 8 hyperlinks, as a real terminal would get.</param>
    public static async Task<string> RenderAsync(string markdown, IImageRenderer? images = null, bool ansi = false, IDiagramRenderer? diagrams = null,
        IDiagramPictureRenderer? pictures = null)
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
            RendererFactory.Create(RenderMode.Ascii, images, diagrams, pictures).RenderBody(parsed.Document);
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
