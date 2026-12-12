namespace MdTerm.Rendering.Ascii;

/// <summary>Recovers the LaTeX source from Markdig's math HTML.</summary>
internal static class MathSource
{
    public const string MathClass = "math";

    /// <summary>Removes the <c>\( \)</c> or <c>\[ \]</c> delimiters Markdig wraps math in.</summary>
    public static string Strip(string text)
    {
        var s = text.Trim();
        if (s.Length >= 4 && s[0] == '\\' && s[1] is '(' or '[' && s[^2] == '\\' && s[^1] is ')' or ']')
            s = s[2..^2];
        return s.Trim();
    }
}
