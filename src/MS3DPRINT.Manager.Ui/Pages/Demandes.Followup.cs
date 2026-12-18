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

/// <summary>Demandes: changing the stage, saving the follow-up, the menus and the report.</summary>
public partial class Demandes
{
    private bool Locked(QuoteInbox.LocalQuote item) => busy || item.Data.StageVersion != version;

    /// <summary>The project is asked for at the gestures that lead to one, while the request has none and none is on its way.</summary>
    private bool NeedsProject(QuoteInbox.LocalQuote item) => step is "a_chiffrer" or "gagne" or "projet" && item.ProjectPath is null && item.ToConvert is null;

    private void SetStage(string value)
    {
        status = value;
        reason = "";
        var (next, days) = Core.Workshop.Requests.Followup(status);
        action = next;
        actionDate = IsOpen(status) ? DateTime.Today.AddDays(days) : null;
        if (status == "devis_envoye") expires = DateTime.Today.AddDays(30);
    }

    /// <summary>A gesture that needs a detail: its fields open under the banner, filled with the usual values.</summary>
    private void OpenStep(string value)
    {
        var item = inbox!.Current.Items[selected!];
        Load(item);
        if (value != "projet") SetStage(value);
        step = value;
        if (NeedsProject(item)) FindClients(item.Data);
        baseline = Snapshot();
        focusAfterRender = value switch { "perdu" => "#demande-reason", "devis_envoye" => "#demande-expires", "gagne" => "#demande-deposit", _ => NeedsProject(item) ? "#demande-project" : "#step-title" };
    }

    private void CancelStep(QuoteInbox.LocalQuote item) { Load(item); focusAfterRender = "#demande-heading"; }

    private Task ConfirmStep() => Save(status == "perdu" && reason == "autre" ? LossNote + lossDetail.Trim() : "");

    private const string LossNote = "Motif de la perte : ";

    /// <summary>The reason typed for « Autre » (17 December 2026).</summary>
    private string lossDetail = "";

    /// <summary>The reason as said: the label, or for « Autre » what was typed, read back from the history.</summary>
    private static string LossText(QuoteInbox.LocalQuote item, string code) =>
        code == "autre" && item.Journal.LastOrDefault(e => e.Text.StartsWith(LossNote, StringComparison.Ordinal)) is { } typed
            ? typed.Text[LossNote.Length..] : Losses.GetValueOrDefault(code, code.Length > 0 ? code : "motif non renseigné");

    /// <summary>A stage that asks for a detail first (expiry, deposit, reason, project): it opens its fields under the banner.</summary>
    private static bool NeedsDetail(QuoteInbox.LocalQuote item, string value) =>
        value is "devis_envoye" or "gagne" or "perdu" || value == "a_chiffrer" && item.ProjectPath is null && item.ToConvert is null;

    /// <summary>Any stage, back or forward, from the picker, the journey or the row menu; the project and the quote noted stay.</summary>
    private Task ChooseStage(string value)
    {
        var item = inbox!.Current.Items[selected!];
        if (value == EffectiveStatus(item) || Locked(item)) return Task.CompletedTask;
        if (value == "spam") return MarkSpam();
        if (NeedsDetail(item, value)) { OpenStep(value); return Task.CompletedTask; }
        Load(item);
        SetStage(value);
        return Save();
    }

    private ElementReference stageMenu;

    private async Task OpenStageMenu()
    {
        await Task.Yield();
        await JS.InvokeVoidAsync("ms3d.popover", stageMenu, "demande-stage");
    }

    private async Task FromStageMenu(Func<Task> action)
    {
        await JS.InvokeVoidAsync("ms3d.hidePopover", stageMenu);
        await action();
    }

    /// <summary>
    /// « Annuler » in the toast of a stage change: a change still waiting on this PC is dropped, one already made
    /// is made again the other way. The journal keeps both lines.
    /// </summary>
    private void OfferUndo(string reference, string label, string message, (string Status, string Action, long Due, string Reason) before) =>
        Notifications.Notify(message, action: ("Annuler", () => _ = InvokeAsync(async () =>
        {
            if (!inbox!.Current.Items.TryGetValue(reference, out var item)) return;
            if (selected != reference) Select(item);
            var data = item.Data;
            if (item.Pending is not null && !data.Manual && (data.Status, data.NextAction, data.NextActionAt, data.LostReason) == before)
                await Run(() => inbox.DropPendingAsync(reference, $"Passage à « {label} » annulé"));
            else
            {
                Load(item);
                (status, action, actionDate, reason) = (before.Status, before.Action, before.Due > 0 ? LocalDate(before.Due) : (DateTime?)null, before.Reason);
                await Save($"Retour à « {Core.Workshop.Requests.MoveLabel(before.Status)} »", undoable: false);
            }
            StateHasChanged();
        })));

