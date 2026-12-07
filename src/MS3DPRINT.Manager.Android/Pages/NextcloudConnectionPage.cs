using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Services;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>Explicit direct account connection; passwords are never saved in a form draft.</summary>
public sealed class NextcloudConnectionPage : UserControl
{
    private readonly Func<NextcloudConnection?> _read;
    private readonly Func<string?> _problem;
    private readonly Func<NextcloudConnection, Task> _connect;
    private readonly Func<Task> _disconnect;
    private readonly Action<string, string, Action> _confirm;
    private readonly Func<int> _pendingCount;
    private readonly TextBox _url = Ui.Ui.Input(new TextBox { Name = "WorkshopDavUrl", PlaceholderText = "https://…/remote.php/dav/files/…/MS3DPRINT/" });
    private readonly TextBox _user = Ui.Ui.Input(new TextBox { Name = "WorkshopDavUser", PlaceholderText = "Votre identifiant Nextcloud" });
    private readonly TextBox _password = Ui.Ui.Input(new TextBox { Name = "WorkshopDavPassword", PasswordChar = '●', PlaceholderText = "Mot de passe d’application" });
    private readonly StackPanel _notice = new() { Spacing = 8 };
    private readonly Button _save = Ui.Ui.Primary("Connecter mon atelier", Glyph.Check);
    private readonly Button _forget = Ui.Ui.Quiet("Déconnecter cet atelier");
    private NextcloudConnection? _initial;
    private bool _busy;
    private readonly Func<Uri, Task> _openBrowser;
    private readonly Func<HttpMessageHandler?> _network;
    private readonly TextBox _server = Ui.Ui.Input(new TextBox { Name = "WorkshopWizardServer", PlaceholderText = "cloud.exemple.fr" });
    private readonly StackPanel _wizard = new() { Spacing = 10 };
    private readonly StackPanel _advanced = new() { Spacing = 14, IsVisible = false };
    private CancellationTokenSource? _wizardOperation;
    private (Uri Server, NextcloudCredentials Account)? _account;
    private string _folder = "";

    /// <param name="openBrowser">Opens the Nextcloud approval page in the phone's browser.</param>
    /// <param name="network">Test hook: a fresh HTTP handler for each client; null uses the platform handler.</param>
    public NextcloudConnectionPage(Func<NextcloudConnection?> read, Func<string?> problem,
        Func<NextcloudConnection, Task> connect, Func<Task> disconnect, Action openWorkshop,
        Action<string, string, Action> confirm, Func<int>? pendingCount = null,
        Func<Uri, Task>? openBrowser = null, Func<HttpMessageHandler?>? network = null)
    {
        _read = read; _problem = problem; _connect = connect; _disconnect = disconnect; _confirm = confirm;
        _pendingCount = pendingCount ?? (() => 0);
        _openBrowser = openBrowser ?? (_ => Task.CompletedTask);
        _network = network ?? (() => null);
        _save.Name = "WorkshopDavConnect";
        AutomationProperties.SetName(_save, "Connecter mon atelier");
        _save.Click += async (_, _) => await ConnectAsync(null);
        _forget.Click += (_, _) => _confirm("Déconnecter cet atelier ?",
            "L’accès mémorisé sera retiré. Les copies hors ligne et changements en attente sont conservés dans le stockage privé du téléphone. Reconnectez le même atelier pour les retrouver.", async () => await DisconnectAsync());
        var open = Ui.Ui.Secondary("Ouvrir mon atelier", Glyph.Projects); open.Click += (_, _) => openWorkshop();
        // The manual WebDAV form is a fallback for when the browser approval cannot be used.
        _advanced.Children.Add(Ui.Ui.Field("Adresse du dossier atelier (WebDAV)", _url,
            "Dans Nextcloud, ouvrez Fichiers → Paramètres pour retrouver l’adresse WebDAV. Ajoutez le chemin du dossier racine de votre atelier, pas « Echanges mobile »."));
        _advanced.Children.Add(Ui.Ui.Field("Identifiant", _user));
        _advanced.Children.Add(Ui.Ui.Field("Mot de passe d’application", _password,
            "À créer dans Nextcloud → Paramètres personnels → Sécurité. L’accès est chiffré sur ce téléphone. Laissez vide pour conserver le mot de passe d’une connexion inchangée."));
        _advanced.Children.Add(_save);
        var advancedToggle = Ui.Ui.Quiet("Connexion avancée (adresse WebDAV)", Glyph.Settings);
        advancedToggle.Name = "WorkshopAdvancedToggle";
        AutomationProperties.SetName(advancedToggle, "Connexion avancée");
        advancedToggle.Click += (_, _) => _advanced.IsVisible = !_advanced.IsVisible;
        var body = new StackPanel
        {
            Spacing = 14, Margin = new Thickness(16, 12, 16, 28),
            Children =
            {
                Ui.Ui.Title("Connexion directe Nextcloud"),
                Ui.Ui.Muted("Travaillez sur les clients, projets et tâches, même lorsque le PC est éteint."),
                _notice,
                Ui.Ui.Section("Assistant de connexion"),
                _wizard,
                advancedToggle,
                _advanced,
                open, _forget,
                Ui.Ui.Muted("Les changements sont enregistrés d’abord sur le téléphone, puis dans Nextcloud. À sa prochaine ouverture, le PC les reprend ou signale un conflit en conservant votre proposition. Les autres rubriques gardent leur fonctionnement actuel.", 13)
            }
        };
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        ResetFromConnection();
        ShowServerStep();
    }

