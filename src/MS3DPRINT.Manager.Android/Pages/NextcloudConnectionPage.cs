using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Services;
using MS3DPRINT.Manager.Companion.Ui;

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

    public NextcloudConnectionPage(Func<NextcloudConnection?> read, Func<string?> problem,
        Func<NextcloudConnection, Task> connect, Func<Task> disconnect, Action openWorkshop,
        Action<string, string, Action> confirm, Func<int>? pendingCount = null)
    {
        _read = read; _problem = problem; _connect = connect; _disconnect = disconnect; _confirm = confirm;
        _pendingCount = pendingCount ?? (() => 0);
        _save.Name = "WorkshopDavConnect";
        AutomationProperties.SetName(_save, "Connecter mon atelier");
        _save.Click += async (_, _) => await ConnectAsync(null);
        _forget.Click += (_, _) => _confirm("Déconnecter cet atelier ?",
            "L’accès mémorisé sera retiré. Les copies hors ligne et changements en attente sont conservés dans le stockage privé du téléphone. Reconnectez le même atelier pour les retrouver.", async () => await DisconnectAsync());
        var open = Ui.Ui.Secondary("Ouvrir mon atelier", Glyph.Projects); open.Click += (_, _) => openWorkshop();
        var body = new StackPanel
        {
            Spacing = 14, Margin = new Thickness(16, 12, 16, 28),
            Children =
            {
                Ui.Ui.Title("Connexion directe Nextcloud"),
                Ui.Ui.Muted("Travaillez sur les clients, projets et tâches, même lorsque le PC est éteint."),
                _notice,
                Ui.Ui.Field("Adresse du dossier atelier (WebDAV)", _url,
                    "Dans Nextcloud, ouvrez Fichiers → Paramètres pour retrouver l’adresse WebDAV. Ajoutez le chemin du dossier racine de votre atelier, pas « Echanges mobile »."),
                Ui.Ui.Field("Identifiant", _user),
                Ui.Ui.Field("Mot de passe d’application", _password,
                    "À créer dans Nextcloud → Paramètres personnels → Sécurité. L’accès est chiffré sur ce téléphone. Laissez vide pour conserver le mot de passe d’une connexion inchangée."),
                _save, open, _forget,
                Ui.Ui.Muted("Les changements sont enregistrés d’abord sur le téléphone, puis dans Nextcloud. À sa prochaine ouverture, le PC les reprend ou signale un conflit en conservant votre proposition. Les autres rubriques gardent leur fonctionnement actuel.", 13)
            }
        };
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        ResetFromConnection();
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
