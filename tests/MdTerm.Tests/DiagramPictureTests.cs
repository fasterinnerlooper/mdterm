using System.Collections;
using System.Text;
using MdTerm.Cli;
using MdTerm.Models;
using MdTerm.Rendering.Diagrams;
using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Tests;

public sealed class DiagramPictureTests
{
    // RenderHelper's console is 200 wide; pictures are indented by 2.
    private const int PictureWidth = 198;

    private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private const string Snowfall = """
        flowchart LR
            A[Snowfall] --> B{More than 30 cm?}
            B -- Yes --> C[Shovel]
            B -- No --> D[Ignore it]
            C --> E[Plough fills driveway end]
            E --> C
        """;

    private sealed class FakePictures(string? picture) : IDiagramPictureRenderer
    {
        public List<(string Language, string Source, int MaxColumns, int MaxRows)> Calls { get; } = [];
        public GraphicsProtocol Protocol => GraphicsProtocol.Symbols;

        public string? Render(string language, string source, int maxColumns, int maxRows, ColorSystem colors)
        {
            Calls.Add((language, source, maxColumns, maxRows));
            return picture;
        }
    }

    private sealed class FakeText(string? diagram) : IDiagramRenderer
    {
        public int Calls { get; private set; }

        public string? Render(string language, string source, int maxColumns, bool unicode)
        {
            Calls++;
            return diagram;
        }
    }

    /// <summary>Stands in for chafa.</summary>
    private sealed class FakeRaster(string? output) : IRasterRenderer
    {
        public List<(byte[] Image, int MaxColumns, int MaxRows, GraphicsProtocol Protocol)> Calls { get; } = [];

        public string? Render(byte[] image, int maxColumns, int maxRows, ColorSystem colors, GraphicsProtocol protocol)
        {
            Calls.Add((image, maxColumns, maxRows, protocol));
            return output;
        }
    }

    /// <summary>
    /// Stands in for merman-cli's PNG output. The probe (the first call) and <c>--version</c> are
    /// answered separately and not recorded in <see cref="Args"/>.
    /// </summary>
    private sealed class FakeMerman(byte[]? stdout)
    {
        public List<string[]> Args { get; } = [];
        public List<string> Sources { get; } = [];
        public List<string[]> ProbeArgs { get; } = [];
        public byte[]? ProbeOutput { get; set; } = Png;

        public MermaidPictureRenderer With(IRasterRenderer raster, GraphicsProtocol protocol = GraphicsProtocol.Sixels, TextWriter? diagnostics = null)
            => new((args, stdin) =>
            {
                var list = args.ToArray();
                if (list is ["--version"])
                    return "merman-cli 0.9.4"u8.ToArray();

                var source = Encoding.UTF8.GetString(stdin!);
                if (ProbeArgs.Count == 0)
                {
                    Assert.Equal(MermanRenderer.ProbeSource, source);
                    ProbeArgs.Add(list);
                    return ProbeOutput;
                }

                Args.Add(list);
                Sources.Add(source);
                return stdout;
            }, raster, protocol, @"C:\tools\merman-cli.exe", diagnostics);
    }

    [Fact]
    public async Task MermaidBlock_DrawsPictureUnderHeader_WithoutPanelOrText()
    {
        var pictures = new FakePictures("PIC1\r\nPIC2\n");
        var text = new FakeText("text diagram");

        var output = await RenderHelper.RenderAsync("```mermaid\ngraph LR\nA-->B\n```\n\nafter", diagrams: text, pictures: pictures);

        Assert.Equal(("mermaid", "graph LR\nA-->B", PictureWidth, 40), Assert.Single(pictures.Calls));
        Assert.Equal(0, text.Calls);
        var lines = RenderHelper.Lines(output);
        var header = Array.FindIndex(lines, l => l.Contains(" mermaid "));
        Assert.Equal(["  PIC1", "  PIC2", ""], lines[(header + 1)..(header + 4)]);
        Assert.DoesNotContain("A-->B", output);
        Assert.DoesNotContain("╭", output);
    }

    [Fact]
    public async Task PictureDeclines_FallsBackToTextDiagram()
    {
        var text = new FakeText("text diagram");

        var output = await RenderHelper.RenderAsync("```mermaid\ngraph LR\n```", diagrams: text, pictures: new FakePictures(null));

        Assert.Equal(1, text.Calls);
        Assert.Contains("text diagram", output);
    }

    [Fact]
    public async Task UntaggedBlock_NeverReachesPictureRenderer()
    {
        var pictures = new FakePictures("PIC");

        await RenderHelper.RenderAsync("```\ngraph LR\n```", pictures: pictures);

        Assert.Empty(pictures.Calls);
    }

