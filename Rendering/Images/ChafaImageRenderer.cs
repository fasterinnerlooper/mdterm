using System.Diagnostics;
using System.Text;

namespace MdTerm.Rendering.Images;

/// <summary>
/// Renders local images by piping them through the chafa CLI (https://hpjansson.org/chafa/).
/// Uses Unicode symbols with SGR colours only, so the output survives <c>less -R</c> and capture.
/// </summary>
public sealed class ChafaImageRenderer : IImageRenderer
{
    private const long MaxImageBytes = 32 * 1024 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _chafaPath;
    private readonly string _baseDirectory;

    private ChafaImageRenderer(string chafaPath, string baseDirectory)
    {
        _chafaPath = chafaPath;
        _baseDirectory = baseDirectory;
    }

    /// <summary>Returns a renderer when chafa is on PATH, otherwise null.</summary>
    public static ChafaImageRenderer? TryCreate(string baseDirectory)
    {
        var chafa = FindOnPath("chafa");
        return chafa == null ? null : new ChafaImageRenderer(chafa, baseDirectory);
    }

    public string? Render(string source, int maxColumns, int maxRows)
    {
        var path = ImageSource.ResolveLocalPath(source, _baseDirectory);
        if (path == null || maxColumns < 1 || maxRows < 1)
            return null;

        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxImageBytes)
                return null;
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return RunChafa(bytes, maxColumns, maxRows);
    }

    private string? RunChafa(byte[] image, int maxColumns, int maxRows)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _chafaPath,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        // The image goes in on stdin: chafa doesn't honour "--", so a path argument starting with '-'
        // would be parsed as an option.
        foreach (var arg in new[]
                 {
                     "--format=symbols", "--polite=on", "--animate=off",
                     $"--size={maxColumns}x{maxRows}", "-"
                 })
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            using var proc = Process.Start(psi);
            if (proc == null)
                return null;

            // Drain both pipes while writing stdin so a large image can't deadlock on a full buffer.
            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();
            try
            {
                using var stdin = proc.StandardInput.BaseStream;
                stdin.Write(image);
            }
            catch (IOException)
            {
                // chafa rejected the input and closed stdin early; the exit code tells us.
            }

            if (!proc.WaitForExit(Timeout))
            {
                try { proc.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return null;
            }

            Task.WaitAll(stdout, stderr);
            return proc.ExitCode == 0 && stdout.Result.Length > 0 ? stdout.Result : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static string? FindOnPath(string name)
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE")
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [""];

        foreach (var dir in dirs)
        {
            foreach (var ext in extensions)
            {
                var candidate = Path.Combine(dir.Trim('"'), name + ext);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }
}
