using System.Security.Cryptography;
using Android.App;
using Android.Content;
using Android.Content.PM;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Finds a newer Compagnon on GitHub, downloads it, checks its SHA-256 and hands it to Android's installer.</summary>
public static class AppUpdater
{
    private const long ApkLimit = 200L * 1024 * 1024;
    private const int ListLimit = 4 * 1024 * 1024; // ten releases with their assets stay far below
    private static DateTimeOffset _lastCheck;
    // Redirects are followed by hand so that only the APK download may leave github.com, and only for GitHub's file hosts.
    private static readonly HttpClient Http = new(AndroidNetwork.Handler()) { Timeout = TimeSpan.FromMinutes(10) };
    private static readonly string[] DownloadHosts = ["github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com"];

    static AppUpdater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MS3DPRINT-Compagnon/1.0");

    private static PackageInfo Package
    {
        get
        {
            var context = Application.Context;
            return context.PackageManager!.GetPackageInfo(context.PackageName!, 0)!;
        }
    }

    /// <summary>What Réglages shows, e.g. « 1.6.0 ».</summary>
    public static string InstalledName => Package.VersionName ?? "?";

    private static long InstalledCode => OperatingSystem.IsAndroidVersionAtLeast(28) ? Package.LongVersionCode : Package.VersionCode;

