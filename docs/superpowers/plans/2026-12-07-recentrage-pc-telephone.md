# Recentrage PC et téléphone — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** un seul stockage (Nextcloud sur la Freebox), un téléphone simple qui s'y connecte en un écran, un PC sans serveur ms3dforge.fr ni comptabilité, et des mises à jour automatiques identiques sur PC et téléphone.

**Architecture:** le PC reste un hôte WPF + Blazor Hybrid (`MS3DPRINT.Manager.Windows.Blazor` + `MS3DPRINT.Manager.Ui`) qui travaille dans le dossier de l'atelier synchronisé par le client Nextcloud. Le téléphone (Avalonia Android, `MS3DPRINT.Manager.Android`) parle directement au dossier de l'atelier par WebDAV (`WorkshopSession`, `WebDavWorkshopRemote`). La logique testable va dans `MS3DPRINT.Manager.Core` ; les pages Android sont testées sans écran par `MS3DPRINT.Manager.Core.Tests` (fichiers liés).

**Tech Stack:** .NET 10, WPF + BlazorWebView (WebView2), Avalonia 12.1.4 (Android et headless), xUnit, bUnit, Velopack 1.2.161, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-07-recentrage-pc-telephone-design.md` (idées hors plan : `docs/IDEES_DEVELOPPEMENT.md`).

## Global Constraints

- Lire `AGENTS.md` et `docs/REPRISE_CLAUDE.md` avant de commencer ; répondre à l'utilisateur en français.
- Préserver les données de l'atelier, les intentions hors ligne et les propositions en conflit ; ne jamais supprimer de données utilisateur (registres comptables, anciens fichiers du téléphone compris).
- Tests sur des ateliers temporaires et l'émulateur isolé `emulator-5580` uniquement ; jamais sur le téléphone réel sans instruction de l'utilisateur.
- Aucun mot de passe (Nextcloud, clé de signature) dans le dépôt, les journaux, les commits ou le chat.
- Commits sur `feature/blazor-hybrid`, message terminé par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Un tag de version, une release, une fusion ou une installation sur le téléphone réel demandent chacun l'accord explicite de l'utilisateur.
- Ne jamais déplacer ni réutiliser un tag existant (`v1.5.20`, `v1.5.21` existent déjà, sans release).
- Les 4 suites lancées par la release doivent passer en Release : `MS3DPRINT.Manager.Core.Tests`, `MS3DPRINT.Manager.Ui.Tests`, `MS3DPRINT.Manager.Server.Tests`, `MS3DPRINT.Estimator.Tests`.
- Textes d'interface en français, apostrophe typographique `’`. En PowerShell, ne pas mettre `’` dans une commande en ligne (utiliser un fichier `.ps1` ou l'outil d'édition).
- Surveillance : **aucun changement** (page PC actuelle conservée ; Bambu Handy couvre le téléphone).
- Hors plan : refonte de Demandes, mail intégré, relais Freebox.

Commande de test de référence (adapter `--filter`) :

```powershell
dotnet test tests/MS3DPRINT.Manager.Core.Tests -c Release --filter "FullyQualifiedName~NomDuTest"
```

---

## Partie 0 — Débloquer la publication Windows

### Task 1: Identifier et corriger le test qui échoue sur GitHub

**Files:**
- Modify: le fichier de test désigné par le journal GitHub (inconnu à ce jour)
- Modify: `src/MS3DPRINT.Manager.Windows.Blazor/MS3DPRINT.Manager.Windows.Blazor.csproj` (`<Version>`), `CHANGELOG.md`

**Interfaces:** aucune.

- [ ] **Step 1: Obtenir le journal.** Demander à l'utilisateur de se connecter à GitHub dans le navigateur intégré, puis ouvrir `https://github.com/Maxdev72/MS3DPRINT-Manager/actions/runs/47777476519` → job `release` → étape `Tests`, et relever chaque ligne `[FAIL]` avec son message d'assertion. Ne pas utiliser les identifiants Git stockés de l'utilisateur sans son accord.
- [ ] **Step 2: Reproduire en local avec la culture et le fuseau de l'agent GitHub.** Créer `C:\Users\msema\AppData\Local\Temp\claude\ci-like.runsettings` :

```xml
<RunSettings>
  <RunConfiguration>
    <EnvironmentVariables>
      <TZ>UTC</TZ>
      <DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY>false</DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY>
    </EnvironmentVariables>
  </RunConfiguration>
</RunSettings>
```

Puis lancer le test fautif seul, dix fois de suite, et sous charge (`dotnet test` de deux suites en parallèle) :

```powershell
1..10 | % { dotnet test tests/MS3DPRINT.Manager.Core.Tests -c Release --filter "FullyQualifiedName~<TestFautif>" --settings C:\Users\msema\AppData\Local\Temp\claude\ci-like.runsettings | Select-String 'Réussi|échec' }
```

