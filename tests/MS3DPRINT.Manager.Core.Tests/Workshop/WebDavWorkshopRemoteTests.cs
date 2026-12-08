using System.Net;
using System.Text;
using System.Text.Json;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class WebDavWorkshopRemoteTests
{
    private static readonly Uri Root = new("https://cloud.example.test/dav/Atelier/");
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken token) =>
            Task.FromResult(respond(message));
    }

    [Fact]
    public async Task Listing_authenticates_depth_one_and_decodes_safe_immediate_children()
    {
        using var remote = new WebDavWorkshopRemote(Root, "alice", "secret", new Handler(request =>
        {
            Assert.Equal("PROPFIND", request.Method.Method);
            Assert.Equal("1", Assert.Single(request.Headers.GetValues("Depth")));
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            return Listing("/dav/Atelier/Plans/a%20b.pdf");
        }));
        var entry = Assert.Single(await remote.ListAsync("Plans"));
        Assert.Equal("Plans/a b.pdf", entry.Path);
        Assert.Equal(12, entry.Length);
        Assert.DoesNotContain("secret", remote.Identity);
    }

    [Theory]
    [InlineData("https://elsewhere.test/dav/Atelier/Plans/file.txt")]
    [InlineData("/dav/Atelier/PlansExtra/file.txt")]
    [InlineData("/dav/Atelier/Plans/foo%2Fbar")]
    [InlineData("/dav/Atelier/Plans/%2e%2e/name")]
    [InlineData("/dav/Atelier/Plans/foo%5cbar")]
    [InlineData("/dav/Atelier/Plans/%252e%252e")]
    public async Task Malformed_or_external_listing_is_rejected(string href)
    {
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(_ => Listing(href)));
        await Assert.ThrowsAnyAsync<Exception>(() => remote.ListAsync("Plans"));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a\\b")]
    [InlineData("https://elsewhere.test/a")]
    [InlineData("/x")]
    [InlineData("docs/%2e%2e/internal")]
    public async Task Invalid_request_path_never_reaches_transport(string path)
    {
        var requests = 0;
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(_ => { requests++; return new(HttpStatusCode.OK); }));
        await Assert.ThrowsAnyAsync<Exception>(() => remote.ReadAsync(path, 256));
        Assert.Equal(0, requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Redirect)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Auth_and_redirect_fail_the_read(HttpStatusCode code)
    {
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(_ => new(code)));
        await Assert.ThrowsAnyAsync<Exception>(() => remote.ListAsync("Plans"));
    }

    [Fact]
    public async Task Immutable_retry_compares_bytes_and_bounds_gets()
    {
        byte[] existing = [1, 2, 3];
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(request =>
        {
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal("*", Assert.Single(request.Headers.IfNoneMatch).Tag);
                return new(HttpStatusCode.PreconditionFailed);
            }
            Assert.Equal(HttpMethod.Get, request.Method);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(existing) };
        }));
        await remote.CreateAsync("change.json", existing);
        await Assert.ThrowsAnyAsync<Exception>(() => remote.CreateAsync("change.json", [4, 5, 6]));
        await Assert.ThrowsAnyAsync<Exception>(() => remote.ReadAsync("change.json", 2));
        Assert.ThrowsAny<Exception>(() => new WebDavWorkshopRemote(new Uri("http://cloud.example.test/"), "u", "p"));
    }

    [Fact]
    public async Task Partial_content_for_a_whole_document_is_never_cached_as_a_successful_download()
    {
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(_ =>
            new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent([1, 2, 3]) }));
        await Assert.ThrowsAnyAsync<Exception>(() => remote.ReadAsync("doc.pdf", 1024));
    }

    [Fact]
    public async Task Listings_and_downloads_share_one_32_MiB_budget()
    {
        const int fileSize = 256 * 1024;
        var ids = Enumerable.Range(0, 127).Select(_ => Guid.NewGuid()).ToArray();
        var workspace = Guid.NewGuid();
        const string open = "<d:multistatus xmlns:d='DAV:'>";
        const string close = "</d:multistatus>";
        var spent = new ProbeContent(Encoding.UTF8.GetBytes(open + new string(' ', fileSize) + close));
        using var remote = new WebDavWorkshopRemote(Root, "u", "p", new Handler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Get)
            {
                if (path.EndsWith("mobile-workspace-id.txt")) return new(HttpStatusCode.OK) { Content = new StringContent(workspace.ToString()) };
                var task = WorkTask.New("Exemple", 0) with { Id = Guid.Parse(Path.GetFileNameWithoutExtension(path)) };
                var bytes = JsonSerializer.SerializeToUtf8Bytes(task);
                var padded = new byte[fileSize];
                padded.AsSpan().Fill(32);
                bytes.CopyTo(padded, 0);
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent(padded) };
            }
            if (path.EndsWith("/changes/")) return new((HttpStatusCode)207) { Content = spent };
            var entries = path.EndsWith("/tasks/") ? string.Concat(ids.Select(id =>
                $"<d:response><d:href>{path}{id}.json</d:href><d:propstat><d:prop><d:resourcetype/></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>")) : "";
            return new((HttpStatusCode)207) { Content = new StringContent(open + entries + close) };
        }));
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var session = new WorkshopSession(dir, remote);
            await session.RefreshAsync();
            // The folders are listed together, so this listing is read first; its bytes count, and the downloads then overflow.
            Assert.True(spent.Opened);
            Assert.NotNull(session.Problem);
            Assert.Null(session.State);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    private sealed class ProbeContent(byte[] bytes) : HttpContent
    {
        public bool Opened;
        protected override bool TryComputeLength(out long length) { length = bytes.Length; return true; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            Opened = true;
            return stream.WriteAsync(bytes).AsTask();
        }
    }

    private static HttpResponseMessage Listing(string href) => new((HttpStatusCode)207)
    {
        Content = new StringContent($"""
            <d:multistatus xmlns:d="DAV:"><d:response><d:href>{href}</d:href><d:propstat><d:prop>
            <d:resourcetype/><d:getcontentlength>12</d:getcontentlength><d:getetag>"etag"</d:getetag>
            </d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response></d:multistatus>
            """, Encoding.UTF8, "application/xml")
    };
}
