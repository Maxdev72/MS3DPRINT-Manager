using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace MS3DPRINT.Manager.Core.Workshop;

public sealed class WebDavWorkshopRemote : IWorkshopRemote, IDisposable
{
    private static readonly XNamespace Dav = "DAV:";
    private static readonly HttpMethod PropFind = new("PROPFIND");
    private const string Properties = """<d:propfind xmlns:d="DAV:"><d:prop><d:resourcetype/><d:getcontentlength/><d:getetag/></d:prop></d:propfind>""";
    private readonly Uri _root;
    private readonly HttpClient _http;
    public string Identity { get; }

    public WebDavWorkshopRemote(Uri workshopUrl, string username, string appPassword, HttpMessageHandler? handler = null)
    {
        if (!workshopUrl.IsAbsoluteUri || workshopUrl.Scheme != Uri.UriSchemeHttps || workshopUrl.Host.Length == 0
            || workshopUrl.UserInfo.Length != 0 || workshopUrl.Query.Length != 0 || workshopUrl.Fragment.Length != 0)
            throw new ArgumentException("Indiquez l’adresse HTTPS du dossier WebDAV sans identifiant ni paramètres.");
        ValidateEscapedPath(workshopUrl.OriginalString);
        if (string.IsNullOrWhiteSpace(username) || username.Contains(':') || username.Any(char.IsControl) || string.IsNullOrEmpty(appPassword))
            throw new ArgumentException("Le compte et le mot de passe d’application sont requis.");
        _root = new Uri(workshopUrl.AbsoluteUri.TrimEnd('/') + "/");
        Identity = WorkshopCodec.Digest(Encoding.UTF8.GetBytes(_root.AbsoluteUri + "\n" + username));
        if (handler is HttpClientHandler clientHandler) clientHandler.AllowAutoRedirect = false;
        if (handler is SocketsHttpHandler socketsHandler) socketsHandler.AllowAutoRedirect = false;
        // A 32 Mio photo or document sent over a slow mobile uplink needs more than the default 100 s.
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromMinutes(10) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(username + ":" + appPassword)));
    }

    private Uri Address(string path, bool directory = false)
    {
        WorkshopCodec.ValidatePath(path, allowRoot: directory);
        return new Uri(_root, string.Join('/', path.Split('/').Select(Uri.EscapeDataString)) + (directory && path.Length != 0 ? "/" : ""));
    }

    public async Task<IReadOnlyList<WorkshopRemoteEntry>> ListAsync(string relativePath, CancellationToken cancellationToken = default)
        => (await ListBoundedAsync(relativePath, WorkshopCodec.ListingLimit, cancellationToken).ConfigureAwait(false)).Entries;

    internal async Task<(IReadOnlyList<WorkshopRemoteEntry> Entries, int Bytes)> ListBoundedAsync(
        string relativePath, int remainingBytes, CancellationToken cancellationToken)
    {
        var address = Address(relativePath, true);
        using var request = new HttpRequestMessage(PropFind, address);
        request.Headers.Add("Depth", "1");
        request.Content = new StringContent(Properties, Encoding.UTF8, "application/xml");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return ([], 0);
        response.EnsureSuccessStatusCode();
        if ((int)response.StatusCode != 207) throw new InvalidDataException("Le serveur n’a pas renvoyé un listage WebDAV.");
        var bytes = await ReadBounded(response.Content, Math.Min(WorkshopCodec.ListingLimit, remainingBytes), cancellationToken).ConfigureAwait(false);
        using var stream = new MemoryStream(bytes, false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = WorkshopCodec.ListingLimit });
        var document = XDocument.Load(reader);
        if (document.Root?.Name != Dav + "multistatus") throw new InvalidDataException("Le listage WebDAV est invalide.");
        var entries = new List<WorkshopRemoteEntry>();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var item in document.Root.Elements(Dav + "response"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++count > WorkshopCodec.EntryLimit + 1) throw new InvalidDataException("Le dossier dépasse 10 000 entrées.");
            var href = (string?)item.Element(Dav + "href") ?? throw new InvalidDataException("Un chemin WebDAV manque.");
            var path = ChildPath(address, relativePath, href);
            if ((string?)item.Element(Dav + "status") is { } status && !IsSuccess(status)) throw new IOException("Une entrée du dossier est inaccessible.");
            var good = item.Elements(Dav + "propstat").Where(ps => IsSuccess((string?)ps.Element(Dav + "status")))
                .SelectMany(ps => ps.Elements(Dav + "prop")).ToArray();
            if (good.Length == 0) throw new IOException("Les propriétés du dossier sont inaccessibles.");
            if (path is null) continue;
            if (entries.Count == WorkshopCodec.EntryLimit || !paths.Add(path)) throw new InvalidDataException("Le listage dépasse la limite ou contient un doublon.");
            var resource = good.SelectMany(p => p.Elements(Dav + "resourcetype")).FirstOrDefault();
            if (resource is null || resource.Elements().Any(e => e.Name != Dav + "collection"))
                throw new InvalidDataException("Le type de ressource WebDAV est inconnu.");
            long length = -1;
            var size = good.SelectMany(p => p.Elements(Dav + "getcontentlength")).FirstOrDefault()?.Value;
            if (size != null && (!long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out length) || length < 0))
                throw new InvalidDataException("La taille du fichier est invalide.");
            entries.Add(new(path, resource.Element(Dav + "collection") != null, length, good.SelectMany(p => p.Elements(Dav + "getetag")).FirstOrDefault()?.Value));
        }
        return (entries, bytes.Length);
    }

    private static bool IsSuccess(string? status)
    {
        var parts = status?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts is { Length: >= 2 } && int.TryParse(parts[1], out var code) && code is >= 200 and < 300;
    }

    private string? ChildPath(Uri address, string directory, string href)
    {
        ValidateEscapedPath(href);
        if (!Uri.TryCreate(address, href, out var uri) || uri.Scheme != _root.Scheme || uri.IdnHost != _root.IdnHost
            || uri.Port != _root.Port || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("Le chemin WebDAV sort de l’atelier.");
        var listed = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        var parent = Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/');
        if (listed == parent) return null;
        if (!listed.StartsWith(parent + "/", StringComparison.Ordinal)) throw new InvalidDataException("Le chemin WebDAV sort du dossier.");
        var child = listed[(parent.Length + 1)..];
        if (child.Contains('/')) throw new InvalidDataException("Le serveur a renvoyé un sous-dossier inattendu.");
        WorkshopCodec.ValidatePath(child);
        return directory.Length == 0 ? child : directory + "/" + child;
    }

    private static void ValidateEscapedPath(string uri)
    {
        if (uri.Contains('\\') || uri.Any(char.IsControl) || uri.Contains('?') || uri.Contains('#') || uri.StartsWith("//", StringComparison.Ordinal))
            throw new InvalidDataException("Le chemin WebDAV est invalide.");
        foreach (var part in uri.Split('/'))
        {
            var decoded = Uri.UnescapeDataString(part);
            if (decoded is "." or ".." || decoded.Contains('/') || decoded.Contains('\\') || decoded.Any(char.IsControl))
                throw new InvalidDataException("Le chemin WebDAV contient une traversée.");
        }
    }

    public async Task<WorkshopRemoteFile?> ReadAsync(string relativePath, int maximumBytes, CancellationToken cancellationToken = default)
    {
        if (maximumBytes is < 0 or > WorkshopCodec.SyncLimit) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        using var request = new HttpRequestMessage(HttpMethod.Get, Address(relativePath));
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException("Le serveur n’a pas renvoyé un fichier complet.");
        return new(await ReadBounded(response.Content, maximumBytes, cancellationToken).ConfigureAwait(false), response.Headers.ETag?.ToString());
    }

    private static async Task<byte[]> ReadBounded(HttpContent content, int maximum, CancellationToken token)
    {
        if (content.Headers.ContentLength > maximum) throw new InvalidDataException("Le fichier dépasse la limite autorisée.");
        using var buffer = new MemoryStream();
        using var source = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var bytes = new byte[32 * 1024];
        while (true)
        {
            int read = await source.ReadAsync(bytes.AsMemory(0, Math.Min(bytes.Length, maximum + 1 - (int)buffer.Length)), token).ConfigureAwait(false);
            if (read == 0)
            {
                if (content.Headers.ContentLength is { } length && length != buffer.Length)
                    throw new InvalidDataException("Le téléchargement est incomplet.");
                return buffer.ToArray();
            }
            if (buffer.Length + read > maximum) throw new InvalidDataException("Le fichier dépasse la limite autorisée.");
            buffer.Write(bytes, 0, read);
        }
    }

    public async Task CreateAsync(string relativePath, byte[] content, CancellationToken cancellationToken = default)
    {
        if (await TryCreateAsync(relativePath, content, cancellationToken, WorkshopCodec.SyncLimit).ConfigureAwait(false)) return;
        var existing = await ReadAsync(relativePath, content.Length, cancellationToken).ConfigureAwait(false);
        if (existing == null || !existing.Content.AsSpan().SequenceEqual(content))
            throw new IOException("Ce nom de fichier immuable contient déjà un autre changement.");
    }

    internal async Task<bool> TryCreateAsync(string relativePath, byte[] content, CancellationToken cancellationToken,
        int limit = WorkshopCodec.MetadataLimit)
    {
        if (content.Length > limit) throw new InvalidDataException(limit == WorkshopCodec.MetadataLimit
            ? "Le changement dépasse 256 Kio." : "Le fichier dépasse 32 Mio.");
        using var request = new HttpRequestMessage(HttpMethod.Put, Address(relativePath));
        request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        request.Content = new ByteArrayContent(content);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.PreconditionFailed) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task EnsureDirectoryAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(new HttpMethod("MKCOL"), Address(relativePath, true));
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        // Existing collections return 405. A subsequent operation on a non-collection will fail.
        if (response.StatusCode != HttpStatusCode.MethodNotAllowed) response.EnsureSuccessStatusCode();
    }

    public void Dispose() => _http.Dispose();
}
