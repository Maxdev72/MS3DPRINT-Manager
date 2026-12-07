using System.Text.Json;

namespace MS3DPRINT.Manager.Core.Mobile;

public sealed record AppRelease(Version Version, Uri Apk, Uri Sha256);

/// <summary>Reads the latest GitHub release of the project and tells whether its phone package is newer than the installed one.</summary>
public static class AppUpdateCheck
{
    public const string LatestRelease = "https://api.github.com/repos/Maxdev72/MS3DPRINT-Manager/releases/latest";
    public const string Downloads = "https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/";

    /// <summary>The phone package of a release, or null when the release has none yet (the APK is attached a few minutes after publication).</summary>
    public static AppRelease? Parse(ReadOnlySpan<byte> releaseJson)
    {
        try
        {
            var reader = new Utf8JsonReader(releaseJson);
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String || tag.GetString() is not { } name
                || !Version.TryParse(name.TrimStart('v'), out var version)) return null;
            Uri? apk = null, sha = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var asset in assets.EnumerateArray())
                {
                    var url = asset.ValueKind == JsonValueKind.Object && asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                    if (url is null || !url.StartsWith(Downloads, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
                    if (url.EndsWith("/MS3DPRINT-Compagnon.apk", StringComparison.Ordinal)) apk = uri;
                    else if (url.EndsWith("/MS3DPRINT-Compagnon.apk.sha256", StringComparison.Ordinal)) sha = uri;
                }
            return apk is null || sha is null ? null : new(version, apk, sha);
        }
        catch (JsonException) { return null; }
    }

    public static bool IsNewer(AppRelease release, Version installed) => IsNewer(release, VersionCode(installed));

    /// <summary>Compares Android version codes: the hand-made 1.7 build has code 9, so any tagged release (1.6.0 → 10600) is newer.</summary>
    public static bool IsNewer(AppRelease release, long installedVersionCode) => VersionCode(release.Version) > installedVersionCode;

    // Same rule as tools/release/android-version.ps1 (the release workflow).
    public static int VersionCode(Version v) => v.Major * 10000 + v.Minor * 100 + Math.Max(0, v.Build);
}
