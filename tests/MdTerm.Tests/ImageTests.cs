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

    [Theory]
    [InlineData("Chafa version 1.18.2\n\nLoaders: PNG", "1.18.2")]
    [InlineData("Chafa version 1.8.0", "1.8.0")]
    [InlineData("chafa: unknown option", null)]
    [InlineData(null, null)]
    public void Chafa_ParseVersion(string? output, string? expected)
    {
        Assert.Equal(expected == null ? null : Version.Parse(expected), ChafaImageRenderer.ParseVersion(output));
    }

    [Fact]
    public void Chafa_VersionGate_RejectsUbuntu2204Build()
    {
        // Ubuntu 22.04 ships 1.8.0 (no --polite); 24.04 ships 1.14.0.
        Assert.True(ChafaImageRenderer.ParseVersion("Chafa version 1.8.0") < ChafaImageRenderer.MinimumVersion);
        Assert.True(ChafaImageRenderer.ParseVersion("Chafa version 1.14.0") >= ChafaImageRenderer.MinimumVersion);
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
