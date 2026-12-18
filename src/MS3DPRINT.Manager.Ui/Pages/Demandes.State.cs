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

/// <summary>Demandes: the state of the page, the texts it shows, loading and selecting a request.</summary>
public partial class Demandes
{
    // ───── State ─────

    private static readonly System.Globalization.CultureInfo French = new("fr-FR");
    private string? focusAfterRender;
    private string baseline = "", offerBaseline = "";
    private string? saveError, saveField, conflictNotice;
    private string? Invalid(string id) => saveField == id ? "true" : null;
    private string? ErrorDescription(string id) => saveField == id ? "demandes-save-error" : null;
    private string InvalidFollowup(string id, string message) { saveField = id; return message; }
    private static string EffectiveStatus(QuoteInbox.LocalQuote item) => item.Pending?.Update.Status ?? item.Data.Status;
    private static string StageClass(string value) => value switch { "gagne" => "ok", "infos_demandees" or "devis_envoye" => "info", "perdu" or "spam" => "", _ => "warn" };
    private static bool IsWaiting(string value) => Core.Workshop.Requests.IsWaiting(value);
    /// <summary>Lost for now but to recontact: it comes back in Relancer on its date.</summary>
    private static bool Postponed(QuoteInbox.LocalQuote item) => EffectiveStatus(item) == "perdu" && (item.Pending?.Update.LostReason ?? item.Data.LostReason) == "budget_reporte";
    /// <summary>The stage in a word for the head of the sheet; a lost request says why.</summary>
    /// <summary>« À traiter · Nouvelle », « Devis envoyé », « Perdue · motif »: the step shown and, within À traiter, where it stands.</summary>
    private static string StageLine(QuoteInbox.LocalQuote item, string stage) => Core.Workshop.Requests.Lane(stage) switch
    {
        "traiter" when !Postponed(item) => "À traiter · " + Within.First(x => x.Status == stage).Label,
        "devis" => "Devis envoyé",
        "gagne" => "Gagnée",
        _ => StageText(item, stage)
    };

    private static string StageText(QuoteInbox.LocalQuote item, string stage) => stage switch
    {
        "spam" => "Spam",
        "perdu" => "Perdue · " + Losses.GetValueOrDefault(item.Pending?.Update.LostReason ?? item.Data.LostReason, "motif non renseigné"),
        _ => Postponed(item) ? "Projet reporté" : Core.Workshop.Requests.MoveLabel(stage)
    };

    /// <summary>What happened after the request, oldest first: notes and steps of the journal (the mails stay in Email).</summary>
    private static IEnumerable<QuoteInbox.Entry> Timeline(QuoteInbox.LocalQuote item) =>
        item.Journal.Where(e => e.Text != "Demande reçue").Select(e => Readable(e, item.Data)).OrderBy(e => e.At);

    /// <summary>A stage written by its code in the journal (« Étape demandée : infos_demandees ») read by its name.</summary>
    private static QuoteInbox.Entry Readable(QuoteInbox.Entry entry, QuoteInbox.Quote data)
    {
        var text = entry.Text;
        if (text.LastIndexOf(": ", StringComparison.Ordinal) is var at and > 0 && Stages.ContainsKey(text[(at + 2)..].Trim()))
            text = text[..(at + 2)] + Core.Workshop.Requests.MoveLabel(text[(at + 2)..].Trim());
        // « E-mail envoyé : Re: [Devis] Martine Vallade · Modélisation [MS3-…] »: the sheet already says whose and which.
        text = text.Replace($" [{data.Ref}]", "", StringComparison.OrdinalIgnoreCase);
        if (data.FullName.Length > 0) text = text.Replace(data.FullName + " · ", "", StringComparison.OrdinalIgnoreCase);
        return entry with { Text = text.Trim() };
    }

