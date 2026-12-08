using System.Text.Json;
using System.Text.RegularExpressions;

namespace MS3DPRINT.Manager.Core.Mobile;

/// <param name="Trial">0 for a real release; N for the trial tag vX.Y.Z-essai.N.</param>
public sealed record AppRelease(Version Version, Uri Apk, Uri Sha256, int Trial = 0)
{
    /// <summary>What the update banner shows, e.g. « 1.6.5 » or « essai 1.6.5 (2) ».</summary>
    public string Label => Trial == 0 ? Version.ToString() : $"essai {Version} ({Trial})";
}

/// <summary>Reads the GitHub releases of the project and finds the newest phone package, trials only when asked for.</summary>
public static partial class AppUpdateCheck
{
    public const string Releases = "https://api.github.com/repos/Maxdev72/MS3DPRINT-Manager/releases?per_page=10";
    public const string Downloads = "https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/";

    // Same tag rule as tools/release/android-version.ps1 (the release workflow).
    [GeneratedRegex(@"^v(\d+)\.(\d+)\.(\d+)(?:-essai\.([1-9]|[1-8]\d|9[0-8]))?$")] // 99 is the real release's code
    private static partial Regex Tag();

    /// <summary>The newest release carrying a phone package in a GitHub releases list, or null. Trial tags count only with <paramref name="trials"/>.</summary>
    public static AppRelease? Newest(ReadOnlySpan<byte> releasesJson, bool trials)
    {
        try
        {
            var reader = new Utf8JsonReader(releasesJson);
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
            AppRelease? newest = null;
            foreach (var element in document.RootElement.EnumerateArray())
                if (Read(element) is { } release && (trials || release.Trial == 0)
                    && (newest is null || VersionCode(release) > VersionCode(newest))) newest = release;
            return newest;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>The phone package of one release, or null when the release has none yet (the APK is attached a few minutes after publication).</summary>
    private static AppRelease? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True
            || !root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String
            || Tag().Match(tag.GetString()!) is not { Success: true } match) return null;
        var trial = match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : 0;
        // A real tag published as pre-release is not finished: never offer it as a real version.
        if (trial == 0 && root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True) return null;
        Uri? apk = null, sha = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            foreach (var asset in assets.EnumerateArray())
            {
                var url = asset.ValueKind == JsonValueKind.Object && asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                if (url is null || !url.StartsWith(Downloads, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
                if (url.EndsWith("/MS3DPRINT-Compagnon.apk", StringComparison.Ordinal)) apk = uri;
                else if (url.EndsWith("/MS3DPRINT-Compagnon.apk.sha256", StringComparison.Ordinal)) sha = uri;
            }
        var version = new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
        return apk is null || sha is null ? null : new(version, apk, sha, trial);
    }

    public static bool IsNewer(AppRelease release, long installedVersionCode) => VersionCode(release) > installedVersionCode;

    public static int VersionCode(AppRelease release) => VersionCode(release.Version, release.Trial);

    /// <summary>
    /// (X*10000 + Y*100 + Z)*100 + N for trial N, + 99 for the real release: trials sit just below their release, so a phone left
    /// on a trial moves to the real version. Above the old rule's codes (1.6.4 → 10604) and the hand-made 1.7 build (9).
    /// Same rule as tools/release/android-version.ps1.
    /// </summary>
    public static int VersionCode(Version v, int trial = 0) => (v.Major * 10000 + v.Minor * 100 + Math.Max(0, v.Build)) * 100 + (trial == 0 ? 99 : trial);
}
