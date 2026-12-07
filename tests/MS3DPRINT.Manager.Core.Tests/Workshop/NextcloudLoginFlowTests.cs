using System.Net;
using System.Text;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class NextcloudLoginFlowTests
{
    [Theory]
    [InlineData("cloud.exemple.fr", "https://cloud.exemple.fr/")]
    [InlineData(" https://exemple.fr/nextcloud/index.php/apps/files/?dir=/ ", "https://exemple.fr/nextcloud/")]
    [InlineData("https://exemple.fr:8443/remote.php/dav/files/lea/Atelier", "https://exemple.fr:8443/")]
    public void Server_address_is_reduced_to_the_nextcloud_base(string input, string expected) =>
        Assert.Equal(expected, NextcloudLoginFlow.NormalizeServer(input).AbsoluteUri);

    [Theory]
    [InlineData("http://cloud.exemple.fr")]
    [InlineData("https://lea:secret@cloud.exemple.fr")]
    [InlineData("")]
    public void Unsafe_or_empty_addresses_are_refused(string input) =>
        Assert.Throws<ArgumentException>(() => NextcloudLoginFlow.NormalizeServer(input));

    [Fact]
    public async Task Browser_approval_returns_login_app_password_and_webdav_account_folder()
    {
        var polls = 0;
        using var flow = new NextcloudLoginFlow(new Handler(request => (request.Method.Method, request.RequestUri!.AbsoluteUri) switch
        {
            ("POST", "https://cloud.test/nc/index.php/login/v2") => Json("""{"poll":{"token":"t","endpoint":"https://cloud.test/nc/login/v2/poll"},"login":"https://cloud.test/nc/login/v2/flow/x"}"""),
            ("POST", "https://cloud.test/nc/login/v2/poll") => ++polls < 2 ? new(HttpStatusCode.NotFound)
                : Json("""{"server":"https://cloud.test/nc","loginName":"lea@exemple.fr","appPassword":"app"}"""),
            ("GET", "https://cloud.test/nc/ocs/v2.php/cloud/user?format=json") when request.Headers.Authorization is not null
                => Json("""{"ocs":{"data":{"id":"lea martin"}}}"""),
            _ => new(HttpStatusCode.InternalServerError)
        }));
        var server = NextcloudLoginFlow.NormalizeServer("cloud.test/nc");
        var login = await flow.StartAsync(server);
        Assert.Equal("https://cloud.test/nc/login/v2/flow/x", login.LoginPage.AbsoluteUri);
        var credentials = await flow.WaitAsync(server, login, TimeSpan.Zero);
        Assert.Equal(("lea@exemple.fr", "app", "lea martin"), (credentials.LoginName, credentials.AppPassword, credentials.UserId));
        Assert.DoesNotContain("app", credentials.ToString());
        Assert.Equal("https://cloud.test/nc/remote.php/dav/files/lea%20martin/", NextcloudLoginFlow.FilesRoot(server, credentials.UserId).AbsoluteUri);
    }

    [Fact]
    public async Task Waiting_for_the_browser_survives_a_network_cut()
    {
        var polls = 0;
        using var flow = new NextcloudLoginFlow(new Handler(request => request.RequestUri!.AbsolutePath switch
        {
            "/login/v2/poll" => ++polls == 1 ? throw new HttpRequestException("Unable to resolve host")
                : Json("""{"server":"https://cloud.test","loginName":"lea","appPassword":"app"}"""),
            "/ocs/v2.php/cloud/user" => Json("""{"ocs":{"data":{"id":"lea"}}}"""),
            _ => new(HttpStatusCode.InternalServerError)
        }));
        var server = NextcloudLoginFlow.NormalizeServer("cloud.test");
        var login = new NextcloudLogin(new Uri("https://cloud.test/login/v2/flow/x"), new Uri("https://cloud.test/login/v2/poll"), "t");
        var credentials = await flow.WaitAsync(server, login, TimeSpan.Zero);
        Assert.Equal(("lea", 2), (credentials.UserId, polls));
    }

    [Fact]
    public async Task A_poll_address_on_another_server_is_refused()
    {
        using var flow = new NextcloudLoginFlow(new Handler(_ =>
            Json("""{"poll":{"token":"t","endpoint":"https://evil.test/poll"},"login":"https://cloud.test/login/v2/flow/x"}""")));
        await Assert.ThrowsAsync<InvalidDataException>(() => flow.StartAsync(NextcloudLoginFlow.NormalizeServer("cloud.test")));
    }

    [Fact]
    public async Task Sign_in_exchanges_the_account_password_for_an_app_password()
    {
        string? seenAuthorization = null;
        var handler = new Handler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == "https://cloud.test/ocs/v2.php/core/getapppassword?format=json")
            {
                seenAuthorization = request.Headers.Authorization?.ToString();
                Assert.Equal("true", request.Headers.GetValues("OCS-APIRequest").Single());
                return Json("""{"ocs":{"data":{"apppassword":"app-secret"}}}""");
            }
            if (request.RequestUri.AbsoluteUri == "https://cloud.test/ocs/v2.php/cloud/user?format=json")
                return Json("""{"ocs":{"data":{"id":"lea"}}}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var flow = new NextcloudLoginFlow(handler);
        var account = await flow.SignInAsync(new Uri("https://cloud.test/"), "lea@exemple.fr", "motdepasse");
        Assert.Equal(("lea@exemple.fr", "app-secret", "lea"), (account.LoginName, account.AppPassword, account.UserId));
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("lea@exemple.fr:motdepasse")), seenAuthorization);
    }

    [Fact]
    public async Task Sign_in_with_a_wrong_password_is_refused()
    {
        using var flow = new NextcloudLoginFlow(new Handler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => flow.SignInAsync(new Uri("https://cloud.test/"), "lea", "faux"));
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