    /// <summary>What the client wants, in their words (the description of the form), else the kind of request.</summary>
    private static string Wish(QuoteInbox.Quote data) =>
        FormFields(data.Details)?.FirstOrDefault(x => x.Label.Equals("Description", StringComparison.OrdinalIgnoreCase)).Value is { Length: > 0 } wish ? System.Text.RegularExpressions.Regex.Replace(wish.Replace('\n', ' '), @"^(bonjour|bonsoir|salut|hello)\b[\s,!.]*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        : string.IsNullOrWhiteSpace(data.ProjectType) ? "Demande" : data.ProjectType;

    /// <summary>Lines of the site's form that the sheet already shows elsewhere (title, Coordonnées).</summary>
    private static readonly HashSet<string> ShownElsewhere = new(StringComparer.OrdinalIgnoreCase) { "Type de projet", "Nom complet", "Email", "E-mail", "Téléphone", "Page d'origine", "Page d’origine" };

    /// <summary>
    /// The site's form (« Label : valeur » lines, « ---- Section ---- » rules) as its fields, without what the sheet shows elsewhere;
    /// a line without a label continues the field above. Null for free text (a manual request, a mail): it is shown as written.
    /// </summary>
    internal static List<(string Label, string Value)>? FormFields(string text)
    {
        if (!text.Contains("\n----", StringComparison.Ordinal)) return null;
        var fields = new List<(string Label, string Value)>();
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("----", StringComparison.Ordinal)) continue;
            var colon = line.IndexOf(" :", StringComparison.Ordinal);
            if (colon is > 0 and <= 40) fields.Add(Field(line[..colon].Trim().TrimStart('-', ' '), line[(colon + 2)..].Trim()));
            else if (fields.Count > 0) fields[^1] = (fields[^1].Label, (fields[^1].Value + "\n" + line).Trim());
        }
        fields.RemoveAll(x => x.Value.Length == 0 || ShownElsewhere.Contains(x.Label));
        // What the client wants comes first, the details after.
        var wish = fields.FindIndex(x => x.Label.Equals("Description", StringComparison.OrdinalIgnoreCase));
        if (wish > 0) { var first = fields[wish]; fields.RemoveAt(wish); fields.Insert(0, first); }
        return fields.Count > 0 ? fields : null;
    }

    /// <summary>
    /// A file field of the site comes as « - Champ : reference_image | Nom : photo.png | Taille : 143890 octets »:
    /// it reads « Image de référence : photo.png · 140,5 Ko ».
    /// </summary>
    private static (string Label, string Value) Field(string label, string value)
    {
        var parts = value.Split(" | ", StringSplitOptions.TrimEntries);
        if (parts.Length < 2 || !parts[1].StartsWith("Nom :", StringComparison.Ordinal)) return (label, value);
        var name = parts[1]["Nom :".Length..].Trim();
        var size = parts.FirstOrDefault(p => p.StartsWith("Taille :", StringComparison.Ordinal)) is { } s
            && long.TryParse(new string(s.Where(char.IsDigit).ToArray()), out var bytes) ? " · " + FileSize(bytes) : "";
        var key = parts[0];
        var title = key == "reference_image" ? "Image de référence" : Capitalized(key.Replace('_', ' '));
        return (title, name + size);
    }

    private static string Received(QuoteInbox.LocalQuote item) => Age(item) switch { 0 => "reçue aujourd’hui", 1 => "reçue hier", var days => $"reçue il y a {days} j" };
    private static string FileSize(long size) => size < 1024 ? $"{size} o" : size < 1048576 ? (size / 1024d).ToString("0.# Ko", French) : (size / 1048576d).ToString("0.# Mo", French);
    private static string Plural(int count, string one, string many) => $"{count} {(count > 1 ? many : one)}";
    private static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpper(text[0], French) + text[1..];
    private static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => char.ToUpper(x[0], French)));
    private static string Day(long value) => Day(LocalDate(value));
    private static string Day(DateTime date) => date == DateTime.Today ? "aujourd’hui" : date == DateTime.Today.AddDays(1) ? "demain" : date == DateTime.Today.AddDays(-1) ? "hier"
        : date.ToString(date.Year == DateTime.Today.Year ? "d MMM" : "d MMM yyyy", French);
    private static string When(long value) => Day(LocalDate(value)) is var day && char.IsDigit(day[0]) ? "le " + day : day;
    private static string When(DateTimeOffset at) => When(at.ToUnixTimeSeconds());
    private IEnumerable<QuoteInbox.LocalQuote> Searched => inbox!.Current.Items.Values.OrderByDescending(x => x.Data.CreatedAt).Where(x => new[] { x.Data.Ref, x.Data.FullName, x.Data.Email, x.Data.ProjectType }
        .Any(text => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, search.Trim(),
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0));
    private void ClearFilters() => search = "";
    private string Snapshot() => System.Text.Json.JsonSerializer.Serialize(new { status, action, actionDate, expires, deposit, reason, lossDetail, project, clientPath, amount });
    private static int Age(QuoteInbox.LocalQuote item) => (int)(DateTime.Today - LocalDate(item.Data.CreatedAt)).TotalDays;
    private string OfferSnapshot() => System.Text.Json.JsonSerializer.Serialize(new { offerLabel, paymentUrl, offerUntil });
    private bool HasNote => selected is not null && !string.IsNullOrWhiteSpace(note);
    private bool HasStepChanges => selected is not null && step is not null && baseline != Snapshot();
    private bool HasFollowupChanges => HasNote || HasStepChanges;
    private bool HasOfferChanges => selected is not null && offerBaseline.Length > 0 && offerBaseline != OfferSnapshot();
    private bool HasChanges => HasFollowupChanges || HasOfferChanges;
    private string UnsavedItems => string.Join(", ", new[] { HasNote ? "la note" : null, HasStepChanges ? "le changement d’étape" : null, HasOfferChanges ? "la préparation du lien d’accord" : null }.OfType<string>());
    private Task<bool> CanLeave() => !HasChanges ? Task.FromResult(true) : Dialogs.Ask(new DialogRequest(
        "Quitter la demande sans enregistrer ?", $"Éléments non enregistrés : {UnsavedItems}. Restez sur la fiche pour les conserver.", "Abandonner les modifications", Destructive: true) { Cancel = "Rester sur la fiche" });

    private async Task Back()
    {
        if (busy || !await CanLeave()) return;
        var reference = selected;
        Seen(reference);
        selected = null;
        saveError = conflictNotice = null;
        if (reference is not null && inbox!.Current.Items.TryGetValue(reference, out var item))
        {
            // The row must be on screen to take the focus back: open its group whatever its size.
            var board = Sort();
            expanded.UnionWith(["repondre", "chiffrer", "relancer", "cloturer", "attente", "recontact", "devis"]);
            if (board.Closed.Contains(item)) { closedOpen = true; expanded.Add("closed"); }
            focusAfterRender = "#request-" + reference;
        }
        else focusAfterRender = "#requests-title";
    }
    // The note typed is kept across the reload (Select keeps it for the same request): it does not depend on the stage that changed.
    private async Task Reload(QuoteInbox.LocalQuote item)
    {
        if (busy || (HasStepChanges && !await Dialogs.Ask(new DialogRequest("Recharger la fiche ?", "Le changement d’étape en préparation sera abandonné ; la note est conservée.",
            "Recharger", Destructive: true) { Cancel = "Garder ma saisie" }))) return;
        Select(item);
    }
    private async Task BeforeNavigate(Microsoft.AspNetCore.Components.Routing.LocationChangingContext context)
    { if (busy || !await CanLeave()) context.PreventNavigation(); }
    /// <summary>Écrire answers in the conversation joined, else opens a new message addressed, the reference in the subject so the answers come back here.</summary>
    private void Compose(QuoteInbox.Quote quote)
    {
        var template = status switch
        {
            "infos_demandees" => "Pouvez-vous me préciser les dimensions, l’usage et la quantité souhaitée ?",
            "devis_envoye" => "Avez-vous pu consulter le devis ? Je reste disponible si vous avez des questions.",
            "perdu" => "Je reviens vers vous au sujet de votre demande et reste disponible si le projet reprend.",
            _ => "Merci pour votre demande. Je reviens vers vous au sujet de votre projet."
        };
        var words = Uri.EscapeDataString($"Bonjour {quote.FullName},\n\n{template}\n\nCordialement,");
        // A conversation already joined: answered in it, so the client finds the earlier messages quoted under the new one.
        if (inbox!.Current.Mail.Where(m => m.Ref == quote.Ref && inbox.Mailbox?.Find(m.Id) is not null).MaxBy(m => m.At) is { } last)
            Nav.NavigateTo($"discussions?message={Uri.EscapeDataString(last.Id)}&repondre=1&texte={words}");
        else
            Nav.NavigateTo($"discussions?ecrire={Uri.EscapeDataString(quote.Email)}&objet={Uri.EscapeDataString($"[{quote.Ref}] Votre demande MS3DPRINT")}&texte={words}");
    }
    private Task Copy(string text, string done) => Run(async () => { await JS.InvokeVoidAsync("ms3d.copy", text); Notifications.Notify(done); });

    internal static IReadOnlyDictionary<string, string> Stages => Core.Workshop.Requests.Stages;
    private static IReadOnlyDictionary<string, string> Losses => Core.Workshop.Requests.Losses;
    private string offerLabel = "", paymentUrl = "";
    private string? offerLink;
    private DateTime? offerUntil;

    private Task CreateOffer(QuoteInbox.Quote quote) => Run(async () =>
    {
        if (offerUntil is not { } date) return;
        offerLink = await inbox!.CreateOfferAsync(quote.Ref, offerLabel, paymentUrl, new DateTimeOffset(date.Date.AddDays(1).AddSeconds(-1)));
        offerBaseline = OfferSnapshot();
        Notifications.Notify("Lien prêt à transmettre avec le devis.");
    });

    private string mailAddress = "";
    private QuoteInbox? inbox;
    private string status = "", action = "", reason = "", note = "", project = "", clientPath = "";
    private string? selected;
    private DateTime? actionDate, expires, deposit;
    private int version;
    private bool configured, busy;
    private List<ClientSummary> matches = [];
    /// <summary>The clients of the workshop with the request's e-mail, read when the request is opened.</summary>
    private List<ClientSummary> known = [];
    private decimal? amount;
    private static long EffectiveDue(QuoteInbox.LocalQuote item) => item.Pending?.Update.NextActionAt ?? item.Data.NextActionAt;
    /// <summary>The gesture being prepared under the banner (a stage, or « projet »); null when none.</summary>
    private string? step;
    /// <summary>The project of the open request, read once per path.</summary>
    private ProjectSummary? linked;
    private string? linkedPath;
    private ElementReference menu;

    protected override void OnInitialized()
    {
        inbox = Services.GetService<QuoteInbox>();
        if (inbox is null) return;
        preferences = Services.GetService<Platform.UiPreferences>();
        lanes = preferences?.RequestColumns ?? false;
        inbox.Changed += Changed;
        try
        {
            mailAddress = inbox.MailAddress ?? "";
            configured = inbox.ReadSettings() is not null;
        }
        catch (Exception ex) { Notifications.Notify("Les réglages des demandes ne peuvent pas être lus.", error: true, detail: ex.Message); }
        // The background loop syncs every five minutes; opening the page brings a stale list up to date at once.
        if (configured && (inbox.Current.LastSync is not { } last || last < DateTimeOffset.Now.AddMinutes(-2)))
            _ = Task.Run(async () => { await inbox.SyncAsync(); await inbox.SyncMailAsync(); });
        // What was sent or received about a request since, found in the copy of Discussions (local work only).
        else _ = Task.Run(inbox.SyncMailAsync);
        // Coming from Discussions: open a request, or start one filled from the conversation.
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(Nav.Uri).Query);
        if (query["ref"] is { } reference && inbox.Current.Items.TryGetValue(reference, out var asked)) Select(asked);
        else if (query["nouvelle"] == "mail")
        {
            StartRequest();
            if (query["message"] is { } id && inbox.Mailbox?.Find(id) is var (_, conversation)) draftMails = conversation.Messages;
            draftSource = "mail";
            draftEmail = query["email"] ?? "";
            draftName = query["nom"] is { Length: > 0 } name ? name : NameFromAddress(draftEmail);
            draftType = query["type"] ?? "";
            draftDetails = query["texte"] ?? "";
        }
    }

    private void Changed() => _ = InvokeAsync(() =>
    {
        if (!busy && !HasChanges && selected is not null && inbox!.Current.Items.TryGetValue(selected, out var item) && item.Data.StageVersion != version)
            Select(item, focus: false);
        StateHasChanged();
    });
    public void Dispose() { if (inbox is not null) { inbox.Changed -= Changed; Seen(selected); } }
    private static bool IsOpen(string value) => value is "nouveau" or "infos_demandees" or "a_chiffrer" or "devis_envoye";
    private static DateTime LocalDate(long value) => DateTimeOffset.FromUnixTimeSeconds(value).LocalDateTime.Date;
    private static DateOnly? DateOnlyOf(DateTime? date) => date is { } value ? DateOnly.FromDateTime(value) : null;

    private async Task Run(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        try { await work(); }
        catch (Exception ex) { Notifications.Notify("L’opération n’a pas abouti.", error: true, detail: ex.Message); }
        finally { busy = false; }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (focusAfterRender is not { } target) return;
        focusAfterRender = null;
        await JS.InvokeVoidAsync("ms3d.focus", target, target == "#demande-heading");
    }

    /// <summary>A row clicked while another request is open: what is typed there is asked about first, as when leaving the page.</summary>
    private async Task Open(QuoteInbox.LocalQuote entry, bool focus = true)
    {
        if (busy || selected == entry.Data.Ref) { if (focus) focusAfterRender = "#demande-heading"; return; }
        if (!await CanLeave()) return;
        Seen(selected);
        Select(entry, focus);
    }

    /// <summary>Leaving a request: the client's answers there are no longer new (the request leaves « À répondre » once you are done with it).</summary>
    private void Seen(string? reference)
    {
        if (reference is not null && inbox!.HasNewAnswer(reference)) _ = inbox.MarkSeenAsync(reference);
    }

    /// <summary>↑ and ↓ in the list move to the row above or below; Entrée opens it.</summary>
    private void RowKey(KeyboardEventArgs e, QuoteInbox.LocalQuote entry)
    {
        if (e.Key is not ("ArrowDown" or "ArrowUp")) return;
        var rows = Shown(Sort()).ToList();
        var at = rows.IndexOf(entry);
        if (at < 0) return;
        focusAfterRender = "#request-" + rows[Math.Clamp(at + (e.Key == "ArrowDown" ? 1 : -1), 0, rows.Count - 1)].Data.Ref;
    }

    /// <summary>The request before or after the open one, in the order of the list; null at either end or when it is not in the list shown.</summary>
    private (int At, int Count, QuoteInbox.LocalQuote? Previous, QuoteInbox.LocalQuote? Next) Neighbours(Board board)
    {
        var rows = Shown(board).ToList();
        var at = rows.FindIndex(x => x.Data.Ref == selected);
        return at < 0 ? (-1, rows.Count, null, null) : (at, rows.Count, at > 0 ? rows[at - 1] : null, at < rows.Count - 1 ? rows[at + 1] : null);
    }

    /// <summary>The rows on screen, in their order, as List draws them.</summary>
    private IEnumerable<QuoteInbox.LocalQuote> Shown(Board board)
    {
        IEnumerable<QuoteInbox.LocalQuote> Part(string group, IReadOnlyList<QuoteInbox.LocalQuote> entries) => expanded.Contains(group) ? entries : entries.Take(GroupSize);
        if (search.Trim().Length > 0) return Part("search", Searched.ToList());
        if (ShowLanes) return LaneGroups(board).All;
        return filter switch
        {
            "repondre" => Part("repondre", board.Answer),
            "chiffrer" => Part("chiffrer", board.Price),
            "relancer" => Part("relancer", board.Remind),
            "cloturer" => Part("cloturer", board.Close),
            "attente" => Part("attente", board.Waiting),
            "closed" => Part("closed", board.Closed),
            _ => LaneGroups(board) is var set ? Part("repondre", set.Answer).Concat(Part("chiffrer", set.Price)).Concat(Part("attente", set.Waiting))
                .Concat(Part("recontact", set.Recontact)).Concat(Part("devis", set.Quotes)).Concat(closedOpen ? Part("closed", board.Closed) : []) : []
        };
    }

    /// <summary>Opens a request; the same one again (a reload, a sync) keeps the note and the link being prepared.</summary>
    private void Select(QuoteInbox.LocalQuote item, bool focus = true)
    {
        if (focus) focusAfterRender = "#demande-heading";
        var data = item.Data;
        if (selected != data.Ref)
        {
            note = "";
            offerLabel = data.Ref;
            offerLink = null;
            paymentUrl = "";
            offerUntil = item.Expires?.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today.AddDays(30);
            offerBaseline = OfferSnapshot();
            allClients = null;
            known = Recognized(item);
        }
        selected = data.Ref;
        conflictNotice = null;
        Load(item);
    }

    /// <summary>The stage fields as stored; the gesture under preparation is closed.</summary>
    private void Load(QuoteInbox.LocalQuote item)
    {
        var data = item.Data;
        saveError = saveField = null;
        step = null;
        version = data.StageVersion;
        status = item.Pending?.Update.Status ?? data.Status;
        action = item.Pending?.Update.NextAction ?? data.NextAction;
        var due = item.Pending?.Update.NextActionAt ?? data.NextActionAt;
        actionDate = due > 0 ? LocalDate(due) : null;
        expires = item.Expires?.ToDateTime(TimeOnly.MinValue);
        deposit = item.Deposit?.ToDateTime(TimeOnly.MinValue);
        reason = item.Pending?.Update.LostReason ?? data.LostReason;
        amount = item.Amount;
        // An open request noted before its next action was said: the usual one for its stage, so saving never asks to invent it.
        if (IsOpen(status) && string.IsNullOrWhiteSpace(action))
        {
            action = Core.Workshop.Requests.Followup(status).Action;
            actionDate ??= DateTime.Today;
        }
        project = item.ToConvert?.ProjectName ?? (string.IsNullOrWhiteSpace(data.ProjectType) ? "Demande de devis" : data.ProjectType);
        clientPath = item.ToConvert?.ClientPath ?? "";
        lossDetail = "";
        if (item.ProjectPath != linkedPath)
        {
            linkedPath = item.ProjectPath;
            linked = null;
            if (linkedPath is not null)
            {
                try { linked = new WorkspaceProjectReader().Load(new WorkspaceLocation().Resolve()).FirstOrDefault(p => string.Equals(p.ProjectPath, linkedPath, StringComparison.OrdinalIgnoreCase)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { linked = null; }
            }
        }
        baseline = Snapshot();
    }

    private void FindClients(QuoteInbox.LocalQuote item)
    {
        matches = Recognized(item);
        clientPath = item.ClientPath ?? (matches.Count == 1 ? matches[0].ClientPath : "");
    }

    /// <summary>The client the request was attached to; otherwise those whose address is the request’s.</summary>
    private static List<ClientSummary> Recognized(QuoteInbox.LocalQuote item)
    {
        if (item.ClientPath is null && string.IsNullOrWhiteSpace(item.Data.Email)) return [];
        return LoadClients().Where(x => item.ClientPath is { } path ? string.Equals(x.ClientPath, path, StringComparison.OrdinalIgnoreCase)
            : string.Equals(x.Profile?.PrimaryContact?.Email, item.Data.Email, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static List<ClientSummary> LoadClients()
    {
        try { return new WorkspaceClientReader().Load(new WorkspaceLocation().Resolve()).OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { return []; }
    }
}