    /// <summary>One-click move, for a stage that needs no detail.</summary>
    private Task Move(string value) { SetStage(value); return Save(); }

    private Task Reopen(QuoteInbox.LocalQuote item) { SetStage(item.ProjectPath is null ? "nouveau" : "a_chiffrer"); return Save("Demande rouverte"); }

    /// <summary>
    /// Out of the workshop and the phone, after saying what goes and what stays; « Annuler » puts it back as it was
    /// (QuoteInbox keeps it whole). A request of the site stays on the site.
    /// </summary>
    private async Task Delete(QuoteInbox.LocalQuote item)
    {
        var data = item.Data;
        var mails = inbox!.Current.Mail.Count(m => m.Ref == data.Ref);
        var kept = string.Join(" ", new[]
        {
            data.Manual ? "Elle disparaît aussi du téléphone." : "Elle reste sur le site, mais ne revient plus ici.",
            item.ProjectPath is not null ? "Son projet reste dans l’atelier." : null,
            mails > 0 ? $"{Plural(mails, "mail reste", "mails restent")} dans Email, sans lien avec elle." : null,
            item.Pending is not null ? "Le changement d’étape pas encore envoyé au site est abandonné." : null
        }.OfType<string>());
        if (!await CanLeave() || !await Dialogs.Ask(new DialogRequest($"Supprimer la demande {data.Ref} ?", kept + " « Annuler » la remet telle quelle.",
            "Supprimer", Destructive: true) { Cancel = "Garder la demande" })) return;
        await Run(async () =>
        {
            await inbox.DeleteAsync(data.Ref);
            note = "";
            selected = null;
            focusAfterRender = "#requests-title";
            // Called from the toast, outside any event of this page: it draws itself again once done.
            Notifications.Notify($"Demande {data.Ref} supprimée.", action: ("Annuler", () => _ = InvokeAsync(async () =>
            {
                await Run(async () =>
                {
                    await inbox.RestoreAsync(data.Ref);
                    if (selected is null && inbox.Current.Items.TryGetValue(data.Ref, out var back)) Select(back);
                    Notifications.Notify($"Demande {data.Ref} remise.");
                });
                StateHasChanged();
            })));
        });
    }

    private async Task MarkSpam()
    {
        if (!await Dialogs.Ask(new DialogRequest("Marquer cette demande comme spam ?", "Elle sort des demandes à traiter. Vous pourrez la rouvrir depuis les clôturées.",
            "Marquer comme spam") { Cancel = "Annuler" })) return;
        SetStage("spam");
        await Save();
    }

    /// <summary>The date of the next action, changed in the banner: saved at once, the stage unchanged.</summary>
    private Task SetDue(ChangeEventArgs args)
    {
        if (!DateTime.TryParse((string?)args.Value, out var date)) return Task.CompletedTask;
        Load(inbox!.Current.Items[selected!]);
        actionDate = date.Date;
        return Save();
    }

    private Task Reminded()
    {
        NextReminder();
        return Save("Relance faite");
    }

    private void NextReminder()
    {
        // A reminder made ahead of its date counts from that date; information asked again counts from today.
        var previous = status != "infos_demandees" && actionDate is { } scheduled && scheduled > DateTime.Today ? scheduled : DateTime.Today;
        if (Core.Workshop.Requests.NextReminder(status, action, previous) is { } next) (action, actionDate) = (next.Action, next.Due);
        else { status = "perdu"; reason = "sans_reponse"; action = ""; actionDate = null; }
        if (expires is { } deadline && actionDate > deadline) actionDate = deadline < DateTime.Today ? DateTime.Today : deadline;
    }

    private void SetReason(ChangeEventArgs args)
    {
        reason = (string?)args.Value ?? "";
        lossDetail = "";
        action = reason == "budget_reporte" ? "Recontacter au sujet du projet reporté" : "";
        actionDate = reason == "budget_reporte" ? DateTime.Today.AddMonths(3) : null;
    }

