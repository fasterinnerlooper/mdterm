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

    [Fact]
    public void Parse_Images_DefaultsToAuto()
    {
        Assert.Equal(ImageMode.Auto, new CommandLineParser().Parse(["a.md"]).Images);
    }

    [Theory]
    [InlineData(new[] { "--images=off", "a.md" }, ImageMode.Off)]
    [InlineData(new[] { "--images", "ON", "a.md" }, ImageMode.On)]
    [InlineData(new[] { "--images=auto", "a.md" }, ImageMode.Auto)]
    public void Parse_Images_Sets(string[] args, ImageMode expected)
    {
        var options = new CommandLineParser().Parse(args);

        Assert.Equal(expected, options.Images);
        Assert.Equal("a.md", options.FilePath);
        Assert.Empty(options.Errors);
    }

    [Fact]
    public void Parse_Images_InvalidOrMissingValue_ReportsError()
    {
        Assert.Contains(new CommandLineParser().Parse(["--images=always", "a.md"]).Errors, e => e.Contains("always"));
        Assert.Contains(new CommandLineParser().Parse(["--images"]).Errors, e => e.Contains("--images"));
    }

    [Fact]
    public void Parse_Dash_ReadsStdin()
    {
        var options = new CommandLineParser().Parse(["-"]);

        Assert.True(options.ReadStdin);
        Assert.Null(options.FilePath);
        Assert.Empty(options.Errors);
    }

    [Fact]
    public void Parse_File_DoesNotReadStdin()
    {
        Assert.False(new CommandLineParser().Parse(["a.md"]).ReadStdin);
    }

    [Theory]
    [InlineData("-", "a.md")]
    [InlineData("a.md", "-")]
    [InlineData("-", "-")]
    public void Parse_DashWithAnotherInput_ReportsError(string first, string second)
    {
        Assert.Contains(new CommandLineParser().Parse([first, second]).Errors, e => e.Contains("Only one"));
    }
}
