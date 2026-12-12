using System.Text;
using MdTerm.Cli;
using MdTerm.Models;
using MdTerm.Rendering.Diagrams;

namespace MdTerm.Tests;

public sealed class DiagramTests
{
    // RenderHelper's console is 200 wide; the panel border and padding take 4.
    private const int PanelInnerWidth = 196;

    private sealed class FakeDiagramRenderer(string? diagram) : IDiagramRenderer
    {
        public List<(string Language, string Source, int MaxColumns, bool Unicode)> Calls { get; } = [];

        public string? Render(string language, string source, int maxColumns, bool unicode)
        {
            Calls.Add((language, source, maxColumns, unicode));
            return diagram;
        }
    }

    /// <summary>
    /// Stands in for merman-cli: answers each render call from the source it was sent. The probe (the
    /// first call) and <c>--version</c> are answered separately and not recorded in <see cref="Args"/>.
    /// </summary>
    private sealed class FakeMerman(Func<string, string?> respond)
    {
        public FakeMerman(string? stdout) : this(_ => stdout) { }

        public List<string[]> Args { get; } = [];
        public List<string> Sources { get; } = [];
        public List<string[]> ProbeArgs { get; } = [];
        public string? ProbeOutput { get; set; } = "A --> B";
        public string? VersionOutput { get; set; } = "merman-cli 0.12.1";

        public MermanRenderer Renderer => RendererWith(null);

        public MermanRenderer RendererWith(TextWriter? diagnostics) => new((args, stdin) =>
        {
            var list = args.ToArray();
            if (list is ["--version"])
                return VersionOutput;

            // The renderer always probes before its first real call, so the first call is the probe.
            // Matching on the source instead would swallow a test that renders the same text.
            var source = Encoding.UTF8.GetString(stdin!);
            if (ProbeArgs.Count == 0)
            {
                Assert.Equal(MermanRenderer.ProbeSource, source);
                ProbeArgs.Add(list);
                return ProbeOutput;
            }

            Args.Add(list);
            Sources.Add(source);
            return respond(source);
        }, @"C:\tools\merman-cli.exe", diagnostics);
    }

    [Fact]
    public async Task MermaidBlock_DrawsDiagramInsteadOfSource()
    {
        // Wider than the " mermaid " header, which Spectre drops from a narrower panel.
        var fake = new FakeDiagramRenderer("┌───┐     ┌───┐\n│ A ├────►│ B │\n└───┘     └───┘");

        var output = await RenderHelper.RenderAsync("```mermaid\ngraph LR\nA-->B\n```", diagrams: fake);

        var call = Assert.Single(fake.Calls);
        Assert.Equal(("mermaid", "graph LR\nA-->B", PanelInnerWidth), (call.Language, call.Source, call.MaxColumns));
        Assert.Contains("│ A ├────►│ B │", output);
        Assert.Contains(" mermaid ", output);
        Assert.DoesNotContain("A-->B", output);
    }

    [Fact]
    public async Task RendererDeclines_ShowsSource()
    {
        var output = await RenderHelper.RenderAsync("```mermaid\npie\n\"a\": 1\n```", diagrams: new FakeDiagramRenderer(null));

        Assert.Contains("pie", output);
        Assert.Contains("\"a\": 1", output);
    }

    [Fact]
    public async Task UntaggedBlock_NeverReachesRenderer()
    {
        var fake = new FakeDiagramRenderer("drawn");

        var output = await RenderHelper.RenderAsync("```\ngraph LR\n```", diagrams: fake);

        Assert.Empty(fake.Calls);
        Assert.Contains("graph LR", output);
    }

    [Fact]
    public async Task DiagramAtFullWidth_DoesNotWrap()
    {
        var line = new string('─', PanelInnerWidth);

        var output = await RenderHelper.RenderAsync("```mermaid\ngraph LR\n```", diagrams: new FakeDiagramRenderer(line));

        Assert.Contains(RenderHelper.Lines(output), l => l.Contains(line) && l.TrimEnd().EndsWith('│'));
    }

    [Fact]
    public void Merman_PassesFixedFlagsAndSourceOnStdin()
    {
        var merman = new FakeMerman("┌─┐");

        Assert.Equal("┌─┐", merman.Renderer.Render("Mermaid", "graph TD\nA-->B", 80, unicode: true));
        Assert.Equal(
            ["render", "--format", "unicode", "--ascii-max-width", "80", "--ascii-layout-profile", "auto",
             "--ascii-overflow", "error", "--ascii-color", "plain", "--ascii-trim-trailing-spaces", "--output", "-", "-"],
            Assert.Single(merman.Args));
        Assert.Equal("graph TD\nA-->B", Assert.Single(merman.Sources));
        Assert.DoesNotContain("--allow-network", merman.Args[0]);

        merman.Renderer.Render("mermaid", "graph TD", 40, unicode: false);
        Assert.Equal("ascii", merman.Args[1][2]);
    }

