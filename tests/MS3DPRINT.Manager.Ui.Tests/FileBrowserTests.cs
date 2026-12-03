using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Ui.Components.Files;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class FileBrowserTests : BunitContext, IDisposable
{
    internal sealed class FakeDesktop : IDesktop
    {
        public IReadOnlyList<string> Picked { get; set; } = [];
        public event Action<string, IReadOnlyList<string>>? FilesDropped { add { } remove { } }
        public event Action<IReadOnlyList<string>, string?>? ModelsDownloaded { add { } remove { } }
        public void OpenModelBrowser(IReadOnlyList<(string Title, string Url)> pages) { }
        public void ReleaseDownloads(IReadOnlyList<string> paths) { }
        public event Action? CloseRequested { add { } remove { } }
        public void CloseWith(bool quit) { }
        public void ResetCloseChoice() { }
        public void Restart() { }
        public event Action? WindowsChanged { add { } remove { } }
        public bool IsWindowOpen(string path) => false;
        public void CloseWindow(string path) { }
        public event Action? Activated { add { } remove { } }
        public event Action<string>? PageRequested { add { } remove { } }
        public Task<string?> PickFile(string title, string filter) => Task.FromResult<string?>(null);
        public Task<IReadOnlyList<string>> PickFiles(string title) => Task.FromResult(Picked);
        public Task<string?> PickFolder(string title) => Task.FromResult<string?>(null);
        public Task<string?> PickSaveFile(string title, string suggestedName, string filter) => Task.FromResult<string?>(null);
        public bool OpenFile(string path) => true;
        public string? OpenWith(string path) => null;
        public void OpenWindow(string path, string title) { }
        public void OpenFolder(string path) { }
        public bool OpenBrowser(string url) => false;
        public void Quit() { }
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ms3dprint-files-" + Guid.NewGuid().ToString("N"));
    private readonly string _outside = Path.Combine(Path.GetTempPath(), "ms3dprint-source-" + Guid.NewGuid().ToString("N"));
    private readonly FakeDesktop _desktop = new();

    public FileBrowserTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Directory.CreateDirectory(Path.Combine(_root, "Dossier"));
        File.WriteAllText(Path.Combine(_root, "plan.pdf"), "pdf");
        File.WriteAllText(Path.Combine(_root, "piece.stl"), "solid");
        Directory.CreateDirectory(_outside);
        Services.AddSingleton<IDesktop>(_desktop);
        Services.AddScoped<Dialogs>();
        Services.AddSingleton<Notifications>();
        Services.AddScoped<FileOpener>();
    }

    void IDisposable.Dispose()
    {
        Directory.Delete(_root, true);
        Directory.Delete(_outside, true);
    }

    private IRenderedComponent<FileBrowser> Browser()
    {
        var browser = Render<FileBrowser>(p => p.Add(f => f.Root, _root).Add(f => f.BrowseRoot, _root).Add(f => f.Directory, _root));
        browser.WaitForElement(".file-table", TimeSpan.FromSeconds(5));
        return browser;
    }

    [Fact]
    public void Lists_folders_first_then_files_and_filters_by_name()
    {
        var browser = Browser();

        Assert.Equal(["Dossier", "piece.stl", "plan.pdf"], browser.FindAll(".file-texts strong").Select(e => e.TextContent));
        Assert.Equal("2 fichiers · 1 dossier", browser.Find(".status").TextContent);

        browser.Find("input[type=search]").Input("plan");
        browser.WaitForAssertion(() => Assert.Equal(["plan.pdf"], browser.FindAll(".file-texts strong").Select(e => e.TextContent)));
    }

    [Fact]
    public void Ctrl_A_selects_the_shown_files_and_Escape_clears_them()
    {
        var browser = Browser();

        browser.Find(".file-table").KeyDown(new KeyboardEventArgs { Key = "a", CtrlKey = true });
        browser.WaitForAssertion(() => Assert.Contains("2 fichiers sélectionnés", browser.Find(".selection-bar").TextContent));

        browser.Find(".file-table").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        browser.WaitForAssertion(() => Assert.Empty(browser.FindAll(".selection-bar")));
    }

    [Fact]
    public void Deleting_the_selection_asks_first_with_the_file_names()
    {
        var browser = Browser();
        browser.Find(".file-table").KeyDown(new KeyboardEventArgs { Key = "a", CtrlKey = true });

        browser.Find(".file-table").KeyDown(new KeyboardEventArgs { Key = "Delete" });

        var dialogs = Services.GetRequiredService<Dialogs>();
        browser.WaitForAssertion(() => Assert.NotNull(dialogs.Current));
        Assert.Equal("Envoyer 2 fichier(s) à la corbeille ?", dialogs.Current!.Heading);
        Assert.Equal(["piece.stl", "plan.pdf"], dialogs.Current.Lines);
        dialogs.Answer(false);
        Assert.True(File.Exists(Path.Combine(_root, "plan.pdf")));
    }

    [Fact]
    public void Import_copies_the_file_and_keeps_the_source_unless_asked()
    {
        var source = Path.Combine(_outside, "nouveau.3mf");
        File.WriteAllText(source, "3mf");
        _desktop.Picked = [source];
        var browser = Browser();

        browser.FindAll("button").First(b => b.TextContent.Contains("Importer des fichiers")).Click();
        browser.WaitForElement(".drawer [data-primary]", TimeSpan.FromSeconds(5)).Click();
        browser.WaitForAssertion(() => Assert.Contains(browser.FindAll(".drawer button"), b => b.TextContent == "Conserver les sources"), TimeSpan.FromSeconds(5));
        browser.FindAll(".drawer button").First(b => b.TextContent == "Conserver les sources").Click();

        browser.WaitForAssertion(() => Assert.Contains("Import terminé", browser.Find(".import-banner").TextContent), TimeSpan.FromSeconds(5));
        Assert.True(File.Exists(Path.Combine(_root, "nouveau.3mf")));
        Assert.True(File.Exists(source));
    }
}
