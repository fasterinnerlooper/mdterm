using MdTerm.Parsing;

namespace MdTerm.Tests;

public class ParserTests
{
    [Fact]
    public async Task Toc_NumbersHierarchically()
    {
        var parsed = await new HtmlMarkdownParser().ParseAsync("# A\n## B\n## C\n# D");

        Assert.Equal(["1", "1.1", "1.2", "2"], parsed.TableOfContents.Select(e => e.Anchor));
    }
}
