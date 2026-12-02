using MdTerm.Rendering.Images;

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

        public string? Render(string source, int maxColumns, int maxRows)
        {
            Requests.Add(source);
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

    [Fact]
    public void Chafa_RendersLocalPng_WhenInstalled()
    {
        var chafa = ChafaImageRenderer.TryCreate(_dir);
        if (chafa == null)
            return; // chafa is optional; nothing to exercise on machines without it.

        WriteImage("-dash.png");

        var picture = chafa.Render("-dash.png", 4, 2);

        Assert.NotNull(picture);
        Assert.Contains("\u001b[", picture);
        // --polite=on: SGR colour codes only, nothing a pager would choke on.
        Assert.Matches(@"^(?:[^\u001b]|\u001b\[[0-9;]*m)*$", picture);
        Assert.Null(chafa.Render("missing.png", 4, 2));
        Assert.Null(chafa.Render("https://example.com/a.png", 4, 2));
    }
}
