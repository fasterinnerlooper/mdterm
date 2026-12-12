using System.Text;
using MdTerm.Models;

namespace MdTerm.Cli;

/// <summary>Where the document comes from: a file, or stdin for pipelines.</summary>
public static class DocumentInput
{
    public const string StdinDisplayName = "<stdin>";

    /// <summary>
    /// <c>-</c> always reads stdin. With no file, stdin is read only when it is redirected, so a bare
    /// <c>mdterm</c> on a terminal shows usage instead of waiting for input.
    /// </summary>
    public static bool UsesStdin(CliOptions options, bool inputRedirected) =>
        options.ReadStdin || (options.FilePath == null && inputRedirected);

    /// <summary>
    /// Decodes as UTF-8 whatever the console code page is, dropping a UTF-8 BOM. Other BOMs are not
    /// sniffed: they decode to U+FFFD like any other invalid UTF-8.
    /// </summary>
    public static async Task<string> ReadAsync(Stream stream)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            detectEncodingFromByteOrderMarks: false);
        var text = await reader.ReadToEndAsync();
        return text.Length > 0 && text[0] == '\uFEFF' ? text[1..] : text;
    }
}
