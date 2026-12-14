namespace MdTerm.Rendering.Images;

/// <summary>iTerm2 inline images: https://iterm2.com/documentation-images.html</summary>
public static class ITermEncoder
{
    /// <summary>
    /// Sends the file bytes as they are; the terminal decodes them and fits them into the cell box
    /// keeping their aspect ratio. No <c>name=</c>: nothing from the document goes into the sequence.
    /// </summary>
    public static string Encode(byte[] file, int columns, int rows)
        => $"\u001b]1337;File=inline=1;size={file.Length};width={columns};height={rows};preserveAspectRatio=1;doNotMoveCursor=1:"
           + Convert.ToBase64String(file) + "\u0007";
}
