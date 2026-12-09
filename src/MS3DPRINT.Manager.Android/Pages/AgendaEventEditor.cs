using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>Adds or changes one event of the phone's agenda; Android then sends it to Google Agenda.</summary>
public sealed class AgendaEventEditor : UserControl
{
    private sealed record CalendarChoice(AgendaCalendar Calendar)
    { public override string ToString() => Calendar.Account.Length == 0 || Calendar.Account == Calendar.Name ? Calendar.Name : Calendar.Name + " · " + Calendar.Account; }

    private readonly AgendaEvent? _original;
    private readonly Func<AgendaEvent, Task> _save;
    private readonly Action _close;
    private readonly Action<string, string, Action> _confirm;
    private readonly TextBox _title = Input("AgendaTitle", "Titre de l’événement", 500);
    private readonly ComboBox _calendar = Identify(UiKit.Input(new ComboBox()), "AgendaCalendar", "Agenda");
    private readonly CheckBox _allDay = Identify(new CheckBox
    {
        Content = UiKit.Text("Toute la journée"), MinHeight = 48, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(8, 7, 0, 0)
    }, "AgendaAllDay", "Toute la journée");
    private readonly DatePicker _startDate = Identify(UiKit.Input(new DatePicker()), "AgendaStartDate", "Date de début");
    private readonly TimePicker _startTime = Identify(UiKit.Input(new TimePicker { ClockIdentifier = "24HourClock" }), "AgendaStartTime", "Heure de début");
    private readonly DatePicker _endDate = Identify(UiKit.Input(new DatePicker()), "AgendaEndDate", "Date de fin");
    private readonly TimePicker _endTime = Identify(UiKit.Input(new TimePicker { ClockIdentifier = "24HourClock" }), "AgendaEndTime", "Heure de fin");
    private readonly TextBox _location = Input("AgendaLocation", "Lieu", 500);
    private readonly TextBox _notes = Input("AgendaNotes", "Notes", 10000, multiline: true);
    private readonly ContentControl _error = new();
    private readonly Button _saveButton = Identify(UiKit.Primary("Enregistrer", Glyph.Check), "AgendaSave", "Enregistrer l’événement");
    private readonly ScrollViewer _scroll;
    private readonly string _baseline;
    private bool _busy;
    private Control _startTimeField = null!, _endTimeField = null!;

