using MdTerm.Cli;
using MdTerm.Models;
using MdTerm.Parsing;
using MdTerm.Rendering;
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
        var parsed = await mdParser.ParseAsync(markdown);

        var renderer = RendererFactory.Create(options.Mode, CreateImageRenderer(options));

        void Render()
        {
            RenderTableOfContents(parsed.TableOfContents);
            renderer.RenderBody(parsed.Document);
        }

        if (options.NoPager || Console.IsOutputRedirected)
            Render();
        else
            WriteWithPager(Render);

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

        var (pager, pagerArgs) = ResolvePager();
        if (pager == null)
        {
            Console.Write(content);
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = pager,
                Arguments = pagerArgs,
                RedirectStandardInput = true,
                StandardInputEncoding = Console.OutputEncoding,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // less strips ANSI colours unless told otherwise; respect an explicit LESS setting.
            if (Path.GetFileNameWithoutExtension(pager).Equals("less", StringComparison.OrdinalIgnoreCase)
                && Environment.GetEnvironmentVariable("LESS") == null)
            {
                psi.Environment["LESS"] = "-R";
            }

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

        if (configured == null)
            return OperatingSystem.IsWindows() ? ("more", "") : ("less", "");

        configured = configured.Trim();
        if (configured.Length == 0 || configured == "cat")
            return (null, "");

        var split = configured.IndexOf(' ');
        return split < 0
            ? (configured, "")
            : (configured[..split], configured[(split + 1)..].TrimStart());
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
