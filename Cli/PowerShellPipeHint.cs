using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace MdTerm.Cli;

/// <summary>
/// Windows PowerShell 5.1, the only PowerShell Windows installs, encodes text piped to a program with
/// <c>$OutputEncoding</c> (ASCII), so every non-ASCII character reaches mdterm as a literal '?'. The
/// bytes are gone before mdterm runs and a child can't change its shell's settings, so all mdterm can
/// do is say why the output looks wrong.
/// </summary>
public static class PowerShellPipeHint
{
    public const string Message =
        "mdterm: some '?' may be lost characters: Windows PowerShell 5.1 pipes text as ASCII by default. "
        + "Run $OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new() first, or use PowerShell 7 (pwsh).";

    // Far enough for a package-manager shim between the shell and us; no further, so a shell that
    // merely started the terminal session doesn't count.
    private const int MaxDepth = 3;

    /// <summary>
    /// An ASCII pipe leaves only ASCII, so any other character proves $OutputEncoding is already fixed.
    /// A pure-ASCII document with a real '?' is indistinguishable from a mangled one, so it warns too.
    /// </summary>
    public static bool ShouldWarn(string? launcher, string input) =>
        string.Equals(launcher, "powershell", StringComparison.OrdinalIgnoreCase)
        && input.Contains('?')
        && Ascii.IsValid(input);

    /// <summary>
    /// The nearest ancestor that isn't another mdterm: Scoop and Chocolatey put a shim named
    /// mdterm.exe on PATH that starts the real one as its child.
    /// </summary>
    public static string? FindLauncher(string ownName, IEnumerable<string> ancestorNames) =>
        ancestorNames.Take(MaxDepth).FirstOrDefault(name => !string.Equals(name, ownName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Process names of this process's parent, grandparent, ...; empty off Windows.</summary>
    public static IEnumerable<string> AncestorNames()
    {
        if (!OperatingSystem.IsWindows())
            yield break;

        var child = Process.GetCurrentProcess();
        for (int depth = 0; depth < MaxDepth; depth++)
        {
            var parent = TryGetParent(child);
            if (parent == null)
                yield break;

            yield return parent.ProcessName;
            child = parent;
        }
    }

    [SupportedOSPlatform("windows")]
    private static Process? TryGetParent(Process child)
    {
        try
        {
            var info = new ProcessBasicInformation();
            if (NtQueryInformationProcess(child.Handle, 0, ref info, Marshal.SizeOf(info), out _) != 0)
                return null;

            var parent = Process.GetProcessById((int)info.InheritedFromUniqueProcessId);
            // A parent that exited leaves its PID free for reuse: a "parent" started after us is not ours.
            return parent.StartTime <= child.StartTime ? parent : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
                                       or System.ComponentModel.Win32Exception)
        {
            // Parent gone, or elevated and not ours to inspect.
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr ExitStatus;
        public IntPtr PebBaseAddress;
        public IntPtr AffinityMask;
        public IntPtr BasePriority;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr process, int infoClass,
        ref ProcessBasicInformation info, int size, out int returnLength);
}
