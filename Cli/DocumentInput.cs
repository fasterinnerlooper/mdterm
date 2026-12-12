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
    /// Decodes like <see cref="File.ReadAllText(string)"/>, whatever the console code page is: UTF-8 unless
    /// a byte order mark says otherwise.
    /// </summary>
    public static async Task<string> ReadAsync(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}
