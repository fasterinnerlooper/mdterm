using MdTerm.Cli;
using MdTerm.Models;
using MdTerm.Parsing;
using MdTerm.Rendering;
using MdTerm.Rendering.Diagrams;
using MdTerm.Rendering.Images;
using Spectre.Console;
using System.Diagnostics;
using System.Text;

namespace MdTerm;

internal class Program
{
    private const int ExitOk = 0;
    private const int ExitError = 1;
    private const int ExitUsage = 2;

    static async Task<int> Main(string[] args)
    {
        // Without this, redirected output on Windows uses the OEM code page and box-drawing
        // characters come out as CP437 bytes.
        TrySetUtf8Output();

        var parser = new CommandLineParser();
        var options = parser.Parse(args);

        if (options.Errors.Count > 0)
        {
            foreach (var error in options.Errors)
                Console.Error.WriteLine($"mdterm: {error}");
            Console.Error.WriteLine("Run 'mdterm --help' for usage.");
            return ExitUsage;
        }

        if (options.ShowHelp)
        {
            HelpWriter.ShowHelp();
            return ExitOk;
        }

        if (options.ShowVersion)
        {
            HelpWriter.ShowVersion(typeof(Program));
            return ExitOk;
        }

        if (options.ListStyles)
        {
            HelpWriter.ListStyles();
            return ExitOk;
        }

        if (options.FilePath == null)
        {
            HelpWriter.ShowHelp();
            return ExitUsage;
        }

        if (!File.Exists(options.FilePath))
        {
            Console.Error.WriteLine($"mdterm: file not found: {options.FilePath}");
            return ExitError;
        }

        var markdown = await File.ReadAllTextAsync(options.FilePath);

        IMarkdownParser mdParser = new HtmlMarkdownParser();
        ParsedDocument parsed;
        try
        {
            parsed = await mdParser.ParseAsync(markdown);
        }
        catch (MarkdownParseException ex)
        {
            Console.Error.WriteLine($"mdterm: cannot render {options.FilePath}: {ex.Message}");
            return ExitError;
        }

        // Helper-tool notes are held until the output (and any pager) is done: rendering is buffered
        // for the pager, so writing them straight to stderr would leave them behind less.
        var toolNotes = new StringWriter();
        var (images, textImages) = CreateImageRenderers(options, toolNotes);
        var diagrams = CreateDiagramRenderer(options, toolNotes);
        var renderer = RendererFactory.Create(options.Mode, images, diagrams);

        void Render(IDocumentRenderer documentRenderer)
        {
            RenderTableOfContents(parsed.TableOfContents);
            documentRenderer.RenderBody(parsed.Document);
        }

        try
        {
            if (options.NoPager || Console.IsOutputRedirected)
            {
                Render(renderer);
            }
            else
            {
                // A pager shows graphics sequences as junk (less -R passes colours and OSC 8 only),
                // so paged output is rendered again with chafa or placeholders.
                WriteWithPager(
                    Capture(() => Render(renderer)),
                    () => images is NativeImageRenderer { DrewNative: true }
                        ? Capture(() => Render(RendererFactory.Create(options.Mode, textImages, diagrams)))
                        : null);
            }
        }
        catch (Exception ex) when (Environment.GetEnvironmentVariable("MDTERM_DEBUG") is not { Length: > 0 })
        {
            // Anything thrown here is a renderer bug, not a problem with the document: the parser
            // already accepted it. Say so in one line; MDTERM_DEBUG=1 lets the stack trace through.
            Console.Out.Flush();
            Console.Error.WriteLine();
            Console.Error.WriteLine($"mdterm: internal error while rendering {options.FilePath}: {ex.Message}");
            Console.Error.WriteLine("This is a bug in mdterm, not in your file. Set MDTERM_DEBUG=1 for details and please report it.");
            return ExitError;
        }
        finally
        {
            Console.Out.Flush();
            Console.Error.Write(toolNotes.ToString());
        }

        return ExitOk;
    }

    /// <returns>
    /// The renderer to use, and the text-only one (chafa, or null for placeholders) that stands in
    /// for it when output goes through a pager.
    /// </returns>
    private static (IImageRenderer? Images, IImageRenderer? TextImages) CreateImageRenderers(CliOptions options, TextWriter notes)
    {
        // Auto stays off for redirected output so piping to a file or another tool gets plain placeholders.
        if (options.Images == ImageMode.Off
            || (options.Images == ImageMode.Auto && Console.IsOutputRedirected))
            return (null, null);

        var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(options.FilePath!))!;
        // One lookup shared by detection and cell sizing; null off Windows.
        Func<WindowsTerminalHost?>? windowsTerminal = null;
        if (OperatingSystem.IsWindows())
        {
            var host = new Lazy<WindowsTerminalHost?>(WindowsTerminalProbe.Find);
            windowsTerminal = () => host.Value;
        }

        var protocol = ImageProtocolDetector.Detect(Environment.GetEnvironmentVariable, notes, windowsTerminal);
        var chafa = ChafaImageRenderer.TryCreate(baseDirectory, notes);

        if (protocol != ImageProtocol.None)
        {
            var inWindowsTerminal = ImageProtocolDetector.FindWindowsTerminal(Environment.GetEnvironmentVariable, windowsTerminal) != null;
            var cell = TerminalCellSize.Resolve(protocol, inWindowsTerminal, TerminalCellSize.Query());
            return (new NativeImageRenderer(protocol, baseDirectory, chafa, TerminalRows, cell), chafa);
        }

