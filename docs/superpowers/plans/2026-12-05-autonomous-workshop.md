# Atelier autonome Android — Implementation Plan

> **For agentic workers:** Utiliser subagent-driven-development avec tâches séparées par propriété de fichiers, puis revue et intégration dans le chat courant. Aucun commit ni publication.

**Goal:** Clients, projets, tâches et accès aux documents sur téléphone, par connexion directe à l’atelier Nextcloud, utilisables sans PC ouvert.

**Architecture:** Lecture directe des métadonnées et projection d’un journal immuable partagé. Le PC reprend les intentions à son ouverture avec comparaison du contenu ; le téléphone n’attend pas cette reprise pour continuer à travailler. Cache et file persistants par compte et dossier.

**Tech Stack:** .NET 10, HttpClient/WebDAV, JSON, Core métier existant, Android Avalonia 12.1.4, Android Keystore, xUnit et Avalonia.Headless ; aucune dépendance nouvelle requise.

**Spec:** `docs/superpowers/specs/2026-12-05-autonomous-workshop-design.md`.

## Global Constraints

- Conserver Nextcloud et les données existantes ; ne pas manipuler l’atelier réel pendant les tests.
- Pas d’écrasement des fiches PC par Android : journal immuable, contrôles de contenu, reçus et branches en conflit conservées.
- HTTPS obligatoire ; pas de secret dans l’atelier, les logs, les URL de liens ou les caches de documents.
- Identité technique immuable pour les fiches existantes ; pas de suppression client/projet.
- Limites : changement/métadonnée 256 Kio, listing 4 Mio/10 000 entrées, synchronisation totale 32 Mio, document 32 Mio.
- Appliquer les validations métier existantes et les bornes d’entrée ; sérialisation des enums compatible avec les fiches PC.
- Préserver les fonctions historiques, les modifications non commitées et la branche actuelle. Ne pas déplacer vers un worktree qui perdrait ces modifications.
- Capturer un binlog unique pour chaque commande .NET ; sérialiser les compilations finales pour éviter les verrous de fichiers.
- Autorisation utilisateur : « Go » sur le premier lot proposé. Réaliser les choix courants et noter les adaptations sans nouvel arrêt d’approbation.

## Contrats partagés et propriété

Racine crée `src/MS3DPRINT.Manager.Core/Workshop/WorkshopContracts.cs` : DTO et interfaces seulement, pas d’implémentation. Ces noms sont la source de vérité pour toutes les tâches.

```csharp
public enum WorkshopEntityKind { Client, Project, Task }
public sealed record WorkshopChange(Guid Id, Guid WorkspaceId, WorkshopEntityKind Kind,
    Guid EntityId, string? BaseHash, JsonElement Value, DateTimeOffset CreatedAt, int Version = 1)
{ public Guid? ParentId { get; init; } }
public sealed record WorkshopReceipt(Guid ChangeId, Guid WorkspaceId, string ChangeHash,
    string Status, string Message, int Version = 1);
public sealed record WorkshopIssue(WorkshopChange Change, string Message);
public sealed record WorkshopState(Guid WorkspaceId, IReadOnlyList<ClientProfile> Clients,
    IReadOnlyList<ProjectProfile> Projects, IReadOnlyList<WorkTask> Tasks,
    IReadOnlyList<WorkshopIssue> Issues, DateTimeOffset RefreshedAt);
public sealed record WorkshopRemoteEntry(string Path, bool IsDirectory, long Length, string? ETag);
public sealed record WorkshopRemoteFile(byte[] Content, string? ETag);
```

`IWorkshopRemote` : `string Identity`, `ListAsync(string,CancellationToken)`, `ReadAsync(string,int,CancellationToken)`, `CreateAsync(string,byte[],CancellationToken)` et `EnsureDirectoryAsync(string,CancellationToken)`. Les listes retournent `IReadOnlyList<WorkshopRemoteEntry>`, lecture `WorkshopRemoteFile?`, créations `Task`.

`IWorkshopSession` : `WorkshopState? State`, `string? Problem`, `bool IsBusy`, `int PendingCount`, événement `Action? Changed`, `RefreshAsync`, `SaveClientAsync(ClientProfile,ClientProfile?,CancellationToken)`, `SaveProjectAsync(ProjectProfile,ProjectProfile?,CancellationToken)`, `SaveTaskAsync(WorkTask,WorkTask?,CancellationToken)`, `ListDocumentsAsync` et `ReadDocumentAsync`. Tous les tokens sont optionnels `= default`. Documents : liste de `WorkshopRemoteEntry`, octets `byte[]`.

## Task 1 — Transport, journal et session autonome

