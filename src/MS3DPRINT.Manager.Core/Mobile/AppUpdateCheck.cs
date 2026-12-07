namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>Phone package versioning. Task 16 extends this class with the release parsing.</summary>
public static class AppUpdateCheck
{
    // Same rule as tools/release/android-version.ps1 (the release workflow).
    public static int VersionCode(Version v) => v.Major * 10000 + v.Minor * 100 + Math.Max(0, v.Build);
}
