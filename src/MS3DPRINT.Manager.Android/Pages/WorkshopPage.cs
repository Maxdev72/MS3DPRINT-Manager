using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>One read-only view of the local Nextcloud workshop, published by the PC.</summary>
public sealed class WorkshopPage : UserControl
{
    private readonly Func<PcSnapshot?> _snapshot;
    private readonly StackPanel _list = new() { Spacing = 12 };
    private readonly TextBox _search = Ui.Ui.Input(new TextBox { PlaceholderText = "Rechercher dans l’atelier" });
    private readonly ComboBox _section = Ui.Ui.Input(new ComboBox
    {
        Name = "WorkshopSection", ItemsSource = new[] { "Tâches", "Calendrier", "Demandes", "Clients" }, SelectedIndex = 0
    });
    private readonly CheckBox _closed = new() { Content = "Inclure les éléments terminés", MinHeight = 48 };
    private readonly TextBlock _period = Ui.Ui.Text("", 18, bold: true);
    private readonly StackPanel _month;
    private readonly TextBlock _notice = Ui.Ui.Muted("");
    private DateOnly _monthStart = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private readonly Func<IReadOnlyList<QueuedTaskChange>> _changes;
    private readonly Func<MobileTaskChange, Task>? _submit;
    private readonly Action<string, string, Action>? _confirm;
    private readonly Control _listView;
    private TaskEditor? _editor;