Expected : l'échec réapparaît (culture `en-US` : nombres « 1,234.5 », dates `MM/dd`; fuseau UTC ; lenteur).
- [ ] **Step 3: Corriger la cause dans le test ou le code**, selon la règle du projet (commit `7f73d5d`) : attendre la condition réelle (`WaitFor(() => condition)` jusqu'à 5 s) au lieu d'un délai fixe ; fixer `CultureInfo` en `fr-FR` dans le test si la sortie attendue est française ; utiliser `TimeProvider`/dates explicites si le test dépend de l'heure locale. Si c'est le code de production qui dépend de la culture de la machine, le corriger lui (formater avec `CultureInfo.GetCultureInfo("fr-FR")`).
- [ ] **Step 4: Lancer les 4 suites en Release.**

```powershell
foreach ($p in 'MS3DPRINT.Manager.Core.Tests','MS3DPRINT.Manager.Ui.Tests','MS3DPRINT.Manager.Server.Tests','MS3DPRINT.Estimator.Tests') { dotnet test "tests/$p" -c Release | Select-String 'Réussi!|échec' }
```

Expected : 4 lignes `Réussi!`.
- [ ] **Step 5: Version et journal.** Passer `<Version>` à `1.5.22`, ajouter en tête de `CHANGELOG.md` une section `## Version 1.5.22 — <date>` décrivant la correction (et la Task 2 si elle est livrée avec).
- [ ] **Step 6: Commit.**

```powershell
git add <fichiers modifiés>
git commit -F <message.txt>   # "release: v1.5.22 — tests indépendants de la machine GitHub"
```

- [ ] **Step 7: Publication, avec accord de l'utilisateur.** `git push origin feature/blazor-hybrid`, puis `git tag v1.5.22 <sha>` et `git push origin v1.5.22`. Vérifier l'état du run (API publique) :

```bash
curl -s "https://api.github.com/repos/Maxdev72/MS3DPRINT-Manager/actions/runs?per_page=1" | python -c "import sys,json; r=json.load(sys.stdin)['workflow_runs'][0]; print(r['head_branch'], r['status'], r['conclusion'])"
```

Expected : `v1.5.22 completed success`, et une Release `MS3DPRINT Manager 1.5.22` publiée.

### Task 2: Page blanche après la sortie de veille

**Files:**
- Create: `src/MS3DPRINT.Manager.Windows.Blazor/WebViewRecovery.cs`
- Modify: `src/MS3DPRINT.Manager.Windows.Blazor/MainWindow.cs:42-60` (`BlazorWebViewInitialized`)
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Windows/WebViewRecoveryTests.cs` (si le projet de test ne référence pas `Windows.Blazor`, lier le fichier comme les pages Android : `<Compile Include="../../src/MS3DPRINT.Manager.Windows.Blazor/WebViewRecovery.cs" Link="Windows/WebViewRecovery.cs" />`)

**Interfaces:**
- Produces: `static class WebViewRecovery { static RecoveryAction Decide(CoreWebView2ProcessFailedKind kind); }` et `enum RecoveryAction { None, Reload, Recreate }`. Pour éviter la dépendance WebView2 dans les tests, `Decide` prend un `int kind` (valeurs de l'énumération WebView2) : `BrowserProcessExited = 0`, `RenderProcessExited = 1`, `RenderProcessUnresponsive = 2`, `FrameRenderProcessExited = 3`, `UtilityProcessExited = 4`, `SandboxHelperProcessExited = 5`, `GpuProcessExited = 6`.

- [ ] **Step 1: Write the failing test**

```csharp
namespace MS3DPRINT.Manager.Core.Tests.Windows;

public sealed class WebViewRecoveryTests
{
    [Theory]
    [InlineData(0, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Recreate)]
    [InlineData(1, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(2, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(3, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.Reload)]
    [InlineData(6, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction.None)]
    public void Process_failures_reload_the_page_or_rebuild_the_view(int kind, MS3DPRINT.Manager.Windows.WebViewRecovery.RecoveryAction expected) =>
        Assert.Equal(expected, MS3DPRINT.Manager.Windows.WebViewRecovery.Decide(kind));
}
```

- [ ] **Step 2: Run test to verify it fails** — `dotnet test tests/MS3DPRINT.Manager.Core.Tests -c Release --filter "FullyQualifiedName~WebViewRecoveryTests"` → FAIL (type introuvable).
- [ ] **Step 3: Implementation**

```csharp
namespace MS3DPRINT.Manager.Windows;

/// <summary>What to do when a WebView2 process stops, typically after the PC wakes up: the window stays, the page comes back.</summary>
public static class WebViewRecovery
{
    public enum RecoveryAction { None, Reload, Recreate }

    // GPU and helper processes restart by themselves; a lost page renderer needs a reload; a lost browser needs a new view.
    public static RecoveryAction Decide(int kind) => kind switch
    {
        0 => RecoveryAction.Recreate,
        1 or 2 or 3 => RecoveryAction.Reload,
        _ => RecoveryAction.None
    };
}
```

Dans `MainWindow.cs`, dans `BlazorWebViewInitialized`, après la ligne `var web = e.WebView.CoreWebView2;` :

```csharp
            web.ProcessFailed += (_, failure) =>
            {
                ErrorLog.Write(new InvalidOperationException("WebView2 : processus arrêté (" + failure.ProcessFailedKind + "), page relancée."));
                switch (WebViewRecovery.Decide((int)failure.ProcessFailedKind))
                {
                    case WebViewRecovery.RecoveryAction.Reload: Dispatcher.BeginInvoke(() => web.Reload()); break;
                    case WebViewRecovery.RecoveryAction.Recreate: Dispatcher.BeginInvoke(() => Content = NewView()); break;
                }
            };
            // After sleep the renderer may hang without a failure event: ask the page for a sign of life.
            Microsoft.Win32.SystemEvents.PowerModeChanged += async (_, change) =>
            {
                if (change.Mode != Microsoft.Win32.PowerModes.Resume) return;
                await Task.Delay(TimeSpan.FromSeconds(5));
                await Dispatcher.InvokeAsync(async () =>
                {
                    var alive = web.ExecuteScriptAsync("1");
                    if (await Task.WhenAny(alive, Task.Delay(TimeSpan.FromSeconds(5))) != alive) web.Reload();
                }).Task.Unwrap();
            };
```

Extraire la création de la vue (lignes 36-60 actuelles) dans une méthode `private BlazorWebView NewView()` appelée par le constructeur (`Content = NewView();`), pour que `Recreate` reconstruise la même vue (même `HostPage`, `StartPath`, services, dossier de profil). Désabonner `PowerModeChanged` à la fermeture de la fenêtre (`Closed += ...`), sinon fuite de l'événement statique.
- [ ] **Step 4: Run test to verify it passes**, puis compiler l'hôte : `dotnet build src/MS3DPRINT.Manager.Windows.Blazor -c Release` → 0 erreur.
- [ ] **Step 5: Vérification manuelle** sur une instance de test (`MS3DPRINT_WINDOW_FILE` défini, profil séparé) : tuer le processus de rendu `msedgewebview2.exe --type=renderer` de cette instance (`Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" | ? CommandLine -match 'type=renderer' | ? CommandLine -match '<dossier de test>'`) → la page revient seule en moins de 2 s et `erreurs.log` contient « processus arrêté ». Ne pas toucher l'instance réelle de l'utilisateur. Ne pas cliquer le bouton de thème (préférences partagées).
- [ ] **Step 6: Commit** — `fix: la page revient seule après la sortie de veille`.

---

## Partie 1 — Connexion simple du téléphone

### Task 3: Mot de passe d'application à partir de l'identifiant et du mot de passe

**Files:**
- Modify: `src/MS3DPRINT.Manager.Core/Workshop/NextcloudLoginFlow.cs`
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Workshop/NextcloudLoginFlowTests.cs`

**Interfaces:**
- Produces: `Task<NextcloudCredentials> NextcloudLoginFlow.SignInAsync(Uri server, string loginName, string password, CancellationToken token = default)`. Lève `HttpRequestException` (StatusCode 401/403) si refus, `IOException` si serveur introuvable, `InvalidDataException` si réponse invalide. `NextcloudCredentials.AppPassword` est le mot de passe d'application obtenu, jamais le mot de passe saisi.

- [ ] **Step 1: Write the failing tests** (même style de faux serveur que les tests existants du fichier) :

```csharp
    [Fact]
    public async Task Sign_in_exchanges_the_account_password_for_an_app_password()
    {
        string? seenAuthorization = null;
        var handler = new Fake(request =>
        {
            if (request.RequestUri!.AbsoluteUri == "https://cloud.test/ocs/v2.php/core/getapppassword?format=json")
            {
                seenAuthorization = request.Headers.Authorization?.ToString();
                Assert.Equal("true", request.Headers.GetValues("OCS-APIRequest").Single());
                return Json("""{"ocs":{"data":{"apppassword":"app-secret"}}}""");
            }
            if (request.RequestUri.AbsoluteUri == "https://cloud.test/ocs/v2.php/cloud/user?format=json")
                return Json("""{"ocs":{"data":{"id":"lea"}}}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var flow = new NextcloudLoginFlow(handler);
        var account = await flow.SignInAsync(new Uri("https://cloud.test/"), "lea@exemple.fr", "motdepasse");
        Assert.Equal(("lea@exemple.fr", "app-secret", "lea"), (account.LoginName, account.AppPassword, account.UserId));
        Assert.Equal("Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("lea@exemple.fr:motdepasse")), seenAuthorization);
    }

    [Fact]
    public async Task Sign_in_with_a_wrong_password_is_refused()
    {
        using var flow = new NextcloudLoginFlow(new Fake(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => flow.SignInAsync(new Uri("https://cloud.test/"), "lea", "faux"));
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }
```

Si le fichier n'a pas encore d'aides `Fake`/`Json`, les ajouter en bas de la classe :

```csharp
    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => Task.FromResult(answer(request));
    }
    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
```

- [ ] **Step 2: Run to verify failure** — `--filter "FullyQualifiedName~NextcloudLoginFlowTests"` → FAIL (`SignInAsync` absent).
- [ ] **Step 3: Implementation** dans `NextcloudLoginFlow`, après `WaitAsync` :

```csharp
    /// <summary>Signs in with the account password and returns a password dedicated to this phone; the account password is not kept.</summary>
    public async Task<NextcloudCredentials> SignInAsync(Uri server, string loginName, string password, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(loginName) || loginName.Contains(':') || loginName.Any(char.IsControl) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Saisissez votre identifiant et votre mot de passe Nextcloud.");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server, "ocs/v2.php/core/getapppassword?format=json"));
        request.Headers.Add("OCS-APIRequest", "true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(loginName + ":" + password)));
        using var answer = await SendAsync(request, token).ConfigureAwait(false);
        if (answer.Status != HttpStatusCode.OK) throw new IOException("Nextcloud est introuvable à cette adresse.");
        var appPassword = Text(answer.Json.RootElement, "ocs", "data", "apppassword");
        if (string.IsNullOrEmpty(appPassword) || appPassword.Length > 1024) throw new InvalidDataException("Réponse de connexion Nextcloud invalide.");
        return new(loginName, appPassword, await UserIdAsync(server, loginName, appPassword, token).ConfigureAwait(false));
    }
```

- [ ] **Step 4: Run to verify pass** → PASS, et toute la classe `NextcloudLoginFlowTests` passe.
- [ ] **Step 5: Commit** — `feat: connexion Nextcloud par identifiant et mot de passe (mot de passe d’application)`.

### Task 4: Trouver seul le dossier de l'atelier

**Files:**
- Create: `src/MS3DPRINT.Manager.Core/Workshop/WorkshopFolderFinder.cs`
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Workshop/WorkshopFolderFinderTests.cs`

**Interfaces:**
- Consumes: `IWorkshopRemote`-like listing — utiliser `WebDavWorkshopRemote.ListAsync(string path, CancellationToken)` qui renvoie `IReadOnlyList<WorkshopRemoteEntry>` (`Path`, `IsDirectory`). Pour tester sans réseau, le finder prend un délégué.
- Produces: `static Task<IReadOnlyList<string>> WorkshopFolderFinder.FindAsync(Func<string, CancellationToken, Task<IReadOnlyList<WorkshopRemoteEntry>>> list, CancellationToken token = default)` → chemins relatifs (sans `/` final) des dossiers reconnus, triés.

- [ ] **Step 1: Write the failing test**

```csharp
namespace MS3DPRINT.Manager.Core.Tests.Workshop;

using MS3DPRINT.Manager.Core.Workshop;

public sealed class WorkshopFolderFinderTests
{
    private static Func<string, CancellationToken, Task<IReadOnlyList<WorkshopRemoteEntry>>> Tree(Dictionary<string, string[]> folders) =>
        (path, _) => Task.FromResult<IReadOnlyList<WorkshopRemoteEntry>>(
            (folders.TryGetValue(path, out var children) ? children : [])
            .Select(child => new WorkshopRemoteEntry((path.Length == 0 ? "" : path + "/") + child, true)).ToArray());

    [Fact]
    public async Task Finds_the_workshop_at_the_root_or_one_level_down_and_skips_hidden_folders()
    {
        var found = await WorkshopFolderFinder.FindAsync(Tree(new()
        {
            [""] = ["Photos", "Pro", ".cache"],
            ["Pro"] = ["MS3DPRINT", "Archives"],
            ["Pro/MS3DPRINT"] = ["01_CLIENTS", ".ms3dprint-manager"],
            [".cache"] = ["01_CLIENTS"],
        }));
        Assert.Equal(["Pro/MS3DPRINT"], found);
    }

    [Fact]
    public async Task Root_itself_counts_when_it_holds_the_workshop()
    {
        var found = await WorkshopFolderFinder.FindAsync(Tree(new() { [""] = ["01_CLIENTS", "02_MODELES"] }));
        Assert.Equal([""], found);
    }
}
```

Vérifier d'abord la forme réelle de `WorkshopRemoteEntry` (`grep "record WorkshopRemoteEntry" src/MS3DPRINT.Manager.Core`) et adapter le constructeur du test à ses paramètres réels.
- [ ] **Step 2: Run to verify failure** → FAIL.
- [ ] **Step 3: Implementation**

```csharp
namespace MS3DPRINT.Manager.Core.Workshop;

/// <summary>Finds the workshop folder in a Nextcloud account: the root and two levels below, hidden folders skipped, bounded.</summary>
public static class WorkshopFolderFinder
{
    private const int MaxListings = 60;

    public static async Task<IReadOnlyList<string>> FindAsync(
        Func<string, CancellationToken, Task<IReadOnlyList<WorkshopRemoteEntry>>> list, CancellationToken token = default)
    {
        var found = new List<string>();
        var queue = new Queue<(string Path, int Depth)>([("", 0)]);
        for (var listings = 0; queue.Count > 0 && listings < MaxListings; listings++)
        {
            var (path, depth) = queue.Dequeue();
            var folders = (await list(path, token).ConfigureAwait(false))
                .Where(entry => entry.IsDirectory).Select(entry => entry.Path.TrimEnd('/'))
                .Select(full => (Full: full, Name: full[(full.LastIndexOf('/') + 1)..])).ToArray();
            if (folders.Any(folder => folder.Name is "01_CLIENTS" or ".ms3dprint-manager")) { found.Add(path); continue; }
            if (depth < 2)
                foreach (var folder in folders.Where(folder => !folder.Name.StartsWith('.')))
                    queue.Enqueue((folder.Full, depth + 1));
        }
        return found.Order(StringComparer.Ordinal).ToArray();
    }
}
```

- [ ] **Step 4: Run to verify pass** → PASS.
- [ ] **Step 5: Commit** — `feat: recherche automatique du dossier de l’atelier dans Nextcloud`.

### Task 5: Écran de connexion en un formulaire

**Files:**
- Modify: `src/MS3DPRINT.Manager.Android/Pages/NextcloudConnectionPage.cs` (déjà modifié par le brouillon 1.7 non commité : résumé « Connecté à… », bouton *Changer d'atelier ou de compte*, `legacyUnsent`, correction du champ `_server` réattaché — garder ces changements)
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Workshop/NextcloudConnectionPageTests.cs`

**Interfaces:**
- Consumes: `NextcloudLoginFlow.SignInAsync` (Task 3), `WorkshopFolderFinder.FindAsync` (Task 4), `NextcloudLoginFlow.NormalizeServer`, `NextcloudLoginFlow.FilesRoot`.
- Produces: page avec contrôles nommés `WorkshopSignInServer` (TextBox, texte initial `cloud.ms3dprint.fr`), `WorkshopSignInUser`, `WorkshopSignInPassword` (PasswordChar `●`), bouton `WorkshopSignIn`, lien `WorkshopOtherAddress` (rend le champ serveur modifiable), lien `WorkshopUseBrowser` (affiche l'assistant navigateur existant `_wizard`). Les contrôles `WorkshopDavUrl`, `WorkshopDavUser`, `WorkshopDavPassword`, `WorkshopDavConnect`, `WorkshopAdvancedToggle` sont **supprimés**.

- [ ] **Step 1: Réécrire les tests de la page.** Supprimer `Remembered_connection_loaded_after_construction_populates_the_form_without_discarding_a_draft`, `Invalid_address_never_calls_the_connection_and_network_failure_keeps_the_form`, `Manual_webdav_form_stays_hidden_until_advanced_connection_is_opened` et `Leaving_typed_credentials_requires_confirmation` (formulaire WebDAV retiré). Adapter `Changing_the_account_with_unsent_work_requires_explicit_confirmation` au nouveau formulaire, et dans `Connected_settings_show_the_workshop_and_keep_the_assistant_behind_change` remplacer les contrôles `WorkshopWizardServer`/`WorkshopDavUrl` par `WorkshopSignInUser` (caché tant que connecté, visible après `WorkshopChange`). Ajouter :

```csharp
    [Fact]
    public async Task Sign_in_with_password_finds_the_single_workshop_and_forgets_the_typed_password()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            MS3DPRINT.Manager.Companion.Services.NextcloudConnection? connected = null; var opened = false;
            var page = new NextcloudConnectionPage(() => connected, () => null, value => { connected = value; return Task.CompletedTask; },
                () => Task.CompletedTask, () => opened = true, (_, _, confirm) => confirm(), null, null, () => new FakeNextcloud());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInServer").Text = "cloud.test";
                Box("WorkshopSignInUser").Text = "lea@exemple.fr";
                Box("WorkshopSignInPassword").Text = "motdepasse";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => connected is not null);
                Assert.Equal(("https://cloud.test/remote.php/dav/files/lea/Atelier/", "lea@exemple.fr", "app"),
                    (connected!.WorkshopUrl, connected.Username, connected.AppPassword));
                Assert.True(opened);
                Assert.True(string.IsNullOrEmpty(Box("WorkshopSignInPassword").Text));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Wrong_password_says_so_and_keeps_the_identifier()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var page = new NextcloudConnectionPage(() => null, () => null, _ => Task.CompletedTask,
                () => Task.CompletedTask, () => { }, (_, _, confirm) => confirm(), null, null, () => new Refusing());
            var window = new Window { Content = page }; window.Show();
            try
            {
                TextBox Box(string name) => page.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == name);
                Box("WorkshopSignInUser").Text = "lea"; Box("WorkshopSignInPassword").Text = "faux";
                Click(page, "WorkshopSignIn");
                await WaitFor(() => page.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Identifiant ou mot de passe incorrect") == true));
                Assert.Equal("lea", Box("WorkshopSignInUser").Text);
                Assert.True(string.IsNullOrEmpty(Box("WorkshopSignInPassword").Text));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    private sealed class Refusing : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized));
    }
```

Ajouter au `FakeNextcloud` existant la route `("GET", "https://cloud.test/ocs/v2.php/core/getapppassword?format=json") => Json("""{"ocs":{"data":{"apppassword":"app"}}}""")`. La racine `files/lea/` liste déjà `Atelier` et `.cache`, et `Atelier/` contient `01_CLIENTS` : un seul atelier est trouvé.
- [ ] **Step 2: Run to verify failure** → FAIL (contrôles absents).
- [ ] **Step 3: Implementation.** Dans `NextcloudConnectionPage` :
  1. Supprimer `_url`, `_user`, `_password`, `_save`, `_advanced`, `advancedToggle`, `HasChanges` basé sur ces champs, `ResetFromConnection` (le remplacer par `Refresh`), et `UseFolderAsync` qui remplissait le formulaire WebDAV.
  2. Ajouter les champs :

```csharp
    private readonly TextBox _signServer = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInServer", Text = "cloud.ms3dprint.fr", IsReadOnly = true });
    private readonly TextBox _signUser = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInUser", PlaceholderText = "Votre identifiant Nextcloud" });
    private readonly TextBox _signPassword = Ui.Ui.Input(new TextBox { Name = "WorkshopSignInPassword", PasswordChar = '●', PlaceholderText = "Votre mot de passe Nextcloud" });
    private readonly Button _signIn = Ui.Ui.Primary("Se connecter", Glyph.Check);
```

  3. Le bloc `_setup` contient : `Field("Cloud", _signServer)`, lien Quiet « Autre adresse » (`WorkshopOtherAddress`, met `_signServer.IsReadOnly = false` et donne le focus), `Field("Identifiant", _signUser)`, `Field("Mot de passe", _signPassword, "Il sert une seule fois : le téléphone reçoit un accès qui lui est propre, révocable dans Nextcloud → Paramètres → Sécurité.")`, `_signIn`, lien Quiet « Se connecter avec le navigateur » (`WorkshopUseBrowser`, bascule la visibilité de `_wizard`, masqué par défaut).
  4. Méthode de connexion :

```csharp
    private async Task SignInAsync()
    {
        if (_busy) return;
        var password = _signPassword.Text ?? "";
        _signPassword.Text = "";
        Uri server;
        try { server = NextcloudLoginFlow.NormalizeServer(_signServer.Text ?? ""); }
        catch (ArgumentException exception) { ShowNotice(exception.Message); return; }
        _busy = true; _signIn.IsEnabled = false;
        try
        {
            using var flow = new NextcloudLoginFlow(_network());
            var account = await flow.SignInAsync(server, (_signUser.Text ?? "").Trim(), password);
            password = "";
            _account = (server, account);
            using var remote = new WebDavWorkshopRemote(FilesRoot, account.LoginName, account.AppPassword, _network());
            var found = await WorkshopFolderFinder.FindAsync(remote.ListAsync);
            _busy = false;
            if (found.Count == 1 && found[0].Length > 0) { _folder = found[0]; await UseAccountFolderAsync(); }
            else await ShowFolderAsync("");   // existing folder browser of the assistant, recognised folders flagged
        }
        catch (HttpRequestException exception) when (exception.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        { ShowNotice("Identifiant ou mot de passe incorrect. Si la double authentification est active, utilisez « Se connecter avec le navigateur »."); }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        { ShowNotice(server.Host + " ne répond pas. Vérifiez le réseau et réessayez."); }
        catch (ArgumentException exception) { ShowNotice(exception.Message); }
        finally { _busy = false; _signIn.IsEnabled = true; }
    }

    private void ShowNotice(string text) { _notice.Children.Clear(); _notice.Children.Add(Ui.Ui.Banner(text, BannerKind.Error)); }
```

  5. `UseAccountFolderAsync()` remplace l'ancien `UseFolderAsync` : construit `new NextcloudConnection(FilesRoot.AbsoluteUri + string.Join('/', _folder.Split('/').Select(Uri.EscapeDataString)) + "/", account.LoginName, account.AppPassword)` et appelle la logique actuelle de `ConnectAsync(connection)` (confirmation si changements en attente pour une autre connexion, `_connect`, puis `_openWorkshop()`). Le bouton « Utiliser ce dossier » de l'explorateur appelle aussi `UseAccountFolderAsync`.
  6. `HasChanges` devient `(_signUser.Text?.Length > 0 || _signPassword.Text?.Length > 0) && _read() is null`.
- [ ] **Step 4: Run to verify pass** — toute la classe `NextcloudConnectionPageTests` passe, puis `dotnet build src/MS3DPRINT.Manager.Android -c Debug -f net10.0-android -p:RuntimeIdentifier=android-x64` → 0 erreur.
- [ ] **Step 5: Vérifier qu'aucun texte WebDAV ne reste** : `Select-String -Path src/MS3DPRINT.Manager.Android -Recurse -Pattern 'WebDAV'` ne renvoie que des commentaires de code.
- [ ] **Step 6: Commit** — `feat: connexion du téléphone en un formulaire, dossier de l’atelier trouvé seul`.

---

## Partie 2 — Téléphone recentré (Compagnon 1.7)

État de départ : brouillon non commité dans l'arbre de travail (`git status` : `MainView.cs`, `AppServices.cs`, `CameraCapture.cs`, `App.cs`, `MainActivity.cs`, `AutonomousWorkshopPage.cs`, `Ui/Ui.cs`, csproj Android en 9 / 1.7, pages et services supprimés, `AndroidMonitoringPageTests.cs` supprimé). Le relire avant la Task 6 ; ne pas le jeter.

### Task 6: Onglets Projets · Tâches · Clients · Documents, ouverture sur Tâches

**Files:**
- Modify: `src/MS3DPRINT.Manager.Android/MainView.cs` (brouillon)
- Modify: `src/MS3DPRINT.Manager.Android/Pages/AutonomousWorkshopPage.cs`
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Workshop/AutonomousWorkshopUiTests.cs`

**Interfaces:**
- Consumes: `AutonomousWorkshopPage.SelectSection(string)`, `SelectedSection`, `SectionChanged`, `CanGoBack`, `RequestBack()`, `RequestLeave(Action)`.
- Produces: `MainView` avec `Sections = ["Projets", "Tâches", "Clients", "Documents"]`, section initiale `"Tâches"`, bouton retour Android : feuille → formulaire/dossier → Tâches → arrière-plan.

- [ ] **Step 1: Test de l'ordre des tâches.** Lire l'ordre de la page Tâches du PC (`src/MS3DPRINT.Manager.Ui/Pages/Tasks.razor` et le service qui trie, probablement `src/MS3DPRINT.Manager.Core/Projects/ProjectTasks.cs`) et écrire un test sans écran dans `AutonomousWorkshopUiTests` qui crée trois tâches (une en retard, une du jour, une sans échéance) dans un `FakeSession` et vérifie l'ordre affiché dans la section Tâches, identique à celui du PC. Exemple de squelette (adapter l'ordre attendu à celui relevé sur le PC) :

```csharp
    [Fact]
    public async Task Tasks_are_listed_in_the_same_order_as_on_the_pc()
    {
        // arrange: FakeSession with tasks "Sans échéance", "Aujourd’hui" (due today), "En retard" (due yesterday)
        // act: page.SelectSection("Tâches"); collect visible TextBlocks of the task rows
        // assert: Assert.Equal(new[] { "En retard", "Aujourd’hui", "Sans échéance" }, titles);
    }
```

Remplacer les commentaires par le code réel en réutilisant les aides du fichier (`FakeSession`, `WaitFor`, recherche des `TextBlock`).
- [ ] **Step 2: Run to verify failure** (l'ordre actuel est `OrderBy(IsCompleted).ThenBy(Order)`, ligne ~279).
- [ ] **Step 3: Implementation.** Remplacer le tri de la ligne ~279 de `AutonomousWorkshopPage.cs` par le même tri que le PC ; si le PC utilise une fonction de Core, l'appeler directement plutôt que de recopier la règle. Dans `MainView.cs` : `Sections = ["Projets", "Tâches", "Clients", "Documents"]`, icônes `[Glyph.Projects, Glyph.Check, Glyph.Users, Glyph.File]`, `_atelier.SelectSection("Tâches")` au démarrage, et dans `HandleBack` remplacer `"Projets"` par `"Tâches"`.
- [ ] **Step 4: Run to verify pass**, puis la classe `AutonomousWorkshopUiTests` entière.
- [ ] **Step 5: Commit** — inclure tout le brouillon 1.7 relu (suppression de l'ancienne architecture) : `feat: Compagnon 1.7 recentré sur l’atelier Nextcloud`.

### Task 7: Bouton « + » par onglet

**Files:**
- Modify: `src/MS3DPRINT.Manager.Android/Pages/AutonomousWorkshopPage.cs:249,260,275` (boutons `WorkshopNewClient`, `WorkshopNewProject`, `WorkshopNewTask`)
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Workshop/AutonomousWorkshopUiTests.cs`

**Interfaces:**
- Produces: un bouton rond `WorkshopAdd` en bas à droite de la section, qui ouvre la création du type de la section (client, projet, tâche) ; absent dans Documents. Les boutons « Nouveau client / projet / tâche » en tête de liste sont retirés.

- [ ] **Step 1: Write the failing test**

```csharp
    [Theory]
    [InlineData("Clients", "WorkshopClientName")]
    [InlineData("Projets", "WorkshopProjectName")]
    [InlineData("Tâches", "WorkshopTaskTitle")]
    public async Task Add_button_opens_the_form_of_the_current_section(string section, string field)
    {
        // Use the file's existing page factory and FakeSession; vérifier les noms réels des champs d'édition
        // dans WorkshopClientEditor.cs, WorkshopProjectEditor.cs et TaskEditor.cs avant d'écrire les InlineData.
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var (page, window) = OpenPage(new FakeSession());
            try
            {
                page.SelectSection(section);
                Click(page, "WorkshopAdd");
                await WaitFor(() => page.GetVisualDescendants().OfType<TextBox>().Any(box => box.Name == field && box.IsEffectivelyVisible));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }
```

(`OpenPage` et `Click` : utiliser les aides existantes du fichier ou les créer sur le modèle de `NextcloudConnectionPageTests`.)
- [ ] **Step 2: Run to verify failure.**
- [ ] **Step 3: Implementation.** Envelopper `_browse` dans une `Grid` avec un `Button` rond (`Width=56, Height=56, CornerRadius=28, Background=Pal.Accent, Content=Glyph.Icon(Glyph.Plus, 26, Pal.Canvas), HorizontalAlignment=Right, VerticalAlignment=Bottom, Margin=16`), `Name="WorkshopAdd"`, `AutomationProperties.Name` = « Nouveau client » / « Nouveau projet » / « Nouvelle tâche » selon la section, visible sauf en Documents et en édition. Son `Click` appelle `EditClient(null, null, BackToBrowse)`, `EditProject(...)` ou `EditTask(...)` selon `_section`. Retirer les trois `ActionButton("Nouveau …")` des listes.
- [ ] **Step 4: Run to verify pass**, puis la classe entière.
- [ ] **Step 5: Commit** — `feat: bouton + de création dans chaque onglet du téléphone`.

### Task 8: Vérification sur l'émulateur et livraison de l'APK 1.7

**Files:**
- Modify: `tools/android/autonomous_smoke.py` (onglets « Onglet Projets/Tâches/Clients/Documents », plus de « Onglet Plus », connexion par le formulaire non testée contre un vrai cloud)
- Delete: `tools/android/monitoring_smoke.py` ; `tools/android/smoke.py` (onglets Saisir/Activité/Atelier disparus) — ou les réduire au lancement et aux onglets
- Modify: `outputs/android-upgrade/delivery/INSTALLATION.txt`, `validation.json` ; `docs/REPRISE_CLAUDE.md` (état du téléphone)

- [ ] **Step 1:** Construire l'APK Release signé comme pour la 1.6.1 (`dotnet publish src/MS3DPRINT.Manager.Android -c Release -f net10.0-android`), vérifier le certificat (`apksigner verify --print-certs` → SHA-256 `09435fd1943554ba2fd91b308faea72aa56d1fdd57357fe30bade998fd905e8d`).
- [ ] **Step 2:** `ANDROID_SERIAL=emulator-5580` : `adb install -r` par-dessus la 1.6.1, lancer, vérifier écran de connexion (cloud prérempli), puis avec un atelier temporaire servi en HTTPS de test si disponible ; sinon vérifier seulement l'écran de connexion, les onglets et le bouton retour. Lancer `python tools/android/autonomous_smoke.py` adapté.
- [ ] **Step 3:** Copier l'APK dans `outputs/android-upgrade/delivery/MS3DPRINT Compagnon.apk`, vérifier le hash identique, mettre à jour `INSTALLATION.txt` (connexion : identifiant et mot de passe Nextcloud) et `validation.json` (version 1.7, versionCode 9, checks).
- [ ] **Step 4: Commit** — `chore: Compagnon 1.7 vérifié sur l’émulateur, scripts adaptés`. Prévenir l'utilisateur que l'APK est prêt ; ne pas l'installer sur son téléphone.

---

## Partie 3 — PC sans ms3dforge.fr ni comptabilité

### Task 9: Retirer ms3dforge.fr de l'interface Windows

**Files:**
- Modify: `src/MS3DPRINT.Manager.Ui/Layout/Shell.razor:52` (`<ServerBar />`)
- Modify: `src/MS3DPRINT.Manager.Ui/Pages/Settings.razor:99-102,210,451-470` (mode serveur, `MigrationWizard`, `SwitchMode`)
- Delete: `src/MS3DPRINT.Manager.Ui/Components/ServerBar.razor`, `src/MS3DPRINT.Manager.Ui/Components/MigrationWizard.razor` (et leurs `.razor.css` éventuels)
- Modify: enregistrement des services serveur dans `src/MS3DPRINT.Manager.Windows.Blazor/MainWindow.cs` (`BuildServices`) s'ils ne servent plus qu'à ces composants
- Test: `tests/MS3DPRINT.Manager.Ui.Tests/` (tests de ces composants)

- [ ] **Step 1: Test bUnit** dans `tests/MS3DPRINT.Manager.Ui.Tests` : rendre `Shell` et `Settings` (sur le modèle des tests existants du projet) et vérifier `Assert.DoesNotContain("ms3dforge", cut.Markup, StringComparison.OrdinalIgnoreCase)` et `Assert.DoesNotContain("MS3DForge", cut.Markup)`.
- [ ] **Step 2: Run to verify failure.**
- [ ] **Step 3:** Retirer `<ServerBar />`, le bloc « Atelier en ligne / local » de Paramètres, le bouton « Synchroniser cet atelier », `<MigrationWizard …/>` et le code `@code` associé (`SwitchMode`, `Migrated`, `SavedSession`, `migrating`). Supprimer les deux composants. Si un service n'est plus injecté nulle part (`grep -r "@inject.*Server" src/MS3DPRINT.Manager.Ui`), retirer son enregistrement. **Si l'utilisateur était en mode serveur** (`Server.SaveMode(true)` enregistré), forcer le retour au mode local au démarrage et l'écrire dans le journal : vérifier où `SaveMode` persiste et lire cette valeur une dernière fois.
- [ ] **Step 4:** Supprimer ou adapter les tests bUnit des composants retirés ; `tests/MS3DPRINT.Manager.Core.Tests/GuidedWorkspaceMigrationUiTests.cs` et `IntegratedServerWorkspaceUiTests.cs` testent l'ancien Desktop : les garder (Desktop n'est pas livré) sauf s'ils ne compilent plus.
- [ ] **Step 5:** 4 suites en Release → `Réussi!`.
- [ ] **Step 6: Commit** — `refactor: le PC n’affiche plus le serveur ms3dforge.fr`.

### Task 10: Inventaire de la comptabilité et des parties partagées

**Files:**
- Create: `docs/superpowers/plans/2026-12-07-retrait-comptabilite-inventaire.md`

- [ ] **Step 1:** Lister, pour chaque élément comptable, qui l'utilise hors comptabilité :

```powershell
foreach ($t in 'RevenueHeader','RevenueJournal','PurchaseJournal','ActivityThresholds','InvoiceCatalog','InvoiceReceivables','ProjectBalanceCalculator','DocumentReader','InvoiceAnalyzer','OcrLayout','ExpensePlans','MobileRevenue','PurchaseExporter','RevenueExporter','IndyInvoiceReader') {
  "== $t"; Get-ChildItem src -Recurse -Include *.cs,*.razor | ? FullName -notmatch '\\(obj|bin)\\' | Select-String -Pattern "\b$t\b" -List | % { $_.Path.Replace((Get-Location).Path+'\','') }
}
```

- [ ] **Step 2:** Classer chaque fichier dans le document : **Supprimer** (uniquement comptable), **Déplacer** (utilisé par devis, estimations, identité d'entreprise, imprimantes — ex. `RevenueHeader` utilisé par `CompanyForm.razor` et les devis, prix d'achat dans `PrinterForm.razor`, `EstimatePrice.razor`), **Garder** (stockage des données existantes, à ne pas toucher). Les projets `MS3DPRINT.Manager.Desktop` et `MS3DPRINT.Manager.Windows` (anciens, non livrés) sont inclus : leurs fenêtres comptables sont supprimées avec le reste.
- [ ] **Step 3:** Relever les chemins des données comptables dans le dossier de l'atelier (`grep -r "\"purchases\"\|\"revenues\"\|achats\|recettes" src/MS3DPRINT.Manager.Core`) et les noter comme **jamais touchés**.
- [ ] **Step 4: Commit** — `docs: inventaire du retrait de la comptabilité`. Montrer le classement à l'utilisateur seulement s'il contient une surprise (élément utile hors comptabilité).

### Task 11: Supprimer la comptabilité de l'interface Windows

**Files (selon l'inventaire) :**
- Delete: `src/MS3DPRINT.Manager.Ui/Pages/Purchases.razor`, `Pages/Revenues.razor`, `Components/Purchases/*`, `Components/Revenues/*`, `Components/Settings/ThresholdsForm.razor`, `Components/Projects/ProjectBalanceSection.razor`, `Components/Mobile/PhoneInbox.razor` (saisies du téléphone), `Components/PointingBar.razor` si uniquement comptable, `Platform/DocumentReadingHelper.cs`
- Modify: `src/MS3DPRINT.Manager.Ui/Navigation.cs` (retirer le commentaire de mise de côté), `Pages/Documents.razor`, `Pages/Estimates.razor`, `Pages/Printers.razor`, `Components/Estimates/EstimatePrice.razor`, `Components/Inventory/PrinterForm.razor`, `Components/Settings/CompanyForm.razor` (garder ce qui sert aux devis)
- Modify: `src/MS3DPRINT.Manager.Windows/WindowsOcrEngine.cs` et son enregistrement (si l'OCR ne sert plus qu'aux tickets)
- Test: `tests/MS3DPRINT.Manager.Ui.Tests/`

- [ ] **Step 1: Test bUnit** : la navigation (`Navigation.Groups`) ne contient aucune route `achats`, `recettes` ; le rendu de Paramètres ne contient ni « Seuils » ni « chiffre d’affaires » ; l'accès direct aux routes `/achats` et `/recettes` affiche la page « introuvable » de l'application.
- [ ] **Step 2: Run to verify failure** (les routes existent encore).
- [ ] **Step 3:** Supprimer les fichiers « Supprimer » de l'inventaire côté Ui ; déplacer les types « Déplacer » vers un dossier neutre (ex. `src/MS3DPRINT.Manager.Core/Company/` pour l'identité d'entreprise), en gardant noms de fichiers de données et formats JSON identiques.
- [ ] **Step 4:** `dotnet build` de `MS3DPRINT.Manager.Windows.Blazor` → 0 erreur ; 4 suites → `Réussi!` (supprimer les tests bUnit des composants supprimés).
- [ ] **Step 5: Commit** — `refactor: retrait de la comptabilité de l’interface Windows (données conservées)`.

### Task 12: Supprimer la comptabilité de Core, des services et des anciens projets

**Files (selon l'inventaire) :**
- Delete: `src/MS3DPRINT.Manager.Core/Purchases/*`, `src/MS3DPRINT.Manager.Core/Revenues/*` (sauf « Déplacer »), `src/MS3DPRINT.Manager.Core/Recognition/*` (si uniquement tickets/factures), `src/MS3DPRINT.Manager.Core/Mobile/MobileRevenue.cs`, `MobileRevenueExchange`, les fenêtres comptables de `src/MS3DPRINT.Manager.Desktop/` (`ExpensePaymentWindow.cs`, `ExpensePlanWindow.cs`, `InvoicePaymentWindow.cs`, `InvoicePreviewUi.cs`, `InvoiceTrackingWindow.cs`, `MainWindow.Purchases*.cs`, `MainWindow.Revenues*.cs`, `MainWindow.Settings.Thresholds.cs`, `MobileRevenueInboxWindow.cs`, `PurchaseEntryWindow.cs`, `RevenueBatchWindow.cs`, `RevenueEntryWindow.cs`, `ThresholdsWindow.cs`)
- Delete tests: `tests/MS3DPRINT.Manager.Core.Tests/Purchases/*`, `Revenues/*`, `Recognition/*` (selon inventaire), `Estimates/ExpensePlanUiTests.cs`, `InvoiceBatch*UiTests.cs`, `InvoiceImportDeduplicationUiTests.cs`, `InvoiceTracking*UiTests.cs`, `MixedInvoiceBatchUiTests.cs`, `MobileRevenueUiTests.cs`, `PurchaseUiTests.cs`, `RevenueUiTests.cs`, `ThresholdAndBalanceUiTests.cs`, `Mobile/MobileRevenueAndSnapshotTests.cs`
- Create: `tests/MS3DPRINT.Manager.Core.Tests/Workspace/AccountingDataPreservedTests.cs`

- [ ] **Step 1: Write the failing safety test** (atelier temporaire) :

```csharp
namespace MS3DPRINT.Manager.Core.Tests.Workspace;

public sealed class AccountingDataPreservedTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "accounting-kept-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Opening_and_using_the_workshop_never_touches_former_accounting_files()
    {
        // Chemins relevés à la Task 10, Step 3 (exemples à remplacer par les chemins réels).
        string[] files = [".ms3dprint-manager/purchases/journal.json", ".ms3dprint-manager/revenues/journal.json"];
        foreach (var file in files)
        {
            var path = Path.Combine(_root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"kept\":true}");
        }
        var before = files.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(_root, f)));

        // Exercise the workshop services that walk the whole folder: migration inventory, trash, file catalog.
        _ = new MS3DPRINT.Manager.Core.Migration.MigrationInventory().Build(_root); // adapter à l'API réelle relevée

        foreach (var file in files) Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(_root, file)));
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
}
```

Remplacer les chemins et l'appel d'exemple par les chemins réels (Task 10) et par les services qui parcourent l'atelier (inventaire de migration, nettoyage, catalogue de fichiers, corbeille). Le test doit compiler et **échouer** seulement si un service supprime ou réécrit ces fichiers ; s'il passe d'emblée, c'est attendu : il garde la non-régression pour la suite.
- [ ] **Step 2:** Supprimer les fichiers de l'inventaire, couche par couche (Desktop, puis Services, puis Core), en compilant la solution après chaque couche :

```powershell
dotnet build MS3DPRINT.Manager.sln -c Release 2>&1 | Select-String 'error CS' | Select-Object -First 20
```

(Vérifier le nom exact du fichier solution avec `Get-ChildItem *.sln*`.) Corriger chaque erreur en supprimant l'usage comptable, jamais en recréant un type comptable.
- [ ] **Step 3:** Si des fichiers de données de l'ancien mode sont listés par `PortableWorkspaceMigrationService` (catégorie `purchases`), **garder** leur prise en compte dans la migration : déplacer un atelier ne doit pas perdre ces fichiers.
- [ ] **Step 4:** 4 suites en Release → `Réussi!` ; `AccountingDataPreservedTests` → PASS.
- [ ] **Step 5:** `Select-String -Path src -Recurse -Include *.cs,*.razor -Pattern 'Recette|Achats|chiffre d’affaires|Encaissement'` → seulement des commentaires expliquant le retrait.
- [ ] **Step 6: Commit** — `refactor: suppression du code comptable (Indy fait foi), données conservées`.

### Task 13: Publier la mise à jour Windows

**Files:** `src/MS3DPRINT.Manager.Windows.Blazor/MS3DPRINT.Manager.Windows.Blazor.csproj`, `CHANGELOG.md`, `docs/REPRISE_CLAUDE.md`, mémoire `accounting-in-indy`

- [ ] **Step 1:** Version `1.6.0` (changement visible : comptabilité et serveur retirés) ; entrée `CHANGELOG.md` en français simple (ce qui disparaît, ce qui est conservé).
- [ ] **Step 2:** Mettre à jour `docs/REPRISE_CLAUDE.md` (PC sans comptabilité ni serveur, téléphone 1.7).
- [ ] **Step 3:** Commit `release: v1.6.0 — PC recentré, comptabilité dans Indy`, push de la branche, puis **avec l'accord de l'utilisateur** tag `v1.6.0` et push du tag ; vérifier le run comme en Task 1 Step 7.

---

## Partie 4 — Mises à jour du téléphone comme sur le PC

### Task 14: Clé de signature de publication

**Files:**
- Modify: `src/MS3DPRINT.Manager.Android/MS3DPRINT.Manager.Android.csproj`
- Modify: `.gitignore` (`*.keystore`, `*.jks`)

- [ ] **Step 1: Avec l'utilisateur, sur son PC** : générer la clé hors du dépôt, l'utilisateur choisissant et tapant lui-même le mot de passe (ne jamais le lire, l'écrire ou le demander dans le chat) :

```powershell
& "$env:JAVA_HOME\bin\keytool.exe" -genkeypair -v -keystore "$env:USERPROFILE\Documents\ms3dprint-compagnon.keystore" -alias compagnon -keyalg RSA -keysize 4096 -validity 36500
```

L'utilisateur range le fichier `.keystore` et son mot de passe dans son gestionnaire de mots de passe.
- [ ] **Step 2: Secrets GitHub (par l'utilisateur)** : dans GitHub → Settings → Secrets and variables → Actions, créer `ANDROID_KEYSTORE_BASE64` (contenu de `[Convert]::ToBase64String([IO.File]::ReadAllBytes("<chemin>.keystore"))`, copié directement dans le presse-papiers par `| Set-Clipboard`), `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` (`compagnon`).
- [ ] **Step 3: csproj** — signature activée seulement quand les propriétés sont fournies (le build local de debug reste inchangé) :

```xml
  <PropertyGroup Condition="'$(AndroidSigningKeyStore)' != ''">
    <AndroidKeyStore>true</AndroidKeyStore>
  </PropertyGroup>
```

- [ ] **Step 4:** `.gitignore` : ajouter `*.keystore` et `*.jks`. Vérifier `git status` : aucun fichier de clé suivi.
- [ ] **Step 5: Commit** — `build: signature de publication Android par propriétés externes`.

### Task 15: APK dans la Release GitHub

**Files:**
- Modify: `.github/workflows/release-windows.yml`
- Create: `tools/release/android-version.ps1`
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Mobile/AppVersionTests.cs` (règle de versionCode, voir Task 16)

**Interfaces:**
- Produces: dans chaque Release, les fichiers `MS3DPRINT-Compagnon.apk` et `MS3DPRINT-Compagnon.apk.sha256` (hash SHA-256 hexadécimal minuscule, seul sur la ligne). versionName = version du tag ; versionCode = `major*10000 + minor*100 + patch` (ex. `1.6.2` → `10602`).

- [ ] **Step 1: Script de version** `tools/release/android-version.ps1` :

```powershell
param([Parameter(Mandatory)][string]$Tag)
# v1.6.2 -> versionName 1.6.2, versionCode 10602 (always above the hand-made codes 1..9)
$v = [version]$Tag.TrimStart('v')
"name=$($v.ToString(3))"
"code=$($v.Major * 10000 + $v.Minor * 100 + $v.Build)"
```

- [ ] **Step 2: Workflow** — après l'étape Tests, ajouter :

```yaml
      - name: Android workload
        run: dotnet workload install android
      - name: Compagnon APK
        env:
          KEYSTORE_BASE64: ${{ secrets.ANDROID_KEYSTORE_BASE64 }}
          KEYSTORE_PASSWORD: ${{ secrets.ANDROID_KEYSTORE_PASSWORD }}
          KEY_ALIAS: ${{ secrets.ANDROID_KEY_ALIAS }}
        run: |
          $keystore = Join-Path $env:RUNNER_TEMP 'compagnon.keystore'
          [IO.File]::WriteAllBytes($keystore, [Convert]::FromBase64String($env:KEYSTORE_BASE64))
          $version = & tools/release/android-version.ps1 -Tag '${{ github.ref_name }}' | ConvertFrom-StringData
          dotnet publish src/MS3DPRINT.Manager.Android -c Release -f net10.0-android `
            -p:ApplicationDisplayVersion=$($version.name) -p:ApplicationVersion=$($version.code) `
            -p:AndroidSigningKeyStore=$keystore -p:AndroidSigningKeyAlias=$env:KEY_ALIAS `
            -p:AndroidSigningKeyPass=env:KEYSTORE_PASSWORD -p:AndroidSigningStorePass=env:KEYSTORE_PASSWORD -o apk
          Remove-Item $keystore
          $apk = Get-ChildItem apk -Filter '*-Signed.apk' | Select-Object -First 1
          Copy-Item $apk.FullName MS3DPRINT-Compagnon.apk
          (Get-FileHash MS3DPRINT-Compagnon.apk -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content MS3DPRINT-Compagnon.apk.sha256 -NoNewline
```

Et après l'étape `vpk upload … --publish` :

```yaml
      - name: Attach APK to the release
        env: { GH_TOKEN: '${{ secrets.GITHUB_TOKEN }}' }
        run: gh release upload '${{ github.ref_name }}' MS3DPRINT-Compagnon.apk MS3DPRINT-Compagnon.apk.sha256 --repo '${{ github.repository }}'
```

Ajouter `src/MS3DPRINT.Manager.Android` à rien d'autre : la suite Core lie déjà les pages Android ; le build Android échoue la release s'il échoue (comportement voulu).
- [ ] **Step 3: Essai sans publier** : sur une branche de test, déclencher le workflow par un tag de test **avec l'accord de l'utilisateur**, ou valider localement l'étape APK avec une clé de test jetable (`keytool` dans `%TEMP%`), en vérifiant `apksigner verify --print-certs` et le contenu du fichier `.sha256`.
- [ ] **Step 4: Commit** — `ci: l’APK du Compagnon est publié dans chaque release`.

### Task 16: Vérification et installation de la mise à jour dans le Compagnon

**Files:**
- Create: `src/MS3DPRINT.Manager.Core/Mobile/AppUpdateCheck.cs`
- Create: `src/MS3DPRINT.Manager.Android/Services/AppUpdater.cs`
- Create: `src/MS3DPRINT.Manager.Android/Services/InstallResultReceiver.cs`
- Modify: `src/MS3DPRINT.Manager.Android/Properties/AndroidManifest.xml` (`<uses-permission android:name="android.permission.REQUEST_INSTALL_PACKAGES" />`)
- Modify: `src/MS3DPRINT.Manager.Android/MainView.cs` (bandeau), `Pages/NextcloudConnectionPage.cs` (version affichée)
- Test: `tests/MS3DPRINT.Manager.Core.Tests/Mobile/AppUpdateCheckTests.cs`

**Interfaces:**
- Produces (Core) :
  - `sealed record AppRelease(Version Version, Uri Apk, Uri Sha256)`
  - `static class AppUpdateCheck { static AppRelease? Parse(ReadOnlySpan<byte> releaseJson); static bool IsNewer(AppRelease release, Version installed); static int VersionCode(Version v); }`
  - `Parse` lit `tag_name` (`v1.6.2`) et, dans `assets`, les `browser_download_url` des fichiers `MS3DPRINT-Compagnon.apk` et `.apk.sha256` ; ne garde que des URL `https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/...` ; renvoie `null` sinon.
- Produces (Android) : `AppUpdater.CheckAsync()` → `AppRelease?` (au plus une fois par heure), `AppUpdater.InstallAsync(AppRelease, IProgress<double>)`.

- [ ] **Step 1: Write the failing tests**

```csharp
namespace MS3DPRINT.Manager.Core.Tests.Mobile;

using MS3DPRINT.Manager.Core.Mobile;

public sealed class AppUpdateCheckTests
{
    private const string Release = """
        {"tag_name":"v1.6.2","assets":[
          {"name":"MS3DPRINT-Compagnon.apk","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINT-Compagnon.apk"},
          {"name":"MS3DPRINT-Compagnon.apk.sha256","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINT-Compagnon.apk.sha256"},
          {"name":"MS3DPRINTManager-win-Setup.exe","browser_download_url":"https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/v1.6.2/MS3DPRINTManager-win-Setup.exe"}]}
        """;

    [Fact]
    public void Reads_the_phone_package_of_a_release()
    {
        var release = AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release))!;
        Assert.Equal(new Version(1, 6, 2), release.Version);
        Assert.EndsWith("/v1.6.2/MS3DPRINT-Compagnon.apk", release.Apk.AbsoluteUri);
        Assert.True(AppUpdateCheck.IsNewer(release, new Version(1, 6, 1)));
        Assert.False(AppUpdateCheck.IsNewer(release, new Version(1, 6, 2)));
    }

    [Fact]
    public void A_release_without_apk_or_from_another_place_is_ignored()
    {
        Assert.Null(AppUpdateCheck.Parse("""{"tag_name":"v1.6.2","assets":[]}"""u8));
        Assert.Null(AppUpdateCheck.Parse(System.Text.Encoding.UTF8.GetBytes(Release.Replace("https://github.com/Maxdev72", "https://evil.test/Maxdev72"))));
    }

    [Theory]
    [InlineData("1.6.2", 10602)]
    [InlineData("1.7.0", 10700)]
    public void Version_code_grows_with_the_version(string version, int code) =>
        Assert.Equal(code, AppUpdateCheck.VersionCode(Version.Parse(version)));
}
```

- [ ] **Step 2: Run to verify failure.**
- [ ] **Step 3: Implementation (Core)**

```csharp
using System.Text.Json;

namespace MS3DPRINT.Manager.Core.Mobile;

public sealed record AppRelease(Version Version, Uri Apk, Uri Sha256);

/// <summary>Reads the latest GitHub release of the project and tells whether its phone package is newer than the installed one.</summary>
public static class AppUpdateCheck
{
    public const string LatestRelease = "https://api.github.com/repos/Maxdev72/MS3DPRINT-Manager/releases/latest";
    private const string Downloads = "https://github.com/Maxdev72/MS3DPRINT-Manager/releases/download/";

    public static AppRelease? Parse(ReadOnlySpan<byte> releaseJson)
    {
        try
        {
            var reader = new Utf8JsonReader(releaseJson);
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (!root.TryGetProperty("tag_name", out var tag) || tag.GetString() is not { } name
                || !Version.TryParse(name.TrimStart('v'), out var version)) return null;
            Uri? apk = null, sha = null;
            foreach (var asset in root.TryGetProperty("assets", out var assets) ? assets.EnumerateArray() : default)
            {
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (url is null || !url.StartsWith(Downloads, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
                if (url.EndsWith("/MS3DPRINT-Compagnon.apk", StringComparison.Ordinal)) apk = uri;
                else if (url.EndsWith("/MS3DPRINT-Compagnon.apk.sha256", StringComparison.Ordinal)) sha = uri;
            }
            return apk is null || sha is null ? null : new(version, apk, sha);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException) { return null; }
    }

    public static bool IsNewer(AppRelease release, Version installed) => Normalize(release.Version) > Normalize(installed);

    public static int VersionCode(Version v) => v.Major * 10000 + v.Minor * 100 + Math.Max(0, v.Build);

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
```

- [ ] **Step 4: Run to verify pass.**
- [ ] **Step 5: Implementation (Android)** `Services/AppUpdater.cs` :

```csharp
using Android.App;
using Android.Content;
using Android.Content.PM;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Finds a newer Compagnon on GitHub, downloads it, checks its SHA-256 and hands it to Android's installer.</summary>
public static class AppUpdater
{
    private const long ApkLimit = 200L * 1024 * 1024;
    private static DateTimeOffset _lastCheck;
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromMinutes(10) };

    static AppUpdater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("MS3DPRINT-Compagnon/1.0");

    public static Version Installed
    {
        get
        {
            var context = Application.Context;
            var info = context.PackageManager!.GetPackageInfo(context.PackageName!, 0)!;
            return Version.TryParse(info.VersionName, out var v) ? v : new Version(0, 0);
        }
    }

    public static async Task<AppRelease?> CheckAsync(bool force = false)
    {
        if (!force && DateTimeOffset.Now - _lastCheck < TimeSpan.FromHours(1)) return null;
        _lastCheck = DateTimeOffset.Now;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, AppUpdateCheck.LatestRelease);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 1024 * 1024) return null;
            var release = AppUpdateCheck.Parse(await response.Content.ReadAsByteArrayAsync());
            return release is not null && AppUpdateCheck.IsNewer(release, Installed) ? release : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException) { return null; }
    }

    public static async Task InstallAsync(AppRelease release)
    {
        var expected = (await Http.GetStringAsync(release.Sha256)).Trim().ToLowerInvariant();
        using var response = await Http.GetAsync(release.Apk, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > ApkLimit) throw new IOException("Mise à jour trop volumineuse.");
        var apk = await response.Content.ReadAsByteArrayAsync();
        if (apk.LongLength > ApkLimit) throw new IOException("Mise à jour trop volumineuse.");
        var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(apk)).ToLowerInvariant();
        if (actual != expected) throw new IOException("La mise à jour téléchargée est abîmée. Réessayez.");

        var context = Application.Context;
        var installer = context.PackageManager!.PackageInstaller;
        var parameters = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
        if (OperatingSystem.IsAndroidVersionAtLeast(31)) parameters.SetRequireUserAction(PackageInstaller.SessionParams.UserActionNotRequired);
        var id = installer.CreateSession(parameters);
        using var session = installer.OpenSession(id);
        using (var output = session.OpenWrite("compagnon.apk", 0, apk.LongLength))
        {
            await output.WriteAsync(apk);
            session.Fsync(output);
        }
        var intent = new Intent(context, typeof(InstallResultReceiver));
        var flags = PendingIntentFlags.UpdateCurrent | (OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0);
        var pending = PendingIntent.GetBroadcast(context, id, intent, flags)!;
        session.Commit(pending.IntentSender);
    }
}
```

`Services/InstallResultReceiver.cs` :

```csharp
using Android.App;
using Android.Content;
using Android.Content.PM;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Android's answer to an update: asks the user when Android requires it, otherwise the app restarts on the new version.</summary>
[BroadcastReceiver(Exported = false)]
public sealed class InstallResultReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null) return;
        var status = intent.GetIntExtra(PackageInstaller.ExtraStatus, -999);
        if (status == (int)PackageInstallStatus.PendingUserAction
            && intent.GetParcelableExtra(Intent.ExtraIntent) is Intent confirm)
        {
            confirm.AddFlags(ActivityFlags.NewTask);
            context.StartActivity(confirm);
        }
    }
}
```

- [ ] **Step 6: Bandeau dans `MainView`.** Dans `Loaded` et `Resumed`, appeler `AppUpdater.CheckAsync()` ; si un `AppRelease` revient, afficher en haut de la page un `UiKit.Banner($"Nouvelle version {release.Version.ToString(3)} disponible", BannerKind.Info)` avec un bouton Primary **Mettre à jour** (`Name="AppUpdateInstall"`). Au clic : si `_app.Workshop?.PendingCount > 0`, lancer d'abord `_app.RefreshWorkshopAsync()` ; puis `AppUpdater.InstallAsync(release)` en affichant « Téléchargement… » et, en cas d'`IOException`/`HttpRequestException`, le message dans le bandeau. Afficher `Version {AppUpdater.Installed.ToString(3)}` dans Réglages (paramètre `Func<string>? version` de `NextcloudConnectionPage`, texte Muted en bas).
- [ ] **Step 7: Manifest** : ajouter `<uses-permission android:name="android.permission.REQUEST_INSTALL_PACKAGES" />` dans `Properties/AndroidManifest.xml`. Compiler l'APK Debug → 0 erreur.
- [ ] **Step 8: Essai sur l'émulateur** (`emulator-5580`) avec une clé de test jetable : installer une version N signée, publier une version N+1 de test (Release GitHub de brouillon **avec l'accord de l'utilisateur**, ou serveur HTTPS local avec une copie modifiée de `LatestRelease` via variable de test), vérifier : bandeau, *Mettre à jour*, demande d'autorisation la première fois, relance sur N+1, données et connexion conservées ; deuxième mise à jour N+2 sans question sur Android 12+ (noter le résultat réel).
- [ ] **Step 9: Commit** — `feat: le Compagnon se met à jour depuis GitHub comme le PC`.

### Task 17: Passage à la clé de publication

**Files:** `CHANGELOG.md`, `outputs/android-upgrade/delivery/INSTALLATION.txt`, `docs/REPRISE_CLAUDE.md`

- [ ] **Step 1:** Préparer une Release (avec l'accord de l'utilisateur) qui contient l'APK signé avec la nouvelle clé.
- [ ] **Step 2:** Rédiger pour l'utilisateur la procédure unique : ouvrir le Compagnon → vérifier « Synchronisé » et 0 en attente → désinstaller l'ancienne version → installer l'APK de la Release → se connecter (identifiant + mot de passe Nextcloud). Le texte va dans `INSTALLATION.txt` et dans le message à l'utilisateur ; ne pas désinstaller à sa place.
- [ ] **Step 3:** Mettre à jour `docs/REPRISE_CLAUDE.md` et la mémoire du projet (signature et mises à jour automatiques en place).
- [ ] **Step 4: Commit** — `docs: passage du Compagnon à la clé de publication`.

---

## Ordre et points d'arrêt

| Étape | Tâches | Point d'arrêt utilisateur |
|---|---|---|
| Préalable | 1, 2 | journal GitHub (connexion) ; accord pour le tag `v1.5.22` |
| Téléphone | 3, 4, 5, 6, 7, 8 | APK 1.7 à essayer (aucune installation sur son téléphone par nous) |
| PC | 9, 10, 11, 12, 13 | surprise éventuelle de l'inventaire ; accord pour le tag `v1.6.0` |
| Mises à jour téléphone | 14, 15, 16, 17 | création de la clé et des secrets par l'utilisateur ; accord pour chaque release ; réinstallation unique |
