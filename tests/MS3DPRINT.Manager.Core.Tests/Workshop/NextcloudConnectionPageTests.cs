using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Core.Tests.Estimates;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

[Collection("WorkspaceEnvironment")]
public sealed class NextcloudConnectionPageTests
{
    [Fact]
    public async Task Remembered_connection_loaded_after_construction_populates_the_form_without_discarding_a_draft()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? current = null;
            var page = new NextcloudConnectionPage(() => current, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm());
            var window = new Window { Content = page }; window.Show();
            try
            {
                current = new("https://example.invalid/Atelier/", "owner", "secret");
                page.Refresh();
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                Assert.Equal(current.WorkshopUrl, boxes["WorkshopDavUrl"].Text);
                Assert.Equal("owner", boxes["WorkshopDavUser"].Text);
                Assert.False(page.HasChanges);
                boxes["WorkshopDavUser"].Text = "draft";
                current = current with { Username = "other" };
                page.Refresh();
                Assert.Equal("draft", boxes["WorkshopDavUser"].Text);
                Assert.True(page.HasChanges);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Changing_the_account_with_unsent_work_requires_explicit_confirmation()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var current = new MS3DPRINT.Manager.Companion.Services.NextcloudConnection("https://example.invalid/Atelier/", "owner", "secret");
            var calls = 0; Action? confirm = null;
            var page = new NextcloudConnectionPage(() => current, () => null, _ => { calls++; return Task.CompletedTask; },
                () => Task.CompletedTask, () => { }, (_, _, action) => confirm = action, () => 2);
            var window = new Window { Content = page }; window.Show();
            try
            {
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                boxes["WorkshopDavUser"].Text = "other"; boxes["WorkshopDavPassword"].Text = "new-password";
                page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkshopDavConnect").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitFor(() => confirm is not null);
                Assert.Equal(0, calls);
                Assert.Equal("other", boxes["WorkshopDavUser"].Text);
                confirm!(); await WaitFor(() => calls == 1);
                Assert.Equal(1, calls);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Invalid_address_never_calls_the_connection_and_network_failure_keeps_the_form()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var calls = 0;
            var page = new NextcloudConnectionPage(() => null, () => null,
                _ => { calls++; throw new IOException("failed"); }, () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm());
            var window = new Window { Content = page }; window.Show();
            try
            {
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                boxes["WorkshopDavUrl"].Text = "http://example.invalid/Atelier/";
                boxes["WorkshopDavUser"].Text = "user"; boxes["WorkshopDavPassword"].Text = "secret";
                var save = page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkshopDavConnect");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(20);
                Assert.Equal(0, calls);
                boxes["WorkshopDavUrl"].Text = "https://example.invalid/Atelier/";
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitFor(() => calls == 1 && page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Connexion impossible") == true));
                Assert.Equal("secret", boxes["WorkshopDavPassword"].Text);
                Assert.True(page.HasChanges);
                Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Connexion impossible") == true);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Wizard_logs_in_through_the_browser_and_connects_the_chosen_workshop_folder()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? connected = null;
            Uri? browser = null;
            var page = new NextcloudConnectionPage(() => connected, () => null, value => { connected = value; return Task.CompletedTask; },
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), null,
                address => { browser = address; return Task.CompletedTask; }, () => new FakeNextcloud());
            var window = new Window { Content = page }; window.Show();
            try
            {
                page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkshopWizardServer").Text = "cloud.test";
                Click(page, "WorkshopWizardStart");
                await WaitFor(() => Has(page, "WorkshopWizardFolder-Atelier"));
                Assert.Equal("https://cloud.test/login/v2/flow/x", browser!.AbsoluteUri);
                Assert.False(Has(page, "WorkshopWizardFolder-.cache"));
                Click(page, "WorkshopWizardFolder-Atelier");
                await WaitFor(() => page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Atelier MS3DPRINT reconnu") == true));
                Click(page, "WorkshopWizardUse");
                await WaitFor(() => connected is not null);
                Assert.Equal(("https://cloud.test/remote.php/dav/files/lea/Atelier/", "lea@exemple.fr", "app"),
                    (connected!.WorkshopUrl, connected.Username, connected.AppPassword));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Manual_webdav_form_stays_hidden_until_advanced_connection_is_opened()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Url() => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkshopDavUrl");
                Assert.False(Url().IsEffectivelyVisible);
                Assert.True(page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkshopWizardServer").IsEffectivelyVisible);
                Click(page, "WorkshopAdvancedToggle");
                Assert.True(Url().IsEffectivelyVisible);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    private static bool Has(Control page, string name) => page.GetVisualDescendants().OfType<Button>().Any(b => b.Name == name);
    private static void Click(Control page, string name) =>
        page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500 && !condition(); attempt++) await Task.Delay(10);
        Assert.True(condition());
    }

    private sealed class FakeNextcloud : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult((request.Method.Method, request.RequestUri!.AbsoluteUri) switch
            {
                ("POST", "https://cloud.test/index.php/login/v2") => Json("""{"poll":{"token":"t","endpoint":"https://cloud.test/login/v2/poll"},"login":"https://cloud.test/login/v2/flow/x"}"""),
                ("POST", "https://cloud.test/login/v2/poll") => Json("""{"server":"https://cloud.test","loginName":"lea@exemple.fr","appPassword":"app"}"""),
                ("GET", "https://cloud.test/ocs/v2.php/cloud/user?format=json") => Json("""{"ocs":{"data":{"id":"lea"}}}"""),
                ("PROPFIND", "https://cloud.test/remote.php/dav/files/lea/") => Listing("/remote.php/dav/files/lea/", "Atelier", ".cache"),
                ("PROPFIND", "https://cloud.test/remote.php/dav/files/lea/Atelier/") => Listing("/remote.php/dav/files/lea/Atelier/", ".ms3dprint-manager", "01_CLIENTS"),
                _ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)
            });

        private static HttpResponseMessage Json(string body) => new(System.Net.HttpStatusCode.OK) { Content = new StringContent(body) };

        private static HttpResponseMessage Listing(string folder, params string[] children)
        {
            static string Item(string href) => $"<d:response><d:href>{href}</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>";
            var body = "<d:multistatus xmlns:d=\"DAV:\">" + Item(folder) + string.Concat(children.Select(child => Item(folder + child + "/"))) + "</d:multistatus>";
            return new((System.Net.HttpStatusCode)207) { Content = new StringContent(body) };
        }
    }

    [Fact]
    public async Task Leaving_typed_credentials_requires_confirmation()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            Action? confirm = null; var left = false;
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, action) => confirm = action);
            var window = new Window { Content = page }; window.Show();
            try
            {
                page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkshopDavUser").Text = "draft";
                page.RequestLeave(() => left = true);
                Assert.NotNull(confirm); Assert.False(left); Assert.True(page.HasChanges);
                confirm!();
                Assert.True(left); Assert.False(page.HasChanges);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }
}
