using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Automation;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Companion.Pages;

public sealed class TaskEditor : UserControl
{
    private readonly PcSnapshot _snapshot;
    private readonly SnapshotTask? _original;
    private readonly Guid _taskId;
    private readonly Func<MobileTaskChange, Task> _submit;
    private readonly Action _close;
    private readonly Action<string, string, Action> _confirm;
    private readonly TextBox _title = Ui.Ui.Input(new TextBox { Name = "MobileTaskTitle", MaxLength = 500 });
    private readonly TextBox _notes = Ui.Ui.Input(new TextBox { MaxLength = 10000, AcceptsReturn = true, MinHeight = 100 });
    private readonly DatePicker _due = Ui.Ui.Input(new DatePicker());
    private readonly ComboBox _priority = Ui.Ui.Input(new ComboBox { ItemsSource = new[] { "Aucune", "Basse", "Moyenne", "Haute" } });
    private readonly ComboBox _project = Ui.Ui.Input(new ComboBox());
    private readonly CheckBox _completed = new() { Content = "Tâche terminée", MinHeight = 48, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(8, 7, 0, 0) };
    private readonly TextBox _stepTitle = Ui.Ui.Input(new TextBox { MaxLength = 500, PlaceholderText = "Nouvelle sous-tâche" });
    private readonly StackPanel _stepList = new() { Spacing = 8 };
    private readonly List<TaskStep> _steps;
    private readonly ContentControl _error = new();
    private readonly Button _save = Ui.Ui.Primary("Enregistrer sur le téléphone", Glyph.Check);
    private readonly ScrollViewer _scroll;
    private readonly string _baseline;
    private bool _busy;

    private sealed record ProjectChoice(Guid? Id, string Label, Guid? ClientId)
    { public override string ToString() => Label; }

