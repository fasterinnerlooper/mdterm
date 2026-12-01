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
    public async Task Blockquote_And_Hr_Render()
    {
        var output = await RenderHelper.RenderAsync("> q\n\n---");

        Assert.Contains("│ q", output);
    }
}
