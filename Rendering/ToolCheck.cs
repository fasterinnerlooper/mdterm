namespace MdTerm.Rendering;

/// <summary>
/// Decides once whether an installed helper CLI works with the options mdterm passes it. The probe
/// runs the tool for real, so a renamed or missing flag is caught whatever the version says; the
/// version only makes the warning more useful. Nothing runs until <see cref="Usable"/> is first read,
/// so documents that never need the tool don't pay for a process launch.
/// </summary>
internal sealed class ToolCheck
{
    private readonly Lazy<bool> _usable;

    /// <param name="probe">Runs the tool on a tiny fixed input with the real flags; true when the output is as expected.</param>
    /// <param name="versionOutput">Runs the tool's <c>--version</c>; only called after a failed probe.</param>
    /// <param name="message">Builds the one-line warning from the version text.</param>
    /// <param name="diagnostics">Receives the warning, at most once.</param>
    public ToolCheck(Func<bool> probe, Func<string?> versionOutput, Func<string, string> message, TextWriter? diagnostics)
    {
        _usable = new Lazy<bool>(() =>
        {
            if (probe())
                return true;

            var version = ExternalTool.ParseVersion(versionOutput())?.ToString() ?? "(unknown version)";
            diagnostics?.WriteLine(message(version));
            return false;
        });
    }

    public bool Usable => _usable.Value;
}