    public TaskEditor(PcSnapshot snapshot, SnapshotTask? original, Func<MobileTaskChange, Task> submit, Action close,
        Action<string, string, Action> confirm, MobileTaskChange? proposal = null)
    {
        _snapshot = snapshot; _original = original; _taskId = original?.Id ?? proposal?.TaskId ?? Guid.NewGuid();
        Identify(_title, "MobileTaskTitle", "Titre de la tâche");
        Identify(_notes, "MobileTaskNotes", "Notes de la tâche");
        Identify(_due, "MobileTaskDueDate", "Échéance de la tâche");
        Identify(_priority, "MobileTaskPriority", "Priorité de la tâche");
        Identify(_project, "MobileTaskProject", "Projet de la tâche");
        Identify(_completed, "MobileTaskCompleted", "Tâche terminée");
        Identify(_stepTitle, "MobileTaskStepTitle", "Nouvelle sous-tâche");
        _submit = submit; _close = close; _confirm = confirm;
        _steps = (proposal is not null ? proposal.Steps ?? [] : original?.Steps ?? []).ToList();
        _title.Text = proposal?.Title ?? original?.Title ?? "";
        _notes.Text = proposal is not null ? proposal.Notes ?? "" : original?.Notes ?? "";
        var due = proposal is not null ? proposal.DueDate : original?.DueDate;
        _due.SelectedDate = due is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue)) : null;
        _priority.SelectedIndex = proposal is not null ? (int)proposal.Priority : Enum.TryParse<ProjectPriority>(original?.Priority, out var priority) ? (int)priority : 0;
        _completed.IsChecked = proposal?.IsCompleted ?? original?.IsCompleted ?? false;
        var selectedProject = proposal is not null ? proposal.ProjectId : original?.ProjectId;
        var choices = new List<ProjectChoice> { new(null, "Sans projet", null) };
        choices.AddRange(snapshot.Projects.Where(p => p.Id is not null && !p.Archived).Select(p => new ProjectChoice(p.Id, p.Title + " · " + p.Reference, p.ClientId)));
        if (selectedProject is not null && choices.All(p => p.Id != selectedProject))
            choices.Add(new(selectedProject, original?.ProjectTitle ?? "Projet lié non publié", proposal?.ClientId ?? original?.ClientId));
        _project.ItemsSource = choices;
        _project.SelectedItem = choices.First(p => p.Id == selectedProject);

        var back = Ui.Ui.Quiet("Retour aux tâches", Glyph.Back); back.Click += (_, _) => RequestBack();
        Identify(back, "MobileTaskBack");
        var clearDate = Ui.Ui.Quiet("Retirer l’échéance");
        Identify(clearDate, "MobileTaskClearDueDate");
        clearDate.Click += (_, _) =>
        {
            if (_due.SelectedDate is not null) _confirm("Retirer l’échéance ?", "La modification sera transmise au PC après enregistrement.", () => _due.SelectedDate = null);
        };
        var add = Ui.Ui.Secondary("Ajouter la sous-tâche", Glyph.Plus);
        Identify(add, "MobileTaskAddStep");
        add.Click += (_, _) => AddStep();
        var body = new StackPanel
        {
            Spacing = 12, Margin = new Thickness(16, 12, 16, 24), Children =
            {
                back, Ui.Ui.Title(original is null ? "Nouvelle tâche" : "Modifier la tâche"),
                Ui.Ui.Muted("Enregistrer conserve la modification sur ce téléphone. Le PC l’applique après synchronisation Nextcloud, si sa version n’a pas changé."),
                _error, Ui.Ui.Field("Titre", _title), Ui.Ui.Field("Notes", _notes), Ui.Ui.Field("Échéance", _due), clearDate,
                Ui.Ui.Field("Priorité", _priority), Ui.Ui.Field("Projet", _project), _completed,
                Ui.Ui.Section("Sous-tâches"), _stepList, _stepTitle, add
            }
        };
        if (proposal is not null && original is not null)
            body.Children.Insert(3, new Expander
            {
                Header = "Comparer avec la version actuelle du PC", HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = Ui.Ui.Muted(original.Title + "\n" + original.Notes + "\nÉchéance : " + (original.DueDate?.ToString("dd/MM/yyyy") ?? "aucune"))
            });
        _save.Name = "MobileTaskSave";
        Identify(_save, "MobileTaskSave");
        _save.Click += async (_, _) => await SaveAsync();
        _scroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var bar = new Border { Background = Pal.Sidebar, Padding = new Thickness(16, 10), Child = _save };
        var layout = new Grid { RowDefinitions = new("*,Auto"), Children = { _scroll, bar } };
        Grid.SetRow(bar, 1); Content = layout;
        RenderSteps(); _baseline = Fingerprint();
    }

    public bool HasChanges => Fingerprint() != _baseline;
    private string Fingerprint() => JsonSerializer.Serialize(new
    {
        Title = _title.Text, Notes = _notes.Text, Date = _due.SelectedDate, Priority = _priority.SelectedIndex,
        Project = (_project.SelectedItem as ProjectChoice)?.Id, Completed = _completed.IsChecked, Steps = _steps, StepDraft = _stepTitle.Text
    });

    public void RequestBack()
    {
        if (_busy) return;
        if (HasChanges) _confirm("Quitter sans enregistrer ?", "Les modifications de cette tâche ne seront pas transmises au PC.", _close);
        else _close();
    }

    private void RenderSteps()
    {
        _stepList.Children.Clear();
        foreach (var step in _steps.ToArray())
        {
            var check = new CheckBox { Content = Ui.Ui.Text(step.Title), IsChecked = step.IsCompleted, MinHeight = 48, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(8, 7, 0, 0) };
            Identify(check, "MobileTaskStepDone-" + step.Id, step.Title);
            check.IsCheckedChanged += (_, _) =>
            {
                var index = _steps.FindIndex(s => s.Id == step.Id);
                if (index >= 0) _steps[index] = _steps[index] with { IsCompleted = check.IsChecked == true };
            };
            var remove = Ui.Ui.Quiet("Retirer", Glyph.Close);
            Identify(remove, "MobileTaskRemoveStep-" + step.Id, "Retirer " + step.Title);
            remove.Click += (_, _) => _confirm("Retirer la sous-tâche ?", step.Title, () => { _steps.RemoveAll(s => s.Id == step.Id); RenderSteps(); });
            _stepList.Children.Add(new StackPanel { Spacing = 4, Children = { check, remove } });
        }
    }

    private void ShowError(string message) { _error.Content = Ui.Ui.Banner(message, BannerKind.Error); _scroll.ScrollToHome(); }

    private bool AddStep()
    {
        if (string.IsNullOrWhiteSpace(_stepTitle.Text)) return true;
        if (_steps.Count >= 100) { ShowError("Une tâche contient au plus 100 sous-tâches."); return false; }
        _steps.Add(new(Guid.NewGuid(), _stepTitle.Text.Trim())); _stepTitle.Text = ""; RenderSteps();
        return true;
    }

    private async Task SaveAsync()
    {
        if (_busy) return;
        if (string.IsNullOrWhiteSpace(_title.Text)) { ShowError("Indiquez le titre de la tâche."); _title.Focus(); return; }
        if (!AddStep()) return;
        _busy = true;
        _save.IsEnabled = _scroll.IsEnabled = false;
        try
        {
            var project = (ProjectChoice)_project.SelectedItem!;
            var change = new MobileTaskChange(Guid.NewGuid(), _snapshot.WorkspaceId ?? Guid.Empty, _taskId, _original?.UpdatedAt,
                _title.Text.Trim(), string.IsNullOrWhiteSpace(_notes.Text) ? null : _notes.Text.Trim(),
                _due.SelectedDate is { } date ? DateOnly.FromDateTime(date.DateTime) : null, (ProjectPriority)_priority.SelectedIndex,
                _completed.IsChecked == true, project.Id, project.ClientId ?? _original?.ClientId, _original?.List, _steps.ToArray());
            MobileTaskProtocol.Validate(change);
            await _submit(change);
            _close();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        { ShowError("La modification n’a pas été enregistrée : " + exception.Message); }
        finally { _busy = false; _save.IsEnabled = _scroll.IsEnabled = true; }
    }

    private static void Identify(Control control, string id, string? name = null)
    {
        AutomationProperties.SetAutomationId(control, id);
        if (name is not null) AutomationProperties.SetName(control, name);
    }
}