    public WorkshopPage(Func<PcSnapshot?> snapshot, Func<IReadOnlyList<QueuedTaskChange>>? changes = null,
        Func<MobileTaskChange, Task>? submit = null, Action<string, string, Action>? confirm = null, Action? openMonitoring = null)
    {
        _snapshot = snapshot;
        _changes = changes ?? (() => []); _submit = submit; _confirm = confirm;
        var previous = Ui.Ui.Secondary("Mois précédent");
        var next = Ui.Ui.Secondary("Mois suivant");
        previous.Click += (_, _) => { _monthStart = _monthStart.AddMonths(-1); Refresh(); };
        next.Click += (_, _) => { _monthStart = _monthStart.AddMonths(1); Refresh(); };
        var monthButtons = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 8, Children = { previous, next } };
        Grid.SetColumn(next, 1);
        _month = new StackPanel { Spacing = 8, Children = { _period, monthButtons } };
        var body = new StackPanel
        {
            Spacing = 12, Margin = new Thickness(16, 12, 16, 28),
            Children = { Ui.Ui.Field("Consulter", _section), _notice, _search, _closed, _month, _list }
        };
        if (openMonitoring is not null)
        {
            var monitoring = Ui.Ui.Secondary("Surveillance des imprimantes", Glyph.Activity);
            Avalonia.Automation.AutomationProperties.SetName(monitoring, "Surveillance des imprimantes");
            monitoring.Click += (_, _) => openMonitoring();
            body.Children.Insert(0, monitoring);
        }
        _listView = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Content = _listView;
        _section.SelectionChanged += (_, _) => { _search.Text = ""; Refresh(); };
        _search.TextChanged += (_, _) => Refresh();
        _closed.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
    }

    public void Refresh()
    {
        if (_editor is not null) return;
        _list.Children.Clear();
        var snapshot = _snapshot();
        _month.IsVisible = _section.SelectedIndex == 1;
        _closed.IsVisible = _section.SelectedIndex is 0 or 2;
        _period.Text = _monthStart.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        _notice.Text = snapshot is null ? "Aucun état de l’atelier reçu. Choisissez le dossier dans Réglages, puis actualisez."
            : $"Copie du PC · {snapshot.GeneratedAt.LocalDateTime:dd/MM/yyyy à HH:mm} · {(_section.SelectedIndex == 0 && CanWrite(snapshot) ? "édition via Nextcloud" : "consultation")}";
        if (snapshot is null) return;
        if (snapshot.DetailsVersion < 1 && _section.SelectedIndex != 3)
        {
            _list.Children.Add(Ui.Ui.Banner("Mettez aussi Manager à jour sur le PC, puis publiez l’état de l’atelier depuis Paramètres → Application mobile.", BannerKind.Info));
            return;
        }
        switch (_section.SelectedIndex)
        {
            case 0: Tasks(snapshot); break;
            case 1: Calendar(snapshot); break;
            case 2: Requests(snapshot); break;
            case 3: Clients(snapshot); break;
        }
        if (_list.Children.Count == 0) _list.Children.Add(Ui.Ui.EmptyState("Aucun résultat", "Aucun élément ne correspond à cette sélection."));
    }

    private bool Matches(params string?[] values)
    {
        var text = string.Join(" ", values);
        return (_search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => CultureInfo.GetCultureInfo("fr-FR").CompareInfo.IndexOf(text, word,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }

    private void Tasks(PcSnapshot snapshot)
    {
        if (CanWrite(snapshot))
        {
            _notice.Text += "\nModifications conservées sur le téléphone jusqu’au retour du PC.";
            var create = Ui.Ui.Primary("Nouvelle tâche", Glyph.Plus);
            create.Click += (_, _) => OpenEditor(snapshot, null);
            _list.Children.Add(create);
        }
        else _list.Children.Add(Ui.Ui.Muted("L’édition nécessite la mise à jour du PC et une nouvelle publication de l’atelier."));
        Changes(snapshot);
        var tasks = (snapshot.Tasks ?? []).Where(t => (_closed.IsChecked == true || !t.IsCompleted) && Matches(t.Title, t.Notes, t.ProjectTitle, t.ClientName, t.List))
            .OrderBy(t => t.IsCompleted).ThenBy(t => t.DueDate ?? DateOnly.MaxValue).ToArray();
        foreach (var task in tasks.Take(100))
        {
            var body = new StackPanel { Spacing = 6 };
            body.Children.Add(Ui.Ui.Text(task.Title, 18, bold: true));
            body.Children.Add(Ui.Ui.Muted(task.IsCompleted ? "Terminée" : Due(task.DueDate)));
            Add(body, task.ProjectTitle is null ? task.List : task.ProjectTitle + " · " + task.ProjectReference);
            Add(body, task.ClientName);
            Add(body, task.Notes);
            foreach (var step in task.Steps ?? []) body.Children.Add(Ui.Ui.Muted((step.IsCompleted ? "Fait : " : "À faire : ") + step.Title));
            if (CanWrite(snapshot) && task.UpdatedAt is not null)
            {
                var change = CurrentChanges(snapshot).FirstOrDefault(c => c.Change.TaskId == task.Id);
                var ready = change is null || (change.Receipt is not null && snapshot.GeneratedAt >= change.Receipt.ProcessedAt);
                var edit = Ui.Ui.Secondary(ready ? "Modifier la tâche" : "En attente du PC"); edit.IsEnabled = ready;
                edit.Click += (_, _) => OpenEditor(snapshot, task);
                body.Children.Add(edit);
            }
            _list.Children.Add(Ui.Ui.Card(body));
        }
        More(tasks.Length);
        if (tasks.Length == 0) _list.Children.Add(Ui.Ui.EmptyState("Aucune tâche", "Les tâches publiées par le PC apparaissent ici. Les créations du téléphone restent en attente jusqu’au retour du PC."));
    }

    public bool CanGoBack => _editor is not null;
    public void GoBack() => _editor?.RequestBack();
    private bool CanWrite(PcSnapshot snapshot) => snapshot.TaskChangesVersion == 1 && snapshot.WorkspaceId is not null && _submit is not null && _confirm is not null;
    private IEnumerable<QueuedTaskChange> CurrentChanges(PcSnapshot snapshot) => _changes().Where(c => c.Change.WorkspaceId == snapshot.WorkspaceId).OrderByDescending(c => c.QueuedAt);

    private void OpenEditor(PcSnapshot snapshot, SnapshotTask? task, MobileTaskChange? proposal = null)
    {
        if (!CanWrite(snapshot)) return;
        _editor = new TaskEditor(snapshot, task, _submit!, () => { _editor = null; Content = _listView; Refresh(); }, _confirm!, proposal);
        Content = _editor;
    }

    private void Changes(PcSnapshot snapshot)
    {
        var changes = CurrentChanges(snapshot).ToArray();
        if (changes.Length == 0) return;
        _list.Children.Add(Ui.Ui.Section("Modifications du téléphone"));
        foreach (var item in changes.Where(c => c.Receipt is null).Concat(changes.Where(c => c.Receipt is not null).Take(5)))
        {
            var status = item.Receipt?.Status switch
            {
                "Applied" => "Appliquée sur le PC", "Conflict" => "Conflit — proposition conservée", "Rejected" => "Refusée — proposition conservée",
                _ => item.Sent ? "Transmise par Nextcloud · en attente du PC" : "Enregistrée sur le téléphone · à transmettre"
            };
            var body = new StackPanel { Spacing = 6, Children = { Ui.Ui.Text(item.Change.Title, 17, bold: true), Ui.Ui.Muted(status) } };
            Add(body, item.Receipt?.Message);
            if (item.Receipt?.Status is "Conflict" or "Rejected")
            {
                var current = snapshot.Tasks?.FirstOrDefault(t => t.Id == item.Change.TaskId);
                var review = Ui.Ui.Secondary("Revoir la proposition");
                review.IsEnabled = CanWrite(snapshot) && snapshot.GeneratedAt >= item.Receipt.ProcessedAt && (current is not null || item.Change.ExpectedVersion is null);
                review.Click += (_, _) => OpenEditor(snapshot, current, item.Change);
                body.Children.Add(review);
            }
            _list.Children.Add(Ui.Ui.Card(body));
        }
    }

    private void Calendar(PcSnapshot snapshot)
    {
        var events = MobileAgenda.Between(snapshot, _monthStart, _monthStart.AddMonths(1).AddDays(-1))
            .Where(item => Matches(item.Title, item.Detail, item.Kind)).ToArray();
        foreach (var day in events.GroupBy(e => e.Date))
        {
            _list.Children.Add(Ui.Ui.Section(day.Key.ToString("dddd d MMMM", CultureInfo.GetCultureInfo("fr-FR"))));
            foreach (var item in day)
            {
                var body = new StackPanel { Spacing = 5, Children = { Ui.Ui.Text(item.Title, 17, bold: true), Ui.Ui.Muted(item.Kind) } };
                Add(body, item.Detail);
                _list.Children.Add(Ui.Ui.Card(body));
            }
        }
        _notice.Text += "\nÉchéances, tâches et relances ; événements Google Agenda non inclus.";
    }

    private void Requests(PcSnapshot snapshot)
    {
        if (snapshot.Requests is null)
        {
            _list.Children.Add(Ui.Ui.Banner("Le PC n’a pas publié les demandes. Actualisez leur suivi sur le PC puis l’état de l’atelier.", BannerKind.Info));
            return;
        }
        var requests = snapshot.Requests.Where(r => (_closed.IsChecked == true || r.Status is not ("gagne" or "perdu" or "spam")) &&
            Matches(r.Reference, r.Name, r.Email, r.Details, r.NextAction)).OrderBy(r => r.NextActionAt == 0 ? long.MaxValue : r.NextActionAt).ToArray();
        foreach (var request in requests.Take(100))
        {
            var body = new StackPanel { Spacing = 6, Children =
            {
                Ui.Ui.Text(request.Name, 18, bold: true), Ui.Ui.Muted(request.Reference + " · " + Stage(request.Status))
            } };
            Add(body, request.ProjectType);
            Add(body, request.Email); Add(body, request.Phone);
            Add(body, request.NextAction);
            if (request.NextActionAt > 0) body.Children.Add(Ui.Ui.Text("Relance : " + DateTimeOffset.FromUnixTimeSeconds(request.NextActionAt).LocalDateTime.ToString("dd/MM/yyyy à HH:mm"), 14, Pal.Accent));
            if (request.PendingSync) body.Children.Add(Ui.Ui.Muted("Modification du PC en attente de synchronisation"));
            if (request.AttachmentCount > 0) body.Children.Add(Ui.Ui.Muted($"{request.AttachmentCount} pièce(s) jointe(s) à consulter sur le PC"));
            if (!string.IsNullOrWhiteSpace(request.Details))
                body.Children.Add(new Expander { Header = "Détail de la demande", Content = Ui.Ui.Muted(request.Details), HorizontalAlignment = HorizontalAlignment.Stretch });
            _list.Children.Add(Ui.Ui.Card(body));
        }
        More(requests.Length);
    }

    private void Clients(PcSnapshot snapshot)
    {
        var clients = snapshot.Clients.Where(c => Matches(c.Name, c.Code, c.Email, c.Phone, c.Address)).OrderBy(c => c.Name).ToArray();
        foreach (var client in clients.Take(100))
        {
            var body = new StackPanel { Spacing = 6, Children = { Ui.Ui.Text(client.Name, 18, bold: true) } };
            Add(body, client.Code); Add(body, client.Email); Add(body, client.Phone); Add(body, client.Address);
            var count = snapshot.Projects.Count(p => p.ClientName == client.Name);
            if (count > 0) body.Children.Add(Ui.Ui.Muted($"{count} projet(s) dans l’atelier"));
            _list.Children.Add(Ui.Ui.Card(body));
        }
        More(clients.Length);
    }

    private void More(int count)
    {
        if (count > 100) _list.Children.Add(Ui.Ui.Muted($"100 éléments affichés sur {count}. Affinez la recherche."));
    }

    private static void Add(StackPanel body, string? text) { if (!string.IsNullOrWhiteSpace(text)) body.Children.Add(Ui.Ui.Muted(text)); }
    private static string Due(DateOnly? date) => date is null ? "Sans échéance" : date < DateOnly.FromDateTime(DateTime.Today) ? $"En retard · {date:dd/MM/yyyy}" : $"Échéance · {date:dd/MM/yyyy}";
    private static string Stage(string status) => status switch
    {
        "nouveau" => "Nouvelle", "a_chiffrer" => "À chiffrer", "devis_envoye" => "Devis envoyé",
        "gagne" => "Gagnée", "perdu" => "Perdue", "spam" => "Spam", _ => status.Replace('_', ' ')
    };
}
