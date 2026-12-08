namespace MS3DPRINT.Manager.Core.Tests.Mobile;

using System.Diagnostics;
using MS3DPRINT.Manager.Core.Mobile;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("1.6.5", 0, 1060599)]
    [InlineData("1.6.5", 2, 1060502)]
    [InlineData("1.7.0", 0, 1070099)]
    public void Version_code_grows_with_the_version(string version, int trial, int code) =>
        Assert.Equal(code, AppUpdateCheck.VersionCode(Version.Parse(version), trial));

    /// <summary>The release workflow computes the code with the script: it must agree with what the phone compares.</summary>
    [Theory]
    [InlineData("v1.6.5", "1.6.5", 0)]
    [InlineData("v1.6.5-essai.2", "1.6.5-essai.2", 2)]
    [InlineData("v2.0.13-essai.98", "2.0.13-essai.98", 98)]
    public void The_release_script_gives_the_same_code(string tag, string name, int trial)
    {
        var output = RunScript(tag);
        var version = Version.Parse(name.Split('-')[0]);
        Assert.Contains("name=" + name, output);
        Assert.Contains("code=" + AppUpdateCheck.VersionCode(version, trial), output);
    }

    [Theory]
    [InlineData("v1.6.5-essai.99")]
    [InlineData("v1.6.5-essai.0")]
    [InlineData("v1.6.5-beta")]
    [InlineData("1.6.5")]
    public void The_release_script_refuses_other_tags(string tag) => Assert.DoesNotContain("code=", RunScript(tag));

    private static string RunScript(string tag)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MS3DPRINT.Manager.sln"))) directory = directory.Parent;
        var script = Path.Combine(directory!.FullName, "tools", "release", "android-version.ps1");
        using var process = Process.Start(new ProcessStartInfo("pwsh", ["-NoProfile", "-File", script, "-Tag", tag])
            { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return output;
    }
}