    public AgendaEventEditor(AgendaEvent? original, AgendaEvent draft, IReadOnlyList<AgendaCalendar> calendars, Func<AgendaEvent, Task> save,
        Func<Task>? delete, Action close, Action<string, string, Action> confirm)
    {
        _original = original;
        _save = save;
        _close = close;
        _confirm = confirm;
        var choices = calendars.Where(calendar => calendar.Writable).Select(calendar => new CalendarChoice(calendar)).ToArray();
        _calendar.ItemsSource = choices;
        _calendar.SelectedItem = choices.FirstOrDefault(choice => choice.Calendar.Id == draft.CalendarId) ?? choices.FirstOrDefault();
        _title.Text = draft.Title;
        _location.Text = draft.Location ?? "";
        _notes.Text = draft.Notes ?? "";
        _allDay.IsChecked = draft.AllDay;
        _startDate.SelectedDate = new DateTimeOffset(draft.Start.Date);
        _startTime.SelectedTime = draft.Start.TimeOfDay;
        // An all-day event ends at midnight after its last day: the form shows that last day.
        var lastDay = draft.AllDay ? draft.End.Date.AddDays(-1) : draft.End.Date;
        _endDate.SelectedDate = new DateTimeOffset(lastDay < draft.Start.Date ? draft.Start.Date : lastDay);
        _endTime.SelectedTime = draft.End.TimeOfDay;
        _allDay.IsCheckedChanged += (_, _) => ShowTimes();
        _startDate.SelectedDateChanged += (_, _) =>
        {
            if (_startDate.SelectedDate is { } start && (_endDate.SelectedDate is not { } end || end < start)) _endDate.SelectedDate = start;
        };
        _saveButton.Click += async (_, _) => await SaveAsync();

        _startTimeField = UiKit.TimeField(_startTime);
        _endTimeField = UiKit.TimeField(_endTime);
        var body = new StackPanel
        {
            Spacing = 16, Margin = new Thickness(16, 12, 16, 24), Children =
            {
                UiKit.Title(original is null ? "Nouvel événement" : "Modifier l’événement"),
                _error, UiKit.FormCard(null, UiKit.Field("Titre", _title), UiKit.Field("Agenda", _calendar)),
                UiKit.FormCard("Quand", _allDay, UiKit.DateField("Début", _startDate, optional: false), _startTimeField,
                    UiKit.DateField("Fin", _endDate, optional: false, shortcuts: false), _endTimeField),
                UiKit.FormCard("Détails", UiKit.Field("Lieu", _location), UiKit.Field("Notes", _notes))
            }
        };
        if (choices.Length == 0)
        {
            body.Children.Insert(2, UiKit.Banner("Aucun agenda modifiable sur ce téléphone. Ajoutez votre compte Google dans les réglages Android.", BannerKind.Warning));
            _saveButton.IsEnabled = false;
        }
        if (original is not null && delete is not null)
        {
            var remove = Identify(UiKit.Danger("Supprimer l’événement", Glyph.Trash), "AgendaDelete", "Supprimer l’événement");
            remove.Click += (_, _) => _confirm("Supprimer l’événement ?", "Il sera aussi retiré de Google Agenda.", async () =>
            {
                if (_busy) return;
                _busy = true;
                try
                {
                    await delete();
                    _close();
                }
                catch (Exception exception) when (exception is IOException or InvalidOperationException) { ShowError("Suppression impossible. " + exception.Message); }
                finally { _busy = false; }
            });
            body.Children.Add(remove);
        }
        _scroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var bar = new Border { Background = Pal.Canvas, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10), Child = _saveButton };
        var layout = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Children = { _scroll, bar } };
        Grid.SetRow(bar, 1);
        Content = layout;
        ShowTimes();
        _baseline = Fingerprint();
    }

    public bool HasChanges => Fingerprint() != _baseline;
    public bool IsSaving => _busy;

    public void RequestBack()
    {
        if (_busy) return;
        if (HasChanges) _confirm("Quitter sans enregistrer ?", "Les modifications de cet événement seront perdues.", _close);
        else _close();
    }

    private void ShowTimes() => _startTimeField.IsVisible = _endTimeField.IsVisible = _allDay.IsChecked != true;

    private string Fingerprint() => JsonSerializer.Serialize(new
    {
        _title.Text, Calendar = (_calendar.SelectedItem as CalendarChoice)?.Calendar.Id, _allDay.IsChecked, Start = _startDate.SelectedDate,
        StartTime = _startTime.SelectedTime, End = _endDate.SelectedDate, EndTime = _endTime.SelectedTime, Location = _location.Text, Notes = _notes.Text
    });

    private AgendaEvent Read()
    {
        if (_calendar.SelectedItem is not CalendarChoice choice) throw new ArgumentException("Choisissez l’agenda.");
        if (_startDate.SelectedDate is not { } startDate || _endDate.SelectedDate is not { } endDate) throw new ArgumentException("Indiquez les dates.");
        var allDay = _allDay.IsChecked == true;
        var start = startDate.Date + (allDay ? TimeSpan.Zero : _startTime.SelectedTime ?? TimeSpan.FromHours(9));
        var end = allDay ? endDate.Date.AddDays(1) : endDate.Date + (_endTime.SelectedTime ?? start.TimeOfDay + TimeSpan.FromHours(1));
        var value = (_original ?? new AgendaEvent(0, choice.Calendar.Id, "", start, end, allDay)) with
        {
            CalendarId = choice.Calendar.Id, Title = _title.Text?.Trim() ?? "", Start = start, End = end, AllDay = allDay,
            Location = string.IsNullOrWhiteSpace(_location.Text) ? null : _location.Text.Trim(),
            Notes = string.IsNullOrWhiteSpace(_notes.Text) ? null : _notes.Text.Trim()
        };
        AgendaEvent.Validate(value);
        return value;
    }

    private async Task SaveAsync()
    {
        if (_busy) return;
        AgendaEvent value;
        try { value = Read(); }
        catch (ArgumentException exception) { ShowError(exception.Message); return; }
        _busy = true;
        _saveButton.IsEnabled = _scroll.IsEnabled = false;
        try
        {
            await _save(value);
            _close();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException) { ShowError("L’événement n’a pas été enregistré. " + exception.Message); }
        finally
        {
            _busy = false;
            _saveButton.IsEnabled = _scroll.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        _error.Content = UiKit.Banner(message, BannerKind.Error);
        _scroll.ScrollToHome();
    }

    private static TextBox Input(string id, string label, int limit, bool multiline = false) => Identify(UiKit.Input(new TextBox
    {
        MaxLength = limit, AcceptsReturn = multiline, TextWrapping = multiline ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
        MinHeight = multiline ? 100 : UiKit.Touch
    }), id, label);

    private static T Identify<T>(T control, string id, string label) where T : Control
    {
        AutomationProperties.SetAutomationId(control, id);
        AutomationProperties.SetName(control, label);
        return control;
    }
}
