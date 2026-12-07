using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MS3DPRINT.Manager.Core.Workshop;

public sealed record NextcloudLogin(Uri LoginPage, Uri PollEndpoint, string Token);
public sealed record NextcloudCredentials(string LoginName, string AppPassword, string UserId)
{
    public override string ToString() => "Accès Nextcloud (protégé)";
}

/// <summary>
/// Nextcloud « Login Flow v2 »: the user approves in the browser and Nextcloud hands an app password to the app.
/// Only HTTPS, no redirects, every answer bounded, and all addresses stay on the server the user typed.
/// </summary>
public sealed class NextcloudLoginFlow : IDisposable
{
    private const int AnswerLimit = 64 * 1024;
    private readonly HttpClient _http;

    public NextcloudLoginFlow(HttpMessageHandler? handler = null)
    {
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("MS3DPRINT-Compagnon/1.0");
    }

    /// <summary>« cloud.exemple.fr », « https://exemple.fr/nextcloud/index.php/apps/files » → https://host/base/</summary>
    public static Uri NormalizeServer(string input)
    {
        var text = (input ?? "").Trim();
        if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host.Length == 0 || uri.UserInfo.Length != 0)
            throw new ArgumentException("Indiquez l’adresse HTTPS de votre Nextcloud, par exemple cloud.exemple.fr.");
        var path = uri.AbsolutePath;
        foreach (var marker in new[] { "/index.php", "/remote.php", "/apps/", "/login" })
            if (path.IndexOf(marker, StringComparison.OrdinalIgnoreCase) is var at and >= 0) path = path[..at];
        return new UriBuilder(Uri.UriSchemeHttps, uri.Host, uri.Port, path.TrimEnd('/') + "/").Uri;
    }

    public static Uri FilesRoot(Uri server, string userId) =>
        new(server, "remote.php/dav/files/" + Uri.EscapeDataString(userId) + "/");

    public async Task<NextcloudLogin> StartAsync(Uri server, CancellationToken token = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(server, "index.php/login/v2"));
        using var answer = await SendAsync(request, token).ConfigureAwait(false);
        if (answer.Status != HttpStatusCode.OK) throw new IOException("Nextcloud est introuvable à cette adresse.");
        var root = answer.Json.RootElement;
        var login = SameServer(server, Text(root, "login"), allowOtherPath: true);
        var endpoint = SameServer(server, Text(root, "poll", "endpoint"), allowOtherPath: false);
        var flowToken = Text(root, "poll", "token");
        if (string.IsNullOrEmpty(flowToken) || flowToken.Length > 1024) throw new InvalidDataException("Réponse de connexion Nextcloud invalide.");
        return new(login, endpoint, flowToken);
    }

    /// <summary>Waits until the user approved in the browser; then finds the account folder name used by WebDAV.</summary>
    public async Task<NextcloudCredentials> WaitAsync(Uri server, NextcloudLogin login, TimeSpan interval, CancellationToken token = default)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            using (var request = new HttpRequestMessage(HttpMethod.Post, login.PollEndpoint)
                   { Content = new FormUrlEncodedContent([new("token", login.Token)]) })
            using (var answer = await PollAsync(request, token).ConfigureAwait(false))
            {
                // No answer: the phone cut the network while the app waited in the background. Ask again later.
                if (answer is null) { await Task.Delay(interval, token).ConfigureAwait(false); continue; }
                if (answer.Status == HttpStatusCode.OK)
                {
                    var root = answer.Json.RootElement;
                    var name = Text(root, "loginName");
                    var password = Text(root, "appPassword");
                    if (string.IsNullOrWhiteSpace(name) || name.Contains(':') || name.Any(char.IsControl) || string.IsNullOrEmpty(password))
                        throw new InvalidDataException("Réponse de connexion Nextcloud invalide.");
                    return new(name, password, await UserIdAsync(server, name, password, token).ConfigureAwait(false));
                }
                if (answer.Status != HttpStatusCode.NotFound) throw new IOException("Nextcloud a interrompu la connexion. Recommencez.");
            }
            await Task.Delay(interval, token).ConfigureAwait(false);
        }
    }

    private async Task<Answer?> PollAsync(HttpRequestMessage request, CancellationToken token)
    {
        try { return await SendAsync(request, token).ConfigureAwait(false); }
        catch (HttpRequestException exception) when (exception.StatusCode is null) { return null; }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; } // one request timed out
    }

    /// <summary>Signs in with the account password and returns a password dedicated to this phone; the account password is not kept.</summary>
    public async Task<NextcloudCredentials> SignInAsync(Uri server, string loginName, string password, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(loginName) || loginName.Contains(':') || loginName.Any(char.IsControl) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Saisissez votre identifiant et votre mot de passe Nextcloud.");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server, "ocs/v2.php/core/getapppassword?format=json"));
        request.Headers.Add("OCS-APIRequest", "true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(loginName + ":" + password)));
        using var answer = await SendAsync(request, token).ConfigureAwait(false);
        if (answer.Status != HttpStatusCode.OK) throw new IOException("Nextcloud est introuvable à cette adresse.");
        var appPassword = Text(answer.Json.RootElement, "ocs", "data", "apppassword");
        if (string.IsNullOrEmpty(appPassword) || appPassword.Length > 1024) throw new InvalidDataException("Réponse de connexion Nextcloud invalide.");
        return new(loginName, appPassword, await UserIdAsync(server, loginName, appPassword, token).ConfigureAwait(false));
    }

    private async Task<string> UserIdAsync(Uri server, string login, string password, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server, "ocs/v2.php/cloud/user?format=json"));
        request.Headers.Add("OCS-APIRequest", "true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(login + ":" + password)));
        using var answer = await SendAsync(request, token).ConfigureAwait(false);
        if (answer.Status != HttpStatusCode.OK) throw new IOException("Nextcloud n’a pas confirmé le compte.");
        var id = Text(answer.Json.RootElement, "ocs", "data", "id");
        if (string.IsNullOrWhiteSpace(id) || id.Length > 255 || id.Contains('/') || id.Any(char.IsControl))
            throw new InvalidDataException("Identifiant de compte Nextcloud invalide.");
        return id;
    }

    private static string Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
                throw new InvalidDataException("Réponse Nextcloud incomplète.");
        return element.ValueKind == JsonValueKind.String ? element.GetString()! : throw new InvalidDataException("Réponse Nextcloud incomplète.");
    }

    private static Uri SameServer(Uri server, string? address, bool allowOtherPath)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.IdnHost != server.IdnHost
            || uri.Port != server.Port || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0
            || !allowOtherPath && uri.Query.Length != 0)
            throw new InvalidDataException("Nextcloud a renvoyé une adresse d’un autre serveur. Connexion refusée.");
        return uri;
    }

    private sealed class Answer(HttpStatusCode status, JsonDocument? json) : IDisposable
    {
        public HttpStatusCode Status { get; } = status;
        public JsonDocument Json => json ?? throw new InvalidDataException("Réponse Nextcloud illisible.");
        public void Dispose() => json?.Dispose();
    }

    private async Task<Answer> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new HttpRequestException("Nextcloud a refusé l’accès.", null, response.StatusCode);
        if (response.StatusCode != HttpStatusCode.OK) return new(response.StatusCode, null);
        if (response.Content.Headers.ContentLength > AnswerLimit) throw new InvalidDataException("Réponse Nextcloud trop volumineuse.");
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[AnswerLimit + 1];
        var length = 0;
        for (int read; length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), token).ConfigureAwait(false)) > 0;) length += read;
        if (length > AnswerLimit) throw new InvalidDataException("Réponse Nextcloud trop volumineuse.");
        try { return new(response.StatusCode, JsonDocument.Parse(buffer.AsMemory(0, length))); }
        catch (JsonException exception) { throw new InvalidDataException("Réponse Nextcloud illisible.", exception); }
    }

    public void Dispose() => _http.Dispose();
}
