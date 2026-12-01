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
    public void Parse_UnknownFlag_ReportsError()
    {
        var options = new CommandLineParser().Parse(["--bogus", "a.md"]);

        Assert.Equal("a.md", options.FilePath);
        Assert.Contains(options.Errors, e => e.Contains("--bogus"));
    }

    [Fact]
    public void Parse_UnknownMode_ReportsError()
    {
        var options = new CommandLineParser().Parse(["--mode=pixel", "a.md"]);

        Assert.Contains(options.Errors, e => e.Contains("pixel"));
    }

    [Fact]
    public void Parse_NoPager_Sets()
    {
        var options = new CommandLineParser().Parse(["--no-pager", "a.md"]);

        Assert.True(options.NoPager);
        Assert.Empty(options.Errors);
    }
}