    private static string TrialsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "versions-essai");

    /// <summary>Réglages → « Recevoir les versions d’essai »: off by default, kept in the app's private storage.</summary>
    public static bool Trials
    {
        get => File.Exists(TrialsFile);
        set
        {
            if (value) File.WriteAllText(TrialsFile, "");
            else File.Delete(TrialsFile);
            _lastCheck = default; // the next look takes the new choice into account
        }
    }

    /// <summary>A newer release that carries the phone package, or null (no network, no APK yet, already up to date). At most one look per hour.</summary>
    public static async Task<AppRelease?> CheckAsync(bool force = false)
    {
        if (!force && DateTimeOffset.Now - _lastCheck < TimeSpan.FromHours(1)) return null;
#if DEBUG
        if (DebugRelease() is { } test) return test;
#endif
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, AppUpdateCheck.Releases);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            _lastCheck = DateTimeOffset.Now; // only once GitHub answered: without network the next resume tries again
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > ListLimit) return null;
            var json = await response.Content.ReadAsByteArrayAsync();
            if (json.Length > ListLimit) return null;
            var release = AppUpdateCheck.Newest(json, Trials);
            return release is not null && AppUpdateCheck.IsNewer(release, InstalledCode) ? release : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException or Java.Lang.Exception)
        {
            Android.Util.Log.Warn("MS3DPRINT", "Recherche de mise à jour : " + exception);
            return null;
        }
    }

    /// <summary>Whether Android already lets the Compagnon install its own updates (« installer des applications inconnues »).</summary>
    public static bool CanInstall => Application.Context.PackageManager?.CanRequestPackageInstalls() == true;

    /// <summary>Downloads the APK into the private cache, checks it against the published SHA-256 and asks Android to install it.</summary>
    public static async Task InstallAsync(AppRelease release, IProgress<double> progress)
    {
        var context = Application.Context;
        var file = Path.Combine(context.CacheDir!.AbsolutePath, "update.apk");
        try
        {
            string expected;
#if DEBUG
            if (release.Apk.IsFile)
            {
                expected = File.ReadAllText(release.Sha256.LocalPath);
                File.Delete(release.Sha256.LocalPath);
                File.Move(release.Apk.LocalPath, file, overwrite: true);
            }
            else
#endif
            {
                using (var sha = await GetAsync(release.Sha256))
                {
                    if (sha.Content.Headers.ContentLength > 4096) throw new UpdateProblem("Empreinte de mise à jour invalide.");
                    expected = await sha.Content.ReadAsStringAsync();
                }
                using var response = await GetAsync(release.Apk);
                var length = response.Content.Headers.ContentLength;
                if (length > ApkLimit) throw new UpdateProblem("Mise à jour trop volumineuse.");
                await using var input = await response.Content.ReadAsStreamAsync();
                await using var output = File.Create(file);
                var buffer = new byte[81920];
                long total = 0;
                for (int read; (read = await input.ReadAsync(buffer)) > 0;)
                {
                    total += read;
                    if (total > ApkLimit) throw new UpdateProblem("Mise à jour trop volumineuse.");
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    if (length > 0) progress.Report((double)total / length.Value);
                }
            }
            expected = expected.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? "";
            string actual;
            await using (var stream = File.OpenRead(file)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream));
            if (actual != expected) throw new UpdateProblem("La mise à jour téléchargée est abîmée. Réessayez.");

            var installer = context.PackageManager!.PackageInstaller;
            var parameters = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
            if (OperatingSystem.IsAndroidVersionAtLeast(31)) parameters.SetRequireUserAction((int)PackageInstallUserAction.NotRequired);
            var id = installer.CreateSession(parameters);
            try
            {
                using var session = installer.OpenSession(id);
                await using (var apk = File.OpenRead(file))
                using (var output = session.OpenWrite("compagnon.apk", 0, apk.Length))
                {
                    await apk.CopyToAsync(output);
                    session.Fsync(output);
                }
                var intent = new Intent(context, typeof(InstallResultReceiver));
                var flags = PendingIntentFlags.UpdateCurrent | (OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0);
                var pending = PendingIntent.GetBroadcast(context, id, intent, flags)!;
                session.Commit(pending.IntentSender);
            }
            catch
            {
                installer.AbandonSession(id);
                throw;
            }
        }
        catch (Exception exception) when (exception is not UpdateProblem
            and (IOException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException or Java.Lang.Exception))
        {
            // System texts are in English and technical: the detail goes to the log, the user gets a fixed sentence.
            Android.Util.Log.Warn("MS3DPRINT", "Mise à jour : " + exception);
            throw new UpdateProblem("La mise à jour n’a pas pu être préparée. Réessayez plus tard.", exception);
        }
        finally { File.Delete(file); }
    }

    /// <summary>GET over HTTPS that follows at most five redirects, each to a GitHub download host.</summary>
    private static async Task<HttpResponseMessage> GetAsync(Uri address)
    {
        for (var hop = 0; hop < 6; hop++)
        {
            if (address.Scheme != Uri.UriSchemeHttps || !DownloadHosts.Contains(address.Host)
                || address.Host == "github.com" && !address.AbsoluteUri.StartsWith(AppUpdateCheck.Downloads, StringComparison.Ordinal))
                throw new UpdateProblem("Adresse de mise à jour refusée.");
            var response = await Http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } next)
            {
                response.Dispose();
                address = next.IsAbsoluteUri ? next : new Uri(address, next);
                continue;
            }
            if (!response.IsSuccessStatusCode) { response.Dispose(); throw new UpdateProblem("Téléchargement impossible pour le moment. Réessayez plus tard."); }
            return response;
        }
        throw new UpdateProblem("Téléchargement impossible pour le moment. Réessayez plus tard.");
    }

    /// <summary>A failure whose message is a French sentence for the user.</summary>
    private sealed class UpdateProblem(string message, Exception? inner = null) : IOException(message, inner);

#if DEBUG
    /// <summary>Debug builds only: an APK pushed into the cache (debug-update.apk + .sha256) poses as a release of version 99.0.0, to try the installer without GitHub.</summary>
    private static AppRelease? DebugRelease()
    {
        var cache = Application.Context.CacheDir!.AbsolutePath;
        var apk = Path.Combine(cache, "debug-update.apk");
        return File.Exists(apk) && File.Exists(apk + ".sha256") ? new AppRelease(new Version(99, 0, 0), new Uri(apk), new Uri(apk + ".sha256")) : null;
    }
#endif
}
