using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Workshop;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>
/// Demandes: every request of the workshop (site, phone, e-mail…), what to do next, and a new request taken on the spot.
/// The PC keeps the files; what the phone changes waits in the workshop until the PC takes it in.
/// </summary>
public sealed partial class AutonomousWorkshopPage
{
    private const int RequestsSection = 6;
    private string? _requestProblem;

    private static DateOnly LocalDay(long seconds) => DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime);
    private static bool IsOpen(RequestData data) => Requests.OpenStages.Contains(data.Status);
    private static bool IsDue(RequestData data, DateOnly today) => IsOpen(data) && (data.Status == "nouveau" || data.NextActionAt > 0 && LocalDay(data.NextActionAt) <= today);

    /// <summary>Open requests whose next action is due today or late, for the Journée.</summary>
    private int RequestsDue() => _requests()?.Items.Count(item => IsDue(item.Data, Today())) ?? 0;

    private void RenderRequests()
    {
        SetAdd("Nouvelle demande", _requests() is not null);
        if (_requests() is not { } board)
        {
            _results.Children.Add(UiKit.EmptyState("Demandes indisponibles", "Reconnectez Nextcloud pour voir les demandes de l’atelier."));
            return;
        }
        if (board.Problem is { } problem) _results.Children.Add(UiKit.Banner(problem, BannerKind.Warning));
        if (_requestProblem is { } own) _results.Children.Add(UiKit.Banner(own, BannerKind.Error));
        var today = Today();
        var query = _search.Text?.Trim() ?? "";
        var items = board.Items.Where(item => Matches(query, item.Data.FullName, item.Data.Ref, item.Data.Email, item.Data.Phone, item.Data.ProjectType, item.Data.Details)).ToArray();
        if (items.Length == 0)
        {
            _results.Children.Add(query.Length > 0 ? UiKit.Muted("Aucun résultat pour cette recherche.")
                : UiKit.EmptyState("Aucune demande", "Les demandes du site arrivent ici. Un appel, un message, une rencontre ? Notez-les avec le bouton +."));
            return;
        }
        if (query.Length > 0)
        {
            AddGroup($"Résultats · {items.Length}", items.Select(item => RequestRow(item, today, stage: true)));
            return;
        }
        var due = items.Where(item => IsDue(item.Data, today)).OrderBy(item => item.Data.NextActionAt).ToArray();
        AddGroup($"À traiter · {due.Length}", due.Select(item => RequestRow(item, today, stage: true)), Pal.Accent);
        // Infos demandées and Devis envoyé share one group, « En attente du client », as on the PC.
        foreach (var stage in Requests.OpenStages.GroupBy(Requests.StageLabel))
        {
            var waiting = items.Where(item => stage.Contains(item.Data.Status) && !due.Contains(item)).OrderBy(item => item.Data.NextActionAt).ToArray();
            if (waiting.Length > 0) AddGroup($"{stage.Key} · {waiting.Length}", waiting.Select(item => RequestRow(item, today)));
        }
        var closed = items.Where(item => !IsOpen(item.Data)).ToArray();
        if (closed.Length > 0) AddFolded("Clôturées", closed.Length, closed.Select(item => RequestRow(item, today, stage: true)), forceOpen: false);
    }

    private Button RequestRow(WorkshopRequest item, DateOnly today, bool stage = false)
    {
        var data = item.Data;
        var day = data.NextActionAt > 0 ? LocalDay(data.NextActionAt) : (DateOnly?)null;
        var late = IsOpen(data) && day < today;
        var next = IsOpen(data) && data.NextAction.Length > 0 ? Joined(data.NextAction, late ? "en retard" : DueLabel(day, today)) : null;
        var meta = Joined(data.Ref, Requests.SourceLabel(data), next ?? (stage ? null : data.ProjectType), item.Waiting ? "en attente du PC" : null);
        var pill = stage ? StagePill(data.Status) : null;
        return Row(data.FullName, meta, "WorkshopRequest-" + data.Ref, () => ShowRequest(data.Ref), late ? Pal.Warning : null, trailing: pill);
    }

    private static Border StagePill(string status) => status switch
    {
        "gagne" => UiKit.Pill(Requests.StageLabel(status), Pal.SuccessSoft, Pal.Success),
        "devis_envoye" => UiKit.Pill(Requests.StageLabel(status), Pal.AccentSoft, Pal.Accent),
        "perdu" or "spam" => UiKit.Pill(Requests.StageLabel(status), Pal.Neutral, Pal.Muted),
        _ => UiKit.Pill(Requests.StageLabel(status), Pal.WarningSoft, Pal.Warning)
    };

    private void ShowRequest(string reference, Action? back = null)
    {
        var to = back ?? BackToBrowse;
        if (_requests()?.Items.FirstOrDefault(item => item.Data.Ref == reference) is not { } item) { to(); return; }
        var data = item.Data;
        var today = Today();
        void Again() => ShowRequest(reference, to);
        var message = new ContentControl();
        var parts = new List<Control>
        {
            UiKit.Text(Joined(data.Ref, Requests.SourceLabel(data), "reçue " + DueLabel(LocalDay(data.CreatedAt), today)), 14, Pal.Muted),
            new WrapPanel { Children = { StagePill(data.Status) } }
        };
        if (item.Waiting) parts.Add(UiKit.Banner("Modifiée sur ce téléphone : le PC l’enregistrera à sa prochaine synchronisation.", BannerKind.Info));
        var actions = RequestContacts(data, message);
        if (actions.Count > 0) parts.Add(ActionRow(actions));
        parts.Add(message);
        if (data.Suspect.Length > 0) parts.Add(UiKit.Banner("Demande à vérifier · " + data.Suspect, BannerKind.Warning));
        parts.Add(NextStep(item, today, Again));
        if (data.Details.Length > 0) parts.AddRange([UiKit.Overline("La demande"), UiKit.Card(UiKit.Text(data.Details, 16))]);
        if (Details(("E-mail", data.Email), ("Téléphone", data.Phone), ("Type de projet", data.ProjectType),
            ("Fichiers", data.Files.Length switch { 0 => null, 1 => "1 fichier, à ouvrir sur le PC", var n => $"{n} fichiers, à ouvrir sur le PC" })) is { Children.Count: > 0 } details)
            parts.AddRange([UiKit.Overline("Coordonnées"), details]);
        parts.Add(UiKit.Overline("Journal"));
        parts.Add(NoteBox(data.Ref, Again));
        var journal = (item.Journal ?? []).OrderByDescending(entry => entry.At).Take(30).Select(entry => (Control)new StackPanel
        {
            Spacing = 2, Margin = new Thickness(16, 10),
            Children = { UiKit.Text(entry.At.LocalDateTime.ToString("d MMM · HH:mm", CultureInfo.GetCultureInfo("fr-FR")), 13, Pal.Faint), UiKit.Text(entry.Text, 15) }
        }).ToArray();
        if (journal.Length > 0) parts.Add(Group(null, journal));
        ShowDetails(data.FullName, to, [.. parts]);
    }

    /// <summary>Call, text, WhatsApp or write with the phone's own apps, from what the request holds.</summary>
    private List<Button> RequestContacts(RequestData data, ContentControl message)
    {
        var actions = new List<Button>();
        void Add(string label, string glyph, string id, string link)
        {
            if (Uri.TryCreate(link, UriKind.Absolute, out var address)) actions.Add(ActionTile(label, glyph, id, () => _ = OpenLinkAsync(address, message)));
        }
        var number = new string(data.Phone.Where(character => char.IsDigit(character) || character == '+').ToArray());
        if (number.Length > 0)
        {
            Add("Appeler", Glyph.Phone, "WorkshopRequestCall", "tel:" + number);
            Add("SMS", Glyph.Message, "WorkshopRequestSms", "sms:" + number);
            // wa.me wants the international number without +: a French 06… becomes 336….
            var international = number.StartsWith('+') ? number[1..] : number.StartsWith('0') ? "33" + number[1..] : number;
            if (data.Source == "whatsapp") Add("WhatsApp", Glyph.Send, "WorkshopRequestWhatsApp", "https://wa.me/" + international);
        }
        if (data.Email.Length > 0) Add("E-mail", Glyph.Mail, "WorkshopRequestMail", $"mailto:{data.Email}?subject={Uri.EscapeDataString($"[{data.Ref}] Votre demande")}");
        return actions;
    }

    /// <summary>The next action and the usual moves from here, in one tap; a won request is confirmed on the PC, which creates the project.</summary>
    private Control NextStep(WorkshopRequest item, DateOnly today, Action again)
    {
        var data = item.Data;
        var body = new StackPanel { Spacing = 10 };
        if (IsOpen(data))
        {
            var day = data.NextActionAt > 0 ? LocalDay(data.NextActionAt) : (DateOnly?)null;
            body.Children.Add(UiKit.Text("Prochaine action", 13, Pal.Faint));
            body.Children.Add(UiKit.Text(data.NextAction.Length > 0 ? data.NextAction : "À prendre en charge", 18, Pal.Text, bold: true));
            if (DueLabel(day, today) is { } when) body.Children.Add(UiKit.Text(day < today ? "En retard · " + when : when, 14, day < today ? Pal.Warning : Pal.Muted));
        }
        else body.Children.Add(UiKit.Text(data.Status == "perdu" && Requests.Losses.TryGetValue(data.LostReason, out var reason)
            ? "Perdue · " + reason : "Demande clôturée : " + Requests.StageLabel(data.Status), 16, Pal.Muted));
        var moves = new WrapPanel();
        void Move(string label, string id, Func<Task> change)
        {
            var button = ActionButton(label, Glyph.Forward, id, () => _ = ChangeRequestAsync(change, again));
            button.Margin = new Thickness(0, 0, 8, 8);
            moves.Children.Add(button);
        }
        Task Stage(string status, string lost = "")
        {
            var (action, days) = Requests.Followup(status);
            return _requests()!.ChangeAsync(data.Ref, "", status, action, action.Length > 0 ? DateTimeOffset.Now.Date.AddDays(days) : null, lost);
        }
        var index = Array.IndexOf(Requests.OpenStages, data.Status);
        if (index >= 0)
        {
            foreach (var stage in Requests.OpenStages.Skip(index + 1).Take(2))
                Move(Requests.MoveLabel(stage), "WorkshopRequestStage-" + stage, () => Stage(stage));
            if (data.Status == "devis_envoye")
            {
                // Same rhythm as the PC: two reminders, then closed if the client never answered.
                var (action, days) = data.NextAction switch
                {
                    "Première relance du devis" => ("Deuxième relance du devis", 4),
                    "Deuxième relance du devis" => ("Clôturer si le client n’a pas répondu", 7),
                    _ => ("", 0)
                };
                if (action.Length > 0)
                    Move("Relance faite", "WorkshopRequestReminded", () => _requests()!.ChangeAsync(data.Ref, "Relance faite", data.Status, action, DateTimeOffset.Now.Date.AddDays(days)));
            }
            var lose = ActionButton("Perdue…", Glyph.Close, "WorkshopRequestLost", () => ChooseLoss(data.Ref, again), quiet: true);
            lose.Margin = new Thickness(0, 0, 8, 8);
            moves.Children.Add(lose);
            body.Children.Add(moves);
            if (data.Status == "devis_envoye") body.Children.Add(UiKit.Muted("Accepté ? Passez-la en Gagnée sur le PC.", 13));
        }
        return UiKit.Card(body, Pal.Raised);
    }

    private void ChooseLoss(string reference, Action again)
    {
        var rows = Requests.Losses.Select(loss => (Control)Row(loss.Value, null, "WorkshopRequestLoss-" + loss.Key,
            () => _ = ChangeRequestAsync(() => _requests()!.ChangeAsync(reference, "", "perdu", "", null, loss.Key), again))).ToArray();
        ShowDetails("Pourquoi perdue ?", again, UiKit.Muted("La demande sera clôturée avec cette raison."), Group(null, rows));
    }

    private Control NoteBox(string reference, Action again)
    {
        var note = WorkshopControls.Identify(UiKit.Input(new TextBox { AcceptsReturn = true, MinHeight = 80, MaxLength = 4000, PlaceholderText = "Appel, précision du client…" }),
            "WorkshopRequestNote", "Note au journal");
        var add = ActionButton("Ajouter au journal", Glyph.Plus, "WorkshopRequestAddNote", () =>
        {
            if (!string.IsNullOrWhiteSpace(note.Text)) _ = ChangeRequestAsync(() => _requests()!.ChangeAsync(reference, note.Text!, null), again);
        });
        add.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel { Spacing = 8, Children = { note, add } };
    }

    /// <summary>Kept on the phone at once, then sent to the workshop; the page shows the change straight away.</summary>
    private async Task ChangeRequestAsync(Func<Task> change, Action again)
    {
        _requestProblem = null;
        try
        {
            await change();
            Motion.Haptic?.Invoke();
            again();
            if (_requests() is { } board) await board.RefreshAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            _requestProblem = "La modification n’a pas été enregistrée : " + exception.Message;
            ShowBrowse();
        }
    }

    /// <summary>A new request typed on the phone, or shared from WhatsApp, SMS or an e-mail app (text already filled in).</summary>
    public void StartRequest(string details = "", string source = "telephone", string name = "")
    {
        if (_requests() is null) return;
        var keys = Requests.Sources.Keys.ToArray();
        var origin = WorkshopControls.Identify(UiKit.Input(new ComboBox { ItemsSource = Requests.Sources.Values.ToArray(), SelectedIndex = Math.Max(0, Array.IndexOf(keys, source)) }),
            "WorkshopRequestSource", "Reçue par");
        TextBox Box(string id, string label, int max, string text = "", bool multiline = false) => WorkshopControls.Identify(UiKit.Input(new TextBox
        { Text = text, MaxLength = max, AcceptsReturn = multiline, MinHeight = multiline ? 120 : 0 }), id, label);
        var fullName = Box("WorkshopRequestName", "Nom ou société", 150, name);
        Avalonia.Input.TextInput.TextInputOptions.SetContentType(fullName, Avalonia.Input.TextInput.TextInputContentType.Name);
        var email = Box("WorkshopRequestEmail", "E-mail", 200);
        Avalonia.Input.TextInput.TextInputOptions.SetContentType(email, Avalonia.Input.TextInput.TextInputContentType.Email);
        var phone = Box("WorkshopRequestPhone", "Téléphone", 40);
        Avalonia.Input.TextInput.TextInputOptions.SetContentType(phone, Avalonia.Input.TextInput.TextInputContentType.Digits);
        var type = Box("WorkshopRequestType", "Type de projet", 100);
        type.PlaceholderText = "Pièce de rechange, prototype, série…";
        var text = Box("WorkshopRequestDetails", "La demande", 10000, details, multiline: true);
        var error = new ContentControl();
        var save = WorkshopControls.Identify(UiKit.Primary("Créer la demande", Glyph.Check), "WorkshopRequestSave");
        var saving = false;
        string Fingerprint() => string.Join('\u0001', origin.SelectedIndex, fullName.Text, email.Text, phone.Text, type.Text, text.Text);
        var baseline = Fingerprint();
        var scroll = Scroll(new StackPanel
        {
            Spacing = 16, Margin = new Thickness(16, 12, 16, 24), Children =
            {
                UiKit.Title("Nouvelle demande"), error,
                UiKit.FormCard(null, UiKit.Field("Reçue par", origin), UiKit.Field("Nom ou société", fullName), UiKit.Field("E-mail", email), UiKit.Field("Téléphone", phone)),
                UiKit.FormCard(null, UiKit.Field("Type de projet", type), UiKit.Field("La demande", text, "Pièce, quantité, matière, délai…"))
            }
        });
        save.Click += async (_, _) =>
        {
            if (saving || _requests() is not { } board) return;
            saving = true;
            save.IsEnabled = false;
            try
            {
                var reference = await board.CreateAsync(keys[Math.Max(0, origin.SelectedIndex)], fullName.Text ?? "", email.Text ?? "", phone.Text ?? "", type.Text ?? "", text.Text ?? "");
                Motion.Haptic?.Invoke();
                _section = RequestsSection;
                _selectTab(RequestsSection);
                SectionChanged?.Invoke();
                ShowRequest(reference);
                _ = board.RefreshAsync();
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
            {
                error.Content = UiKit.Banner(exception.Message, BannerKind.Error);
                scroll.ScrollToHome();
            }
            finally { saving = false; save.IsEnabled = true; }
        };
        var bar = new Border { Background = Pal.Canvas, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10), Child = save };
        var layout = new Grid { RowDefinitions = new("*,Auto"), Children = { scroll, bar } };
        Grid.SetRow(bar, 1);
        Show(layout, BackToBrowse, () => Fingerprint() != baseline, () => saving);
    }
}
