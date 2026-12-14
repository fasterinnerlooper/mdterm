using MdTerm.Rendering.Images;
using Spectre.Console;

namespace MdTerm.Tests;

public sealed class ImageTests : IDisposable
{
    // 1x1 opaque red PNG.
    private static readonly byte[] RedPixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==");

    private readonly string _dir = Directory.CreateTempSubdirectory("mdterm-tests-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string WriteImage(string relativePath)
    {
        var path = Path.Combine(_dir, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, RedPixelPng);
        return path;
    }

    private sealed class FakeImageRenderer(ImagePicture? picture) : IImageRenderer
    {
        public FakeImageRenderer(string? text) : this(text == null ? null : new ImagePicture(text)) { }

        public List<string> Requests { get; } = [];
        public List<ColorSystem> Colors { get; } = [];

        public ImagePicture? Render(string source, int maxColumns, int maxRows, ColorSystem colors)
        {
            Requests.Add(source);
            Colors.Add(colors);
            return picture;
        }
    }

    [Fact]
    public void Resolve_RelativeAndEncoded()
    {
        var expected = WriteImage(Path.Combine("img", "my pic.png"));

        Assert.Equal(expected, ImageSource.ResolveLocalPath("img/my%20pic.png", _dir));
        Assert.Equal(expected, ImageSource.ResolveLocalPath("img/my%20pic.png?raw=true#x", _dir));
        Assert.Equal(expected, ImageSource.ResolveLocalPath("./img/../img/my pic.png", _dir));
    }

    [Fact]
    public void Resolve_AbsolutePathAndFileUri()
    {
        var expected = WriteImage("a.png");
        var elsewhere = Path.GetTempPath();

        Assert.Equal(expected, ImageSource.ResolveLocalPath(expected, elsewhere));
        Assert.Equal(expected, ImageSource.ResolveLocalPath(new Uri(expected).AbsoluteUri, elsewhere));
    }

    [Theory]
    [InlineData("https://example.com/a.png")]
    [InlineData("http://example.com/a.png")]
    [InlineData("//example.com/a.png")]
    [InlineData(@"\\example.com\share\a.png")]
    [InlineData("file://example.com/share/a.png")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("missing.png")]
    [InlineData("")]
    public void Resolve_NonLocalOrMissing_ReturnsNull(string source)
    {
        WriteImage("a.png");

        Assert.Null(ImageSource.ResolveLocalPath(source, _dir));
    }

    [Fact]
    public async Task ImageOnlyParagraph_RendersPictureIndented()
    {
        var fake = new FakeImageRenderer("\u001b[31mAB\u001b[0m\r\n\u001b[31mCD\u001b[0m\r\n");

        var output = await RenderHelper.RenderAsync("before\n\n![red](a.png)\n\nafter", fake);
        var lines = RenderHelper.Lines(output);

        Assert.Equal(["a.png"], fake.Requests);
        Assert.Contains("  \u001b[31mAB\u001b[0m", lines);
        Assert.Contains("  \u001b[31mCD\u001b[0m", lines);
        Assert.DoesNotContain("[image", output);
        Assert.True(Array.FindIndex(lines, l => l.Contains("AB")) < Array.FindIndex(lines, l => l.Contains("after")));
    }

    [Fact]
    public async Task LinkedImageParagraph_RendersPictureThenLinkTarget()
    {
        var fake = new FakeImageRenderer("\u001b[31mAB\u001b[0m\n");

        var output = await RenderHelper.RenderAsync("[![red](a.png)](https://example.ca)\n\nafter", fake);
        var lines = RenderHelper.Lines(output);

        Assert.Equal(["a.png"], fake.Requests);
        Assert.Contains("  \u001b[31mAB\u001b[0m", lines);
        Assert.DoesNotContain("[image", output);
        var picture = Array.FindIndex(lines, l => l.Contains("AB"));
        var link = Array.FindIndex(lines, l => l.Contains("https://example.ca"));
        Assert.True(picture >= 0 && link > picture && link < Array.FindIndex(lines, l => l.Contains("after")));
        Assert.Matches(@"^  [↑^] red · links to https://example\.ca$", lines[link]);
    }

    [Theory]
    [InlineData("![A red square](a.png)", "A red square")]
    [InlineData("![](a.png \"From the title\")", "From the title")]
    [InlineData("![Alt wins](a.png \"title\")", "Alt wins")]
    [InlineData("![two\nlines](a.png)", "two lines")]
    [InlineData("[![](a.png)](https://example.ca)", "image links to https://example.ca")]
    [InlineData("[![A red square](a.png)](https://example.ca)", "A red square · links to https://example.ca")]
    public async Task DrawnPicture_CaptionUnderneath(string markdown, string expected)
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync(markdown, new FakeImageRenderer("AB\n")));

