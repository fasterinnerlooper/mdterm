using System.Text;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Splits Spectre.Console markup into lines that each parse on their own. A style open across a
/// line break (code block or hard break inside <c>**bold**</c>) is closed at the end of the line
/// and reopened on the next; splitting the raw string instead leaves tags unbalanced and Spectre throws.
/// </summary>
public static class MarkupLines
{
    public static IReadOnlyList<string> Split(string markup)
    {
        var lines = new List<string>();
        var open = new List<string>();
        var line = new StringBuilder();

        void EndLine()
        {
            line.Append(string.Concat(Enumerable.Repeat("[/]", open.Count)));
            lines.Add(line.ToString());
            line.Clear();
            foreach (var tag in open)
                line.Append(tag);
        }

        for (var i = 0; i < markup.Length; i++)
        {
            var c = markup[i];
            if (c == '\n')
            {
                EndLine();
            }
            else if ((c == '[' || c == ']') && i + 1 < markup.Length && markup[i + 1] == c)
            {
                // Escaped bracket.
                line.Append(c).Append(c);
                i++;
            }
            else if (c == '[')
            {
                var end = markup.IndexOf(']', i);
                if (end < 0)
                {
                    line.Append(markup, i, markup.Length - i);
                    break;
                }

                var tag = markup.Substring(i, end - i + 1);
                if (tag == "[/]")
                {
                    if (open.Count > 0)
                        open.RemoveAt(open.Count - 1);
                }
                else
                {
                    open.Add(tag);
                }

                line.Append(tag);
                i = end;
            }
            else
            {
                line.Append(c);
            }
        }

        EndLine();
        return lines;
    }
}