    private Button WizardButton(string title, string id, Action action, bool primary = false, string? glyph = null)
    {
        var button = primary ? Ui.Ui.Primary(title, glyph ?? Glyph.Check) : Ui.Ui.Secondary(title, glyph);
        button.Name = id;
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => action();
        return button;
    }

    private void ShowServerStep(string? problem = null)
    {
        _wizardOperation?.Cancel(); _wizardOperation = null;
        _account = null; _folder = "";
        _wizard.Children.Clear();
        _wizard.Children.Add(Ui.Ui.Muted("1. Adresse de votre Nextcloud · 2. Validation dans le navigateur · 3. Choix du dossier de l’atelier"));
        if (problem is not null) _wizard.Children.Add(Ui.Ui.Banner(problem, BannerKind.Error));
        _wizard.Children.Add(Ui.Ui.Field("Adresse de votre Nextcloud", _server,
            "Celle que vous tapez dans le navigateur pour ouvrir Nextcloud, par exemple cloud.exemple.fr."));
        _wizard.Children.Add(WizardButton("Se connecter avec le navigateur", "WorkshopWizardStart", () => _ = StartLoginAsync(), primary: true));
    }

    private async Task StartLoginAsync()
    {
        Uri server;
        try { server = NextcloudLoginFlow.NormalizeServer(_server.Text ?? ""); }
        catch (ArgumentException exception) { ShowServerStep(exception.Message); return; }
        using var operation = new CancellationTokenSource(TimeSpan.FromMinutes(20));
        _wizardOperation?.Cancel(); _wizardOperation = operation;
        _wizard.Children.Clear();
        _wizard.Children.Add(Ui.Ui.Muted("Contact de " + server.Host + "…"));
        try
        {
            using var flow = new NextcloudLoginFlow(_network());
            var login = await flow.StartAsync(server, operation.Token);
            _wizard.Children.Clear();
            _wizard.Children.Add(Ui.Ui.Banner("Étape 2 : dans la page Nextcloud qui s’ouvre, connectez-vous puis cliquez sur « Autoriser l’accès ». Revenez ensuite ici.", BannerKind.Info));
            _wizard.Children.Add(WizardButton("Rouvrir la page Nextcloud", "WorkshopWizardReopen", () => _ = _openBrowser(login.LoginPage)));
            _wizard.Children.Add(WizardButton("Annuler", "WorkshopWizardCancel", () => ShowServerStep()));
            await _openBrowser(login.LoginPage);
            var account = await flow.WaitAsync(server, login, TimeSpan.FromSeconds(2), operation.Token);
            if (!ReferenceEquals(_wizardOperation, operation)) return;
            _wizardOperation = null;
            _account = (server, account);
            await ShowFolderAsync("");
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or HttpRequestException
            or OperationCanceledException or ArgumentException or InvalidOperationException)
        {
            // A cancelled or replaced attempt has already left the screen to the user.
            if (ReferenceEquals(_wizardOperation, operation))
                ShowServerStep(exception is OperationCanceledException ? "La validation a pris trop de temps. Recommencez."
                    : exception is HttpRequestException { StatusCode: null } ? "Nextcloud ne répond pas. Vérifiez l’adresse et le réseau."
                    : exception.Message);
        }
    }

