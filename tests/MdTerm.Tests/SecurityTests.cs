using System.Text.RegularExpressions;
using MdTerm.Parsing;

namespace MdTerm.Tests;

/// <summary>
/// A markdown file is untrusted input. Nothing in it may reach the terminal as a control
/// character: escape sequences can rewrite the screen, set the clipboard (OSC 52), spoof
/// hyperlinks or, on some terminals, inject input into the shell.
/// </summary>
public partial class SecurityTests
{
    private const string Esc = "\u001b";

    public static TheoryData<string> HostileInputs => new()
    {
        $"para {Esc}]0;title\u0007 end",
        "entity &#27;[31mred&#27;[0m end",
        "hex entity &#x1b;[2J end",
        $"```\ncode {Esc}]52;c;cHduZWQ=\u0007 end\n```",
        $"    indented {Esc}[2J code",
        $"# h1 {Esc}[2J",
        $"#### h4 {Esc}[2J",
        $"| a |\n|---|\n| cell {Esc}[21t |",
        $"- item {Esc}[2J",
        $"> quote {Esc}[2J",
        $"> [!NOTE]\n> alert {Esc}[2J",
        $"![alt {Esc}[2J](x.png)",
        $"[text {Esc}[2J](https://ok.example)",
        $"`inline {Esc}[2J`",
        "c1 csi \u009b2J end",
        "carriage\u000dreturn overwrite",
        "backspace\u0008\u0008\u0008 hide",
        "<span>raw html &#27;[2J</span>",
        "inline <script>&#27;[2J</script>",
        "<script>block &#27;[2J &#155;2J</script>",
        "Term &#27;[2J\n: Definition &#27;[2J",
    };

    [Theory]
    [MemberData(nameof(HostileInputs))]
    public async Task PlainOutput_ContainsNoControlCharacters(string markdown)
    {
        var output = await RenderHelper.RenderAsync(markdown);

        AssertNoControlCharacters(output);
    }

    [Theory]
    [MemberData(nameof(HostileInputs))]
    public async Task AnsiOutput_ContainsOnlyRendererSequences(string markdown)
    {
        var output = await RenderHelper.RenderAsync(markdown, ansi: true);

        AssertNoControlCharacters(AllowedSequence().Replace(output, ""));
    }

    [Fact]
    public async Task RawHtmlHref_CannotBreakOutOfHyperlink()
    {
        var output = await RenderHelper.RenderAsync(
            "<a href=\"https://ok.example/&#27;]8;;https://evil.example&#27;\\\">x</a>", ansi: true);

        AssertNoControlCharacters(AllowedSequence().Replace(output, ""));
    }

    [Theory]
    [InlineData("[x](javascript:alert(1))")]
    [InlineData("<a href=\"file:///etc/passwd\">x</a>")]
    [InlineData("<a href=\"ssh://host\">x</a>")]
    [InlineData("[x](relative/path.md)")]
    public async Task Link_NonWebScheme_IsNotHyperlinked(string markdown)
    {
        var output = await RenderHelper.RenderAsync(markdown, ansi: true);

        Assert.DoesNotContain($"{Esc}]8;id=", output);
        Assert.Contains("x", output);
    }

    [Theory]
    [InlineData("[x](https://ok.example)", "https://ok.example")]
    [InlineData("[x](http://ok.example)", "http://ok.example")]
    [InlineData("[x](mailto:a@ok.example)", "mailto:a@ok.example")]
    public async Task Link_WebScheme_IsHyperlinked(string markdown, string url)
    {
        var output = await RenderHelper.RenderAsync(markdown, ansi: true);

        Assert.Matches($@"{Esc}\]8;id=\d+;{Regex.Escape(url)}", output);
    }

    [Theory]
    [InlineData("para one\r\nline two\r\n\r\n- item\r\n")]
    [InlineData("```\r\ncode one\r\ncode two\r\n```\r\n")]
    [InlineData("| a |\r\n|---|\r\n| b |\r\n")]
    public async Task CrlfInput_IsNotMangled(string markdown)
    {
        var output = await RenderHelper.RenderAsync(markdown);

        Assert.DoesNotContain('�', output);
    }

    [Fact]
    public async Task TableOfContents_ContainsNoControlCharacters()
    {
        var parsed = await new HtmlMarkdownParser().ParseAsync($"# a {Esc}[2J\n# b &#27;[2J");

        Assert.All(parsed.TableOfContents, e => AssertNoControlCharacters(e.Text));
    }

    [Fact]
    public async Task DeeplyNestedInput_ThrowsMarkdownParseException()
    {
        await Assert.ThrowsAsync<MarkdownParseException>(
            () => new HtmlMarkdownParser().ParseAsync(new string('>', 5000) + " x\n"));
    }

    private static void AssertNoControlCharacters(string output)
    {
        var offending = output.Replace("\r\n", "\n")
            .Select((c, i) => (c, i))
            .Where(x => char.IsControl(x.c) && x.c != '\n')
            .ToList();

        Assert.True(offending.Count == 0,
            $"Control characters in output: {string.Join(", ", offending.Select(x => $"U+{(int)x.c:X4}@{x.i}"))}\n{output.Replace(Esc, "<ESC>")}");
    }

    /// <summary>What Spectre itself emits: SGR styling, and OSC 8 hyperlinks whose URL holds no control characters.</summary>
    [GeneratedRegex(@"\u001b\[[0-9;]*m|\u001b\]8;id=\d+;[^\u0000-\u001f\u007f-\u009f]*\u001b\\|\u001b\]8;;\u001b\\")]
    private static partial Regex AllowedSequence();
}
