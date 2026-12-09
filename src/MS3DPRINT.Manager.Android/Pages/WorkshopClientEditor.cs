using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Naming;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

internal sealed class WorkshopClientEditor : WorkshopProfileEditor
{
    private readonly ComboBox _kind = Choice("WorkshopClientKind", "Type de client", ["Professionnel", "Particulier"]);
    private readonly TextBox _company = Input("WorkshopClientCompany", "Raison sociale", 500);
    private readonly TextBox _firstName = Input("WorkshopClientFirstName", "Prénom du client", 500);
    private readonly TextBox _lastName = Input("WorkshopClientLastName", "Nom du client", 500);
    private readonly TextBox _code = Input("WorkshopClientCode", "Code client", 255);
    private readonly TextBox _contactFirst = Input("WorkshopClientContactFirstName", "Prénom du contact", 500);
    private readonly TextBox _contactLast = Input("WorkshopClientContactLastName", "Nom du contact", 500);
    private readonly TextBox _role = Input("WorkshopClientContactRole", "Fonction du contact", 500);
    private readonly TextBox _email = Input("WorkshopClientEmail", "Adresse e-mail", 500);
    private readonly TextBox _phone = Input("WorkshopClientPhone", "Téléphone", 500);
    private readonly TextBox _mobile = Input("WorkshopClientMobile", "Téléphone mobile", 500);
    private readonly TextBox _address = Input("WorkshopClientAddress", "Adresse", 4000, multiline: true);
    private readonly TextBox _notes = Input("WorkshopClientNotes", "Notes du client", 10000, multiline: true);

    public WorkshopClientEditor(ClientProfile? original, ClientProfile? proposal, Func<IReadOnlyList<ClientProfile>> knownClients,
        Func<ClientProfile, Task> save, Action back, Action saved)
    {
        var source = proposal ?? original;
        var contact = source?.PrimaryContact;
        var id = source?.Id ?? Guid.NewGuid();
        _kind.SelectedIndex = (int)(original?.Kind ?? source?.Kind ?? ClientKind.Professional);
        _kind.IsEnabled = original is null;
        _company.Text = source?.CompanyName;
        _firstName.Text = source?.FirstName;
        _lastName.Text = source?.LastName;
        _code.Text = source?.ClientCode;
        _code.IsReadOnly = original is not null;
        _contactFirst.Text = contact?.FirstName;
        _contactLast.Text = contact?.LastName;
        _role.Text = contact?.Role;
        _email.Text = contact?.Email;
        _phone.Text = contact?.Phone;
        _mobile.Text = contact?.Mobile;
        _address.Text = source?.Address;
        _notes.Text = source?.Notes;

        var companyField = UiKit.Field("Raison sociale", _company);
        var firstField = UiKit.Field("Prénom", _firstName);
        var lastField = UiKit.Field("Nom", _lastName);
        string? suggestedCode = null;
        bool IsCompany() => _kind.SelectedIndex == (int)ClientKind.Professional;
        string Identity() => IsCompany() ? _company.Text ?? "" : (_firstName.Text + " " + _lastName.Text).Trim();
        string SuggestCode() => ClientCodeSuggester.SuggestUnique(Identity(), knownClients().Select(client => client.ClientCode));
        void Suggest()
        {
            if (original is not null || !string.IsNullOrWhiteSpace(_code.Text) && _code.Text != suggestedCode) return;
            suggestedCode = SuggestCode();
            _code.Text = suggestedCode;
        }
        void ChangeKind()
        {
            companyField.IsVisible = IsCompany();
            firstField.IsVisible = lastField.IsVisible = !IsCompany();
            Suggest();
        }

        _kind.SelectionChanged += (_, _) => ChangeKind();
        // Two big buttons instead of a list: the combo box stays as the value the form saves.
        var kind = UiKit.Segmented(["Professionnel", "Particulier"], index => _kind.SelectedIndex = index, _kind.SelectedIndex);
        kind.View.IsEnabled = original is null;
        _kind.IsVisible = false;
        foreach (var box in new[] { _firstName, _lastName, _contactFirst, _contactLast, _company })
            Avalonia.Input.TextInput.TextInputOptions.SetContentType(box, Avalonia.Input.TextInput.TextInputContentType.Name);
        Avalonia.Input.TextInput.TextInputOptions.SetContentType(_email, Avalonia.Input.TextInput.TextInputContentType.Email);
        foreach (var box in new[] { _phone, _mobile })
            Avalonia.Input.TextInput.TextInputOptions.SetContentType(box, Avalonia.Input.TextInput.TextInputContentType.Digits);
        _company.TextChanged += (_, _) => Suggest();
        _firstName.TextChanged += (_, _) => Suggest();
        _lastName.TextChanged += (_, _) => Suggest();
        ChangeKind();

        Build(original is null && proposal is null ? "Nouveau client" : "Modifier le client", "WorkshopSaveClient", back, saved, SaveAsync,
            [
                UiKit.FormCard(null, kind.View, _kind, companyField, firstField, lastField, UiKit.Field("Code client", _code)),
                UiKit.FormCard("Contact principal", UiKit.Field("Prénom", _contactFirst), UiKit.Field("Nom", _contactLast), UiKit.Field("Fonction", _role),
                    UiKit.Field("E-mail", _email), UiKit.Field("Téléphone", _phone), UiKit.Field("Mobile", _mobile)),
                UiKit.FormCard("Adresse et notes", UiKit.Field("Adresse", _address), UiKit.Field("Notes", _notes))
            ],
            [_kind, _company, _firstName, _lastName, _code, _address, _notes, _contactFirst, _contactLast, _role, _email, _phone, _mobile]);

        Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(IsCompany() ? _company.Text : _lastName.Text))
                throw new ArgumentException(IsCompany() ? "Indiquez la raison sociale." : "Indiquez le nom du client.");

