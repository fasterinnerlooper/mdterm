using MdTerm.Cli;

namespace MdTerm.Tests;

public class PagerCommandTests
{
    private const string Less = @"C:\Program Files\Git\usr\bin\less.exe";

    private static bool OnlyLess(string path) => path == Less;

    [Fact]
    public void UnquotedPathWithSpaces_IsKeptWhole()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var (pager, args) = PagerResolver.Split(Less, OnlyLess);

        Assert.Equal(Less, pager);
        Assert.Equal("", args);
    }

    [Fact]
    public void UnquotedPathWithSpaces_SplitsTrailingArgs()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var (pager, args) = PagerResolver.Split(Less + " -R -S", OnlyLess);

        Assert.Equal(Less, pager);
        Assert.Equal("-R -S", args);
    }

    [Fact]
    public void QuotedPath_SplitsAtClosingQuote()
    {
        var (pager, args) = PagerResolver.Split($"\"{Less}\" -R", _ => false);

        Assert.Equal(Less, pager);
        Assert.Equal("-R", args);
    }

    [Fact]
    public void BareCommand_SplitsAtFirstSpace()
    {
        var (pager, args) = PagerResolver.Split("less -R", _ => false);

        Assert.Equal("less", pager);
        Assert.Equal("-R", args);
    }

    [Fact]
    public void RelativeCommand_DoesNotProbeFiles()
    {
        // A prefix lookup on a relative name would read the current directory.
        var probed = new List<string>();

        var (pager, args) = PagerResolver.Split("my pager -R", path => { probed.Add(path); return true; });

        Assert.Empty(probed);
        Assert.Equal("my", pager);
        Assert.Equal("pager -R", args);
    }
}
