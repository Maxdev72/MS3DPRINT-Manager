using System.Globalization;
using Avalonia.Controls;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

internal sealed class WorkshopProjectEditor : WorkshopProfileEditor
{
    private static readonly string[] StatusLabels = ["Devis", "En cours", "Terminé"];
    private static readonly string[] PriorityLabels = ["Aucune", "Basse", "Moyenne", "Haute"];

    private readonly TextBox _title = Input("WorkshopProjectTitle", "Titre du projet", 500);
    private readonly TextBox _description = Input("WorkshopProjectDescription", "Description du projet", 10000, multiline: true);
    private readonly TextBox _notes = Input("WorkshopProjectNotes", "Notes du projet", 10000, multiline: true);
    private readonly ComboBox _status = Choice("WorkshopProjectStatus", "Statut du projet", StatusLabels);
    private readonly ComboBox _priority = Choice("WorkshopProjectPriority", "Priorité du projet", PriorityLabels);
    private readonly ComboBox _client = WorkshopControls.Identify(UiKit.Input(new ComboBox()), "WorkshopProjectClient", "Client du projet");
    private readonly DatePicker _due = WorkshopControls.Identify(UiKit.Input(new DatePicker()), "WorkshopProjectDueDate", "Échéance du projet");

    public WorkshopProjectEditor(ProjectProfile? original, ProjectProfile? proposal, IReadOnlyList<ClientProfile> clients,
        Func<IReadOnlyList<ProjectProfile>> knownProjects, Func<ProjectProfile, Task> save, Action back, Action saved,
        Action<string, string, Action> confirm, Func<IReadOnlyList<string>>? occupiedReferences = null)
    {
        var source = proposal ?? original;
        var id = source?.Id ?? Guid.NewGuid();
        _title.Text = source?.ProjectName;
        _description.Text = source?.Description;
        _notes.Text = source?.Notes;
        _status.SelectedIndex = (int)(source?.Status ?? ProjectStatus.Quote);
        _priority.SelectedIndex = (int)(source?.Priority ?? ProjectPriority.None);
        if (source?.DueDate is { } date) _due.SelectedDate = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue));

        var clientId = original?.ClientId ?? source?.ClientId;
        var choices = clients.OrderBy(WorkshopControls.ClientName, StringComparer.CurrentCultureIgnoreCase)
            .Select(client => new ClientChoice(client.Id, WorkshopControls.ClientName(client) + " · " + client.ClientCode, client)).ToList();
        if (original is not null && choices.All(choice => choice.Id != original.ClientId))
            choices.Add(new(original.ClientId, original.ClientCode, null));
        _client.ItemsSource = choices;
        _client.SelectedItem = choices.FirstOrDefault(choice => choice.Id == clientId);
        _client.IsEnabled = original is null;

        var clearDue = WorkshopControls.Identify(UiKit.Quiet("Retirer l’échéance"), "WorkshopProjectClearDueDate");
        clearDue.IsEnabled = _due.SelectedDate is not null;
        _due.SelectedDateChanged += (_, _) => clearDue.IsEnabled = _due.SelectedDate is not null;
        clearDue.Click += (_, _) => confirm("Retirer l’échéance ?", "Le projet n’aura plus d’échéance après enregistrement.",
            () => _due.SelectedDate = null);

        Build(original is null && proposal is null ? "Nouveau projet" : "Modifier le projet", "WorkshopSaveProject", back, saved, SaveAsync,
            [
                UiKit.Field("Client", _client),
                UiKit.Field("Titre", _title),
                UiKit.Field("Statut", _status),
                UiKit.Field("Priorité", _priority),
                UiKit.Field("Échéance", _due), clearDue,
                UiKit.Field("Description", _description),
                UiKit.Field("Notes", _notes)
            ],
            [_client, _title, _status, _priority, _due, _description, _notes]);

        Task SaveAsync()
        {
            var title = Value(_title, source?.ProjectName);
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Indiquez le titre du projet.");
            var now = DateTimeOffset.UtcNow;
            var profile = original;
            if (profile is null)
            {
                if (_client.SelectedItem is not ClientChoice { Client: { } client })
                    throw new ArgumentException("Sélectionnez un client pour ce projet.");
                var existing = knownProjects().SelectMany(project => new[] { project.FolderName, project.Reference + "_PROJET" })
                    .Concat((occupiedReferences?.Invoke() ?? []).Select(reference => reference + "_PROJET"));
                var reference = ProjectReferenceGenerator.Create(client.ClientCode, DateTime.Now.Year, existing, title);
                var referenceText = string.Create(CultureInfo.InvariantCulture, $"{reference.ClientCode}-{reference.Year:D4}-{reference.Sequence:D3}");
                var clientPath = client.RelativePath?.Replace('\\', '/') ?? "01_CLIENTS/" + client.FolderName;
                profile = new(id, client.Id, client.ClientCode, referenceText, reference.FolderName, title, ProjectStatus.Quote,
                    source?.CreatedAt ?? now, null, null, null, now, clientPath.TrimEnd('/') + "/" + reference.FolderName, Tasks: source?.Tasks);
            }

            return save(profile with
            {
                ProjectName = title,
                Status = (ProjectStatus)_status.SelectedIndex,
                Priority = (ProjectPriority)_priority.SelectedIndex,
                DueDate = _due.SelectedDate is { } due ? DateOnly.FromDateTime(due.DateTime) : null,
                Description = Value(_description, source?.Description),
                Notes = Value(_notes, source?.Notes),
                UpdatedAt = now
            });
        }
    }

    internal static string StatusLabel(ProjectStatus status) => Enum.IsDefined(status) ? StatusLabels[(int)status] : "Statut inconnu";
    internal static string PriorityLabel(ProjectPriority priority) => Enum.IsDefined(priority) ? PriorityLabels[(int)priority] : "Priorité inconnue";

    private sealed record ClientChoice(Guid Id, string Label, ClientProfile? Client)
    {
        public override string ToString() => Label;
    }
}
