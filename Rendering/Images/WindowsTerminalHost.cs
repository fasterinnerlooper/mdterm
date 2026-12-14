using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MdTerm.Rendering.Images;

/// <summary>A Windows Terminal window hosting this console.</summary>
/// <param name="Version">The terminal's version, or null when its executable couldn't be read.</param>
public readonly record struct WindowsTerminalHost(Version? Version)
{
    /// <summary>1.22 added Sixel. An unreadable version is assumed current: nothing older is in common use.</summary>
    public bool SupportsSixel => Version is null || Version >= new Version(1, 22);
}

/// <summary>
/// Finds the Windows Terminal that hosts this process's console. With Windows Terminal as the default
/// terminal application the shell is started by Explorer or the Start menu, not by Windows Terminal,
/// so <c>WT_SESSION</c> is unset and no ancestor process is Windows Terminal. The console's window is
/// still the pseudo-console window Windows Terminal owns, which needs no terminal query and never
/// touches stdin.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public static class WindowsTerminalProbe
{
    private const string HostingWindowClass = "CASCADIA_HOSTING_WINDOW_CLASS";
    private const uint GA_ROOTOWNER = 3;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    public static WindowsTerminalHost? Find()
    {
        try
        {
            var console = GetConsoleWindow();
            if (console == IntPtr.Zero)
                return null;

            // Under Windows Terminal the console window is a PseudoConsoleWindow owned by its top-level window.
            var owner = GetAncestor(console, GA_ROOTOWNER);
            var name = new char[64];
            var nameLength = owner == IntPtr.Zero ? 0 : GetClassName(owner, name, name.Length);
            if (nameLength == 0 || new string(name, 0, nameLength) != HostingWindowClass
                || GetWindowThreadProcessId(owner, out var pid) == 0)
                return null;

            return new WindowsTerminalHost(ReadVersion(pid));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    private static Version? ReadVersion(uint pid)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (process == IntPtr.Zero)
            return null;

        try
        {
            var path = new char[1024];
            var length = (uint)path.Length;
            if (!QueryFullProcessImageName(process, 0, path, ref length))
                return null;

            var info = FileVersionInfo.GetVersionInfo(new string(path, 0, (int)length));
            // Major and minor only: the build part follows the Windows Terminal package's own numbering.
            return info.FileMajorPart > 0 || info.FileMinorPart > 0
                ? new Version(info.FileMajorPart, info.FileMinorPart)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, char[] name, int capacity);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, char[] name, ref uint size);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
