namespace MdTerm.Tests;

public class RendererTests
{
    private static int LeadingSpaces(string line) => line.Length - line.TrimStart(' ').Length;

    [Fact]
    public async Task List_Nested_EachItemOnce()
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync("- a\n  - b\n    - c\n- d"));

        // Every line mentioning the item must be exactly one bullet line for it.
        string Single(string item)
        {
            var matches = lines.Where(l => l.Contains(item)).ToList();
            var line = Assert.Single(matches);
            Assert.Equal($"* {item}", line.Trim());
            return line;
        }

        var a = Single("a");
        var b = Single("b");
        var c = Single("c");
        Single("d");

        Assert.Equal(LeadingSpaces(a) + 2, LeadingSpaces(b));
        Assert.Equal(LeadingSpaces(a) + 4, LeadingSpaces(c));
    }

    [Fact]
    public async Task List_Ordered_HonoursStart()
    {
        var output = await RenderHelper.RenderAsync("3. x\n4. y");

        Assert.Contains("3. x", output);
        Assert.Contains("4. y", output);
    }

    [Fact]
    public async Task Table_WithoutThead_DoesNotThrow()
    {
        var output = await RenderHelper.RenderAsync("<table><tr><td>1</td><td>2</td></tr></table>");

        Assert.Contains("1", output);
        Assert.Contains("2", output);
    }

    [Fact]
    public async Task Inline_Code_Bold_Link()
    {
        var output = await RenderHelper.RenderAsync("**b** `c` [l](http://x)");

        Assert.Contains("b", output);
        Assert.Contains("c", output);
        Assert.Contains("l", output);
        Assert.DoesNotContain("[bold]", output);
        Assert.DoesNotContain("[link", output);
    }

    [Fact]
    public async Task CodeBlock_ContentIsNotParsedAsMarkup()
    {
        var output = await RenderHelper.RenderAsync("```js\nx = a[0]; // [bold]y[/] [unbalanced\n```");

        Assert.Contains("x = a[0]; // [bold]y[/] [unbalanced", output);
        Assert.Contains("js", output);
    }

    [Fact]
    public async Task FrontMatter_IsStripped()
    {
        var output = await RenderHelper.RenderAsync("---\ntitle: Secret\n---\n\nbody");

        Assert.DoesNotContain("title", output);
        Assert.Contains("body", output);
    }

    [Fact]
    public async Task TaskList_ShowsCheckboxes()
    {
        var output = await RenderHelper.RenderAsync("- [ ] open\n- [x] done");

        Assert.Contains("☐ open", output);
        Assert.Contains("☑ done", output);
    }

    [Fact]
    public async Task Alert_RendersTitleAndBody()
    {
        var output = await RenderHelper.RenderAsync("> [!WARNING]\n> careful");

        Assert.Contains("│ Warning", output);
        Assert.Contains("│ careful", output);
    }

    [Fact]
    public async Task Table_InlineFormattingRendered()
    {
        var output = await RenderHelper.RenderAsync("| h |\n|---|\n| **b** `c` |");

        Assert.Contains("b", output);
        Assert.DoesNotContain("**", output);
        Assert.DoesNotContain("`", output);
    }

    [Fact]
    public async Task Blockquote_And_Hr_Render()
    {
        var output = await RenderHelper.RenderAsync("> q\n\n---");

        Assert.Contains("│ q", output);
    }

    [Fact]
    public async Task List_FencedCodeInItem_RendersEachLineIndented()
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync(
            "1. **Code:**\n\n   ```bash\n   echo \"[x]\"\n     indented\n   ```\n"));

        var echo = Assert.Single(lines, l => l.Contains("echo \"[x]\""));
        var indented = Assert.Single(lines, l => l.Contains("indented"));
        Assert.Equal(LeadingSpaces(echo) + 2, LeadingSpaces(indented));
        Assert.True(LeadingSpaces(echo) >= 5, "code lines sit under the item text, not at the margin");
    }

    [Theory]
    [InlineData("- **first  \nsecond**")]
    [InlineData("> **first  \nsecond**")]
    [InlineData("- [first  \nsecond](http://x)")]
    public async Task StyledSpan_AcrossHardBreak_StaysStyledOnBothLines(string markdown)
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync(markdown, ansi: true));

        // Each half carries its own SGR escape right before the text.
        Assert.Matches("\u001b\\[[0-9;]+mfirst", Assert.Single(lines, l => l.Contains("first")));
        Assert.Matches("\u001b\\[[0-9;]+msecond", Assert.Single(lines, l => l.Contains("second")));
    }

    [Fact]
    public void MarkupLines_Split_ReopensTagsOnEachLine()
    {
        var lines = Rendering.Ascii.MarkupLines.Split("[bold]a[[b]]\n[red]c[/]\nd[/] e");

        string[] expected = ["[bold]a[[b]][/]", "[bold][red]c[/][/]", "[bold]d[/] e"];

        Assert.Equal(expected, lines);
    }

    [Fact]
    public async Task DefinitionList_TermThenIndentedDefinition()
    {
        var lines = await NonBlankLinesAsync("Format\n: How: `table`, **json** or `raw`.\n\nAlias\n: A short name.\n: A second definition.");

        Assert.Equal(
            ["  Format", "    How:  table , json or  raw .", "  Alias", "    A short name.", "    A second definition."],
            lines);
    }

    [Fact]
    public async Task DefinitionList_KeepsNestedBlocksUnderTheDefinition()
    {
        var lines = await NonBlankLinesAsync("Term\n:   Intro\n\n    - item\n\n    ```\n    code\n    ```");

        Assert.Equal(["  Term", "    Intro", "    * item", "    code"], lines);
    }

    [Fact]
    public async Task DefinitionList_InsideQuote_KeepsIndentation()
    {
        var lines = await NonBlankLinesAsync("> Term\n> : Meaning");

        Assert.Equal(["  │ Term", "  │   Meaning"], lines);
    }

    [Fact]
    public async Task DefinitionList_DivWrappedGroup_IsNotDropped()
    {
        var lines = await NonBlankLinesAsync("<dl><div><dt>Term</dt><dd>Meaning</dd></div></dl>");

        Assert.Equal(["  Term", "    Meaning"], lines);
    }

    [Theory]
    [InlineData("first\\\nsecond", "  first", "  second")]
    [InlineData("first  \nsecond", "  first", "  second")]
    [InlineData("first<br>second", "  first", "  second")]
    [InlineData("- first\\\n  second", "  * first", "    second")]
    [InlineData("> first\\\n> second", "  │ first", "  │ second")]
    public async Task HardBreak_IsOneLineBreak(string markdown, string first, string second)
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync(markdown));

        Assert.Equal(new[] { first, second }, lines.Take(2));
    }

    [Theory]
    [InlineData("a <script>alert(\"x\") && 1 < 2</script>", "alert(\"x\") && 1 < 2")]
    [InlineData("a <style>b > \"c\"</style>", "b > \"c\"")]
    public async Task RawTextElement_InlineContentIsNotDoubleEscaped(string markdown, string expected)
    {
        Assert.Contains(expected, await RenderHelper.RenderAsync(markdown));
    }

    private static async Task<string[]> NonBlankLinesAsync(string markdown)
        => RenderHelper.Lines(await RenderHelper.RenderAsync(markdown)).Where(l => l.Trim().Length > 0).ToArray();
}
