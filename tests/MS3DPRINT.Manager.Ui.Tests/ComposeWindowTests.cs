using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Components.Mail;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>The new message over every page: what is written outlives the window that showed it (a change of page).</summary>
public sealed class ComposeWindowTests : BunitContext, IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "manager-compose-" + Guid.NewGuid());

    public ComposeWindowTests()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "comptes"), "[{\"id\":\"b\",\"kind\":\"ionos\",\"address\":\"atelier@example.invalid\",\"password\":\"fictif\"}]");
        Services.AddSingleton(new MailCenter(folder, bytes => bytes, bytes => bytes));
        Services.AddSingleton<IDesktop>(new FileBrowserTests.FakeDesktop());
        Services.AddSingleton<Notifications>();
        Services.AddScoped<ComposeState>();
        Services.AddScoped<FileOpener>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void MessageBegunSurvivesLeavingThePage()
    {
        var state = Services.GetRequiredService<ComposeState>();
        var window = Render<ComposeWindow>();
        Assert.Empty(window.FindAll(".compose-window"));

        state.Start("b", "lea@example.invalid");
        window.Find(".compose-row input[maxlength]").Input("Devis figurine");
        state.Body = "<p>Bonjour Léa</p>";
        state.Files.Add(@"C:\atelier\devis.pdf");
        // Another page: this window goes, a new one comes with the next.
        window.Dispose();
        var again = Render<ComposeWindow>();

        Assert.Equal("Devis figurine", again.Find("#compose-title").TextContent);
        Assert.Equal("lea@example.invalid", again.Find("#new-to").GetAttribute("value"));
        Assert.Contains("devis.pdf", again.Find(".discussions-files").TextContent);
        Assert.True(state.HasText);
    }

    [Fact]
    public async Task AMessageBegunIsReplacedOnlyWhenTheUserAgrees()
    {
        var state = new ComposeState();
        var dialogs = new Dialogs();
        Assert.True(await state.MayReplace(dialogs, "le message au client"));
        Assert.Null(dialogs.Current);

        state.Body = "<p>Bonjour Léa</p>";
        var asked = state.MayReplace(dialogs, "le message au client");
        Assert.Equal("Remplacer le message en cours ?", dialogs.Current?.Heading);
        Assert.True(dialogs.Current!.Destructive);
        dialogs.Answer(false);
        Assert.False(await asked);
    }

    [Fact]
    public void WritingAgainKeepsTheMessageBegunAndClosingKeepsIt()
    {
        var state = Services.GetRequiredService<ComposeState>();
        var window = Render<ComposeWindow>();
        state.Start("b", "lea@example.invalid");
        state.Body = "<p>Bonjour</p>";
        state.Close();
        Assert.Empty(window.FindAll(".compose-window"));

        // « Écrire » on another conversation brings back the message begun rather than a blank one.
        state.Start("b", "lucas@example.invalid");
        Assert.Equal("lea@example.invalid", state.To);
        Assert.NotEmpty(window.FindAll(".compose-window"));

        state.Clear();
        state.Start("b", "lucas@example.invalid");
        Assert.Equal("lucas@example.invalid", state.To);
    }

    [Fact]
    public void FoldedDownWindowShowsOnlyItsBar()
    {
        var state = Services.GetRequiredService<ComposeState>();
        var window = Render<ComposeWindow>();
        state.Start("b");
        state.Minimize();
        Assert.Contains("min", window.Find(".compose-window").ClassList);
        Assert.Empty(window.FindAll(".compose-body"));
    }

    [Fact]
    public void AttachmentsShowTheirPictureSizeAndAWarningWhenTooHeavy()
    {
        var picture = Path.Combine(folder, "photo.png");
        var model = Path.Combine(folder, "piece.stl");
        var quote = Path.Combine(folder, "devis.pdf");
        File.WriteAllBytes(picture, new byte[2048]);
        File.WriteAllText(model, "solid x\nendsolid x\n");
        File.WriteAllBytes(quote, new byte[10]);
        var files = new List<string> { picture, model, quote };

        var list = Render<AttachmentList>(p => p.Add(x => x.Files, files));

        var tiles = list.FindAll(".attach-tile");
        Assert.Equal(3, tiles.Count);
        Assert.Single(tiles[0].QuerySelectorAll("img.attach-thumb"));
        Assert.Single(tiles[1].QuerySelectorAll("img.attach-thumb"));
        // A PDF shows its icon, never a broken picture.
        Assert.Contains("thumb-none", tiles[2].ClassList);
        Assert.Contains("2 Ko", tiles[0].TextContent);
        Assert.Contains("3 fichiers", list.Find(".attach-total").TextContent);
        Assert.DoesNotContain("warn", list.Find(".attach-total").ClassList);

        list.FindAll(".attach-remove")[2].Click();
        Assert.Equal([picture, model], files);

        using (var heavy = File.Create(Path.Combine(folder, "gros.zip"))) heavy.SetLength(AttachmentList.Heavy + 1);
        files.Add(Path.Combine(folder, "gros.zip"));
        list.Render();
        Assert.Contains("warn", list.Find(".attach-total").ClassList);
        Assert.Contains("trop lourd", list.Find(".attach-total").TextContent);
    }

    [Theory]
    [InlineData(512, "512 o")]
    [InlineData(2048, "2 Ko")]
    [InlineData(5 * 1024 * 1024 + 300 * 1024, "5,3 Mo")]
    public void SizesReadLikeTheExplorer(long bytes, string shown)
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new("fr-FR");
        try { Assert.Equal(shown, AttachmentList.Size(bytes)); }
        finally { System.Globalization.CultureInfo.CurrentCulture = previous; }
    }

    public new void Dispose()
    {
        base.Dispose();
        try { Directory.Delete(folder, true); } catch (IOException) { }
    }
}
