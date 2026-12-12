using MdTerm.Cli;

namespace MdTerm.Tests;

public class PowerShellPipeHintTests
{
    [Theory]
    [InlineData("powershell", "Caf? ?", true)]
    [InlineData("PowerShell", "what?", true)]   // a real '?' still warns: the hint can't tell them apart
    [InlineData("powershell", "Café ─", false)] // nothing was lost
    [InlineData("powershell", "Café, really?", false)] // non-ASCII arrived, so $OutputEncoding is already fixed
    [InlineData("pwsh", "Caf? ?", false)]       // PowerShell 7 pipes UTF-8
    [InlineData("cmd", "Caf? ?", false)]        // cmd.exe passes bytes through
    [InlineData(null, "Caf? ?", false)]         // launcher unknown
    public void ShouldWarn(string? launcher, string input, bool expected)
    {
        Assert.Equal(expected, PowerShellPipeHint.ShouldWarn(launcher, input));
    }

    [Fact]
    public void FindLauncher_SkipsPackageManagerShimsNamedLikeUs()
    {
        // Scoop and Chocolatey put a shim mdterm.exe on PATH that starts the real one as a child.
        Assert.Equal("powershell", PowerShellPipeHint.FindLauncher("mdterm", ["mdterm", "powershell", "explorer"]));
    }

    [Fact]
    public void FindLauncher_TakesTheDirectParent()
    {
        Assert.Equal("powershell", PowerShellPipeHint.FindLauncher("mdterm", ["powershell", "WindowsTerminal"]));
    }

    [Fact]
    public void FindLauncher_NoAncestors_ReturnsNull()
    {
        Assert.Null(PowerShellPipeHint.FindLauncher("mdterm", []));
        Assert.Null(PowerShellPipeHint.FindLauncher("mdterm", ["mdterm"]));
    }

    [Fact]
    public void AncestorNames_OnWindows_WalksPastTheParent()
    {
        if (!OperatingSystem.IsWindows())
            return;

        // testhost <- dotnet test <- a shell: the walk must get past the direct parent, as it must
        // past a package-manager shim.
        Assert.True(PowerShellPipeHint.AncestorNames().Count() >= 2);
    }

    [Fact]
    public void Message_GivesTheFix()
    {
        // $OutputEncoding covers text sent to mdterm; [Console]::OutputEncoding covers text read from git, gh, ...
        Assert.Contains("$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new()", PowerShellPipeHint.Message);
        Assert.Contains("pwsh", PowerShellPipeHint.Message);
    }
}