    private string? ValidateFollowup(QuoteInbox.LocalQuote item)
    {
        saveField = null;
        if (IsOpen(status) || reason == "budget_reporte")
        {
            if (string.IsNullOrWhiteSpace(action)) return InvalidFollowup("demande-action-date", "Indiquez la prochaine action.");
            if (actionDate is null) return InvalidFollowup("demande-action-date", "Indiquez la date de la prochaine action.");
        }
        if (status == "perdu" && reason.Length == 0) return InvalidFollowup("demande-reason", "Choisissez le motif de la perte.");
        if (status == "perdu" && reason == "autre" && string.IsNullOrWhiteSpace(lossDetail)) return InvalidFollowup("demande-loss-detail", "Précisez le motif de la perte.");
        if (status == "devis_envoye" && expires is null) return InvalidFollowup("demande-expires", "Indiquez la date d’expiration du devis.");
        if (amount < 0) return InvalidFollowup("demande-amount", "Le montant ne peut pas être négatif.");
        if (status == "gagne" && deposit is null) return InvalidFollowup("demande-deposit", "Indiquez la date de réception de l’acompte ou du bon de commande.");
        if (NeedsProject(item) && string.IsNullOrWhiteSpace(project)) return InvalidFollowup("demande-project", "Indiquez le nom du projet.");
        return null;
    }

    /// <summary>Saves the stage as prepared (a gesture, a date); the note typed in the thread is not part of it.</summary>
    private Task Save(string journal = "", bool undoable = true) => Run(async () =>
    {
        var item = inbox!.Current.Items[selected!];
        conflictNotice = null;
        saveError = ValidateFollowup(item);
        if (saveError is not null)
        {
            // A detail missing from a one-click gesture (a date left empty): its fields open with the message.
            if (step is null && status != EffectiveStatus(item)) { var (error, field) = (saveError, saveField); OpenStep(status); (saveError, saveField) = (error, field); }
            await JS.InvokeVoidAsync("ms3d.focus", "#" + saveField);
            return;
        }
        long due = actionDate is { } date ? new DateTimeOffset(date).ToUnixTimeSeconds() : 0;
        var data = item.Data;
        var update = data.Status == status && data.NextAction == action.Trim() && data.NextActionAt == due && data.LostReason == reason
            ? null : new QuoteInbox.StageUpdate(status, action.Trim(), due, reason, version);
        var conversion = NeedsProject(item) ? new QuoteInbox.Conversion(project, clientPath) : item.ToConvert;
        var before = (EffectiveStatus(item), item.Pending?.Update.NextAction ?? data.NextAction, EffectiveDue(item), item.Pending?.Update.LostReason ?? data.LostReason);
        var board = Sort();
        var wasToDo = board.Answer.Concat(board.Price).Concat(board.Remind).Concat(board.Close).Contains(item);
        var order = Shown(board).ToList();
        // Back to the stage the site knows, after a stage change still waiting: that change is dropped, the site's values stay.
        if (item.Pending is { } waiting && !data.Manual && waiting.Update.Status != data.Status && status == data.Status) update = null;
        if (update is null && item.Pending is not null && !data.Manual)
            await inbox.DropPendingAsync(data.Ref, $"Étape remise à « {Core.Workshop.Requests.MoveLabel(status)} »");
        await inbox.EditAsync(data.Ref, journal, update, DateOnlyOf(expires), DateOnlyOf(deposit), item.ProjectPath, conversion, amount);
        await inbox.SyncAsync();
        if (!inbox.Current.Items.TryGetValue(data.Ref, out var saved)) return;
        if (saved.Conflict is not null)
        {
            conflictNotice = "Le site a refusé ce changement. Vos saisies sont conservées pour comparaison avant de recharger la fiche.";
            return;
        }
        Load(saved);
        var created = saved.ProjectPath is not null && item.ProjectPath is null;
        var nextBoard = Sort();
        bool toDo(Board b, string r) => b.Answer.Concat(b.Price).Concat(b.Remind).Concat(b.Close).Any(x => x.Data.Ref == r);
        // The next one below it on screen still to deal with, else the first of « Commencer ».
        var upNext = order.Skip(order.FindIndex(x => x.Data.Ref == data.Ref) + 1).Select(x => x.Data.Ref).FirstOrDefault(r => toDo(nextBoard, r)) is { } below
            ? inbox.Current.Items.GetValueOrDefault(below) : First(nextBoard);
        if (!created && step is null && wasToDo && !toDo(nextBoard, data.Ref) && upNext is not null && upNext.Data.Ref != data.Ref)
        {
            Seen(data.Ref);
            Select(upNext);
        }
        var message = saved.Pending is not null ? "Enregistré sur ce PC. Transmis au site à la prochaine connexion."
            : created ? $"Projet « {conversion?.ProjectName} » créé dans l’atelier."
            : "Demande mise à jour.";
        // A stage changed by mistake comes back in one click; a project just created stays (it is removed from Projets).
        if (undoable && !created && update is not null && update.Status != before.Item1)
        {
            var label = Core.Workshop.Requests.MoveLabel(update.Status);
            OfferUndo(data.Ref, label, $"Étape : {label}. " + message, before);
        }
        else Notifications.Notify(message);
    });

