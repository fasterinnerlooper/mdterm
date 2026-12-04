namespace MdTerm.Rendering.Images;

public static class ImageSource
{
    /// <summary>
    /// Resolves an <c>img</c> <c>src</c> to an existing local file, relative paths against
    /// <paramref name="baseDirectory"/>. Remote, network-share and data URIs resolve to null:
    /// mdterm makes no network calls, and even <c>File.Exists</c> on a UNC path would.
    /// </summary>
    public static string? ResolveLocalPath(string source, string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(source) || IsNetworkPath(source))
            return null;

        string path;
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri))
        {
            // Covers file: URIs and bare absolute paths ("C:\x.png", and "/x.png" on Unix).
            if (!uri.IsFile || uri.IsUnc)
                return null;
            path = uri.LocalPath;
        }
        else
        {
            // Markdown links are URL-encoded ("my%20image.png") and may carry a query or fragment.
            var end = source.IndexOfAny(['?', '#']);
            var relative = Uri.UnescapeDataString(end < 0 ? source : source[..end]);
            if (relative.Length == 0)
                return null;
            path = Path.Combine(baseDirectory, relative);
        }

        try
        {
            path = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        // GetFullPath can still yield a UNC path (e.g. from "\\?\UNC\host\share").
        return !IsNetworkPath(path) && File.Exists(path) ? path : null;
    }

    // Protocol-relative URLs ("//host/x.png") and UNC paths (two leading backslashes).
    private static bool IsNetworkPath(string path)
        => path.Length >= 2 && path[0] is ('/' or '\\') && path[1] is ('/' or '\\');
}