    [Fact]
    public void Merman_TooWideHorizontalFlowchart_RetriesTopDown()
    {
        var merman = new FakeMerman(source => source.StartsWith("flowchart TD", StringComparison.Ordinal) ? "vertical" : null);

        Assert.Equal("vertical", merman.Renderer.Render("mermaid", "flowchart LR\nA-->B", 40, unicode: true));
        Assert.Equal(["flowchart LR\nA-->B", "flowchart TD\nA-->B"], merman.Sources);
    }

    [Fact]
    public void Merman_FitsFirstTime_DoesNotRetry()
    {
        var merman = new FakeMerman("drawn");

        merman.Renderer.Render("mermaid", "flowchart LR\nA-->B", 40, unicode: true);

        Assert.Single(merman.Sources);
    }

    [Theory]
    [InlineData("sequenceDiagram\nA->>B: hi")]
    [InlineData("flowchart TD\nA-->B")]
    public void Merman_FailsAndCannotFlip_ReturnsNullAfterOneTry(string source)
    {
        var merman = new FakeMerman((string?)null);

        Assert.Null(merman.Renderer.Render("mermaid", source, 40, unicode: true));
        Assert.Single(merman.Sources);
    }

    [Fact]
    public void Merman_FlippedStillTooWide_ReturnsNull()
    {
        var merman = new FakeMerman((string?)null);

        Assert.Null(merman.Renderer.Render("mermaid", "graph LR\nA-->B", 40, unicode: true));
        Assert.Equal(2, merman.Sources.Count);
    }

    [Theory]
    [InlineData("flowchart LR\nA-->B", "flowchart TD\nA-->B")]
    [InlineData("graph RL;\nA-->B", "graph BT;\nA-->B")]
    [InlineData("  flowchart LR  \nA-->B", "  flowchart TD  \nA-->B")]
    [InlineData("---\ntitle: LR\n---\n%% LR\n%%{init: {}}%%\n\nflowchart LR\nA-->B", "---\ntitle: LR\n---\n%% LR\n%%{init: {}}%%\n\nflowchart TD\nA-->B")]
    [InlineData("flowchart LR\nsubgraph s\ndirection LR\nend", "flowchart TD\nsubgraph s\ndirection LR\nend")]
    public void FlipToVertical_RewritesTopLevelDirection(string source, string expected)
    {
        Assert.Equal(expected, MermanRenderer.TryFlipToVertical(source));
    }

    [Theory]
    [InlineData("flowchart TD\nA-->B")]
    [InlineData("graph\nA-->B")]
    [InlineData("sequenceDiagram\nLR->>B: hi")]
    [InlineData("flowchart LRX\nA-->B")]
    [InlineData("---\ntitle: unclosed\nflowchart LR")]
    [InlineData("%% only a comment")]
    public void FlipToVertical_LeavesOtherDiagramsAlone(string source)
    {
        Assert.Null(MermanRenderer.TryFlipToVertical(source));
    }

    [Theory]
    [InlineData("csharp", "graph LR", 80)]
    [InlineData("mermaid", "   \n", 80)]
    [InlineData("mermaid", "graph LR", 0)]
    public void Merman_SkipsWithoutRunning(string language, string source, int maxColumns)
    {
        var merman = new FakeMerman("drawn");

        Assert.Null(merman.Renderer.Render(language, source, maxColumns, unicode: true));
        Assert.Empty(merman.Args);
        Assert.Empty(merman.ProbeArgs);
    }

    [Fact]
    public void Merman_OversizedSource_SkipsWithoutRunning()
    {
        var merman = new FakeMerman("drawn");

        Assert.Null(merman.Renderer.Render("mermaid", "graph TD\n" + new string('A', 64 * 1024), 80, unicode: true));
        Assert.Empty(merman.Args);
        Assert.Empty(merman.ProbeArgs);
    }