**Propriété exclusive :** nouveaux fichiers `src/MS3DPRINT.Manager.Core/Workshop/WorkshopCodec.cs`, `WorkshopProjection.cs`, `WorkshopSession.cs`, `WebDavWorkshopRemote.cs` et nouveaux tests sous `tests/MS3DPRINT.Manager.Core.Tests/Workshop/`. Ne pas modifier les contrats sans coordination avec racine.

**Interfaces produites :**
- `WebDavWorkshopRemote(Uri workshopUrl, string username, string appPassword, HttpMessageHandler? handler = null) : IWorkshopRemote, IDisposable`.
- `WorkshopSession(string privateDirectory, IWorkshopRemote remote) : IWorkshopSession`.
- `WorkshopCodec.Serialize(WorkshopChange)`, `ParseChange(ReadOnlySpan<byte>)`, `Serialize(WorkshopReceipt)`, `ParseReceipt(ReadOnlySpan<byte>)`, `Hash(WorkshopChange)`, `ValueHash(WorkshopEntityKind, JsonElement)`, `Value<T>(T)` et `Validate(WorkshopChange)`.
- `WorkshopProjection.Build(Guid, clients, projects, tasks, changes, receipts, DateTimeOffset)` retourne `WorkshopState` ; collections typées comme les contrats.
- `WorkshopCodec.JournalDirectory = ".ms3dprint-manager/mobile-workshop"`, `ChangePath(Guid)`, `ReceiptPath(Guid)` ; ces fonctions retournent les chemins relatifs complets.

- [x] Écrire les tests avant l’implémentation. Exemple de reprise immuable :

```csharp
var remote = new InMemoryWorkshopRemote(); // fixture de test, données fictives
await remote.CreateAsync("file.json", "abc"u8.ToArray());
await remote.CreateAsync("file.json", "abc"u8.ToArray());
await Assert.ThrowsAsync<IOException>(() => remote.CreateAsync("file.json", "def"u8.ToArray()));
```

- [x] Constater le rouge sur les nouvelles classes avec `dotnet test tests/MS3DPRINT.Manager.Core.Tests --filter FullyQualifiedName~Workshop '-bl:outputs/autonomous/core-red-{}.binlog'`. Coordonner les builds avec racine.
- [x] Implémenter HTTP borné, sans redirection/auth hors origine, paths/hrefs stricts, PROPFIND Depth 1 et MKCOL. Les erreurs 401/403 ne deviennent pas des listes vides. Retry uniquement après preuve qu’un fichier immuable existant contient exactement les mêmes octets.
- [x] Codec : valider UUID, type/ID de payload, enums, dates/tailles/champs métier et chemins. `ValueHash` sérialise la fiche typée en remplaçant seulement UpdatedAt par default. Le hash de changement inclut tous les champs et ParentId.
- [x] Projection : appliquer les chaînes par hash et ParentId ; ignorer les ancêtres déjà reflétés et les reçus Applied liés ; préserver les forks, reçus Conflict/Rejected et liens invalides en Issues. Une dépendance absente reste à synchroniser. Ne pas trancher selon une horloge ou un ordre de fichiers.
- [x] Session : cache atomique isolé par remote.Identity, intentions atomiques avant UI ; ajouter les changements locaux à la projection immédiatement. Lire l’identité d’atelier, les fiches, les changements et les reçus ; vérifier noms/ID/hash/atelier et les limites cumulées. Une lecture échouée garde l’ancien état. Envoyer les parents avant fils et vérifier la relecture avant de marquer Sent.
- [x] Les formulaires envoient la fiche originale ; comparer son hash à la fiche courante pour refuser une saisie devenue périmée. Imposer les champs d’identité immuables sur les éditions. Les sauvegardes ne dépendent pas de la réussite réseau.
- [x] Documents : listing borné sous l’atelier choisi, exclusion des métadonnées internes dans l’UI ; cache par identité/path/ETag, téléchargement 32 Mio maximum. Pas de suppression ni écrasement distant dans cette tâche.
- [x] Tester hors ligne, redémarrage, collision de change ID, reçu falsifié, fork, fils avant père, reçu Applied puis modification PC, changement d’atelier, annulation et refus de traversée. Passer au vert ; produire un bref rapport de tests pour racine.

## Task 2 — Intégrer le journal au PC

**Propriété exclusive :** `src/MS3DPRINT.Manager.Core/Workshop/WorkshopInboxProcessor.cs` et `tests/MS3DPRINT.Manager.Core.Tests/Workshop/WorkshopInboxProcessorTests.cs`. Racine branche le processeur dans MobilePublisher.

**Consomme :** contrats et `WorkshopCodec` de Task 1. **Produit :** `WorkshopInboxProcessor(string root).Process()` retourne `IReadOnlyList<WorkshopReceipt>` ; `Errors` est une liste lisible de messages. Aucune connexion WebDAV, aucun secret.

