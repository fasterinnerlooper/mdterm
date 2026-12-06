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

        var pictures = CreateDiagramPictureRenderer(options);
        var renderer = RendererFactory.Create(options.Mode, CreateImageRenderer(options), CreateDiagramRenderer(options), pictures);

        // less -R passes SGR only: sixel and kitty sequences would arrive as literal ^[P… text.
        var pixelGraphics = pictures != null && pictures.Protocol != GraphicsProtocol.Symbols;

        void Render()
        {
            RenderTableOfContents(parsed.TableOfContents);
            renderer.RenderBody(parsed.Document);
        }

        try
        {
            if (options.NoPager || Console.IsOutputRedirected || pixelGraphics)
                Render();
            else
                WriteWithPager(Render);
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

        return ExitOk;
    }

    private static IImageRenderer? CreateImageRenderer(CliOptions options)
    {
        // Auto stays off for redirected output so piping to a file or another tool gets plain placeholders.
        if (options.Images == ImageMode.Off
            || (options.Images == ImageMode.Auto && Console.IsOutputRedirected))
            return null;

        var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(options.FilePath!))!;
        var images = ChafaImageRenderer.TryCreate(baseDirectory, Console.Error);
        if (images == null && options.Images == ImageMode.On)
            Console.Error.WriteLine("mdterm: chafa not found on PATH; showing image placeholders.");

        return images;
    }

    private static IDiagramRenderer? CreateDiagramRenderer(CliOptions options)
    {
        // Same rule as images: redirected output keeps the source unless asked otherwise.
        // Graphics mode falls back to text, so it gets the text renderer as well.
        if (options.Diagrams == DiagramMode.Off
            || (options.Diagrams == DiagramMode.Auto && Console.IsOutputRedirected))
            return null;

        var diagrams = MermanRenderer.TryCreate();
        if (diagrams == null && options.Diagrams == DiagramMode.On)
            Console.Error.WriteLine("mdterm: merman-cli not found on PATH; showing diagram source.");

        return diagrams;
    }

    private static IDiagramPictureRenderer? CreateDiagramPictureRenderer(CliOptions options)
    {
        if (options.Diagrams != DiagramMode.Graphics)
            return null;

        if (TerminalGraphics.Detect(Environment.GetEnvironmentVariables()) is not { } protocol)
        {
            Console.Error.WriteLine(
                $"mdterm: no sixel or kitty graphics detected (set {TerminalGraphics.OverrideVariable}=sixels|kitty|symbols); drawing diagrams as text.");
            return null;
        }

        var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(options.FilePath!))!;
        var chafa = ChafaImageRenderer.TryCreate(baseDirectory, Console.Error);
        var pictures = chafa == null ? null : MermaidPictureRenderer.TryCreate(chafa, protocol);
        if (pictures == null)
            Console.Error.WriteLine("mdterm: --diagrams graphics needs merman-cli and chafa on PATH; drawing diagrams as text.");

        return pictures;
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

    private static void WriteWithPager(Action renderAction)
    {
        // Capture Console output while rendering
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

        var content = sw.ToString();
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

    /// <summary>
    /// MDTERM_PAGER, then PAGER, then the platform default. An empty value (or "cat") disables paging.
    /// </summary>
    private static (string? Pager, string Args) ResolvePager()
    {
        var configured = Environment.GetEnvironmentVariable("MDTERM_PAGER")
                         ?? Environment.GetEnvironmentVariable("PAGER");

        // No default pager on Windows: more.com mangles UTF-8 (lines of box-drawing characters
        // disappear), and less isn't installed by default. The terminal's scrollback works instead.
        if (configured == null)
            return OperatingSystem.IsWindows() ? (null, "") : ("less", "");

        configured = configured.Trim();
        if (configured.Length == 0 || configured == "cat")
            return (null, "");

        return SplitPagerCommand(configured, File.Exists);
    }

    /// <summary>
    /// Splits a pager command line into program and arguments. Handles a quoted program path
    /// ("C:\Program Files\...\less.exe" -R) and an unquoted one containing spaces, which is
    /// common on Windows (C:\Program Files\Git\usr\bin\less.exe -R).
    /// </summary>
    internal static (string Pager, string Args) SplitPagerCommand(string command, Func<string, bool> fileExists)
    {
        if (command[0] == '"')
        {
            var close = command.IndexOf('"', 1);
            if (close > 0)
                return (command[1..close], command[(close + 1)..].Trim());
        }

        // Longest prefix, ending at a space, that names an existing file.
        for (var end = command.Length; end > 0; end = command.LastIndexOf(' ', end - 1))
        {
            var candidate = command[..end];
            if (fileExists(candidate) || fileExists(candidate + ".exe"))
                return (candidate, command[end..].Trim());
        }

        var split = command.IndexOf(' ');
        return split < 0
            ? (command, "")
            : (command[..split], command[(split + 1)..].TrimStart());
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
