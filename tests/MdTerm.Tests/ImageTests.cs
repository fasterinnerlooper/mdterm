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

    private sealed class FakeImageRenderer(string? picture) : IImageRenderer
    {
        public List<string> Requests { get; } = [];
        public List<ColorSystem> Colors { get; } = [];

        public string? Render(string source, int maxColumns, int maxRows, ColorSystem colors)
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
    }

    [Fact]
    public async Task LinkedImageRenderFails_FallsBackToPlaceholder()
    {
        var output = await RenderHelper.RenderAsync("[![red](a.png)](https://example.ca)", new FakeImageRenderer(null));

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
        var output = await RenderHelper.RenderAsync("![red](a.png)", new FakeImageRenderer(null));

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

        Assert.Equal("pic", fake.Renderer(_dir).Render("a.png", 4, 2, ColorSystem.TrueColor));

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

        var picture = chafa.Render("-dash.png", 4, 2, ColorSystem.TrueColor);

        Assert.NotNull(picture);
        Assert.Contains("\u001b[38;2;", picture);
        // --polite=on: SGR colour codes only, nothing a pager would choke on.
        Assert.Matches(@"^(?:[^\u001b]|\u001b\[[0-9;]*m)*$", picture);

        var eightBit = chafa.Render("-dash.png", 4, 2, ColorSystem.EightBit);
        Assert.NotNull(eightBit);
        Assert.DoesNotContain("38;2;", eightBit);

        Assert.Null(chafa.Render("missing.png", 4, 2, ColorSystem.TrueColor));
        Assert.Null(chafa.Render("https://example.com/a.png", 4, 2, ColorSystem.TrueColor));
    }
}
