namespace MdTerm.Models;

public sealed class CliOptions
{
    public bool ShowHelp { get; init; }
    public bool ShowVersion { get; init; }
    public bool ListStyles { get; init; }
    public bool NoPager { get; init; }
    public RenderMode Mode { get; init; } = RenderMode.Ascii;
    public ImageMode Images { get; init; } = ImageMode.Auto;
    public DiagramMode Diagrams { get; init; } = DiagramMode.Auto;
    public string? FilePath { get; init; }
    /// <summary>Set by a <c>-</c> argument: read the document from stdin.</summary>
    public bool ReadStdin { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
}
