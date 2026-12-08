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
    public async Task Changing_the_account_with_unsent_work_requires_explicit_confirmation()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var current = new MS3DPRINT.Manager.Companion.Services.NextcloudConnection("https://example.invalid/Atelier/", "owner", "secret");
            var calls = 0; Action? confirm = null;
            var page = new NextcloudConnectionPage(() => current, () => null, _ => { calls++; return Task.CompletedTask; },
                () => Task.CompletedTask, () => { }, (_, _, action) => confirm = action, () => 2, null, () => new FakeNextcloud());
            var window = new Window { Content = page }; window.Show();
            try
            {
                var boxes = page.GetVisualDescendants().OfType<TextBox>().ToDictionary(b => b.Name!);
                boxes["WorkshopSignInServer"].Text = "cloud.test";
                boxes["WorkshopSignInUser"].Text = "lea@exemple.fr"; boxes["WorkshopSignInPassword"].Text = "new-password";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => confirm is not null);
                Assert.Equal(0, calls);
                Assert.True(string.IsNullOrEmpty(boxes["WorkshopSignInPassword"].Text));
                confirm!(); await WaitFor(() => calls == 1);
                Assert.Equal(1, calls);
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
    public async Task Connected_settings_show_the_workshop_and_keep_the_assistant_behind_change()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            var current = new MS3DPRINT.Manager.Companion.Services.NextcloudConnection("https://cloud.test/remote.php/dav/files/lea/Mon%20Atelier/", "lea", "secret");
            var page = new NextcloudConnectionPage(() => current, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), describe: () => "Synchronisé à l’instant", legacyUnsent: () => 2);
            var window = new Window { Content = page }; window.Show();
            try
            {
                string[] texts() => page.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToArray();
                bool visible(string name) => page.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name).IsEffectivelyVisible;
                Assert.Contains("Dossier de l’atelier : Mon Atelier", texts());
                Assert.Contains(texts(), t => t.Contains("cloud.test"));
                Assert.Contains(texts(), t => t.StartsWith("2 ancienne"));
                Assert.False(visible("WorkshopSignInUser"));
                Click(page, "WorkshopChange");
                Assert.True(visible("WorkshopSignInUser"));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Sign_in_with_password_finds_the_single_workshop_and_forgets_the_typed_password()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? connected = null; var opened = false;
            var page = new NextcloudConnectionPage(() => connected, () => null, value => { connected = value; return Task.CompletedTask; },
                () => Task.CompletedTask, () => opened = true, (_, _, confirm) => confirm(), null, null, () => new FakeNextcloud());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInServer").Text = "cloud.test";
                Box("WorkshopSignInUser").Text = "lea@exemple.fr";
                Box("WorkshopSignInPassword").Text = "motdepasse";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => connected is not null);
                Assert.Equal(("https://cloud.test/remote.php/dav/files/lea/Atelier/", "lea@exemple.fr", "app"),
                    (connected!.WorkshopUrl, connected.Username, connected.AppPassword));
                Assert.True(opened);
                Assert.True(string.IsNullOrEmpty(Box("WorkshopSignInPassword").Text));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Wrong_password_says_so_and_keeps_the_identifier()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), null, null, () => new Refusing());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInUser").Text = "lea"; Box("WorkshopSignInPassword").Text = "faux";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Identifiant ou mot de passe incorrect") == true));
                Assert.Equal("lea", Box("WorkshopSignInUser").Text);
                Assert.True(string.IsNullOrEmpty(Box("WorkshopSignInPassword").Text));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Two_workshop_folders_are_not_connected_automatically()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? connected = null;
            var page = new NextcloudConnectionPage(() => connected, () => null, value => { connected = value; return Task.CompletedTask; },
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), null, null, () => new FakeNextcloud(twoWorkshops: true));
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInServer").Text = "cloud.test"; Box("WorkshopSignInUser").Text = "lea@exemple.fr"; Box("WorkshopSignInPassword").Text = "x";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => Has(page, "WorkshopWizardUse"));
                Assert.Null(connected);
                Assert.True(page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "WorkshopWizardUse").IsEffectivelyVisible);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Unreachable_server_says_so_and_keeps_the_identifier()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), null, null, () => new Unreachable());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInUser").Text = "lea"; Box("WorkshopSignInPassword").Text = "x";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("ne répond pas") == true));
                Assert.Equal("lea", Box("WorkshopSignInUser").Text);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    private sealed class Unreachable : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            throw new HttpRequestException("hors ligne");
    }

    private sealed class Refusing : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Apparence_saves_the_theme_and_the_accent_the_user_taps()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            var saved = new List<MS3DPRINT.Manager.Core.Storage.ThemeAppearance>();
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask, () => Task.CompletedTask, () => { }, (_, _, _) => { },
                appearance: (() => new MS3DPRINT.Manager.Core.Storage.ThemeAppearance(), saved.Add));
            var window = new Window { Content = page }; window.Show();
            try
            {
                Click(page, "AppearanceAccentGreen");
                var dark = page.GetVisualDescendants().OfType<Button>().Single(b => b.Content is TextBlock { Text: "Sombre" });
                dark.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(MS3DPRINT.Manager.Core.Storage.AccentPreference.Green, saved[0].Accent);
                Assert.Equal(new MS3DPRINT.Manager.Core.Storage.ThemeAppearance(MS3DPRINT.Manager.Core.Storage.ThemePreference.Dark, MS3DPRINT.Manager.Core.Storage.AccentPreference.Green), saved[^1]);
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

    private sealed class FakeNextcloud(bool twoWorkshops = false) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult((request.Method.Method, request.RequestUri!.AbsoluteUri) switch
            {
                ("POST", "https://cloud.test/index.php/login/v2") => Json("""{"poll":{"token":"t","endpoint":"https://cloud.test/login/v2/poll"},"login":"https://cloud.test/login/v2/flow/x"}"""),
                ("POST", "https://cloud.test/login/v2/poll") => Json("""{"server":"https://cloud.test","loginName":"lea@exemple.fr","appPassword":"app"}"""),
                ("GET", "https://cloud.test/ocs/v2.php/core/getapppassword?format=json") => Json("""{"ocs":{"data":{"apppassword":"app"}}}"""),
                ("GET", "https://cloud.test/ocs/v2.php/cloud/user?format=json") => Json("""{"ocs":{"data":{"id":"lea"}}}"""),
                ("PROPFIND", "https://cloud.test/remote.php/dav/files/lea/") => Listing("/remote.php/dav/files/lea/", twoWorkshops ? ["Atelier", "Autre", ".cache"] : ["Atelier", ".cache"]),
                ("PROPFIND", "https://cloud.test/remote.php/dav/files/lea/Autre/") => Listing("/remote.php/dav/files/lea/Autre/", "01_CLIENTS"),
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

}
