using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Ui.Components;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class PageErrorBoundaryTests : BunitContext
{
    public PageErrorBoundaryTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<Notifications>();
        Services.AddSingleton<IDesktop>(new FileBrowserTests.FakeDesktop());
    }

    private sealed class FailingPage : ComponentBase
    {
        protected override void OnInitialized() => throw new InvalidOperationException("scène vide " + Marker);
        public static readonly string Marker = Guid.NewGuid().ToString("N");
    }

    [Fact]
    public void A_failing_page_shows_its_name_and_the_error_and_logs_it()
    {
        var page = Render<PageErrorBoundary>(p => p.Add(x => x.Page, "Rendu produit").AddChildContent<FailingPage>());

        Assert.Contains("« Rendu produit » ne peut pas s’afficher.", page.Markup);
        Assert.Contains("scène vide", page.Find(".page-error-detail").TextContent);
        Assert.Equal(["Réessayer", "Copier le détail", "Ouvrir le journal d’erreurs"], page.FindAll(".page-error-actions button").Select(b => b.TextContent.Trim()));
        Assert.Contains(FailingPage.Marker, File.ReadAllText(ErrorLog.DefaultPath));
    }
}
