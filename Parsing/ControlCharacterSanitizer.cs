using AngleSharp.Dom;

namespace MdTerm.Parsing;

/// <summary>
/// Strips terminal control characters from a parsed document. Markdown is untrusted input, and an
/// ESC (raw, or decoded from <c>&amp;#27;</c>) reaching the terminal lets the file rewrite the screen,
/// set the clipboard (OSC 52), spoof hyperlinks or inject input on vulnerable terminals.
/// Sanitising the DOM rather than the source catches characters produced by entity decoding.
/// </summary>
public static class ControlCharacterSanitizer
{
    private const char Replacement = '�';

    public static void Sanitize(IDocument document)
    {
        foreach (var node in document.Descendants())
        {
            switch (node)
            {
                case IText text when ContainsUnsafe(text.Data):
                    text.Data = Sanitize(text.Data);
                    break;
                case IElement element:
                    foreach (var attr in element.Attributes.ToList())
                    {
                        if (ContainsUnsafe(attr.Value))
                            element.SetAttribute(attr.NamespaceUri, attr.Name, Sanitize(attr.Value));
                    }
                    break;
            }
        }
    }

    /// <summary>Replaces C0 and C1 controls (and DEL), keeping only newline and tab.</summary>
    public static string Sanitize(string value)
        => ContainsUnsafe(value)
            ? string.Create(value.Length, value, static (span, src) =>
            {
                for (var i = 0; i < src.Length; i++)
                    span[i] = IsUnsafe(src[i]) ? Replacement : src[i];
            })
            : value;

    private static bool ContainsUnsafe(string value)
    {
        foreach (var c in value)
        {
            if (IsUnsafe(c))
                return true;
        }

        return false;
    }

    private static bool IsUnsafe(char c) => char.IsControl(c) && c != '\n' && c != '\t';
}