            var now = DateTimeOffset.UtcNow;
            var profile = original;
            if (profile is null)
            {
                var name = NameNormalizer.Normalize(Identity());
                var code = NameNormalizer.Normalize(string.IsNullOrWhiteSpace(_code.Text) || _code.Text == suggestedCode ? SuggestCode() : _code.Text);
                if (name.Length == 0 || code.Length == 0)
                    throw new ArgumentException("Le nom et le code du client doivent contenir une lettre ou un chiffre.");
                var clients = knownClients();
                if (clients.Any(client => string.Equals(client.ClientCode, code, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Ce code client est déjà utilisé. Choisissez un autre code.");
                if (clients.Any(client => string.Equals(client.FolderName, name, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Ce nom correspond déjà à un dossier client. Choisissez un autre nom.");
                profile = new(id, (ClientKind)_kind.SelectedIndex, name, code, null, null, null, null, null,
                    new(null, null, null, null, null), source?.CreatedAt ?? now, now, source?.Siret, "01_CLIENTS/" + name);
            }

            return save(profile with
            {
                CompanyName = IsCompany() ? Value(_company, source?.CompanyName) : profile.CompanyName,
                FirstName = IsCompany() ? profile.FirstName : Value(_firstName, source?.FirstName),
                LastName = IsCompany() ? profile.LastName : Value(_lastName, source?.LastName),
                Address = Value(_address, source?.Address),
                Notes = Value(_notes, source?.Notes),
                PrimaryContact = new(Value(_contactFirst, contact?.FirstName), Value(_contactLast, contact?.LastName),
                    Value(_role, contact?.Role), Value(_phone, contact?.Phone), Value(_email, contact?.Email), Value(_mobile, contact?.Mobile)),
                UpdatedAt = now
            });
        }
    }
}

internal abstract class WorkshopProfileEditor : UserControl
{
    private IReadOnlyList<Control> _fields = [];
    private object?[] _initial = [];

    public bool IsSaving { get; private set; }
    public bool HasChanges => !_initial.SequenceEqual(_fields.Select(FieldValue));

    protected void Build(string title, string saveId, Action back, Action saved, Func<Task> submit,
        IReadOnlyList<Control> controls, IReadOnlyList<Control> fields)
    {
        _fields = fields;
        _initial = fields.Select(FieldValue).ToArray();
        var error = new ContentControl();
        var body = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(16, 12, 16, 24),
            Children = { UiKit.Title(title), error }
        };
        foreach (var control in controls) body.Children.Add(control);
        var scroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var save = WorkshopControls.Identify(UiKit.Primary("Enregistrer", Glyph.Check), saveId);
        save.Click += async (_, _) =>
        {
            if (IsSaving) return;
            IsSaving = true;
            save.IsEnabled = body.IsEnabled = false;
            error.Content = null;
            try
            {
                await submit();
                saved();
            }
            catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
            {
                error.Content = UiKit.Banner("La modification n’a pas été enregistrée. " + exception.Message, BannerKind.Error);
                scroll.ScrollToHome();
            }
            finally
            {
                IsSaving = false;
                save.IsEnabled = body.IsEnabled = true;
            }
        };
        var actions = new Border { Background = Pal.Canvas, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10), Child = save };
        Grid.SetRow(actions, 1);
        Content = new Grid { RowDefinitions = new("*,Auto"), Children = { scroll, actions } };
    }

    protected static TextBox Input(string id, string label, int limit, bool multiline = false) => WorkshopControls.Identify(
        UiKit.Input(new TextBox { MaxLength = limit, AcceptsReturn = multiline, TextWrapping = multiline ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap }),
        id, label);

    protected static ComboBox Choice(string id, string label, IReadOnlyList<string> values) =>
        WorkshopControls.Identify(UiKit.Input(new ComboBox { ItemsSource = values }), id, label);

    protected static string? Value(TextBox input, string? original) =>
        (input.Text ?? "") == (original ?? "") ? original : WorkshopControls.Clean(input.Text);

    private static object? FieldValue(Control field) => field switch
    {
        TextBox input => input.Text ?? "",
        ComboBox choice => choice.SelectedIndex,
        DatePicker date => date.SelectedDate,
        _ => null
    };
}

internal static class WorkshopControls
{
    public static T Identify<T>(T control, string id, string? label = null) where T : Control
    {
        AutomationProperties.SetAutomationId(control, id);
        if (label is not null) AutomationProperties.SetName(control, label);
        return control;
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string ClientName(ClientProfile client) =>
        (client.Kind == ClientKind.Professional ? Clean(client.CompanyName) : Clean(client.FirstName + " " + client.LastName))
        ?? client.FolderName;

    public static bool IsExpectedFailure(Exception exception) => exception is IOException or UnauthorizedAccessException
        or HttpRequestException or ArgumentException or InvalidOperationException or InvalidDataException or FormatException
        or JsonException or System.Xml.XmlException or TimeoutException or OperationCanceledException;
}
