using System.Collections.Concurrent;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>Binary content handed to the web interface without base64: a camera image, a 3D mesh…</summary>
public sealed record WebResource(byte[] Data, string ContentType);

/// <summary>
/// Content the pages load from https://local.ms3dprint/{key}: the host (WebView2) answers these requests with the
/// registered handler, which receives the query string. Nothing leaves the PC: this address is never on the network.
/// </summary>
public static class WebResources
{
    public const string Host = "local.ms3dprint";
    private static readonly ConcurrentDictionary<string, Func<string, Task<WebResource?>>> Handlers = new();

    /// <returns>The address of the content; <see cref="Remove"/> it when the page closes.</returns>
    public static string Add(Func<string, Task<WebResource?>> handler)
    {
        var key = Guid.NewGuid().ToString("N");
        Handlers[key] = handler;
        return $"https://{Host}/{key}";
    }

    public static string Add(WebResource resource) => Add(_ => Task.FromResult<WebResource?>(resource));

    public static void Remove(string url) => Handlers.TryRemove(url[(url.LastIndexOf('/') + 1)..], out _);

    /// <summary>The content for a request, or null when the address is unknown or has nothing yet.</summary>
    public static Task<WebResource?> Get(Uri uri) =>
        Handlers.TryGetValue(uri.AbsolutePath.Trim('/'), out var handler) ? handler(uri.Query) : Task.FromResult<WebResource?>(null);
}