    private Uri FilesRoot => NextcloudLoginFlow.FilesRoot(_account!.Value.Server, _account.Value.Account.UserId);

    private async Task ShowFolderAsync(string folder)
    {
        if (_account is not { } account) return;
        _folder = folder;
        _wizard.Children.Clear();
        _wizard.Children.Add(Ui.Ui.Muted("Chargement des dossiers…"));
        IReadOnlyList<WorkshopRemoteEntry> entries;
        try
        {
            using var remote = new WebDavWorkshopRemote(FilesRoot, account.Account.LoginName, account.Account.AppPassword, _network());
            entries = await remote.ListAsync(folder);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or HttpRequestException
            or OperationCanceledException or ArgumentException or System.Xml.XmlException)
        {
            if (_account is null || _folder != folder) return;
            _wizard.Children.Clear();
            _wizard.Children.Add(Ui.Ui.Banner("Impossible d’afficher ce dossier. " + exception.Message, BannerKind.Error));
            _wizard.Children.Add(WizardButton("Réessayer", "WorkshopWizardRetry", () => _ = ShowFolderAsync(folder)));
            _wizard.Children.Add(WizardButton("Recommencer", "WorkshopWizardCancel", () => ShowServerStep()));
            return;
        }
        if (_account is null || _folder != folder) return;
        string Name(WorkshopRemoteEntry entry) => entry.Path[(entry.Path.LastIndexOf('/') + 1)..];
        var recognized = entries.Any(entry => entry.IsDirectory && Name(entry) is ".ms3dprint-manager" or "01_CLIENTS");
        _wizard.Children.Clear();
        _wizard.Children.Add(Ui.Ui.Banner("Connecté en tant que " + account.Account.LoginName + ". Étape 3 : ouvrez le dossier de votre atelier (celui qui contient 01_CLIENTS), puis choisissez-le.", BannerKind.Success));
        _wizard.Children.Add(Ui.Ui.Muted("Dossier : " + (folder.Length == 0 ? "racine de votre Nextcloud" : folder)));
        if (recognized) _wizard.Children.Add(Ui.Ui.Banner("Atelier MS3DPRINT reconnu dans ce dossier.", BannerKind.Success));
        var use = WizardButton(recognized ? "Utiliser ce dossier" : "Utiliser ce dossier quand même", "WorkshopWizardUse", () => _ = UseFolderAsync(), primary: true);
        use.IsEnabled = folder.Length > 0;
        _wizard.Children.Add(use);
        if (folder.Length > 0)
            _wizard.Children.Add(WizardButton("Dossier parent", "WorkshopWizardParent", () => _ = ShowFolderAsync(folder[..Math.Max(0, folder.LastIndexOf('/'))]), glyph: Glyph.Back));
        foreach (var entry in entries.Where(entry => entry.IsDirectory && !Name(entry).StartsWith('.'))
                     .OrderBy(Name, StringComparer.CurrentCultureIgnoreCase))
            _wizard.Children.Add(WizardButton(Name(entry), "WorkshopWizardFolder-" + Name(entry), () => _ = ShowFolderAsync(entry.Path)));
        _wizard.Children.Add(WizardButton("Recommencer", "WorkshopWizardCancel", () => ShowServerStep()));
    }

    private async Task UseFolderAsync()
    {
        if (_account is not { } account || _folder.Length == 0) return;
        _url.Text = FilesRoot.AbsoluteUri + string.Join('/', _folder.Split('/').Select(Uri.EscapeDataString)) + "/";
        _user.Text = account.Account.LoginName;
        _password.Text = account.Account.AppPassword;
        await ConnectAsync(null);
        if (_read() is { } connected && connected.WorkshopUrl == _url.Text) ShowServerStep();
    }

