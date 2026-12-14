using MdTerm.Cli;

namespace MdTerm.Tests;

public class PagerCommandTests
{
    private const string Less = @"C:\Program Files\Git\usr\bin\less.exe";

    private static bool OnlyLess(string path) => path == Less;

    [Fact]
    public void UnquotedPathWithSpaces_IsKeptWhole()
    {
        var (pager, args) = PagerResolver.SplitPagerCommand(Less, OnlyLess);

        Assert.Equal(Less, pager);
        Assert.Equal("", args);
    }

    [Fact]
    public void UnquotedPathWithSpaces_SplitsTrailingArgs()
    {
        var (pager, args) = PagerResolver.SplitPagerCommand(Less + " -R -S", OnlyLess);

        Assert.Equal(Less, pager);
        Assert.Equal("-R -S", args);
    }

    [Fact]
    public void QuotedPath_SplitsAtClosingQuote()
    {
        var (pager, args) = PagerResolver.SplitPagerCommand($"\"{Less}\" -R", _ => false);

        Assert.Equal(Less, pager);
        Assert.Equal("-R", args);
    }

    [Fact]
    public void BareCommand_SplitsAtFirstSpace()
    {
        var (pager, args) = PagerResolver.SplitPagerCommand("less -R", _ => false);

        Assert.Equal("less", pager);
        Assert.Equal("-R", args);
    }
}