    [Fact]
    public void Merman_RasterisesWithFixedFlagsAtPixelSize_AndSendsPngToRaster()
    {
        var merman = new FakeMerman(Png);
        var raster = new FakeRaster("drawn");

        Assert.Equal("drawn", merman.With(raster, GraphicsProtocol.Kitty).Render("Mermaid", "graph TD\nA-->B", 76, 40, ColorSystem.TrueColor));

        Assert.Equal(
            ["render", "--format", "png", "--resource-profile", "constrained", "--operation-timeout-ms", "5000",
             "--background", "white", "--scale", "2", "--raster-fit-width", "380", "--raster-fit-height", "400",
             "--quiet", "--output", "-", "-"],
            Assert.Single(merman.Args));
        Assert.DoesNotContain(merman.Args[0], a => a.Contains("network") || a.Contains("icon") || a.Contains("-file") || a.Contains("-dir"));
        Assert.Equal("graph TD\nA-->B", Assert.Single(merman.Sources));
        var call = Assert.Single(raster.Calls);
        Assert.Equal((Png, 76, 40, GraphicsProtocol.Kitty), (call.Image, call.MaxColumns, call.MaxRows, call.Protocol));
    }

    [Theory]
    [InlineData(new object?[] { null })]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { (byte)'<', (byte)'s', (byte)'v', (byte)'g' })]
    public void Merman_FailsOrPrintsNonPng_ReturnsNullWithoutRaster(byte[]? stdout)
    {
        var raster = new FakeRaster("drawn");

        Assert.Null(new FakeMerman(stdout).With(raster).Render("mermaid", "graph TD", 80, 40, ColorSystem.TrueColor));
        Assert.Empty(raster.Calls);
    }

    [Fact]
    public void Merman_IncompatibleBuild_WarnsOnceWithoutRenderingOrRaster()
    {
        var merman = new FakeMerman(Png) { ProbeOutput = null };
        var raster = new FakeRaster("drawn");
        var diagnostics = new StringWriter();
        var pictures = merman.With(raster, diagnostics: diagnostics);

        Assert.Null(pictures.Render("mermaid", "graph TD\nA-->B", 80, 40, ColorSystem.TrueColor));
        Assert.Null(pictures.Render("mermaid", "graph TD\nC-->D", 80, 40, ColorSystem.TrueColor));

        Assert.Equal(MermaidPictureRenderer.Arguments(40, 20), Assert.Single(merman.ProbeArgs));
        Assert.Empty(merman.Args);
        Assert.Empty(raster.Calls);
        var line = Assert.Single(diagnostics.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("merman-cli 0.9.4", line);
        Assert.Contains(@"C:\tools\merman-cli.exe", line);
        Assert.Contains("drawing diagrams as text", line);
    }

    [Theory]
    [InlineData(GraphicsProtocol.Symbols, "--format=symbols")]
    [InlineData(GraphicsProtocol.Sixels, "--format=sixels")]
    [InlineData(GraphicsProtocol.Kitty, "--format=kitty")]
    public void Chafa_ProbesTheProtocolItWillDraw(GraphicsProtocol protocol, string format)
    {
        var calls = new List<string[]>();
        var diagnostics = new StringWriter();
        var chafa = new ChafaImageRenderer((args, _) =>
        {
            calls.Add(args.ToArray());
            return calls[^1] is ["--version"] ? "Chafa version 1.8.0" : null;
        }, "chafa", Path.GetTempPath(), diagnostics, protocol, "drawing diagrams as text");

        Assert.Null(chafa.Render(Png, 76, 40, ColorSystem.TrueColor, protocol));

        Assert.Equal(2, calls.Count);
        Assert.Contains(format, calls[0]);
        Assert.Equal(["--version"], calls[1]);
        Assert.Contains("chafa 1.8.0", diagnostics.ToString());
        Assert.Contains("drawing diagrams as text", diagnostics.ToString());
    }

    [Theory]
    [InlineData(GraphicsProtocol.Sixels, "\u001bP")]
    [InlineData(GraphicsProtocol.Kitty, "\u001b_G")]
    public void Chafa_DrawsPixelFormats_WhenInstalled(GraphicsProtocol protocol, string prefix)
    {
        var diagnostics = new StringWriter();
        var chafa = ChafaImageRenderer.TryCreate(Path.GetTempPath(), diagnostics, protocol);
        if (chafa == null)
        {
            Assert.Null(Environment.GetEnvironmentVariable("MDTERM_REQUIRE_CHAFA"));
            return;
        }

        var drawn = chafa.Render(ChafaImageRenderer.ProbeImage, 4, 2, ColorSystem.TrueColor, protocol);

        Assert.Equal("", diagnostics.ToString());
        Assert.NotNull(drawn);
        Assert.StartsWith(prefix, drawn);
    }

    [Fact]
    public void RasterDeclines_ReturnsNull()
    {
        Assert.Null(new FakeMerman(Png).With(new FakeRaster(null)).Render("mermaid", "graph TD", 80, 40, ColorSystem.TrueColor));
    }

    [Theory]
    [InlineData("csharp", "graph LR", 80, 40)]
    [InlineData("mermaid", "  \n", 80, 40)]
    [InlineData("mermaid", "graph LR", 0, 40)]
    [InlineData("mermaid", "graph LR", 80, 0)]
    public void Merman_SkipsWithoutRunning(string language, string source, int maxColumns, int maxRows)
    {
        var merman = new FakeMerman(Png);

        Assert.Null(merman.With(new FakeRaster("drawn")).Render(language, source, maxColumns, maxRows, ColorSystem.TrueColor));
        Assert.Empty(merman.Args);
        Assert.Empty(merman.ProbeArgs);
    }

    [Fact]
    public void Merman_OversizedSource_SkipsWithoutRunning()
    {
        var merman = new FakeMerman(Png);

        Assert.Null(merman.With(new FakeRaster("drawn")).Render("mermaid", "graph TD\n" + new string('A', 64 * 1024), 80, 40, ColorSystem.TrueColor));
        Assert.Empty(merman.Args);
    }

    [Theory]
    [InlineData(new object?[] { null })]
    [InlineData(GraphicsProtocol.Kitty, "TERM", "xterm-kitty")]
    [InlineData(GraphicsProtocol.Kitty, "KITTY_WINDOW_ID", "1")]
    [InlineData(GraphicsProtocol.Kitty, "TERM_PROGRAM", "ghostty")]
    [InlineData(GraphicsProtocol.Sixels, "WT_SESSION", "0a1b")]
    [InlineData(GraphicsProtocol.Sixels, "TERM_PROGRAM", "WezTerm")]
    [InlineData(GraphicsProtocol.Sixels, "TERM", "foot-extra")]
    [InlineData(null, "TERM", "xterm-256color")]
    [InlineData(null, "WT_SESSION", "0a1b", "TMUX", "/tmp/tmux-1000/default,1,0")]
    [InlineData(null, "TERM", "screen-256color", "WT_SESSION", "0a1b")]
    [InlineData(GraphicsProtocol.Kitty, "MDTERM_GRAPHICS", "KITTY", "WT_SESSION", "0a1b")]
    [InlineData(GraphicsProtocol.Sixels, "MDTERM_GRAPHICS", "sixel", "TMUX", "x")]
    [InlineData(GraphicsProtocol.Symbols, "MDTERM_GRAPHICS", "symbols", "TERM", "xterm-kitty")]
    [InlineData(GraphicsProtocol.Kitty, "MDTERM_GRAPHICS", "bogus", "TERM", "xterm-kitty")]
    public void Detect_PicksProtocolFromEnvironment(GraphicsProtocol? expected, params string[] pairs)
    {
        var env = new Hashtable();
        for (var i = 0; i < pairs.Length; i += 2)
            env[pairs[i]] = pairs[i + 1];

        Assert.Equal(expected, TerminalGraphics.Detect(env));
    }

    [Fact]
    public void Parse_DiagramsGraphics()
    {
        var options = new CommandLineParser().Parse(["--diagrams=graphics", "a.md"]);

        Assert.Equal(DiagramMode.Graphics, options.Diagrams);
        Assert.Empty(options.Errors);
    }

    [Theory]
    [InlineData(GraphicsProtocol.Symbols)]
    [InlineData(GraphicsProtocol.Sixels)]
    [InlineData(GraphicsProtocol.Kitty)]
    public void MermanAndChafa_DrawSampleFlowchart_WhenInstalled(GraphicsProtocol protocol)
    {
        var chafa = ChafaImageRenderer.TryCreate(Path.GetTempPath());
        var pictures = chafa == null ? null : MermaidPictureRenderer.TryCreate(chafa, protocol);
        if (pictures == null)
            return; // Optional, and not installed in CI.

        var drawn = pictures.Render("mermaid", Snowfall, 76, 40, ColorSystem.EightBit);

        Assert.NotNull(drawn);
        switch (protocol)
        {
            case GraphicsProtocol.Sixels:
                // 826 CSS px wide natively: fitted to 380, then rendered at 2x for 76 cells of 10 px.
                Assert.StartsWith("\u001bP0;1;0q\"1;1;760;", drawn);
                break;
            case GraphicsProtocol.Kitty:
                Assert.StartsWith("\u001b_Ga=T,f=32,s=760,", drawn);
                Assert.Contains(",c=76,", drawn);
                break;
            default:
                var lines = drawn.TrimEnd('\n').Split('\n');
                Assert.InRange(lines.Length, 2, 40);
                Assert.DoesNotContain("\u001bP", drawn);
                Assert.DoesNotContain("\u001b_G", drawn);
                break;
        }

        Assert.Null(pictures.Render("mermaid", "graph TD\nA-->", 76, 40, ColorSystem.EightBit));
    }
}
