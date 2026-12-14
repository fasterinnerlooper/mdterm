using MdTerm.Cli;

namespace MdTerm.Tests;

/// <summary>
/// The pager is started by name. Resolving that name must never pick up a binary from the current
/// directory: running mdterm inside a cloned repository would otherwise execute a planted "less"/"more".
/// </summary>
public sealed class PagerResolverTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mdterm-pager-").FullName;
    private readonly string _originalCwd = Directory.GetCurrentDirectory();

    public void Dispose()
    {
        Directory.SetCurrentDirectory(_originalCwd);
        Directory.Delete(_root, recursive: true);
    }

    private string Dir(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    private static string ExeName(string name) => OperatingSystem.IsWindows() ? name + ".exe" : name;

    private static string Plant(string dir, string name)
    {
        var path = Path.Combine(dir, ExeName(name));
        File.WriteAllText(path, "");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    [Fact]
    public void BareName_InCurrentDirectoryOnly_IsNotResolved()
    {
        var cwd = Dir("repo");
        Plant(cwd, "evilpager");
        Directory.SetCurrentDirectory(cwd);

        var result = PagerResolver.Resolve("evilpager", pathVariable: Dir("empty"));

        Assert.Null(result);
    }

    [Fact]
    public void BareName_OnPath_ResolvesToAbsolutePath()
    {
        var bin = Dir("bin");
        var expected = Plant(bin, "mypager");

        var result = PagerResolver.Resolve("mypager -R", pathVariable: bin);

        Assert.NotNull(result);
        Assert.Equal(expected, result.FileName);
        Assert.Equal("-R", result.Arguments);
    }

    [Fact]
    public void RelativePathEntries_AreSkipped()
    {
        var cwd = Dir("repo");
        Plant(cwd, "evilpager");
        Directory.SetCurrentDirectory(cwd);

        var sep = Path.PathSeparator;
        var result = PagerResolver.Resolve("evilpager", pathVariable: $".{sep}{sep}repo{sep}./");

        Assert.Null(result);
    }

    [Fact]
    public void BareName_PrefersPathOverCurrentDirectory()
    {
        var cwd = Dir("repo");
        Plant(cwd, "mypager");
        var bin = Dir("bin");
        var expected = Plant(bin, "mypager");
        Directory.SetCurrentDirectory(cwd);

        var result = PagerResolver.Resolve("mypager", pathVariable: bin);

        Assert.Equal(expected, result?.FileName);
    }

    [Fact]
    public void AbsolutePath_IsUsedAsIs()
    {
        var path = Plant(Dir("bin"), "mypager");

        var result = PagerResolver.Resolve(path, pathVariable: "");

        Assert.Equal(path, result?.FileName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("cat")]
    public void DisablingValues_ReturnNull(string configured)
    {
        Assert.Null(PagerResolver.Resolve(configured, pathVariable: Dir("bin")));
    }

    [Fact]
    public void Default_OnWindows_IsNoPager()
    {
        if (!OperatingSystem.IsWindows())
            return;

        // more.com garbles UTF-8 and colour; the terminal's scrollback serves instead.
        Assert.Null(PagerResolver.Resolve(null, Environment.GetEnvironmentVariable("PATH")));
    }

    [Fact]
    public void AbsolutePathWithSpaces_IsKeptWhole()
    {
        var path = Plant(Dir("Program Files"), "my pager");

        var result = PagerResolver.Resolve(path + " -R", pathVariable: "");

        Assert.Equal(path, result?.FileName);
        Assert.Equal("-R", result?.Arguments);
    }

    [Fact]
    public void NonExecutableOnPath_IsSkipped_OnUnix()
    {
        if (OperatingSystem.IsWindows())
            return;

        var bin = Dir("bin");
        var path = Path.Combine(bin, "mypager");
        File.WriteAllText(path, "");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        Assert.Null(PagerResolver.Resolve("mypager", pathVariable: bin));
    }

    [Fact]
    public void PagerEnvironment_UserSetLess_StillGetsUtf8Charset()
    {
        var env = PagerResolver.PagerEnvironment("/usr/bin/less", name => name == "LESS" ? "-FRX" : null);

        Assert.False(env.ContainsKey("LESS"));
        Assert.Equal("utf-8", env["LESSCHARSET"]);
    }

    [Fact]
    public void PagerEnvironment_NothingSet_AddsColourAndCharset()
    {
        var env = PagerResolver.PagerEnvironment(Path.Combine("bin", "less.exe"), _ => null);

        Assert.Equal("-R", env["LESS"]);
        Assert.Equal("utf-8", env["LESSCHARSET"]);
    }

    [Theory]
    [InlineData("LESSCHARSET")]
    [InlineData("LESSCHARDEF")]
    public void PagerEnvironment_UserCharset_IsRespected(string variable)
    {
        var env = PagerResolver.PagerEnvironment("/usr/bin/less", name => name == variable ? "latin1" : null);

        Assert.False(env.ContainsKey("LESSCHARSET"));
    }

    [Fact]
    public void PagerEnvironment_OtherPager_GetsNothing()
        => Assert.Empty(PagerResolver.PagerEnvironment("/usr/bin/most", _ => null));
}
