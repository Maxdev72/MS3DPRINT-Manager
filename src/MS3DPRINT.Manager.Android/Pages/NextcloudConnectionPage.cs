using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using MS3DPRINT.Manager.Core.Storage;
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
    private readonly TextBox _signServer = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInServer", Text = "cloud.ms3dprint.fr", IsReadOnly = true });
    private readonly TextBox _signUser = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInUser", PlaceholderText = "Votre identifiant Nextcloud" });
    private readonly TextBox _signPassword = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInPassword", PasswordChar = '●', PlaceholderText = "Votre mot de passe Nextcloud" });
    private readonly Button _signIn = Ui.Ui.Primary("Se connecter", Glyph.Check);
    private readonly StackPanel _notice = new() { Spacing = 8 };
    private readonly Button _forget = Ui.Ui.Quiet("Déconnecter cet atelier");
    private bool _busy;
    private bool _signingIn;
    private readonly Func<Uri, Task> _openBrowser;
    private readonly Func<HttpMessageHandler?> _network;
    private readonly TextBox _server = Ui.Ui.Input(new TextBox { Name = "WorkshopWizardServer", PlaceholderText = "cloud.exemple.fr" });
    private readonly StackPanel _wizard = new() { Spacing = 10, IsVisible = false };
    private CancellationTokenSource? _wizardOperation;
    private (Uri Server, NextcloudCredentials Account)? _account;
    private string _folder = "";
    private readonly Action _openWorkshop;
    private readonly Func<string> _describe;
    private readonly Func<int> _legacyUnsent;
    private readonly Button _sync = Ui.Ui.Primary("Synchroniser maintenant", Glyph.Refresh);
    private readonly Button _change = Ui.Ui.Secondary("Changer d’atelier ou de compte", Glyph.Folder);
    private readonly StackPanel _summary = new() { Spacing = 10 };
    private readonly StackPanel _setup = new() { Spacing = 14 };
    private bool _changing;
    private readonly Action<Exception> _report;
    private readonly Func<string?> _lastError;
    private readonly StackPanel _diagnostic = new() { Spacing = 4 };
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private StackPanel _body = null!;

    /// <param name="openBrowser">Opens the Nextcloud approval page in the phone's browser.</param>
    /// <param name="network">Test hook: a fresh HTTP handler for each client; null uses the platform handler.</param>
    public NextcloudConnectionPage(Func<NextcloudConnection?> read, Func<string?> problem,
        Func<NextcloudConnection, Task> connect, Func<Task> disconnect, Action openWorkshop,
        Action<string, string, Action> confirm, Func<int>? pendingCount = null,
        Func<Uri, Task>? openBrowser = null, Func<HttpMessageHandler?>? network = null,
        Func<Task>? synchronize = null, Func<string>? describe = null, Func<int>? legacyUnsent = null,
        Func<string>? version = null, Action<Exception>? report = null, Func<string?>? lastError = null,
        (Func<bool> Read, Action<bool> Write)? trials = null,
        (Func<ThemeAppearance> Read, Action<ThemeAppearance> Write)? appearance = null)
    {
        _report = exception => { report?.Invoke(exception); ShowDiagnostic(); };
        _lastError = lastError ?? (() => null);
        _read = read; _problem = problem; _connect = connect; _disconnect = disconnect; _confirm = confirm;
        _pendingCount = pendingCount ?? (() => 0);
        _openBrowser = openBrowser ?? (_ => Task.CompletedTask);
        _network = network ?? (() => null);
        _openWorkshop = openWorkshop;
        _describe = describe ?? (() => "");
        _legacyUnsent = legacyUnsent ?? (() => 0);
        _signIn.Name = "WorkshopSignIn";
        AutomationProperties.SetName(_signIn, "Se connecter");
        _signIn.Click += async (_, _) => await SignInAsync();
        _forget.Name = "WorkshopDisconnect";
        _forget.Click += (_, _) => _confirm("Se déconnecter de cet atelier ?",
            "L’accès mémorisé sera retiré. Les copies hors ligne et changements en attente sont conservés dans le stockage privé du téléphone. Reconnectez le même atelier pour les retrouver.", async () => await DisconnectAsync());
        _sync.Name = "WorkshopSettingsSync";
        _sync.Click += async (_, _) =>
        {
            if (synchronize is null) return;
            _sync.IsEnabled = false;
            try { await synchronize(); } finally { _sync.IsEnabled = true; Refresh(); }
        };
        _change.Name = "WorkshopChange";
        _change.Click += (_, _) => { _changing = !_changing; ShowServerStep(); Refresh(); };
        var otherAddress = Ui.Ui.Quiet("Autre adresse");
        otherAddress.Name = "WorkshopOtherAddress";
        AutomationProperties.SetName(otherAddress, "Autre adresse");
        otherAddress.Click += (_, _) => { _signServer.IsReadOnly = false; _signServer.Focus(); };
        var useBrowser = Ui.Ui.Quiet("Se connecter avec le navigateur");
        useBrowser.Name = "WorkshopUseBrowser";
        AutomationProperties.SetName(useBrowser, "Se connecter avec le navigateur");
        useBrowser.Click += (_, _) => _wizard.IsVisible = !_wizard.IsVisible;
        _setup.Children.Add(Ui.Ui.Section("Connexion à votre Nextcloud"));
        _setup.Children.Add(Ui.Ui.Field("Cloud", _signServer));
        _setup.Children.Add(otherAddress);
        _setup.Children.Add(Ui.Ui.Field("Identifiant", _signUser));
        _setup.Children.Add(Ui.Ui.Field("Mot de passe", _signPassword,
            "Il sert une seule fois : le téléphone reçoit un accès qui lui est propre, révocable dans Nextcloud → Paramètres → Sécurité."));
        _setup.Children.Add(_signIn);
        _setup.Children.Add(useBrowser);
        _setup.Children.Add(_wizard);
        var body = _body = new StackPanel
        {
            Spacing = 14, Margin = new Thickness(16, 12, 16, 28),
            Children =
            {
                _notice,
                _summary,
                _setup
            }
        };
        if (appearance is { } look)
        {
            body.Children.Add(Ui.Ui.Overline("Apparence"));
            body.Children.Add(AppearanceChoice(look.Read, look.Write));
        }
        var application = new StackPanel { Spacing = 10 };
        if (version is not null) application.Children.Add(Ui.Ui.Text(version(), 16));
        if (trials is { } choice)
        {
            var box = new CheckBox { Content = Ui.Ui.Text("Recevoir les versions d’essai"), IsChecked = choice.Read(), MinHeight = 48, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top, Padding = new Thickness(8, 7, 0, 0), Name = "AppUpdateTrials" };
            box.IsCheckedChanged += (_, _) =>
            {
                try { choice.Write(box.IsChecked == true); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { _report(exception); }
            };
            application.Children.Add(box);
            application.Children.Add(Ui.Ui.Muted("Pour essayer une nouvelle version avant sa publication. La version définitive la remplace ensuite toute seule.", 13));
        }
        if (application.Children.Count > 0)
        {
            body.Children.Add(Ui.Ui.Overline("Application"));
            body.Children.Add(Ui.Ui.Card(application, padding: 18));
        }
        body.Children.Add(_diagnostic);
        _scroll.Content = body;
        Content = _scroll;
        ResetFromConnection();
        ShowServerStep();
    }

    private static readonly (AccentPreference Value, string Name)[] Accents =
        [(AccentPreference.Blue, "Bleu"), (AccentPreference.Green, "Vert"), (AccentPreference.Violet, "Violet"), (AccentPreference.Red, "Rouge"), (AccentPreference.Orange, "Orange"), (AccentPreference.Yellow, "Jaune")];

    /// <summary>Réglages → Apparence: light, dark or the phone's choice, and the accent colour; applied at once.</summary>
    private Control AppearanceChoice(Func<ThemeAppearance> read, Action<ThemeAppearance> write)
    {
        var current = read();
        var dots = new List<(Border Dot, (Color Dark, Color Light) Colors)>();
        void Save(ThemeAppearance next)
        {
            current = next;
            try { write(next); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { _report(exception); }
            foreach (var (dot, colors) in dots) dot.Background = new SolidColorBrush(Pal.Dark ? colors.Dark : colors.Light); // the theme may have just changed
        }
        ThemePreference[] themes = [ThemePreference.Automatic, ThemePreference.Light, ThemePreference.Dark];
        var theme = Ui.Ui.Segmented(["Automatique", "Clair", "Sombre"], i => Save(current with { Theme = themes[i] }), Math.Max(0, Array.IndexOf(themes, current.Theme)));
        theme.View.Name = "AppearanceTheme";
        var swatches = new WrapPanel { ItemSpacing = 2, LineSpacing = 8 };
        var rings = new List<Border>();
        void PaintRings() { for (var i = 0; i < rings.Count; i++) rings[i].BorderBrush = Accents[i].Value == current.Accent ? Pal.Text : Brushes.Transparent; }
        foreach (var (value, name) in Accents)
        {
            var colors = Pal.AccentColors(value);
            var dot = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(Pal.Dark ? colors.Dark : colors.Light) };
            var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(2), Child = dot };
            var button = new Button { Content = ring, Background = Brushes.Transparent, Padding = new Thickness(0), MinWidth = 44, MinHeight = 48, Name = "AppearanceAccent" + value };
            AutomationProperties.SetName(button, "Couleur " + name);
            button.Click += (_, _) => { Save(current with { Accent = value }); PaintRings(); };
            dots.Add((dot, colors));
            rings.Add(ring); swatches.Children.Add(button);
        }
        PaintRings();
        var stack = new StackPanel { Spacing = 14, Children = { Ui.Ui.Field("Thème", theme.View), Ui.Ui.Field("Couleur des actions", swatches) } };
        return Ui.Ui.Card(stack, padding: 18);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this)?.InputPane is { } pane) pane.StateChanged += KeyboardChanged;
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.InputPane is { } pane) pane.StateChanged -= KeyboardChanged;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>The keyboard covers the bottom of the screen without shrinking it: scroll the field being typed in,
    /// and the sign-in button under it, above the keyboard.</summary>
    private async void KeyboardChanged(object? sender, Avalonia.Controls.Platform.InputPaneStateEventArgs e)
    {
        var top = TopLevel.GetTopLevel(this);
        var closed = e.NewState != Avalonia.Controls.Platform.InputPaneState.Open || top is null;
        // Room to scroll the last controls up to the keyboard's edge.
        _body.Margin = new Thickness(16, 12, 16, 28 + (closed ? 0 : e.EndRect.Height));
        if (closed) return;
        await Task.Delay(150); // let the new margin take its place
        var focused = top!.FocusManager?.GetFocusedElement() as Control;
        var target = focused == _signUser || focused == _signPassword || focused == _signServer ? _signIn : focused;
        if (target?.TranslatePoint(new Point(0, target.Bounds.Height), top) is not { } bottom) return;
        var hidden = bottom.Y + 16 - e.EndRect.Top;
        if (hidden > 0) _scroll.Offset = _scroll.Offset.WithY(_scroll.Offset.Y + hidden);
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
        // The same box comes back on every restart of the assistant: free it from the previous step's field first.
        (_server.Parent as Panel)?.Children.Remove(_server);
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
        catch (Exception exception)
        {
            // A cancelled or replaced attempt has already left the screen to the user.
            if (!ReferenceEquals(_wizardOperation, operation)) return;
            _report(exception);
            ShowServerStep(exception is OperationCanceledException ? "La validation a pris trop de temps. Recommencez."
                : NextcloudFailure.Describe(exception, server.Host));
        }
    }

    private Uri FilesRoot => NextcloudLoginFlow.FilesRoot(_account!.Value.Server, _account.Value.Account.UserId);

    private async Task ShowFolderAsync(string folder)
    {
        if (_account is not { } account) return;
        _folder = folder;
        _wizard.IsVisible = true;
        _wizard.Children.Clear();
        _wizard.Children.Add(Ui.Ui.Muted("Chargement des dossiers…"));
        IReadOnlyList<WorkshopRemoteEntry> entries;
        try
        {
            using var remote = new WebDavWorkshopRemote(FilesRoot, account.Account.LoginName, account.Account.AppPassword, _network());
            entries = await remote.ListAsync(folder);
        }
        catch (Exception exception)
        {
            if (_account is null || _folder != folder) return;
            _report(exception);
            _wizard.Children.Clear();
            _wizard.Children.Add(Ui.Ui.Banner("Impossible d’afficher ce dossier. " + NextcloudFailure.Describe(exception, account.Server.Host), BannerKind.Error));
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
        var use = WizardButton(recognized ? "Utiliser ce dossier" : "Utiliser ce dossier quand même", "WorkshopWizardUse", () => _ = UseAccountFolderAsync(), primary: true);
        use.IsEnabled = folder.Length > 0;
        _wizard.Children.Add(use);
        if (folder.Length > 0)
            _wizard.Children.Add(WizardButton("Dossier parent", "WorkshopWizardParent", () => _ = ShowFolderAsync(folder[..Math.Max(0, folder.LastIndexOf('/'))]), glyph: Glyph.Back));
        foreach (var entry in entries.Where(entry => entry.IsDirectory && !Name(entry).StartsWith('.'))
                     .OrderBy(Name, StringComparer.CurrentCultureIgnoreCase))
            _wizard.Children.Add(WizardButton(Name(entry), "WorkshopWizardFolder-" + Name(entry), () => _ = ShowFolderAsync(entry.Path)));
        _wizard.Children.Add(WizardButton("Recommencer", "WorkshopWizardCancel", () => ShowServerStep()));
    }

    private async Task SignInAsync()
    {
        if (_busy || _signingIn) return;
        _signingIn = true; _signIn.IsEnabled = false;
        var password = _signPassword.Text ?? "";
        _signPassword.Text = "";
        Uri server;
        try { server = NextcloudLoginFlow.NormalizeServer(_signServer.Text ?? ""); }
        catch (ArgumentException exception) { ShowNotice(exception.Message); _signingIn = false; _signIn.IsEnabled = true; return; }
        _busy = true;
        try
        {
            ShowProgress("1/3 · Connexion à " + server.Host + "…");
            using var flow = new NextcloudLoginFlow(_network());
            var account = await flow.SignInAsync(server, (_signUser.Text ?? "").Trim(), password);
            password = "";
            _account = (server, account);
            ShowProgress("2/3 · Recherche du dossier de l’atelier…");
            using var remote = new WebDavWorkshopRemote(FilesRoot, account.LoginName, account.AppPassword, _network());
            var read = 0;
            var found = await WorkshopFolderFinder.FindAsync((path, token) =>
            {
                var count = Interlocked.Increment(ref read);
                // The finder continues off the UI thread (ConfigureAwait(false)).
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_busy) ShowProgress($"2/3 · Recherche du dossier de l’atelier… ({count} dossier(s) lu(s))"); });
                return remote.ListAsync(path, token);
            });
            _busy = false;
            if (found.Count == 1 && found[0].Length > 0)
            {
                _folder = found[0];
                ShowProgress("3/3 · Chargement de l’atelier « " + _folder + " »… (jusqu’à une minute)");
                await UseAccountFolderAsync();
            }
            else { _notice.Children.Clear(); await ShowFolderAsync(""); }
        }
        catch (Exception exception)
        {
            // Any failure, even an unforeseen one, stays on screen instead of closing the app.
            _report(exception);
            ShowNotice(NextcloudFailure.Describe(exception, server.Host));
        }
        finally { _busy = false; _signingIn = false; _signIn.IsEnabled = true; }
    }

    private void ShowNotice(string text)
    {
        _notice.Children.Clear(); _notice.Children.Add(Ui.Ui.Banner(text, BannerKind.Error));
        _scroll.ScrollToHome(); // the message sits above the form, out of sight once the keyboard scrolled it
    }

    /// <summary>Shows which step the sign-in is at, so a long wait never looks like nothing happens.</summary>
    private void ShowProgress(string text)
    {
        _notice.Children.Clear(); _notice.Children.Add(Ui.Ui.Banner(text, BannerKind.Info));
        _scroll.ScrollToHome();
    }

    private void ShowDiagnostic()
    {
        _diagnostic.Children.Clear();
        if (_lastError() is not { Length: > 0 } last) return;
        _diagnostic.Children.Add(Ui.Ui.Muted("Dernière erreur enregistrée (à transmettre en cas de problème) :", 13));
        _diagnostic.Children.Add(new SelectableTextBlock { Text = last, FontSize = 12, Foreground = Pal.Faint, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
    }

    private async Task UseAccountFolderAsync()
    {
        if (_account is not { } account || _folder.Length == 0) return;
        var url = FilesRoot.AbsoluteUri + string.Join('/', _folder.Split('/').Select(Uri.EscapeDataString)) + "/";
        await ConnectAsync(new NextcloudConnection(url, account.Account.LoginName, account.Account.AppPassword), null);
    }

    public bool HasChanges => (_signUser.Text?.Length > 0 || _signPassword.Text?.Length > 0) && _read() is null;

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
        if (current is null) _changing = false;
        _setup.IsVisible = current is null || _changing;
        _change.Content = _changing ? "Garder l’atelier actuel" : "Changer d’atelier ou de compte";
        _notice.Children.Clear();
        ShowDiagnostic();
        if (_problem() is { } problem) _notice.Children.Add(Ui.Ui.Banner(problem, BannerKind.Warning));
        _summary.Children.Clear();
        if (current is null)
        {
            _summary.Children.Add(Ui.Ui.Title("Connecter votre atelier"));
            _summary.Children.Add(Ui.Ui.Muted("Le téléphone travaille directement dans le dossier de votre atelier sur Nextcloud, même quand le PC est éteint."));
            return;
        }
        var (server, folder) = Describe(current);
        var facts = new StackPanel { Spacing = 6 };
        // Out of reach: the banner above explains, the card says it in the same words.
        var offline = _problem() is not null;
        var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = offline ? Pal.Warning : Pal.Success, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        facts.Children.Add(new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { dot, Ui.Ui.Text((offline ? "Hors ligne · " : "Connecté à ") + server, 16, bold: true) } });
        facts.Children.Add(Ui.Ui.Muted("Compte : " + current.Username));
        facts.Children.Add(Ui.Ui.Muted("Dossier de l’atelier : " + folder));
        if (!offline && _describe() is { Length: > 0 } state) facts.Children.Add(Ui.Ui.Muted(state));
        if (_legacyUnsent() is var legacy and > 0)
            facts.Children.Add(Ui.Ui.Muted($"{legacy} ancienne(s) saisie(s) de l’ancien mode d’échange restent stockées sur ce téléphone, sans être envoyées.", 13));
        _summary.Children.Add(Ui.Ui.Overline("Atelier"));
        _summary.Children.Add(Ui.Ui.Card(facts, padding: 18));
        _summary.Children.Add(_sync);
        _summary.Children.Add(_change);
        _summary.Children.Add(_forget);
    }

    /// <summary>Server host and the folder path read back from the WebDAV address, for display only.</summary>
    private static (string Server, string Folder) Describe(NextcloudConnection connection)
    {
        var uri = connection.ValidateAndGetUri();
        var path = Uri.UnescapeDataString(uri.AbsolutePath).Trim('/');
        var marker = path.IndexOf("remote.php/dav/files/", StringComparison.Ordinal);
        if (marker >= 0)
        {
            var rest = path[(marker + "remote.php/dav/files/".Length)..];
            var slash = rest.IndexOf('/');
            path = slash < 0 ? "" : rest[(slash + 1)..];
        }
        return (uri.Host, path.Length == 0 ? "racine de Nextcloud" : path);
    }

    private void ResetFromConnection()
    {
        _signUser.Text = ""; _signPassword.Text = "";
        _signServer.Text = "cloud.ms3dprint.fr"; _signServer.IsReadOnly = true;
        Refresh();
    }

    private async Task ConnectAsync(NextcloudConnection connection, NextcloudConnection? confirmedReplacement)
    {
        if (_busy) return;
        try { connection.ValidateAndGetUri(); }
        catch (ArgumentException exception) { ShowConnectionFailure(exception); return; }
        var current = _read();
        if (current is not null && _pendingCount() > 0 && connection != confirmedReplacement
            && (connection.ValidateAndGetUri() != current.ValidateAndGetUri() || connection.Username != current.Username))
        {
            _confirm("Changer d’atelier ou de compte ?",
                "Des changements restent à envoyer pour la connexion actuelle. Ils seront conservés sur ce téléphone ; il faudra reconnecter cet atelier pour les synchroniser.",
                () => _ = ConnectAsync(connection, connection));
            return;
        }
        _busy = true; _signIn.IsEnabled = false; _forget.IsEnabled = false;
        try
        {
            await _connect(connection);
            _busy = false; _changing = false; _wizard.IsVisible = false; ResetFromConnection(); ShowServerStep();
            _notice.Children.Add(Ui.Ui.Banner("Atelier chargé depuis Nextcloud.", BannerKind.Success));
            _openWorkshop();
        }
        catch (Exception exception)
        {
            _report(exception);
            ShowConnectionFailure(exception);
        }
        finally { _busy = false; _signIn.IsEnabled = true; _forget.IsEnabled = true; }
    }

    private void ShowConnectionFailure(Exception exception)
    {
        _scroll.ScrollToHome();
        _notice.Children.Clear();
        _notice.Children.Add(Ui.Ui.Banner(exception switch
        {
            ArgumentException => exception.Message,
            IOException or InvalidOperationException or UnauthorizedAccessException or HttpRequestException or System.Security.Cryptography.CryptographicException
                => "Connexion impossible. Vérifiez l’adresse, l’identifiant, le mot de passe d’application et le réseau. Vos copies et changements locaux sont conservés.",
            _ => "Connexion impossible. " + NextcloudFailure.Describe(exception, "Nextcloud") + " Vos copies et changements locaux sont conservés."
        }, BannerKind.Error));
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