        if (chafa == null && options.Images == ImageMode.On)
            notes.WriteLine("mdterm: chafa not found on PATH and no terminal image protocol detected; showing image placeholders.");

        return (chafa, chafa);
    }

    private static int? TerminalRows()
    {
        if (Console.IsOutputRedirected)
            return null;
        try
        {
            return Console.WindowHeight > 0 ? Console.WindowHeight : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static IDiagramRenderer? CreateDiagramRenderer(CliOptions options, TextWriter notes)
    {
        // Same rule as images: redirected output keeps the source unless asked otherwise.
        if (options.Diagrams == DiagramMode.Off
            || (options.Diagrams == DiagramMode.Auto && Console.IsOutputRedirected))
            return null;

        var diagrams = MermanRenderer.TryCreate(notes);
        if (diagrams == null && options.Diagrams == DiagramMode.On)
            notes.WriteLine("mdterm: merman-cli not found on PATH; showing diagram source.");

        return diagrams;
    }

    private static void TrySetUtf8Output()
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (IOException)
        {
            // No console attached; keep the default encoding.
        }
    }

    private static Encoding? TrySetUtf8Input()
    {
        try
        {
            var original = Console.InputEncoding;
            Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            return original;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void RestoreInputEncoding(Encoding? original)
    {
        if (original == null)
            return;

        try
        {
            Console.InputEncoding = original;
        }
        catch (IOException)
        {
            // Console went away; nothing to restore.
        }
    }

    private static string Capture(Action renderAction)
    {
        var originalOut = Console.Out;
        var sw = new StringWriter();
        Console.SetOut(sw);
        try
        {
            renderAction();
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        return sw.ToString();
    }

    /// <param name="content">The rendered document, for the terminal.</param>
    /// <param name="forPager">Renders it again for a pager, or returns null when <paramref name="content"/> will do.</param>
    private static void WriteWithPager(string content, Func<string?> forPager)
    {
        if (string.IsNullOrEmpty(content))
            return;

        // Content that fits on one screen doesn't need a pager.
        if (FitsOnScreen(content))
        {
            Console.Write(content);
            return;
        }

        // Always an absolute path from PATH: never a binary planted in the current directory.
        var pager = PagerResolver.Resolve();
        if (pager == null)
        {
            Console.Write(content);
            return;
        }

        content = forPager() ?? content;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = pager.FileName,
                Arguments = pager.Arguments,
                RedirectStandardInput = true,
                // Always pipe UTF-8 (no BOM), independent of whatever the console code page is.
                StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                // The pager must share our console: CreateNoWindow (CREATE_NO_WINDOW) starts it
                // with no console attached, so it sees no TTY and just dumps everything like cat.
                UseShellExecute = false
            };

            // less strips ANSI colours unless told otherwise; respect an explicit LESS setting.
            if (Path.GetFileNameWithoutExtension(pager.FileName).Equals("less", StringComparison.OrdinalIgnoreCase)
                && Environment.GetEnvironmentVariable("LESS") == null)
            {
                // less strips ANSI colours unless told otherwise; respect an explicit LESS setting.
                if (Environment.GetEnvironmentVariable("LESS") == null)
                    psi.Environment["LESS"] = "-R";

                // Without a UTF-8 locale (e.g. Git for Windows' less launched from PowerShell), less
                // treats input as a single-byte charset and box-drawing characters come out as
                // mojibake like "ÔöÇ". Respect an explicit charset setting.
                if (Environment.GetEnvironmentVariable("LESSCHARSET") == null
                    && Environment.GetEnvironmentVariable("LESSCHARDEF") == null)
                {
                    psi.Environment["LESSCHARSET"] = "utf-8";
                }
            }

            // If configured anyway, Windows' more.com decodes piped input with the console *input* code page (OEM, e.g.
            // 850), so UTF-8 box-drawing characters come out as "ÔöÇ". Switch it to UTF-8 while the
            // pager runs; the code page is console-wide, so put it back afterwards.
            var originalInputEncoding = TrySetUtf8Input();
            try
            {
                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    using (var writer = proc.StandardInput)
                    {
                        try
                        {
                            writer.Write(content);
                        }
                        catch (IOException)
                        {
                            // User quit the pager before reading everything.
                        }
                    }
                    proc.WaitForExit();
                    return;
                }
            }
            finally
            {
                RestoreInputEncoding(originalInputEncoding);
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Pager not found or failed to start; fall through to plain output.
        }

        Console.Write(content);
    }

    private static bool FitsOnScreen(string content)
    {
        int height;
        try
        {
            height = Console.WindowHeight;
        }
        catch (IOException)
        {
            return false;
        }

        if (height <= 0)
            return false;

        var lines = content.Count(c => c == '\n');
        return lines < height;
    }

    private static void RenderTableOfContents(IReadOnlyList<TocEntry> toc)
    {
        // A single heading (or none) isn't worth a table of contents.
        if (toc.Count < 2)
            return;

        AnsiConsole.MarkupLine("[underline]Table of Contents[/]");
        foreach (var entry in toc)
        {
            AnsiConsole.MarkupLine($"[bold]{entry.Anchor.EscapeMarkup()}[/] {entry.Text.EscapeMarkup()}");
        }
        AnsiConsole.WriteLine();
    }
}
