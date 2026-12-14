using System.Runtime.InteropServices;

namespace MdTerm.Rendering.Images;

/// <summary>The terminal window as the tty reports it: cells, and pixels when the terminal fills them in.</summary>
public readonly record struct TerminalWindow(int Columns, int Rows, int PixelWidth, int PixelHeight);

/// <summary>
/// Works out the cell size pictures are sized for. Sixel is drawn at real pixels, so a picture sized
/// for the wrong cell spills out of the rows reserved for it; Kitty and iTerm2 scale into their cells
/// and only their aspect ratio depends on it.
/// </summary>
public static class TerminalCellSize
{
    /// <summary>Small enough that Sixel stays inside its block on all but tiny fonts.</summary>
    public static readonly CellSize SixelFallback = new(8, 16);

    public static CellSize Resolve(ImageProtocol protocol, bool windowsTerminal, TerminalWindow? window)
    {
        if (protocol == ImageProtocol.Sixel && windowsTerminal)
            return CellSize.Default;

        if (window is { Columns: > 0, Rows: > 0 } w
            && w.PixelWidth / w.Columns is var width and > 0
            && w.PixelHeight / w.Rows is var height and > 0)
            return new CellSize(width, height);

        return protocol == ImageProtocol.Sixel ? SixelFallback : CellSize.Default;
    }

    /// <summary>
    /// The window size from <c>TIOCGWINSZ</c>, which xterm, foot, kitty, WezTerm and Ghostty fill with
    /// pixels too. Unlike asking the terminal (<c>CSI 16 t</c>) it reads nothing from stdin. Linux
    /// only: ioctl is variadic, and macOS arm64 passes variadic arguments differently from a P/Invoke.
    /// </summary>
    public static TerminalWindow? Query()
    {
        if (!OperatingSystem.IsLinux())
            return null;

        foreach (var fd in (int[])[1, 2, 0])
        {
            try
            {
                if (IoctlWinSize(fd, TIOCGWINSZ, out var ws) == 0)
                    return new TerminalWindow(ws.Columns, ws.Rows, ws.PixelWidth, ws.PixelHeight);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return null;
            }
        }

        return null;
    }

    // asm-generic value, used by x86-64 and arm64.
    private const nuint TIOCGWINSZ = 0x5413;

    [StructLayout(LayoutKind.Sequential)]
    private struct WinSize
    {
        public ushort Rows;
        public ushort Columns;
        public ushort PixelWidth;
        public ushort PixelHeight;
    }

    [DllImport("libc", EntryPoint = "ioctl")]
    private static extern int IoctlWinSize(int fd, nuint request, out WinSize size);
}
