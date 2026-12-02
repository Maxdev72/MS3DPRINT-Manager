using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Desktop.Viewer;
using MS3DPRINT.Manager.Ui.Components;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ShellComponentTests : BunitContext
{
    public ShellComponentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<Dialogs>();
        Services.AddSingleton<Notifications>();
    }

    [Fact]
    public void Destructive_dialog_focuses_cancel_and_never_confirms_on_enter()
    {
        var host = Render<DialogHost>();
        var dialogs = Services.GetRequiredService<Dialogs>();
        _ = dialogs.ConfirmTrash("Devis.pdf", "Le fichier pourra être restauré depuis la corbeille.");

        var dialog = host.Find("dialog");
        Assert.Equal("false", dialog.GetAttribute("data-enter-confirms"));
        var buttons = host.FindAll("button");
        Assert.Equal("Annuler", buttons[0].TextContent);
        Assert.True(buttons[0].HasAttribute("autofocus"));
        Assert.False(buttons[1].HasAttribute("autofocus"));
        Assert.Contains("danger-solid", buttons[1].ClassName);
        Assert.Equal("Envoyer « Devis.pdf » à la corbeille ?", host.Find("h2").TextContent);
    }

    [Fact]
    public void Plain_question_confirms_on_enter_from_a_field()
    {
        var host = Render<DialogHost>();
        _ = Services.GetRequiredService<Dialogs>().ConfirmUpdate("1.5.1");

        Assert.Equal("true", host.Find("dialog").GetAttribute("data-enter-confirms"));
        Assert.True(host.Find("[data-primary]").HasAttribute("autofocus"));
        Assert.Equal("Plus tard", host.FindAll("button")[0].TextContent);
    }

    [Fact]
    public async Task Answer_closes_the_dialog_and_returns_the_choice()
    {
        var host = Render<DialogHost>();
        var answer = Services.GetRequiredService<Dialogs>().ConfirmRemoval("Ligne 2", "La ligne est retirée du devis.");

        host.Find("[data-primary]").Click();

        Assert.True(await answer);
        Assert.Empty(host.FindAll("dialog"));
    }

    [Fact]
    public async Task Escape_cancels()
    {
        var host = Render<DialogHost>();
        var answer = Services.GetRequiredService<Dialogs>().ConfirmRemoval("Ligne 2", "La ligne est retirée du devis.");

        host.Find("dialog").TriggerEvent("oncancel", EventArgs.Empty);

        Assert.False(await answer);
    }

    [Fact]
    public async Task A_new_question_cancels_the_previous_one()
    {
        var dialogs = new Dialogs();
        var first = dialogs.ConfirmRemoval("A", "a");
        _ = dialogs.ConfirmRemoval("B", "b");

        Assert.False(await first);
        Assert.Equal("Retirer « B » ?", dialogs.Current!.Heading);
    }

    [Fact]
    public void Trash_of_files_lists_each_name_under_their_folder()
    {
        var dialogs = new Dialogs();
        var folder = Path.Combine("C:", "Atelier", "Projet");
        _ = dialogs.ConfirmTrash([Path.Combine(folder, "a.stl"), Path.Combine(folder, "b.3mf")]);

        Assert.Equal("Envoyer 2 fichier(s) à la corbeille ?", dialogs.Current!.Heading);
        Assert.Equal(folder, dialogs.Current.LinesHeading);
        Assert.Equal(["a.stl", "b.3mf"], dialogs.Current.Lines);
    }

    [Fact]
    public void Toasts_show_two_at_most_and_never_the_same_twice()
    {
        var toasts = Render<Toasts>();
        var notifications = Services.GetRequiredService<Notifications>();

        notifications.Notify("Un");
        notifications.Notify("Un");
        notifications.Notify("Deux");
        notifications.Notify("Trois");

        var shown = toasts.FindAll(".toast-text > span").Select(e => e.TextContent).ToArray();
        Assert.Equal(["Trois", "Deux"], shown);
        // The repeated « Un » is one line of the centre with a counter.
        Assert.Equal(3, notifications.Entries.Count);
        Assert.Equal(2, notifications.Entries.Single(e => e.Title == "Un").Repeats);
    }

    [Fact]
    public void Error_toast_offers_the_details()
    {
        var toasts = Render<Toasts>();
        Services.GetRequiredService<Notifications>().Notify("Import impossible", error: true, detail: "Fichier verrouillé");

        Assert.Contains("error", toasts.Find(".toast").ClassName);
        Assert.Contains(toasts.FindAll("button"), b => b.TextContent == "Détails");
    }

    [Fact]
    public void Notification_history_keeps_the_last_200()
    {
        var notifications = new Notifications();
        for (var i = 0; i < 230; i++) notifications.Notify("Message " + i);

        Assert.Equal(Notifications.Kept, notifications.Entries.Count);
        Assert.Equal("Message 229", notifications.Entries[0].Title);
        Assert.Equal(200, notifications.Unread);
        notifications.MarkRead();
        Assert.Equal(0, notifications.Unread);
    }

    [Fact]
    public void Theme_choice_is_kept_between_sessions()
    {
        var path = Path.Combine(Path.GetTempPath(), "ms3dprint-ui-" + Guid.NewGuid().ToString("N"), "interface.json");
        try
        {
            Assert.True(new UiPreferences(path).Dark);
            new UiPreferences(path) { Dark = false }.ToString();
            Assert.False(new UiPreferences(path).Dark);
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, recursive: true); }
    }

    [Fact]
    public void Damaged_preferences_fall_back_to_the_dark_theme()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{ pas du json");
            Assert.True(new UiPreferences(path).Dark);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Mesh_packet_holds_counts_positions_then_indices()
    {
        var mesh = new MeshModel([new(0, 0, 0), new(1, 0, 0), new(0, 2, 3)], [0, 1, 2]);

        var packet = MeshPacket.Write(mesh);

        Assert.Equal(8 + 9 * 4 + 3 * 4, packet.Length);
        Assert.Equal(3, BitConverter.ToInt32(packet, 0));
        Assert.Equal(3, BitConverter.ToInt32(packet, 4));
        Assert.Equal(3f, BitConverter.ToSingle(packet, 8 + 8 * 4));
        Assert.Equal(2, BitConverter.ToInt32(packet, 8 + 9 * 4 + 2 * 4));
    }

    [Fact]
    public async Task Web_resources_answer_only_while_registered()
    {
        var url = WebResources.Add(new WebResource([1, 2, 3], "application/octet-stream"));
        var uri = new Uri(url + "?n=1");

        Assert.Equal(WebResources.Host, uri.Host);
        Assert.Equal([1, 2, 3], (await WebResources.Get(uri))!.Data);
        WebResources.Remove(url);
        Assert.Null(await WebResources.Get(uri));
    }
}