    public bool HasChanges => _password.Text?.Length > 0
        || (_url.Text ?? "").Trim() != (_initial?.WorkshopUrl ?? "")
        || (_user.Text ?? "").Trim() != (_initial?.Username ?? "");

    public void RequestLeave(Action navigate)
    {
        if (_busy) return;
        if (!HasChanges) { navigate(); return; }
        _confirm("Quitter la connexion ?", "Les informations de connexion non enregistrées seront abandonnées.", () => { ResetFromConnection(); navigate(); });
    }

    public void Refresh()
    {
        if (_busy) return;
        var current = _read();
        if (current != _initial && !HasChanges)
        {
            _initial = current; _url.Text = current?.WorkshopUrl ?? ""; _user.Text = current?.Username ?? ""; _password.Text = "";
        }
        _forget.IsVisible = current is not null;
        _notice.Children.Clear();
        if (_problem() is { } problem) _notice.Children.Add(Ui.Ui.Banner(problem, BannerKind.Warning));
        else if (_read() is not null) _notice.Children.Add(Ui.Ui.Banner("Connexion mémorisée sur ce téléphone.", BannerKind.Success));
    }

    private void ResetFromConnection()
    {
        _initial = _read(); _url.Text = _initial?.WorkshopUrl ?? ""; _user.Text = _initial?.Username ?? ""; _password.Text = "";
        Refresh();
    }

    private async Task ConnectAsync(NextcloudConnection? confirmedReplacement)
    {
        if (_busy) return;
        NextcloudConnection connection;
        try
        {
            var url = (_url.Text ?? "").Trim(); var username = (_user.Text ?? "").Trim();
            var password = _password.Text ?? "";
            if (password.Length == 0 && url == _initial?.WorkshopUrl && username == _initial?.Username) password = _initial.AppPassword;
            connection = new NextcloudConnection(url, username, password);
            connection.ValidateAndGetUri();
        }
        catch (ArgumentException exception) { ShowConnectionFailure(exception); return; }
        var current = _read();
        if (current is not null && _pendingCount() > 0 && connection != confirmedReplacement
            && (connection.ValidateAndGetUri() != current.ValidateAndGetUri() || connection.Username != current.Username))
        {
            _confirm("Changer d’atelier ou de compte ?",
                "Des changements restent à envoyer pour la connexion actuelle. Ils seront conservés sur ce téléphone ; il faudra reconnecter cet atelier pour les synchroniser.",
                () => _ = ConnectAsync(connection));
            return;
        }
        _busy = true; _save.IsEnabled = false; _forget.IsEnabled = false;
        try
        {
            await _connect(connection);
            _busy = false; ResetFromConnection();
            _notice.Children.Add(Ui.Ui.Banner("Atelier chargé depuis Nextcloud. Vous pouvez maintenant travailler dans Mon atelier.", BannerKind.Success));
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or HttpRequestException or System.Security.Cryptography.CryptographicException)
        {
            ShowConnectionFailure(exception);
        }
        finally { _busy = false; _save.IsEnabled = true; _forget.IsEnabled = true; }
    }

    private void ShowConnectionFailure(Exception exception)
    {
        _notice.Children.Clear();
        _notice.Children.Add(Ui.Ui.Banner(exception is ArgumentException ? exception.Message
            : "Connexion impossible. Vérifiez l’adresse, l’identifiant, le mot de passe d’application et le réseau. Vos copies et changements locaux sont conservés.", BannerKind.Error));
    }

    private async Task DisconnectAsync()
    {
        if (_busy) return;
        _busy = true;
        try { await _disconnect(); _busy = false; ResetFromConnection(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        { _notice.Children.Clear(); _notice.Children.Add(Ui.Ui.Banner("La déconnexion n’a pas pu être enregistrée. Réessayez.", BannerKind.Error)); }
        finally { _busy = false; }
    }
}
