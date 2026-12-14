using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace MdTerm.Rendering;

/// <summary>Finds and runs the optional helper CLIs (chafa, merman-cli).</summary>
internal static partial class ExternalTool
{
    /// <summary>The first <c>major.minor.patch</c> in a tool's <c>--version</c> output, or null.</summary>
    public static Version? ParseVersion(string? output)
    {
        var match = VersionPattern().Match(output ?? "");
        return match.Success && Version.TryParse(match.Value, out var version) ? version : null;
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionPattern();

    /// <summary>
    /// Absolute path of <paramref name="name"/> on PATH, or null. Never the current directory, so a
    /// repository can't plant its own helper next to the document.
    /// </summary>
    public static string? FindOnPath(string name)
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

    /// <summary>Runs the tool and returns stdout as UTF-8 text, or null on failure, non-zero exit or timeout.</summary>
    public static string? Run(string path, IEnumerable<string> args, byte[]? stdin, TimeSpan timeout)
        => RunBytes(path, args, stdin, timeout) is { } bytes ? new UTF8Encoding(false).GetString(bytes) : null;

    /// <summary>Runs the tool and returns stdout as raw bytes, or null on failure, non-zero exit or timeout.</summary>
    public static byte[]? RunBytes(string path, IEnumerable<string> args, byte[]? stdin, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo
        {
            FileName = path,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        try
        {
            using var proc = Process.Start(psi);
            if (proc == null)
                return null;

            // Drain both pipes while writing stdin so large input can't deadlock on a full buffer.
            var stdout = ReadAllAsync(proc.StandardOutput.BaseStream);
            var stderr = proc.StandardError.ReadToEndAsync();
            try
            {
                using var input = proc.StandardInput.BaseStream;
                if (stdin != null)
                    input.Write(stdin);
            }
            catch (IOException)
            {
                // The tool rejected the input and closed stdin early; the exit code tells us.
            }

            if (!proc.WaitForExit(timeout))
            {
                try { proc.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return null;
            }

            Task.WaitAll(stdout, stderr);
            return proc.ExitCode == 0 ? stdout.Result : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }
}