        var picture = Array.FindIndex(lines, l => l.Contains("AB"));
        Assert.Matches(@"^  [↑^] " + System.Text.RegularExpressions.Regex.Escape(expected) + "$", lines[picture + 1]);
    }

    [Fact]
    public async Task DrawnPicture_NoAltTitleOrLink_NoCaption()
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync("![](a.png)\n\nafter", new FakeImageRenderer("AB\n")));

        Assert.DoesNotContain(lines, l => l.Contains('↑') || l.Contains('^'));
    }

    [Fact]
    public async Task AltWithMarkupCharacters_ShownLiterally()
    {
        var output = await RenderHelper.RenderAsync("![a [b] c](a.png)", new FakeImageRenderer("AB\n"));

        Assert.Contains("a [b] c", output);
    }

    [Fact]
    public async Task TwoImagesInOneLink_EachCaptioned()
    {
        var lines = RenderHelper.Lines(await RenderHelper.RenderAsync("[![one](a.png)![two](b.png)](https://example.ca)", new FakeImageRenderer("AB\n")));

        Assert.Contains(lines, l => l.EndsWith("one · links to https://example.ca", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.EndsWith("two · links to https://example.ca", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LinkedImageCaption_OnlyTargetIsHyperlinked()
    {
        var output = await RenderHelper.RenderAsync("[![red](a.png)](https://example.ca)", new FakeImageRenderer("AB\n"), ansi: true);
        var caption = Assert.Single(RenderHelper.Lines(output), l => l.Contains("links to"));

        // OSC 8 opens after the label, so only the URL is clickable.
        var label = caption.IndexOf("links to", StringComparison.Ordinal);
        var osc = caption.IndexOf("\u001b]8;", StringComparison.Ordinal);
        Assert.True(osc > label, caption);
        Assert.Contains("https://example.ca", caption[osc..]);
    }

    [Fact]
    public async Task LinkedImageCaption_UnsafeTargetShownButNotClickable()
    {
        var output = await RenderHelper.RenderAsync("[![red](a.png)](javascript:alert(1))", new FakeImageRenderer("AB\n"), ansi: true);
        var caption = Assert.Single(RenderHelper.Lines(output), l => l.Contains("links to"));

        Assert.Contains("javascript:alert(1)", caption);
        Assert.DoesNotContain("\u001b]8;", caption);
    }

    [Fact]
    public async Task LinkedImageRenderFails_FallsBackToPlaceholder()
    {
        var output = await RenderHelper.RenderAsync("[![red](a.png)](https://example.ca)", new FakeImageRenderer((string?)null));

        Assert.Contains("[image: red]", output);
    }

    [Fact]
    public async Task LinkWithTextAndImage_StaysPlaceholder()
    {
        var fake = new FakeImageRenderer("PICTURE");

        var output = await RenderHelper.RenderAsync("[logo ![red](a.png)](https://example.ca)", fake);

        Assert.Empty(fake.Requests);
        Assert.Contains("[image: red]", output);
    }

    [Fact]
    public async Task ImageMixedWithText_StaysPlaceholder()
    {
        var fake = new FakeImageRenderer("PICTURE");

        var output = await RenderHelper.RenderAsync("see ![red](a.png) here", fake);

        Assert.Empty(fake.Requests);
        Assert.Contains("[image: red]", output);
    }

    [Fact]
    public async Task ImageRenderFails_FallsBackToPlaceholder()
    {
        var output = await RenderHelper.RenderAsync("![red](a.png)", new FakeImageRenderer((string?)null));

        Assert.Contains("[image: red]", output);
    }

    [Fact]
    public async Task NoImageRenderer_KeepsPlaceholder()
    {
        var output = await RenderHelper.RenderAsync("![red](a.png)");

        Assert.Contains("[image: red]", output);
    }

    /// <summary>Stands in for chafa: records each call and answers from <c>respond</c>.</summary>
    private sealed class FakeChafa(Func<string[], string?> respond)
    {
        public const string ToolPath = @"C:\tools\chafa.exe";

        public List<(string[] Args, byte[]? Stdin)> Calls { get; } = [];

        public ChafaImageRenderer Renderer(string baseDirectory, TextWriter? diagnostics = null) =>
            new((args, stdin) =>
            {
                var list = args.ToArray();
                Calls.Add((list, stdin));
                return respond(list);
            }, ToolPath, baseDirectory, diagnostics);
    }

    [Fact]
    public void Chafa_IncompatibleBuild_WarnsOnceAndShowsPlaceholders()
    {
        WriteImage("a.png");
        WriteImage("b.png");
        var diagnostics = new StringWriter();
        var chafa = new FakeChafa(args => args is ["--version"] ? "Chafa version 1.8.0" : null)
            .Renderer(_dir, diagnostics);

        Assert.Null(chafa.Render("a.png", 4, 2, ColorSystem.TrueColor));
        Assert.Null(chafa.Render("b.png", 4, 2, ColorSystem.TrueColor));

        var line = Assert.Single(diagnostics.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("chafa 1.8.0", line);
        Assert.Contains(FakeChafa.ToolPath, line);
        Assert.Contains("showing image placeholders", line);
        Assert.Contains("winget install hpjansson.Chafa", line);
    }

    [Fact]
    public void Chafa_ProbePasses_RendersWithoutVersionCall()
    {
        WriteImage("a.png");
        var fake = new FakeChafa(_ => "pic");

        Assert.Equal("pic", fake.Renderer(_dir).Render("a.png", 4, 2, ColorSystem.TrueColor)?.Text);

        Assert.Equal(2, fake.Calls.Count);
        Assert.Equal(ChafaImageRenderer.ProbeImage, fake.Calls[0].Stdin);
        Assert.Equal(ChafaImageRenderer.Arguments(4, 2, ColorSystem.TrueColor), fake.Calls[0].Args);
        Assert.DoesNotContain(fake.Calls, c => c.Args.Contains("--version"));
    }

    [Fact]
    public void Chafa_NoLocalImage_NeverProbes()
    {
        var fake = new FakeChafa(_ => "pic");
        var chafa = fake.Renderer(_dir);

        Assert.Null(chafa.Render("https://example.com/a.png", 4, 2, ColorSystem.TrueColor));
        Assert.Null(chafa.Render("missing.png", 4, 2, ColorSystem.TrueColor));

        Assert.Empty(fake.Calls);
    }

    [Theory]
    [InlineData(ColorSystem.TrueColor, "full")]
    [InlineData(ColorSystem.EightBit, "256")]
    [InlineData(ColorSystem.Standard, "16")]
    [InlineData(ColorSystem.Legacy, "8")]
    [InlineData(ColorSystem.NoColors, "none")]
    public void Chafa_ColorMode_FollowsTerminal(ColorSystem colors, string expected)
    {
        Assert.Equal(expected, ChafaImageRenderer.ColorMode(colors));
    }

    [Fact]
    public void Chafa_RendersLocalPng_WhenInstalled()
    {
        var chafa = ChafaImageRenderer.TryCreate(_dir);
        if (chafa == null)
        {
            // chafa is optional locally. CI sets MDTERM_REQUIRE_CHAFA where it installs chafa,
            // so this test can't pass vacuously there.
            Assert.Null(Environment.GetEnvironmentVariable("MDTERM_REQUIRE_CHAFA"));
            return;
        }

        WriteImage("-dash.png");

        var picture = chafa.Render("-dash.png", 4, 2, ColorSystem.TrueColor)?.Text;

        Assert.NotNull(picture);
        Assert.Contains("\u001b[38;2;", picture);
        // --polite=on: SGR colour codes only, nothing a pager would choke on.
        Assert.Matches(@"^(?:[^\u001b]|\u001b\[[0-9;]*m)*$", picture);

        var eightBit = chafa.Render("-dash.png", 4, 2, ColorSystem.EightBit)?.Text;
        Assert.NotNull(eightBit);
        Assert.DoesNotContain("38;2;", eightBit);

        Assert.Null(chafa.Render("missing.png", 4, 2, ColorSystem.TrueColor));
        Assert.Null(chafa.Render("https://example.com/a.png", 4, 2, ColorSystem.TrueColor));
    }

    // ---- Native terminal image protocols ----

    private static Func<string, string?> Env(params string[] pairs)
    {
        var map = new Dictionary<string, string>();
        for (var i = 0; i < pairs.Length; i += 2)
            map[pairs[i]] = pairs[i + 1];
        return name => map.GetValueOrDefault(name);
    }

    [Theory]
    [InlineData(ImageProtocol.Kitty, "KITTY_WINDOW_ID", "1")]
    [InlineData(ImageProtocol.Kitty, "TERM", "xterm-kitty")]
    [InlineData(ImageProtocol.Kitty, "TERM", "xterm-ghostty")]
    [InlineData(ImageProtocol.Kitty, "TERM_PROGRAM", "ghostty")]
    [InlineData(ImageProtocol.ITerm, "TERM_PROGRAM", "iTerm.app")]
    [InlineData(ImageProtocol.ITerm, "TERM_PROGRAM", "WezTerm")]
    [InlineData(ImageProtocol.Sixel, "WT_SESSION", "3f2d4e1a-0000-0000-0000-000000000000")]
    [InlineData(ImageProtocol.None, "TERM", "xterm-256color")]
    [InlineData(ImageProtocol.None, "TERM_PROGRAM", "vscode")]
    [InlineData(ImageProtocol.None, "TERM_PROGRAM", "Apple_Terminal")]
    public void Detect_FromTerminalEnvironment(ImageProtocol expected, string name, string value)
    {
        Assert.Equal(expected, ImageProtocolDetector.Detect(Env(name, value)));
    }

    [Fact]
    public void Detect_NothingSet_None()
    {
        Assert.Equal(ImageProtocol.None, ImageProtocolDetector.Detect(Env()));
    }

    [Theory]
    [InlineData("TMUX", "/tmp/tmux-1000/default,1234,0")]
    [InlineData("STY", "1234.pts-0.host")]
    [InlineData("TERM", "screen-256color")]
    [InlineData("TERM", "tmux-256color")]
    public void Detect_InsideMultiplexer_None_EvenWhenOuterTerminalLeaks(string name, string value)
    {
        // tmux and screen pass the outer terminal's environment through, but drop or mangle graphics
        // sequences unless passthrough is configured: chafa's symbols are the safe choice.
        Assert.Equal(ImageProtocol.None,
            ImageProtocolDetector.Detect(Env(name, value, "KITTY_WINDOW_ID", "1", "TERM_PROGRAM", "iTerm.app")));
    }

    [Fact]
    public void Detect_WezTermInsideWindowsTerminal_PrefersTermProgram()
    {
        // WT_SESSION leaks into terminals launched from Windows Terminal; TERM_PROGRAM names the real one.
        Assert.Equal(ImageProtocol.ITerm, ImageProtocolDetector.Detect(Env("WT_SESSION", "x", "TERM_PROGRAM", "WezTerm")));
    }

    [Theory]
    [InlineData("kitty", ImageProtocol.Kitty)]
    [InlineData("ITERM", ImageProtocol.ITerm)]
    [InlineData("iterm2", ImageProtocol.ITerm)]
    [InlineData("sixel", ImageProtocol.Sixel)]
    [InlineData("chafa", ImageProtocol.None)]
    public void Detect_OverrideWins(string value, ImageProtocol expected)
    {
        var env = Env(ImageProtocolDetector.OverrideVariable, value, "WT_SESSION", "x", "TMUX", "t");

        Assert.Equal(expected, ImageProtocolDetector.Detect(env));
    }

    [Fact]
    public void Detect_UnknownOverride_WarnsAndDetects()
    {
        var diagnostics = new StringWriter();

        var protocol = ImageProtocolDetector.Detect(Env(ImageProtocolDetector.OverrideVariable, "png", "WT_SESSION", "x"), diagnostics);

        Assert.Equal(ImageProtocol.Sixel, protocol);
        Assert.Contains("MDTERM_IMAGE_PROTOCOL", diagnostics.ToString());
        Assert.Contains("png", diagnostics.ToString());
    }

    [Theory]
    [InlineData("auto")]
    [InlineData("")]
    public void Detect_AutoOverride_Detects(string value)
    {
        Assert.Equal(ImageProtocol.Kitty, ImageProtocolDetector.Detect(Env(ImageProtocolDetector.OverrideVariable, value, "TERM", "xterm-kitty")));
    }

    [Theory]
    // Small images keep their natural size (10x20 px cells), never upscaled.
    [InlineData(1, 1, 80, 24, 1, 1, 1, 1)]
    [InlineData(100, 40, 80, 24, 10, 2, 100, 40)]
    // Wide image: width-bound.
    [InlineData(1600, 400, 80, 24, 80, 10, 800, 200)]
    // Tall image: height-bound.
    [InlineData(400, 1600, 80, 24, 12, 24, 120, 480)]
    // Partial cells round up so the reserved block always covers the picture.
    [InlineData(105, 41, 80, 24, 11, 3, 105, 41)]
    public void Fit_ScalesIntoCellBox(int w, int h, int maxCols, int maxRows, int cols, int rows, int pw, int ph)
    {
        var fit = ImageGeometry.Fit(w, h, maxCols, maxRows);

        Assert.Equal((cols, rows, pw, ph), (fit.Columns, fit.Rows, fit.PixelWidth, fit.PixelHeight));
    }

    [Fact]
    public void Kitty_SmallPng_SingleChunkWithPlacement()
    {
        var output = KittyEncoder.EncodePng(RedPixelPng, columns: 3, rows: 2);

        // a=T transmit+display, f=100 PNG, c/r cell box, C=1 keep cursor, q=2 no replies on stdin.
        Assert.Equal($"\u001b_Ga=T,f=100,c=3,r=2,C=1,q=2;{Convert.ToBase64String(RedPixelPng)}\u001b\\", output);
    }

    [Fact]
    public void Kitty_LargePayload_ChunkedAt4096()
    {
        var payload = new byte[10_000];
        new Random(1).NextBytes(payload);

        var output = KittyEncoder.EncodePng(payload, columns: 10, rows: 5);
        var chunks = System.Text.RegularExpressions.Regex.Matches(output, "\u001b_G([^;]*);([^\u001b]*)\u001b\\\\");

        Assert.Equal(output.Length, chunks.Sum(m => m.Length));
        Assert.Equal(4, chunks.Count); // 13,336 base64 chars
        Assert.Equal("a=T,f=100,c=10,r=5,C=1,q=2,m=1", chunks[0].Groups[1].Value);
        Assert.Equal("m=1", chunks[1].Groups[1].Value);
        Assert.Equal("m=1", chunks[2].Groups[1].Value);
        Assert.Equal("m=0", chunks[3].Groups[1].Value);
        Assert.All(chunks.Take(3), m => Assert.Equal(4096, m.Groups[2].Length));
        Assert.Equal(payload, Convert.FromBase64String(string.Concat(chunks.Select(m => m.Groups[2].Value))));
    }

    [Fact]
    public void Kitty_Rgba_ZlibCompressedWithPixelSize()
    {
        var rgba = new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 };

        var output = KittyEncoder.EncodeRgba(rgba, width: 2, height: 1, columns: 1, rows: 1);
        var match = System.Text.RegularExpressions.Regex.Match(output, "^\u001b_Ga=T,f=32,s=2,v=1,o=z,c=1,r=1,C=1,q=2;([A-Za-z0-9+/=]+)\u001b\\\\$");

        Assert.True(match.Success, output);
        using var inflate = new System.IO.Compression.ZLibStream(
            new MemoryStream(Convert.FromBase64String(match.Groups[1].Value)), System.IO.Compression.CompressionMode.Decompress);
        var roundTrip = new MemoryStream();
        inflate.CopyTo(roundTrip);
        Assert.Equal(rgba, roundTrip.ToArray());
    }

    [Fact]
    public void ITerm_InlineFileInCellBox()
    {
        var output = ITermEncoder.Encode(RedPixelPng, columns: 3, rows: 2);

        Assert.Equal(
            $"\u001b]1337;File=inline=1;size={RedPixelPng.Length};width=3;height=2;preserveAspectRatio=1;doNotMoveCursor=1:"
            + Convert.ToBase64String(RedPixelPng) + "\u0007",
            output);
    }

    [Fact]
    public void Sixel_OnePixel_RasterAttributesPaletteAndBand()
    {
        var output = SixelEncoder.Encode([255, 0, 0, 255], width: 1, height: 1);

        // P2=1: unset pixels stay transparent. "1;1 fixes square pixels; red is cube entry 5*36 = 180.
        Assert.Equal("\u001bP0;1;0q\"1;1;1;1#180;2;100;0;0#180@\u001b\\", output);
    }

    [Fact]
    public void Sixel_RunLengthAndTransparency()
    {
        // 6 px wide, 1 px tall: four white, one transparent, one white.
        byte[] rgba =
        [
            255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
            0, 0, 0, 0, 255, 255, 255, 255
        ];

        var output = SixelEncoder.Encode(rgba, width: 6, height: 1);

        Assert.EndsWith("#215!4@?@\u001b\\", output);
    }

    [Fact]
    public void Sixel_SecondBand_StartsWithGraphicsNewLine()
    {
        var rgba = Enumerable.Repeat<byte>(255, 1 * 7 * 4).ToArray(); // 1x7 white: two bands

        var output = SixelEncoder.Encode(rgba, width: 1, height: 7);

        Assert.EndsWith("#215~-#215@\u001b\\", output);
    }

    [Fact]
    public void Scale_AreaAveragesDownsample()
    {
        // 2x1 black + white -> 1x1 mid grey.
        byte[] rgba = [0, 0, 0, 255, 255, 255, 255, 255];

        var scaled = ImageScaler.Resize(rgba, 2, 1, 1, 1);

        Assert.Equal(new byte[] { 128, 128, 128, 255 }, scaled);
    }

    private NativeImageRenderer Native(ImageProtocol protocol, IImageRenderer? fallback = null, int? terminalRows = null)
        => new(protocol, _dir, fallback, () => terminalRows);

    [Theory]
    [InlineData(ImageProtocol.Kitty, "\u001b_Ga=T,f=100,c=1,r=1,")]
    [InlineData(ImageProtocol.ITerm, "\u001b]1337;File=inline=1;")]
    [InlineData(ImageProtocol.Sixel, "\u001bP0;1;0q\"1;1;1;1")]
    public void Native_LocalPng_ReservesRows(ImageProtocol protocol, string prefix)
    {
        WriteImage("a.png");
        var native = Native(protocol);

        var picture = native.Render("a.png", 80, 24, ColorSystem.TrueColor);

        Assert.NotNull(picture);
        Assert.StartsWith(prefix, picture.Text);
        Assert.Equal(1, picture.ReservedRows);
        Assert.True(native.DrewNative);
    }

    [Fact]
    public void Native_OutputCarriesOnlyFileBytes_NeverDocumentText()
    {
        WriteImage("a.png");

        foreach (var protocol in new[] { ImageProtocol.Kitty, ImageProtocol.ITerm, ImageProtocol.Sixel })
        {
            var text = Native(protocol).Render("a.png", 80, 24, ColorSystem.TrueColor)!.Text;

            // Escape introducers/terminators plus base64, digits and sixel data only: no path, no alt text.
            Assert.DoesNotContain("a.png", text);
            Assert.Matches(@"^[\u001b\u0007\x20-\x7e]*$", text);
        }
    }

    [Fact]
    public void Native_RemoteOrMissing_DelegatesToFallback()
    {
        var fallback = new FakeImageRenderer("CHAFA");
        var native = Native(ImageProtocol.Kitty, fallback);

        Assert.Equal("CHAFA", native.Render("https://example.com/a.png", 80, 24, ColorSystem.TrueColor)?.Text);
        Assert.Equal("CHAFA", native.Render("missing.png", 80, 24, ColorSystem.TrueColor)?.Text);
        Assert.False(native.DrewNative);
    }

    [Fact]
    public void Native_UndecodableFile_DelegatesToFallback()
    {
        File.WriteAllText(Path.Combine(_dir, "vector.svg"), "<svg xmlns='http://www.w3.org/2000/svg'/>");
        var fallback = new FakeImageRenderer("CHAFA");

        var picture = Native(ImageProtocol.Sixel, fallback).Render("vector.svg", 80, 24, ColorSystem.TrueColor);

        Assert.Equal("CHAFA", picture?.Text);
        Assert.Equal(0, picture?.ReservedRows);
    }

    [Fact]
    public void Native_NoFallback_ReturnsNullForPlaceholder()
    {
        Assert.Null(Native(ImageProtocol.Kitty).Render("missing.png", 80, 24, ColorSystem.TrueColor));
    }

    [Fact]
    public void Native_ClampsRowsToTerminalHeight()
    {
        File.WriteAllBytes(Path.Combine(_dir, "tall.png"), TallPng(width: 10, height: 1000));

        var picture = Native(ImageProtocol.ITerm, terminalRows: 10).Render("tall.png", 80, 24, ColorSystem.TrueColor);

        // One row kept free so reserving the block never scrolls the line above it off screen.
        Assert.Equal(9, picture?.ReservedRows);
    }

    /// <summary>A valid, fully transparent RGBA PNG of the given size.</summary>
    private static byte[] TallPng(int width, int height)
    {
        var ihdr = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA

        var raw = new byte[height * (1 + width * 4)]; // filter byte 0 + zeroed pixels per row
        var idat = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(idat, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            z.Write(raw);

        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", idat.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();

        static void WriteChunk(Stream s, string type, byte[] data)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            Span<byte> word = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
            s.Write(word);
            s.Write(body);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(word, Crc32(body));
            s.Write(word);
        }

        static uint Crc32(byte[] bytes)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var b in bytes)
            {
                crc ^= b;
                for (var k = 0; k < 8; k++)
                    crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
            return ~crc;
        }
    }

    [Fact]
    public async Task NativePicture_ReservesBlockThenDrawsInPlace()
    {
        var fake = new FakeImageRenderer(new ImagePicture("<IMG>", ReservedRows: 3));

        var output = await RenderHelper.RenderAsync("before\n\n![red](a.png)\n\nafter", fake);

        // Scroll room for 3 rows, climb back, draw with cursor saved, return below the block.
        Assert.Contains("\n\n\n\u001b[3A  \u001b7<IMG>\u001b8\u001b[3B\r  ↑ red", output.Replace("\r\n", "\n"));
    }

    // ---- Cell size ----

    [Fact]
    public void Fit_UsesGivenCellSize()
    {
        // 9x18 cells: a 180x90 image is 20x5 cells, drawn at its own pixel size.
        var fit = ImageGeometry.Fit(180, 90, 80, 24, new CellSize(9, 18));

        Assert.Equal(new ImageFit(20, 5, 180, 90), fit);
    }

    [Fact]
    public void Fit_SmallerCells_NeverOverflowBlock()
    {
        foreach (var cell in new[] { new CellSize(7, 14), new CellSize(9, 17), new CellSize(12, 24) })
        {
            var fit = ImageGeometry.Fit(1000, 700, 78, 24, cell);

            Assert.True(fit.PixelWidth <= fit.Columns * cell.Width, $"{cell}: {fit}");
            Assert.True(fit.PixelHeight <= fit.Rows * cell.Height, $"{cell}: {fit}");
        }
    }

    [Theory]
    // The tty reports the window in pixels: cells are its share of each.
    [InlineData(ImageProtocol.Sixel, false, 100, 30, 900, 510, 9, 17)]
    [InlineData(ImageProtocol.Kitty, false, 80, 24, 880, 528, 11, 22)]
    // Windows Terminal draws Sixel on a virtual 10x20 cell whatever its font.
    [InlineData(ImageProtocol.Sixel, true, 100, 30, 900, 510, 10, 20)]
    // No pixel size (ConPTY, a plain pty): Sixel errs small so it can't spill, others keep 10x20.
    [InlineData(ImageProtocol.Sixel, false, 100, 30, 0, 0, 8, 16)]
    [InlineData(ImageProtocol.ITerm, false, 100, 30, 0, 0, 10, 20)]
    [InlineData(ImageProtocol.Sixel, false, 0, 0, 900, 510, 8, 16)]
    public void CellSize_Resolve(ImageProtocol protocol, bool windowsTerminal, int cols, int rows, int xPixels, int yPixels, int width, int height)
    {
        var size = TerminalCellSize.Resolve(protocol, windowsTerminal, new TerminalWindow(cols, rows, xPixels, yPixels));

        Assert.Equal(new CellSize(width, height), size);
    }

    [Fact]
    public void CellSize_NoWindow_FallsBack()
    {
        Assert.Equal(new CellSize(8, 16), TerminalCellSize.Resolve(ImageProtocol.Sixel, false, null));
        Assert.Equal(CellSize.Default, TerminalCellSize.Resolve(ImageProtocol.Kitty, false, null));
    }

    [Fact]
    public void Native_Sixel_DrawsAtTerminalCellSize()
    {
        File.WriteAllBytes(Path.Combine(_dir, "wide.png"), TallPng(width: 200, height: 100));
        var native = new NativeImageRenderer(ImageProtocol.Sixel, _dir, null, () => null, new CellSize(8, 16));

        var picture = native.Render("wide.png", 80, 24, ColorSystem.TrueColor);

        // 200x100 px on 8x16 cells: 25 columns, 7 rows (100/16 rounded up).
        Assert.StartsWith("\u001bP0;1;0q\"1;1;200;100", picture?.Text);
        Assert.Equal(7, picture?.ReservedRows);
    }

    // ---- Windows Terminal found by its console host window ----

    private static ImageProtocol DetectWithHost(WindowsTerminalHost? host, out int probeCalls, params string[] env)
    {
        var calls = 0;
        var protocol = ImageProtocolDetector.Detect(Env(env), null, () => { calls++; return host; });
        probeCalls = calls;
        return protocol;
    }

    [Fact]
    public void Detect_DefaultTerminalApp_NoWtSession_FoundByHostWindow()
    {
        // Windows Terminal as the default terminal application leaves WT_SESSION unset in the shell.
        Assert.Equal(ImageProtocol.Sixel, DetectWithHost(new WindowsTerminalHost(new Version(1, 25)), out _));
    }

    [Fact]
    public void Detect_HostWindowIsOldWindowsTerminal_None()
    {
        Assert.Equal(ImageProtocol.None, DetectWithHost(new WindowsTerminalHost(new Version(1, 21)), out _));
        // The version applies when WT_SESSION says it's Windows Terminal too.
        Assert.Equal(ImageProtocol.None, DetectWithHost(new WindowsTerminalHost(new Version(1, 21)), out _, "WT_SESSION", "x"));
    }

    [Fact]
    public void Detect_HostWindowVersionUnreadable_AssumesCurrentWindowsTerminal()
    {
        Assert.Equal(ImageProtocol.Sixel, DetectWithHost(new WindowsTerminalHost(null), out _));
    }

    [Fact]
    public void Detect_NoHostWindow_None_ButWtSessionStillTrusted()
    {
        Assert.Equal(ImageProtocol.None, DetectWithHost(null, out _));
        Assert.Equal(ImageProtocol.Sixel, DetectWithHost(null, out _, "WT_SESSION", "x"));
    }

    [Theory]
    [InlineData("KITTY_WINDOW_ID", "1")]
    [InlineData("TERM", "xterm-kitty")]
    [InlineData("TERM_PROGRAM", "WezTerm")]
    [InlineData("TERM_PROGRAM", "vscode")]
    [InlineData("TMUX", "/tmp/tmux,1,0")]
    [InlineData(ImageProtocolDetector.OverrideVariable, "kitty")]
    public void Detect_ProbeSkippedWhenEnvironmentAlreadyDecides(string name, string value)
    {
        DetectWithHost(new WindowsTerminalHost(new Version(1, 25)), out var calls, name, value);

        Assert.Equal(0, calls);
    }

    [Fact]
    public void Detect_ProbeCalledOnceAtMost()
    {
        DetectWithHost(new WindowsTerminalHost(new Version(1, 25)), out var calls, "WT_SESSION", "x");

        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(1, 22, true)]
    [InlineData(1, 25, true)]
    [InlineData(2, 0, true)]
    [InlineData(1, 21, false)]
    [InlineData(0, 9, false)]
    public void WindowsTerminalHost_SixelFromVersion(int major, int minor, bool supported)
    {
        Assert.Equal(supported, new WindowsTerminalHost(new Version(major, minor)).SupportsSixel);
    }

    [Fact]
    public void Native_UsesTerminalHeightNotTheDefaultCap()
    {
        File.WriteAllBytes(Path.Combine(_dir, "tall.png"), TallPng(width: 10, height: 1000));

        var picture = Native(ImageProtocol.ITerm, terminalRows: 60).Render("tall.png", 80, 24, ColorSystem.TrueColor);

        // 1000 px at 20 px a row is 50 rows: more than the chafa path's 24, less than the 55 the screen allows.
        Assert.Equal(50, picture?.ReservedRows);
    }

    [Theory]
    [InlineData(30, 25)]  // 30-row window: the 24-row cap is within height - 5, so height - 5 = 25 wins
    [InlineData(40, 35)]
    [InlineData(100, 50)] // the picture itself is only 50 rows
    [InlineData(10, 9)]   // small windows keep the old clamp: height - 1
    public void Native_LeavesRoomBelowTheBlock(int terminalRows, int expectedRows)
    {
        File.WriteAllBytes(Path.Combine(_dir, "tall.png"), TallPng(width: 10, height: 1000));

        var picture = Native(ImageProtocol.ITerm, terminalRows: terminalRows).Render("tall.png", 80, 24, ColorSystem.TrueColor);

        Assert.Equal(expectedRows, picture?.ReservedRows);
    }
}
