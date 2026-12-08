namespace MS3DPRINT.Manager.Core.Tests.Mobile;

using System.Text;
using MS3DPRINT.Manager.Core.Mobile;

public sealed class AppUpdateCheckTests
{
    private static string Release(string tag, bool prerelease = false, bool apk = true, string host = "https://github.com/Maxdev72") => $$"""
        {"tag_name":"{{tag}}","draft":false,"prerelease":{{(prerelease ? "true" : "false")}},"assets":[
          {{(apk ? $$"""{"name":"MS3DPRINT-Compagnon.apk","browser_download_url":"{{host}}/MS3DPRINT-Manager/releases/download/{{tag}}/MS3DPRINT-Compagnon.apk"},""" : "")}}
          {"name":"MS3DPRINT-Compagnon.apk.sha256","browser_download_url":"{{host}}/MS3DPRINT-Manager/releases/download/{{tag}}/MS3DPRINT-Compagnon.apk.sha256"},
          {"name":"MS3DPRINTManager-win-Setup.exe","browser_download_url":"{{host}}/MS3DPRINT-Manager/releases/download/{{tag}}/MS3DPRINTManager-win-Setup.exe"}]}
        """;

    private static AppRelease? Newest(bool trials, params string[] releases) =>
        AppUpdateCheck.Newest(Encoding.UTF8.GetBytes("[" + string.Join(",", releases) + "]"), trials);

    [Fact]
    public void Reads_the_phone_package_of_the_newest_release()
    {
        var release = Newest(false, Release("v1.6.4"), Release("v1.6.5"), Release("v1.6.3"))!;
        Assert.Equal(new Version(1, 6, 5), release.Version);
        Assert.Equal(0, release.Trial);
        Assert.Equal("1.6.5", release.Label);
        Assert.EndsWith("/v1.6.5/MS3DPRINT-Compagnon.apk", release.Apk.AbsoluteUri);
        Assert.EndsWith("/v1.6.5/MS3DPRINT-Compagnon.apk.sha256", release.Sha256.AbsoluteUri);
    }

    [Fact]
    public void Trials_are_offered_only_to_a_phone_that_asked_for_them()
    {
        string[] list = [Release("v1.6.5-essai.2", prerelease: true), Release("v1.6.5-essai.1", prerelease: true), Release("v1.6.4")];
        Assert.Equal(new Version(1, 6, 4), Newest(false, list)!.Version);
        var trial = Newest(true, list)!;
        Assert.Equal(2, trial.Trial);
        Assert.Equal("essai 1.6.5 (2)", trial.Label);
    }

    [Fact]
    public void The_real_release_wins_over_its_trials()
    {
        var release = Newest(true, Release("v1.6.5-essai.3", prerelease: true), Release("v1.6.5"))!;
        Assert.Equal(0, release.Trial);
        Assert.True(AppUpdateCheck.IsNewer(release, AppUpdateCheck.VersionCode(new Version(1, 6, 5), trial: 3)));
    }

    [Fact]
    public void Unfinished_foreign_or_malformed_releases_are_ignored()
    {
        Assert.Null(Newest(true, Release("v1.6.5", apk: false)));
        Assert.Null(Newest(true, Release("v1.6.5", prerelease: true))); // real tag still being built
        Assert.Null(Newest(true, Release("v1.6.5", host: "https://evil.test/Maxdev72")));
        Assert.Null(Newest(true, Release("v1.6.5", host: "http://github.com/Maxdev72")));
        Assert.Null(Newest(true, Release("v1.6.5").Replace("\"draft\":false", "\"draft\":true")));
        Assert.Null(Newest(true, Release("v1.6.5-essai.99", prerelease: true)));
        Assert.Null(Newest(true, Release("v1.6.5-beta", prerelease: true)));
        Assert.Null(AppUpdateCheck.Newest("""{"message":"Not Found"}"""u8, true));
        Assert.Null(AppUpdateCheck.Newest("not json"u8, true));
        Assert.Null(AppUpdateCheck.Newest("[]"u8, true));
    }

    [Fact]
    public void Every_new_release_installs_over_the_codes_already_on_phones()
    {
        var next = Newest(false, Release("v1.6.5"))!;
        Assert.True(AppUpdateCheck.IsNewer(next, installedVersionCode: 9));     // hand-made 1.7 build
        Assert.True(AppUpdateCheck.IsNewer(next, installedVersionCode: 10604)); // 1.6.4, old rule
        Assert.False(AppUpdateCheck.IsNewer(next, AppUpdateCheck.VersionCode(next)));
    }
}