- [x] Écrire tests rouge : création d’un client puis projet et tâche, changement PC concurrent, doublon, crash avant reçu, parent absent, fichier invalide et path traversal. Exemple d’assertions :

```csharp
Assert.Equal("Applied", Assert.Single(new WorkshopInboxProcessor(root).Process()).Status);
Assert.Single(new ClientProfileStore(new WorkspaceMetadataPaths(root)).LoadAll());
Assert.True(Directory.Exists(Path.Combine(root, "01_CLIENTS", client.FolderName)));
```

- [x] Sous verrous existants, relire la fiche, vérifier BaseHash ou contenu souhaité déjà atteint. Utiliser les stores métier pour les mutations. Les créations ajoutent les dossiers standards de manière idempotente et ne suppriment aucun document existant. Vérifier les doublons de code, référence et chemin, y compris les dossiers historiques ; ne pas détourner un dossier existant d’un autre client.
- [x] Relations : projet vers client existant ou créé dans le même lot ; tâche vers projet/client cohérents. Patienter pour un parent dont le reçu est absent. Si le parent échoue, conserver le fils avec résultat Conflict explicite.
- [x] Les éditions ne modifient pas les identifiants/chemins/codes/références du profil existant. La fiche PC conserve tout champ non inclus dans une modification explicite du formulaire (les formulaires partent de la fiche intégrale).
- [x] Journal privé durable pour replay et reçu public atomique lié au hash. Un change ID réutilisé avec un autre payload n’est jamais appliqué. Limiter le nombre d’opérations par cycle sans supprimer les fichiers non traités ; analyser les dépendances avant de conclure à un conflit.
- [x] Vérifier les créations avec `ClientCatalog` et `ProjectCatalog`, pas seulement la présence du JSON. Faire passer les tests, sans changer l’UI PC historique ou lancer l’application réelle.

## Task 3 — Écrans clients, projets, tâches et documents

**Propriété exclusive :** nouveaux `src/MS3DPRINT.Manager.Android/Pages/AutonomousWorkshopPage.cs`, `WorkshopClientEditor.cs`, `WorkshopProjectEditor.cs` ; tests `tests/MS3DPRINT.Manager.Core.Tests/Workshop/AutonomousWorkshopUiTests.cs`. Racine ajoute les liens source au csproj des tests et branche MainView.

**Interface produite :** `AutonomousWorkshopPage(Func<IWorkshopSession?> session, Action openSettings, Action<string,string,Action> confirm, Func<string,byte[],Task> openDocument) : UserControl`, avec `Refresh()`, `SelectSection(string)` (Clients/Projets/Tâches/Documents), `bool CanGoBack`, `GoBack()` et `RequestBack()` préservant les brouillons. Racine appelle Refresh via Dispatcher.UIThread lors du Changed de session.

- [x] Tests headless rouges avec session fictive injectable : listes sans snapshot PC, édition conserve original et champs non modifiés, brouillon conservé sur erreur, abandon confirmé/Annuler, tâche terminée, conflit visible, documents navigables.
- [x] Clients : professionnel/particulier, nom, code à la création, contact/e-mail/téléphone, adresse et notes. Réutiliser NameNormalizer et ClientCodeSuggester ; `RelativePath = "01_CLIENTS/" + FolderName` à la création, champs d’identité figés en édition.
- [x] Projets : choisir client existant, titre, description, notes, statut, priorité et échéance. Générer nouvelle référence/folder via ProjectReferenceGenerator sur les références déjà connues. Ne pas renuméroter ni déplacer un projet existant. Conserver Tasks et autres champs de la fiche originale.
- [x] Tâches : réutiliser TaskEditor et adapter PcSnapshot depuis WorkshopState si cela évite une duplication. Reconvertir MobileTaskChange en WorkTask local via IWorkshopSession.SaveTaskAsync ; ne pas appeler l’ancien échange de tâches. Conserver l’original, l’ordre et les dates de création.
- [x] Montrer sauvegarde locale, nombre d’intentions non envoyées, dernière synchronisation et problème réseau sans supprimer les listes. Présenter les Issues et la proposition conservée ; permettre reprise avec un formulaire qui part de la version courante. Identifiants AutomationProperties stables pour actions et champs.
- [x] Documents : navigateur des dossiers de l’atelier, retour au parent, téléchargement et appel du callback openDocument ; message explicite si pas de réseau et document non mis en cache. Pas de navigateur Web externe ni exécution silencieuse.
- [x] Tests avec `session.Dispatch<T>` retournant `true`. Utiliser Ui/Ui.cs et Pal existants, pas de redesign global. Rapporter les tests réussis et les fichiers à lier.

