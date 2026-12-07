namespace MS3DPRINT.Manager.Core.Tests.Mobile;

using MS3DPRINT.Manager.Core.Mobile;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("1.6.2", 10602)]
    [InlineData("1.7.0", 10700)]
    public void Version_code_grows_with_the_version(string version, int code) =>
        Assert.Equal(code, AppUpdateCheck.VersionCode(Version.Parse(version)));

    [Fact]
    public void Version_code_is_above_the_hand_made_codes() =>
        Assert.True(AppUpdateCheck.VersionCode(new Version(1, 7, 0)) > 9);
}
