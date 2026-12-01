using MdTerm.Cli;
using MdTerm.Models;

namespace MdTerm.Tests;

public class CommandLineParserTests
{
    [Fact]
    public void Parse_ModeEquals_SetsAscii()
    {
        var options = new CommandLineParser().Parse(["--mode=ascii", "a.md"]);

        Assert.Equal(RenderMode.Ascii, options.Mode);
        Assert.Equal("a.md", options.FilePath);
    }

    [Fact]
    public void Parse_UnknownFlag_Ignored()
    {
        var options = new CommandLineParser().Parse(["--bogus", "a.md"]);

        Assert.Equal("a.md", options.FilePath);
        Assert.False(options.ShowHelp);
    }
}
