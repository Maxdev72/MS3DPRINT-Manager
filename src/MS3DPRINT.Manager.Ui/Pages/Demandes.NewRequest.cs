using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Naming;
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

    /// <summary>The client chosen in the drawer; null while none was chosen by hand, the likely one being proposed.</summary>
    private string? draftClient;
    private List<ClientSummary>? allClients;
    private List<ClientSummary> AllClients => allClients ??= LoadClients();
    private List<ClientSummary> DraftLikely => Likely(AllClients, draftName, draftEmail);
    private string DraftClient { get => draftClient ?? DraftLikely.FirstOrDefault()?.ClientPath ?? ""; set => draftClient = value; }

    // Addresses anyone can have: their domain says nothing of the company.
    private static readonly HashSet<string> PublicDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "gmail.com", "googlemail.com", "hotmail.com", "hotmail.fr", "outlook.com", "outlook.fr", "live.com", "live.fr", "msn.com", "yahoo.com", "yahoo.fr",
        "icloud.com", "me.com", "aol.com", "orange.fr", "wanadoo.fr", "free.fr", "sfr.fr", "neuf.fr", "laposte.net", "bbox.fr", "gmx.fr", "gmx.com",
        "protonmail.com", "proton.me"
    };

    /// <summary>
    /// The clients of the workshop a request probably comes from, best first: the same address, then the same company domain
    /// (j.meziere@mpo.fr for a client written to at mpo.fr), then the same name.
    /// </summary>
    public static List<ClientSummary> Likely(IEnumerable<ClientSummary> clients, string name, string email)
    {
        var address = email.Trim();
        var at = address.IndexOf('@');
        var domain = at > 0 && !PublicDomains.Contains(address[(at + 1)..]) ? "@" + address[(at + 1)..] : "";
        var key = NameNormalizer.Normalize(name.Trim());
        int Rank(ClientSummary client)
        {
            var mail = client.Profile?.PrimaryContact?.Email?.Trim() ?? "";
            if (address.Length > 0 && mail.Equals(address, StringComparison.OrdinalIgnoreCase)) return 0;
            if (domain.Length > 0 && mail.EndsWith(domain, StringComparison.OrdinalIgnoreCase)) return 1;
            if (key.Length > 0 && (NameNormalizer.Normalize(client.DisplayName) == key || NameNormalizer.Normalize(client.Profile?.CompanyName ?? "") == key)) return 2;
            return 3;
        }
        return clients.Select(client => (Client: client, Rank: Rank(client))).Where(x => x.Rank < 3).OrderBy(x => x.Rank).Select(x => x.Client).ToList();
    }

    /// <summary>Attaches the open request, of the site or entered by hand, to a client of the workshop (or detaches it).</summary>
    private Task AttachClient(QuoteInbox.LocalQuote item, string? path) => Run(async () =>
    {
        var client = AllClients.FirstOrDefault(c => string.Equals(c.ClientPath, path, StringComparison.OrdinalIgnoreCase));
        await inbox!.SetClientAsync(item.Data.Ref, client?.ClientPath, client is null ? "Détachée de son client" : $"Rattachée au client {client.DisplayName}");
        if (inbox.Current.Items.TryGetValue(item.Data.Ref, out var saved)) known = Recognized(saved);
        Notifications.Notify(client is null ? "Demande détachée de son client." : $"Demande rattachée à {client.DisplayName}.");
    });

    /// <summary>The request entered by hand being corrected in the drawer; null when the drawer creates one.</summary>
    private string? editingRef;

    private void StartEdit(QuoteInbox.Quote data)
    {
        StartRequest();
        editingRef = data.Ref;
        (draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails) = (data.Source, data.FullName, data.Email, data.Phone, data.ProjectType, data.Details);
        draftClient = inbox?.Current.Items.GetValueOrDefault(data.Ref)?.ClientPath;
    }

    private void StartRequest()
    {
        editingRef = null;
        draftError = null;
        draftMails = [];
        draftClient = null;
        allClients = null;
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
            try { await inbox!.UpdateManualAsync(edited, draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails, DraftClient); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { draftError = ex.Message; return; }
            creating = false;
            editingRef = null;
            Notifications.Notify($"Demande {edited} corrigée.");
            return;
        }
        string reference;
        try { reference = await inbox!.CreateAsync(draftSource, draftName, draftEmail, draftPhone, draftType, draftDetails, draftMails, DraftClient); }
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