    /// <summary>A note goes to the journal at any stage, even while a change waits for the site.</summary>
    private Task SaveNote() => Run(async () =>
    {
        if (string.IsNullOrWhiteSpace(note)) return;
        var item = inbox!.Current.Items[selected!];
        await inbox.EditAsync(item.Data.Ref, note, null, item.Expires, item.Deposit, item.ProjectPath, item.ToConvert);
        note = "";
        Notifications.Notify("Note ajoutée au journal.");
    });

    private async Task OpenMore()
    {
        await Task.Yield();
        await JS.InvokeVoidAsync("ms3d.popover", menu, "demande-more");
    }

    private async Task FromMenu(Func<Task> action)
    {
        await JS.InvokeVoidAsync("ms3d.hidePopover", menu);
        await action();
    }

    private Task FromMenu(Action action) => FromMenu(() => { action(); return Task.CompletedTask; });

    /// <summary>The tab of the sheet: « demande » (what was asked) or « suivi » (notes and history); kept from one request to the next.</summary>

    private QuoteInbox.LocalQuote? menuFor;
    private ElementReference rowMenu;

    private async Task OpenRowMenu(QuoteInbox.LocalQuote entry)
    {
        menuFor = entry;
        StateHasChanged();
        await Task.Yield();
        await JS.InvokeVoidAsync("ms3d.popover", rowMenu, "more-" + entry.Data.Ref);
    }

    private async Task FromRow(Func<QuoteInbox.LocalQuote, Task> action)
    {
        await JS.InvokeVoidAsync("ms3d.hidePopover", rowMenu);
        if (menuFor is { } entry) await action(entry);
    }

    /// <summary>A change of stage from the list opens the request first: its checks, its fields (a date, a reason) and its lock are those of the sheet.</summary>
    private async Task InSheet(QuoteInbox.LocalQuote entry, Func<Task> gesture)
    {
        await Open(entry);
        if (selected == entry.Data.Ref && !Locked(inbox!.Current.Items[entry.Data.Ref])) await gesture();
    }

    private Task InSheet(QuoteInbox.LocalQuote entry, Action gesture) => InSheet(entry, () => { gesture(); return Task.CompletedTask; });

    /// <summary>The next action moved by a few days, from the list or the sheet; the stage stays.</summary>
    private Task Postpone(QuoteInbox.LocalQuote entry, int days) => InSheet(entry, () =>
    {
        Load(inbox!.Current.Items[entry.Data.Ref]);
        actionDate = DateTime.Today.AddDays(days);
        return Save(days == 1 ? "Reportée à demain" : $"Reportée de {days} jours");
    });

    private (int Total, int Won, string Success, string Delay, string[] Losses) BuildReport(DateTime from)
    {
        var until = from.AddMonths(1);
        var cohort = inbox!.Current.Items.Values.Where(x => x.Data.Status != "spam" && LocalDate(x.Data.CreatedAt) >= from && LocalDate(x.Data.CreatedAt) < until).ToArray();
        int won = cohort.Count(x => x.Data.Status == "gagne");
        var lost = cohort.Where(x => x.Data.Status == "perdu").ToArray();
        var createdByRef = cohort.ToDictionary(x => x.Data.Ref, x => x.Data.CreatedAt);
        var delays = inbox.Current.Mail.Where(mail => mail.Ref is not null &&
                (mail.State is "sent" or "sent_pending_copy") && createdByRef.TryGetValue(mail.Ref, out var created) && mail.At.ToUnixTimeSeconds() >= created)
            .GroupBy(mail => mail.Ref!)
            .Select(group => group.Min(mail => (mail.At.ToUnixTimeSeconds() - createdByRef[group.Key]) / 3600d)).ToArray();
        return (cohort.Length, won, won + lost.Length == 0 ? "—" : $"{won / (double)(won + lost.Length):P0}",
            delays.Length == 0 ? "—" : delays.Average() < 48 ? $"{delays.Average():0.#} h" : $"{delays.Average() / 24:0.#} j",
            lost.GroupBy(x => x.Data.LostReason).OrderByDescending(x => x.Count())
                .Select(group => $"{Losses.GetValueOrDefault(group.Key, "Raison non renseignée")} {group.Count()}").ToArray());
    }
}
