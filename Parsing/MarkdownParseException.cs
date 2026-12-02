namespace MdTerm.Parsing;

public sealed class MarkdownParseException(string message, Exception inner) : Exception(message, inner);
