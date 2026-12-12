using MdTerm.Rendering;

namespace MdTerm.Tests;

public sealed class ToolCheckTests
{
    private sealed class Counters
    {
        public int Probes;
        public int Versions;
    }

    private static ToolCheck Check(bool probeResult, string? versionOutput, Counters counters, TextWriter? diagnostics) =>
        new(
            () => { counters.Probes++; return probeResult; },
            () => { counters.Versions++; return versionOutput; },
            v => $"bad {v}",
            diagnostics);

    [Theory]
    [InlineData("Chafa version 1.18.2\n\nLoaders: PNG", "1.18.2")]
    [InlineData("merman-cli 0.12.1", "0.12.1")]
    [InlineData("chafa: unknown option", null)]
    [InlineData(null, null)]
    public void ParseVersion(string? output, string? expected)
    {
        Assert.Equal(expected == null ? null : Version.Parse(expected), ExternalTool.ParseVersion(output));
    }

    [Fact]
    public void ToolCheck_ProbePasses_NoVersionCallNoMessage()
    {
        var counters = new Counters();
        var writer = new StringWriter();

        Assert.True(Check(true, "x 1.0.0", counters, writer).Usable);
        Assert.Equal(0, counters.Versions);
        Assert.Equal("", writer.ToString());
    }

    [Fact]
    public void ToolCheck_ProbeFails_WritesOneLineWithVersion()
    {
        var writer = new StringWriter();

        Assert.False(Check(false, "merman-cli 0.9.4", new Counters(), writer).Usable);
        Assert.Equal("bad 0.9.4" + Environment.NewLine, writer.ToString());
    }

    [Fact]
    public void ToolCheck_ProbeFails_UnknownVersion()
    {
        var writer = new StringWriter();

        Assert.False(Check(false, null, new Counters(), writer).Usable);
        Assert.Equal("bad (unknown version)" + Environment.NewLine, writer.ToString());
    }

    [Fact]
    public void ToolCheck_ProbesOnce()
    {
        var counters = new Counters();
        var writer = new StringWriter();
        var check = Check(false, "x 1.0.0", counters, writer);

        for (var i = 0; i < 3; i++)
            Assert.False(check.Usable);

        Assert.Equal(1, counters.Probes);
        Assert.Equal(1, counters.Versions);
        Assert.Single(writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void ToolCheck_NeverRead_NeverProbes()
    {
        var counters = new Counters();

        _ = Check(false, null, counters, null);

        Assert.Equal(0, counters.Probes);
    }
}