## Task 4 — Réglages, sécurité Android et intégration

**Responsable : racine.** Modifier `Services/AppServices.cs`, ajouter `Services/AppServices.Workshop.cs`, `Services/NextcloudConnectionStore.cs`, `Pages/NextcloudConnectionPage.cs`, `MainView.cs`, `Pages/SettingsPage.cs`, `Resources/xml/file_paths.xml` et le csproj des tests. Modifier `Ui/Platform/MobilePublisher.cs` pour traiter le journal avant la publication du snapshot.

- [x] Configuration : adresse HTTPS WebDAV du dossier atelier, identifiant et mot de passe d’application masqué. Tester connexion sans enregistrer un faux succès. Après succès, protéger la configuration via Android Keystore et charger la session persistante. Refuser les URL avec userinfo, query ou fragment ; aucun log du secret.
- [x] En cas de changement/déconnexion, confirmer si des brouillons ou intentions restent ; conserver leur cache lié à l’ancienne connexion. Ne pas réutiliser une session pendant qu’une connexion est remplacée. Événements dispatchés sur UIThread.
- [x] Brancher Mon atelier, les onglets Atelier/Projets et le retour. Conserver l’accès aux vues PC et au serveur séparé. Ajouter l’état du mode autonome dans l’en-tête. Les anciens flux restent inchangés quand aucune connexion directe n’est configurée.
- [x] Ouvrir les documents via FileProvider privé cache/documents, permissions temporaires de lecture et type MIME approprié. Si aucune application ne sait ouvrir le format, proposer l’export avec le sélecteur système. Ne pas charger une URI distante authentifiée dans une autre application.
- [x] Appeler le processeur PC au démarrage/cycle mobile même si le partage snapshot est désactivé ; le traitement des changements mobiles d’un atelier local est distinct du partage de sa copie. Conserver les erreurs visibles dans les réglages/notifications et les anciens reçus de tâches.
- [x] Tests d’intégration PC journal/snapshot et headless UI, puis build Android pour vérifier Keystore/FileProvider. Tester configuration incomplète/refus réseau sur émulateur sans compte réel.

## Task 5 — Revue, validation et livraison

- [x] Revue des tâches puis revue globale, centrées sur absence de perte, confidentialité, cohérence des chemins, collisions et cycles de session.
- [x] Tests Core, Ui, Server, Estimator complets avec binlogs uniques ; comparer les décomptes au point de départ 1 504/90/148/73 sans les présenter comme un résultat actuel.
- [x] Build APK Release ARM64/x86_64 et Windows win-x64, versions 1.5/code 6 et 1.5.19. Vérifier signature et package réellement livrés.
- [x] Essais sur émulateur de navigation/configuration et régression des saisies et tâches existantes. Les tests de transport/session simulés vérifient explicitement travail PC éteint. Si le compte Nextcloud réel n’est pas configuré, le signaler dans la livraison ; ne pas prétendre qu’il a été essayé.
- [x] Mettre à jour CHANGELOG, docs/application-compagnon-android.md, INSTALLATION.txt et validation.json. Expliquer le journal, reprise PC à l’ouverture, fonctionnalités autonomes exactes, consultation des dossiers historiques, conflits et limites des autres rubriques.
- [x] Copier sous les noms habituels après sauvegarde de la livraison précédente et vérifier les SHA256. Ne pas installer sur téléphone réel, publier, taguer ou commiter.


## Compte rendu de réalisation — 6 décembre 2026

- Lots1–4 réalisés. Les10 constats de la revue indépendante (4P1,6P2) ont reçu des corrections et tests de régression ; les sources finales ont été réinspectées par le coordinateur après les limites d’usage des agents.
- Tests finaux : Core1581, Ui92, Server148, Estimator73, total1894. Filtre fonctionnel atelier95tests. Android :16 contrôles historiques,9 de navigation/validation directe,6 de tâches, tous réussis sur l’émulateur isolé.
- APK1.5/code6 et Windows1.5.19 compilés, signature Android inchangée. Payload Windows comparé au package ; fichiers de livraison comparés aux sources par SHA256.
- Livraison habituelle remplacée sous `outputs/android-upgrade/delivery`, ancienne1.4 conservée dans `outputs/backups/android-before-autonomous-1.4`.
- Limites de validation explicites : pas de compte Nextcloud réel configuré, pas de test ARM64 réel. L’éditeur utilise les fiches existantes ; les dossiers historiques sans fiche restent dans Documents. Pas d’ajout de fichiers ou caméras dans ce lot.
- Aucun commit, tag, publication distante, lancement d’une instance PC supplémentaire ou installation sur téléphone réel.
