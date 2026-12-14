using System.Globalization;
using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using Markdig;
using MdTerm.Models;

namespace MdTerm.Parsing;

public sealed class HtmlMarkdownParser : IMarkdownParser
{
    private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseEmojiAndSmiley()
        // Not part of UseAdvancedExtensions; without it front matter renders as an <hr> plus a setext <h2>.
        .UseYamlFrontMatter()
        .Build();

    public async Task<ParsedDocument> ParseAsync(string markdown)
    {
        string html;
        try
        {
            html = Markdown.ToHtml(markdown, _pipeline);
        }
        catch (ArgumentException ex)
        {
            // Markdig rejects pathologically nested input (its depth limit) with ArgumentException.
            throw new MarkdownParseException(ex.Message, ex);
        }

        // Configuration.Default has no loader or scripting: raw HTML in the markdown fetches
        // and executes nothing. Keep it that way.
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(req => req.Content(html));

        // Must precede sanitising: decoding can produce control characters.
        DecodeRawTextElements(document);

        // Before the TOC is built, so heading text is clean everywhere it is used.
        ControlCharacterSanitizer.Sanitize(document);

        var toc = BuildTableOfContents(document);

        return new ParsedDocument
        {
            Document = document,
            TableOfContents = toc
        };
    }

    /// <summary>
    /// Markdig entity-escapes the text between inline raw HTML tags, but HTML parsers don't decode
    /// entities inside these elements, so <c>&lt;script&gt;"x"&lt;/script&gt;</c> would show as <c>&amp;quot;x&amp;quot;</c>.
    /// </summary>
    private static void DecodeRawTextElements(IDocument document)
    {
        foreach (var text in document.QuerySelectorAll("script, style, xmp, iframe, noembed, noframes")
                     .SelectMany(el => el.ChildNodes.OfType<IText>()))
        {
            text.Data = WebUtility.HtmlDecode(text.Data);
        }
    }

    private static IReadOnlyList<TocEntry> BuildTableOfContents(IDocument document)
    {
        var headings = document.QuerySelectorAll("h1, h2, h3, h4, h5, h6")
            .OfType<IElement>()
            .ToList();

        var toc = new List<TocEntry>();
        var counters = new int[6];

        foreach (var h in headings)
        {
            var level = int.Parse(h.TagName.AsSpan(1), CultureInfo.InvariantCulture) - 1;
            counters[level]++;
            for (int i = level + 1; i < counters.Length; i++)
                counters[i] = 0;

            var anchor = string.Join(".", counters.Take(level + 1).Where(c => c > 0));
            h.SetAttribute("id", anchor);

            toc.Add(new TocEntry
            {
                Anchor = anchor,
                Text = h.TextContent
            });
        }

        return toc;
    }
}