    [Fact]
    public void Merman_IncompatibleBuild_WarnsOnceAndShowsSource()
    {
        var merman = new FakeMerman("drawn") { ProbeOutput = null, VersionOutput = "merman-cli 0.9.4" };
        var diagnostics = new StringWriter();
        var renderer = merman.RendererWith(diagnostics);

        Assert.Null(renderer.Render("mermaid", "graph LR\nA-->B", 80, unicode: true));
        Assert.Null(renderer.Render("mermaid", "graph LR\nC-->D", 80, unicode: true));

        // No render call and no top-down retry once the probe has failed.
        Assert.Empty(merman.Args);
        var line = Assert.Single(diagnostics.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("merman-cli 0.9.4", line);
        Assert.Contains(@"C:\tools\merman-cli.exe", line);
        Assert.Contains("showing diagram source", line);
        Assert.Contains("cargo install merman-cli", line);
    }

    [Fact]
    public void Merman_ProbePassesOnce_AcrossBlocks()
    {
        var merman = new FakeMerman("drawn");
        var renderer = merman.Renderer;

        for (var i = 0; i < 3; i++)
            Assert.Equal("drawn", renderer.Render("mermaid", $"graph TD\nA{i}-->B", 80, unicode: true));

        Assert.Single(merman.ProbeArgs);
        Assert.Equal(3, merman.Args.Count);
    }

    [Fact]
    public void Merman_ProbeSource_UsesNewlineForm()
    {
        // "graph TD;" leans on optional grammar; a build that rejects it would be flagged as broken.
        Assert.Equal("graph TD\nA-->B", MermanRenderer.ProbeSource);
    }

    [Fact]
    public void Merman_ProbeUsesRenderFlags()
    {
        var merman = new FakeMerman("drawn");

        merman.Renderer.Render("mermaid", "graph TD", 80, unicode: true);

        var probe = Assert.Single(merman.ProbeArgs);
        Assert.Equal(MermanRenderer.Arguments(40, unicode: false), probe);
        Assert.Contains("--ascii-overflow", probe);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void Merman_PrintsNothing_ReturnsNull(string stdout)
    {
        Assert.Null(new FakeMerman(stdout).Renderer.Render("mermaid", "graph TD", 80, unicode: true));
    }

    [Fact]
    public void Merman_OutputWiderThanLimit_ReturnsNull()
    {
        // merman enforces --ascii-max-width itself; this is the backstop if a build doesn't.
        Assert.Null(new FakeMerman(new string('─', 11)).Renderer.Render("mermaid", "graph TD", 10, unicode: true));
    }

    [Fact]
    public void Merman_WideCharactersCountAsTwoCells()
    {
        Assert.Null(new FakeMerman("│ 日本語日本 │").Renderer.Render("mermaid", "graph TD", 12, unicode: true));
        Assert.NotNull(new FakeMerman("│ 日本語日本 │").Renderer.Render("mermaid", "graph TD", 14, unicode: true));
    }

    [Fact]
    public void Merman_SanitisesControlCharactersAndNormalisesLines()
    {
        var drawn = new FakeMerman("│ x\u001b[31mRED │   \r\n│ ok │\r\n\r\n").Renderer
            .Render("mermaid", "graph TD", 80, unicode: true);

        Assert.Equal("│ x�[31mRED │\n│ ok │", drawn);
    }

    [Fact]
    public void Merman_RendersAndFitsSampleFlowchart_WhenInstalled()
    {
        var merman = MermanRenderer.TryCreate();
        if (merman == null)
            return; // Optional, and not installed in CI.

        const string snowfall = """
            flowchart LR
                A[Snowfall] --> B{More than 30 cm?}
                B -- Yes --> C[Shovel]
                B -- No --> D[Ignore it]
                C --> E[Plough fills driveway end]
                E --> C
            """;

        // Wide enough for the left-right layout (92 columns canonical).
        var wide = merman.Render("mermaid", snowfall, 120, unicode: true);
        Assert.NotNull(wide);
        Assert.Contains("< More than 30 cm? >─┤", wide);

        // Too narrow for either left-right layout; drawn top-down (36 columns).
        var narrow = merman.Render("mermaid", snowfall, 51, unicode: true);
        Assert.NotNull(narrow);
        Assert.All(narrow.Split('\n'), l => Assert.True(l.Length <= 51, l));
        Assert.StartsWith("┌──────────┐", narrow.Split('\n')[0].Trim());

        var ascii = merman.Render("mermaid", "graph TD\nA-->B", 80, unicode: false);
        Assert.NotNull(ascii);
        Assert.Matches(@"^[\x20-\x7E\n]+$", ascii);

        // A parse error exits 1 (mermaid-ascii drew "A-->" as a node instead).
        Assert.Null(merman.Render("mermaid", "graph TD\nA-->", 80, unicode: true));
        Assert.Null(merman.Render("mermaid", "sequenceDiagram\nAlice->>Bob: a message far too long to fit in twenty", 20, unicode: true));
        Assert.Null(merman.Render("mermaid", "not a diagram at all", 80, unicode: true));
    }

    [Fact]
    public void Parse_Diagrams_DefaultsToAuto()
    {
        Assert.Equal(DiagramMode.Auto, new CommandLineParser().Parse(["a.md"]).Diagrams);
    }

    [Theory]
    [InlineData(new[] { "--diagrams=off", "a.md" }, DiagramMode.Off)]
    [InlineData(new[] { "--diagrams", "ON", "a.md" }, DiagramMode.On)]
    public void Parse_Diagrams_Sets(string[] args, DiagramMode expected)
    {
        var options = new CommandLineParser().Parse(args);

        Assert.Equal(expected, options.Diagrams);
        Assert.Equal("a.md", options.FilePath);
        Assert.Empty(options.Errors);
    }

    [Theory]
    [InlineData(new[] { "--diagrams=sometimes", "a.md" }, "sometimes")]
    [InlineData(new[] { "a.md", "--diagrams" }, "requires a value")]
    public void Parse_Diagrams_InvalidOrMissingValue_ReportsError(string[] args, string expected)
    {
        Assert.Contains(new CommandLineParser().Parse(args).Errors, e => e.Contains(expected));
    }
}
