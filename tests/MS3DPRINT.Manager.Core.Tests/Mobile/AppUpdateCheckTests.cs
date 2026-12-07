namespace MS3DPRINT.Manager.Core.Tests.Mobile;

using MS3DPRINT.Manager.Core.Mobile;

public sealed class AppUpdateCheckTests
{
    private const string Release = """
        {"tag_name":"v1.6.2","assets":[
          {"name":"MS3DPRINT-Compagnon.apk","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINT-Compagnon.apk"},
          {"name":"MS3DPRINT-Compagnon.apk.sha256","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINT-Compagnon.apk.sha256"},
          {"name":"MS3DPRINTManager-win-Setup.exe","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINTManager-win-Setup.exe"}]}
        """;

    [Fact]
    public void Reads_the_phone_package_of_a_release()
    {
        var release = AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release))!;
        Assert.Equal(new Version(1, 6, 2), release.Version);
        Assert.EndsWith("/v1.6.2/MS3DPRINT-Compagnon.apk", release.Apk.AbsoluteUri);
        Assert.EndsWith("/v1.6.2/MS3DPRINT-Compagnon.apk.sha256", release.Sha256.AbsoluteUri);
        Assert.True(AppUpdateCheck.IsNewer(release, installedVersionCode: 10601));
        Assert.False(AppUpdateCheck.IsNewer(release, installedVersionCode: 10602));
    }

    [Fact]
    public void A_release_without_apk_or_from_another_place_is_ignored()
    {
        Assert.Null(AppUpdateCheck.Parse("""{"tag_name":"v1.6.2","assets":[]}"""u8));
        Assert.Null(AppUpdateCheck.Parse("""{"tag_name":"v1.6.2"}"""u8));
        Assert.Null(AppUpdateCheck.Parse("""{"message":"Not Found"}"""u8));
        Assert.Null(AppUpdateCheck.Parse("not json"u8));
        Assert.Null(AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release.Replace("https://github.com/Maxdev72", "https://evil.test/Maxdev72"))));
        Assert.Null(AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release.Replace("https://", "http://"))));
    }

    [Fact]
    public void A_tagged_release_is_newer_than_the_hand_made_1_7_build()
    {
        var release = AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release.Replace("1.6.2", "1.6.0")))!;
        Assert.True(AppUpdateCheck.IsNewer(release, installedVersionCode: 9));
        Assert.False(AppUpdateCheck.IsNewer(release, installedVersionCode: 10600));
    }
}
