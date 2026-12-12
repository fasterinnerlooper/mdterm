using System.Diagnostics;
using System.Text;
using MdTerm.Cli;
using MdTerm.Models;

namespace MdTerm.Tests;

public class StdinInputTests
{
    [Theory]
    [InlineData(false, null, false, false)] // interactive, no file: help, never block
    [InlineData(false, null, true, true)]   // piped, no file
    [InlineData(false, "a.md", true, false)] // file wins over a redirected stdin
    [InlineData(true, null, false, true)]   // explicit '-' even on a terminal
    public void UsesStdin(bool dash, string? file, bool inputRedirected, bool expected)
    {
        var options = new CliOptions { ReadStdin = dash, FilePath = file };

        Assert.Equal(expected, DocumentInput.UsesStdin(options, inputRedirected));
    }

    [Fact]
    public async Task Read_DecodesUtf8AndStripsBom()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("# Café ─")).ToArray();

        var text = await DocumentInput.ReadAsync(new MemoryStream(bytes));

        Assert.Equal("# Café ─", text);
    }

    [Fact]
    public async Task Read_DecodesUtf16WithBom_LikeAFile()
    {
        // Windows PowerShell 5.1's '>' writes UTF-16, so these files are common.
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("# Café ─")).ToArray();

        var text = await DocumentInput.ReadAsync(new MemoryStream(bytes));

        Assert.Equal("# Café ─", text);
    }

    [Fact]
    public async Task EndToEnd_NoFileAndEmptyStdin_IsAnError()
    {
        // e.g. `mdterm $FILE < /dev/null` in a script where FILE was never set.
        var (exit, stdout, stderr) = await RunMdterm([], "");

        Assert.Equal(2, exit);
        Assert.Empty(stdout);
        Assert.Contains("no file given and stdin is empty", stderr);
    }

    [Fact]
    public async Task EndToEnd_DashAndEmptyStdin_IsAnEmptyDocument()
    {
        var (exit, _, stderr) = await RunMdterm(["-"], "");

        Assert.Equal(0, exit);
        Assert.Empty(stderr);
    }

    [Fact]
    public async Task EndToEnd_DashRendersPipedMarkdownThroughSanitizer()
    {
        var (exit, stdout, _) = await RunMdterm(["-", "--no-pager"], "# Piped\n\nbody \u001b[2J text\n");

        Assert.Equal(0, exit);
        Assert.Contains("body", stdout);
        Assert.Contains("\uFFFD", stdout);
        // Ordinal: the default culture comparison gives ESC zero weight, so it would match "[2J".
        Assert.DoesNotContain("\u001b[2J", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EndToEnd_NoFileWithRedirectedStdin_ReadsIt()
    {
        var (exit, stdout, _) = await RunMdterm(["--no-pager"], "plain *piped* words\n");

        Assert.Equal(0, exit);
        Assert.Contains("piped", stdout);
        Assert.DoesNotContain("Usage", stdout);
    }

    private static async Task<(int Exit, string Stdout, string Stderr)> RunMdterm(string[] args, string stdin)
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "mdterm.dll");
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(dll);
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi)!;
        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        await proc.StandardInput.BaseStream.WriteAsync(Encoding.UTF8.GetBytes(stdin));
        proc.StandardInput.Close();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, await stdoutTask, await stderrTask);
    }
}
