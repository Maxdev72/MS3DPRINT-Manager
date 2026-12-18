using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Desktop.Dashboard;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Components;
using MS3DPRINT.Manager.Ui.Components.Projects;
using MS3DPRINT.Manager.Ui.Layout;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Pages;

/// <summary>Demandes: entering a request by hand (telephone, salon, mail) and editing it.</summary>
public partial class Demandes
{
    // ───── New request ─────

    private bool creating;
    private string draftSource = "telephone", draftName = "", draftEmail = "", draftPhone = "", draftType = "", draftDetails = "";
    private string? draftError;
    /// <summary>The conversation of Discussions the request is made from: joined to it once created.</summary>
    private IReadOnlyList<MailCenter.Message> draftMails = [];

    /// <summary>The request entered by hand being corrected in the drawer; null when the drawer creates one.</summary>
    private string? editingRef;

    private void StartEdit(QuoteInbox.Quote data)
    {
        StartRequest();
        editingRef = data.Ref;
        (draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails) = (data.Source, data.FullName, data.Email, data.Phone, data.ProjectType, data.Details);
    }

    private void StartRequest()
    {
        editingRef = null;
        draftError = null;
        draftMails = [];
        draftSource = "telephone";
        draftEmail = draftName = draftPhone = draftType = draftDetails = "";
        creating = true;
        focusAfterRender = "#draft-name";
    }

    private static string NameFromAddress(string address) => address.Split('@')[0].Replace('.', ' ').Replace('_', ' ').Replace('-', ' ') is var words
        ? string.Join(' ', words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpper(word[0], French) + word[1..])) : "";

    private Task CreateRequest() => Run(async () =>
    {
        draftError = null;
        if (editingRef is { } edited)
        {
            try { await inbox!.UpdateManualAsync(edited, draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { draftError = ex.Message; return; }
            creating = false;
            editingRef = null;
            Notifications.Notify($"Demande {edited} corrigée.");
            return;
        }
        string reference;
        try { reference = await inbox!.CreateAsync(draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails, draftMails); }
        catch (ArgumentException ex) { draftError = ex.Message; return; }
        creating = false;
        Notifications.Notify($"Demande {reference} créée.");
        if (inbox!.Current.Items.TryGetValue(reference, out var item)) Select(item);
    });

    private Task JoinRunning(string reference) => Run(async () =>
    {
        await inbox!.LinkAsync(reference, draftMails);
        creating = false;
        Notifications.Notify($"Mail rattaché à la demande {reference}.");
        if (inbox.Current.Items.TryGetValue(reference, out var item)) Select(item);
    });
}
