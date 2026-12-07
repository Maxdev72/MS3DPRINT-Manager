# Surveillance Android — Implementation Plan

> **For agentic workers:** Utiliser `superpowers:executing-plans` pour exécuter ce plan tâche par tâche dans le chat courant. Les cases suivent l’avancement. Aucune délégation n’est demandée ici.

**Goal:** Afficher sur l’APK les états et alertes des imprimantes de l’atelier Nextcloud, puis les images caméra si cette option est retenue.

**Architecture:** Le PC transforme sa surveillance existante en données mobiles sans secrets. L’APK réutilise le dossier d’échange et son cache. Les caméras par images constituent un lot conditionnel ; une vidéo directe ne sera pas simulée par des fichiers Nextcloud.

**Tech Stack:** .NET 10, Core/Services existants, Windows Blazor Hybrid, Android Avalonia 12.1.4, xUnit, bUnit, Avalonia.Headless ; bibliothèques caméra déjà présentes sur le PC uniquement.

**Spec:** `docs/superpowers/specs/2026-12-05-android-printer-monitoring-design.md`.

## Global Constraints

- Conserver l’atelier Nextcloud actuel comme source principale.
- Consultation des imprimantes uniquement ; aucun contrôle de machine.
- Android reste indépendant de Services, WPF et LibVLC.
- Aucun secret de connexion dans les échanges Nextcloud.
- Conserver `PcSnapshot.CurrentVersion = 1`, limite JSON 4 Mio.
- Publication PC toutes les 3 minutes ; lecture Android toutes les 60 secondes seulement sur la page visible.
- Dernière observation de plus de 10 minutes : « Données anciennes ». Date future de plus de 2 minutes : « Horloge à vérifier ».
- Lot caméra conditionnel, partage d’images désactivé par défaut ; aucune vidéo distante promise.
- Ne pas modifier les projets Avalonia PC abandonnés.
- Préserver toutes les modifications non commitées présentes ; pas de commit, installation ou publication automatique.
- Pendant l’exécution, appliquer les compétences de tests et de vérification appropriées. Les commandes ci-dessous partent de la racine du dépôt dans PowerShell ; préparer `outputs` si nécessaire.

## Ordre et livrables

| Lot | Dépendances | Résultat vérifiable |
|---|---|---|
| 1 — Contrat et observations PC | Aucune | Données cohérentes, datées et sans secrets |
| 2 — Publication Nextcloud | 1 | Le fichier mobile contient les machines et alertes |
| 3 — Écran Android | 2 | États consultables et ancienneté visible |
| 4 — Images caméra, conditionnel | 1–3 et choix utilisateur | Image datée, grand affichage et reprise de synchronisation |
| 5 — Validation et livraison | Lots retenus | APK et installeur vérifiés, documentation exacte |

## Lot 1 — Définir les données et figer une observation cohérente

**Fichiers à créer :**
- `src/MS3DPRINT.Manager.Core/Mobile/MobilePrinterMonitoring.cs` : DTO et règle d’ancienneté.
- `tests/MS3DPRINT.Manager.Core.Tests/Mobile/MobilePrinterMonitoringTests.cs`.
- `tests/MS3DPRINT.Manager.Core.Tests/Printers/PrinterMonitorSnapshotTests.cs`.

**Fichiers à modifier :**
- `src/MS3DPRINT.Manager.Core/Mobile/PcSnapshot.cs` : propriétés additives.
- `src/MS3DPRINT.Manager.Services/Printers/PrinterMonitor.cs` : horodatage, verrou de lecture/écriture et capture immuable.

**Interfaces à produire :**

```csharp
// Namespace MS3DPRINT.Manager.Core.Mobile
public sealed record SnapshotPrinterAlert(string Code, string Severity, string Message);
public sealed record SnapshotPrinter(Guid Id, string Name, string Model,
    string ConnectionState, DateTimeOffset? ObservedAt,
    MS3DPRINT.Manager.Core.Printers.BambuStatus? Status,
    IReadOnlyList<SnapshotPrinterAlert> Alerts);

// Propriétés ajoutées à PcSnapshot, absentes dans les anciens fichiers.
public int MonitoringVersion { get; init; }
public IReadOnlyList<SnapshotPrinter>? Printers { get; init; }

public static class MobilePrinterFreshness
{
    // Retourne Unknown, ClockSkew, Stale ou Recent ; ne déduit pas la connexion.
    public static string Evaluate(DateTimeOffset? observedAt, DateTimeOffset now)
        => observedAt is null ? "Unknown"
        : observedAt > now.AddMinutes(2) ? "ClockSkew"
        : now - observedAt.Value > TimeSpan.FromMinutes(10) ? "Stale" : "Recent";
}

// Ajout au PrinterMonitor existant.
public IReadOnlyList<SnapshotPrinter> CaptureMobileSnapshot(string workspaceRoot);
```

- [x] Écrire d’abord les tests de round-trip, lecture d’un ancien JSON sans bloc, limite 4 Mio, valeurs nulles et dates. Exemple de test de frontière :

```csharp
[Fact]
public void Publishing_again_does_not_make_an_old_observation_recent()
{
    var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    Assert.Equal("Stale", MobilePrinterFreshness.Evaluate(now.AddMinutes(-11), now));
    Assert.Equal("Recent", MobilePrinterFreshness.Evaluate(now.AddMinutes(-10), now));
    Assert.Equal("ClockSkew", MobilePrinterFreshness.Evaluate(now.AddMinutes(3), now));
    Assert.Equal("Unknown", MobilePrinterFreshness.Evaluate(null, now));
}
```

- [x] Exécuter `dotnet test tests/MS3DPRINT.Manager.Core.Tests --filter FullyQualifiedName~MobilePrinterMonitoring '-bl:outputs/monitoring-contract-red-{}.binlog'` et constater l’échec attendu avant ajout du contrat.
- [x] Ajouter les types ci-dessus. Dans le moniteur, figer statut/date sous le même verrou ; cloner les listes Alerts/Trays. Déclencher les événements après libération du verrou. Conserver une représentation des profils actifs même sans connexion ; aucune ouverture réseau supplémentaire dans `CaptureMobileSnapshot()`.
- [x] Capturer `ObservedAt` seulement lorsqu’un statut est effectivement reçu, avec une horloge injectable `TimeProvider` optionnelle. Une déconnexion conserve la date et les dernières valeurs avec `ConnectionState = "Offline"`. Une reconnexion attend un nouveau statut avant de repasser à Online. Changement de connexion : remettre l’observation à zéro.
- [x] Traduire les HMS avec `BambuHmsCatalog.Describe` et `BambuHmsTexts.Current` sur le PC ; code et sévérité restent disponibles si le catalogue manque. Utiliser uniquement les codes d’erreur prévus dans la spécification.
- [x] Tester hors ligne après impression, sans configuration, erreur de lecture et lectures concurrentes. Utiliser la méthode interne `Update(WatchedPrinter watched, BambuStatus? status, string? offline)` appelée par le transport et les tests pour exercer le même traitement sans imprimante réelle. Ignorer les callbacks d’une connexion retirée ; vérifier qu’ils ne contaminent pas sa remplaçante.
- [x] Vérifier le contrat exporté contre les propriétés interdites `Host`, `Serial`, `AccessCode`, `Connection` et des valeurs secrètes sentinelles. Ne pas se limiter à rechercher une chaîne dans un test vide.
- [x] Relancer les deux classes de tests ; résultat attendu : tous les cas ci-dessus passent, surveillance PC inchangée.

## Lot 2 — Publier sans changer le rythme de synchronisation

**Modifier :**
- `src/MS3DPRINT.Manager.Ui/Platform/MobilePublisher.cs`.
- `src/MS3DPRINT.Manager.Windows.Blazor/MainWindow.cs` seulement si l’injection existante doit être complétée.
- **Créer :** `tests/MS3DPRINT.Manager.Ui.Tests/MobileMonitoringSnapshotTests.cs`.

**Consomme :** `PrinterMonitor.CaptureMobileSnapshot(string workspaceRoot)` et `PcSnapshot` du lot 1. **Produit :** le même `etat-pc.json`, enrichi sans casser les tâches ni les demandes.

- [x] Ajouter un point d’injection `Func<string, Task<IReadOnlyList<SnapshotPrinter>>>? capturePrinters` optionnel dans `MobilePublisher`, branché sur le singleton existant par la fabrique DI. Ne pas créer un second moniteur.
- [x] Écrire un test avec une imprimante fictive en pause et une alerte HMS ; publier dans un atelier temporaire marqué, lire `PcSnapshotFile.Read(root)` et vérifier `MonitoringVersion == 1`, l’identifiant et la vraie date d’observation. Cas négatif : partage désactivé, aucun fichier écrit et aucun appel au fournisseur.
- [x] Lancer `dotnet test tests/MS3DPRINT.Manager.Ui.Tests --filter FullyQualifiedName~MobileMonitoringSnapshot '-bl:outputs/monitoring-publish-red-{}.binlog'` ; constater l’échec avant branchement.
- [x] Enrichir le snapshot dans le cycle existant :

```csharp
snapshot = snapshot with
{
    MonitoringVersion = 1,
    Printers = capturePrinters is null ? [] : await capturePrinters(root)
};
```

- [x] En cas d’échec de capture, publier les autres rubriques avec `MonitoringVersion = 1`, `MonitoringProblem = "ReadError"`, `Printers = null` et une erreur PC explicite ; ne pas republier un bloc précédent comme observation nouvelle. Garder l’écriture atomique et le dernier fichier valide en cas de dépassement de taille.
- [x] Tester le traitement des tâches mobile toujours appliqué et reçu, les demandes conservées et le mode serveur sans publication. Relancer la classe de tests : réussite attendue.

## Lot 3 — Ajouter l’écran Surveillance à l’APK

**Créer :**
- `src/MS3DPRINT.Manager.Android/Pages/MonitoringPage.cs`.
- `tests/MS3DPRINT.Manager.Core.Tests/Mobile/AndroidMonitoringPageTests.cs`.

**Modifier :**
- `src/MS3DPRINT.Manager.Android/MainView.cs` : entrée Plus et accès Atelier, retour et visibilité.
- `src/MS3DPRINT.Manager.Android/MainActivity.cs` : arrêt au passage en arrière-plan.
- `tests/MS3DPRINT.Manager.Core.Tests/MS3DPRINT.Manager.Core.Tests.csproj` : liens source de la page pour tests headless.

**Interfaces :**

```csharp
// Namespace MS3DPRINT.Manager.Companion.Pages ; présentation indépendante du stockage Android.
public sealed class MonitoringPage : Avalonia.Controls.UserControl
{
    public MonitoringPage(Func<PcSnapshot?> readSnapshot,
        Func<string?> readProblem, Func<Task<string>> refresh,
        TimeProvider? clock = null);
    public void Refresh();
    public void SetActive(bool active);
}
```

- [x] Écrire des tests Avalonia.Headless avec `HeadlessUnitTestSession` et `session.Dispatch<T>` retournant `true`, comme les tests TaskEditor existants. Vérifier les textes d’une imprimante RUNNING à 42 %, une pause/alerte, l’absence de températures, un snapshot ancien et un ancien PC sans capacité.
- [x] Lancer `dotnet test tests/MS3DPRINT.Manager.Core.Tests --filter FullyQualifiedName~AndroidMonitoringPage '-bl:outputs/monitoring-ui-red-{}.binlog'` et constater l’échec avant création de la page.
- [x] Construire les cartes avec `Ui/Ui.cs`, `Pal` et composants Avalonia existants. Fournir des identifiants d’automatisation stables : `MobileMonitoringPage`, `MobileMonitoringRefresh`, `MobilePrinter_<id:N>`. Afficher la progression avec texte ; la couleur ne porte jamais seule une information.
- [x] Brancher `readSnapshot` sur `AppServices.Current.Snapshot`, `readProblem` sur `SnapshotProblem`, `refresh` sur `RefreshSnapshotAsync`. Rafraîchir le rendu via `Dispatcher.UIThread` lors de `Changed`.
- [x] `SetActive(true)` déclenche une lecture puis un `DispatcherTimer` de 60 secondes ; `false` l’arrête. Sérialiser les appels de la page via `SemaphoreSlim.WaitAsync(0)` avec libération en `finally`. Les lectures globales attendent le sémaphore pour ne pas perdre une actualisation après changement de dossier. Après attente, revérifier la visibilité. Le retour depuis l’arrière-plan utilise aussi le chemin existant de rafraîchissement, sans doubles requêtes.
- [x] Ajouter `MainView.Suspended()` et l’appeler depuis `MainActivity.OnPause()` ; ne pas perturber les formulaires, la capture photo ni les intentions de partage. Appeler `SetActive(false)` lors de chaque navigation hors de Surveillance.
- [x] Tester timer arrêté en arrière-plan, absence de rafraîchissements simultanés et panne conservant la carte précédente avec avertissement. Relancer les tests du lot et les tests TaskEditor.

## Lot 4 — Images caméra via Nextcloud, uniquement si retenues

**Ce lot est conditionnel.** Il décrit des images fixes datées. Si l’utilisateur choisit uniquement la vidéo directe, ne pas l’exécuter et rédiger un plan dédié LAN/VPN, stockage des accès Android et lecteur vidéo après validation du mode réseau.

**Créer :**
- `src/MS3DPRINT.Manager.Core/Mobile/MobileCameraImage.cs` : contrat, validation de nom/empreinte/taille.
- `src/MS3DPRINT.Manager.Services/Printers/MobileCameraPublisher.cs` : capture bornée et fichiers atomiques.
- `src/MS3DPRINT.Manager.Android/Services/MobileCameraCache.cs` : cache isolé par atelier, lecture vérifiée.
- `tests/MS3DPRINT.Manager.Core.Tests/Mobile/MobileCameraImageTests.cs`.
- `tests/MS3DPRINT.Manager.Ui.Tests/MobileCameraPublisherTests.cs`.

**Modifier :** `src/MS3DPRINT.Manager.Services/Printers/CameraFeed.cs`, `src/MS3DPRINT.Manager.Core/Mobile/PcSnapshot.cs`, `src/MS3DPRINT.Manager.Core/Mobile/MobileSettings.cs`, `src/MS3DPRINT.Manager.Ui/Pages/Settings.razor`, `src/MS3DPRINT.Manager.Ui/Platform/MobilePublisher.cs`, `src/MS3DPRINT.Manager.Android/Services/ExchangeFolder.cs`, `src/MS3DPRINT.Manager.Android/Pages/MonitoringPage.cs` et `src/MS3DPRINT.Manager.Android/MainView.cs`.

**Interfaces :**

```csharp
// Core.Mobile ; propriété optionnelle IReadOnlyList<SnapshotCameraImage>? CameraImages sur PcSnapshot.
public sealed record SnapshotCameraImage(Guid PrinterId, string FileName,
    string Sha256, int Length, DateTimeOffset CapturedAt);
public static class MobileCameraImage
{
    public static string FileName(Guid workspaceId, Guid printerId, string sha256);
    public static void Validate(Guid workspaceId, SnapshotCameraImage image,
        ReadOnlySpan<byte> content); // IOException si nom, taille, hash ou en-tête JPEG invalide.
}
// Services : capture atomique des octets et de leur date, pas une date calculée au téléchargement.
public sealed record CameraFrame(byte[] Jpeg, DateTimeOffset ReceivedAt);
// Méthode ajoutée à CameraFeed :
public Task<CameraFrame?> CaptureAsync(TimeSpan timeout, CancellationToken cancellationToken);
```

- [ ] Tester avant réalisation : `../`, nom d’un autre atelier, contenu tronqué, empreinte différente, taille > 1 Mio, image valide et date préservée. Nom exact : `camera-{workspaceId:N}-{printerId:N}-{sha256.ToLowerInvariant()}.jpg`, SHA256 de 64 caractères hexadécimaux. Refuser toute autre forme.
- [ ] Tester une caméra simulée qui ne répond jamais : publication bornée, libération du hub exactement une fois et autres données publiées. Tester le partage désactivé avec un fournisseur qui lève si appelé. Capturer l’interface de test par délégué `Func<Guid, CancellationToken, Task<CameraFrame?>>`, sans charger VLC en test.
- [ ] Lancer les deux classes avant code et constater les échecs attendus, avec `dotnet test` et un binlog distinct par projet.
- [ ] Implémenter `CaptureAsync` avec une date stockée au moment de réception/décodage et un accès verrouillé. Attendre une nouvelle image au plus 8 secondes ; ne pas dater une image conservée à l’heure actuelle. Arrêt/annulation libèrent les attentes. Conserver le fonctionnement actuel `NextAsync` des cartes PC.
- [ ] Publier séquentiellement, au plus 8 caméras et budget global de 20 secondes par cycle. Au-delà, faire tourner la sélection entre cycles ; indiquer l’absence d’image récente. Les statuts ne dépendent jamais du succès de capture. Redimensionner en conservant les proportions, encoder via SkiaSharp déjà installé ; si > 1 Mio après réduction, omettre l’image et conserver la précédente datée.
- [ ] Ajouter `MobileCameraPublisher.PublishAsync(root, workspaceId, printers, cancellationToken)` retournant `IReadOnlyList<SnapshotCameraImage>`. Acquérir via `CameraHub`, libérer dans `finally`, écrire par fichier temporaire puis déplacement atomique sous `WorkspacePathSafety`. Ne pas démarrer de serveur ou de transport Android.
- [ ] Ajouter le réglage `PublishCameraImages` à `MobileSettings`, valeur initiale false. Publier les images avant le JSON ; n’ajouter leurs références que si elles ont été écrites avec succès. Appliquer la rétention décrite dans la spécification sous le même verrou de publication.
- [ ] Ajouter une surcharge bornée `ExchangeFolder.ReadAsync(string name, int maximumBytes)` et garder `ReadAsync(string name)` à 32 Mio pour les usages actuels. La lecture caméra utilise 1 Mio, valide avant décodage et refuse les dimensions > 1280 × 720. Aucun fichier manquant ou corrompu ne remplace un cache valide.
- [ ] Implémenter `MobileCameraCache.LoadAsync(Guid workspaceId, SnapshotCameraImage image, CancellationToken token)` retournant `byte[]?`, avec lecteur injectable `Func<string, int, Task<byte[]?>>`. Clé atelier/imprimante, écritures atomiques, cache total 32 Mio ; vérifier la référence encore courante avant affichage après une attente. Décharger et disposer les bitmaps à la fermeture de page.
- [ ] Ajouter miniature et ouverture agrandie dans Surveillance, avec date de capture et bouton Retour. Afficher « Image en cours de synchronisation », « Image ancienne » ou « Caméra indisponible » selon le cas. Le retour Android ferme d’abord l’image. Une seule image décodée par imprimante visible.
- [ ] Relancer les tests contrat/publication ; étendre les tests headless à image absente, périmée, corrompue, changement d’atelier et sortie de l’image agrandie. Essayer une famille JPEG et une famille RTSP réelles si disponibles ; documenter les modèles non testés.

## Lot 5 — Valider les lots retenus et préparer la livraison

**Modifier :** `tools/android/etat-pc-exemple.json`, `tools/android/smoke.py`, `docs/application-compagnon-android.md`, `CHANGELOG.md` et les deux fichiers projet de version lors de la livraison uniquement. **Créer :** `tools/android/monitoring_smoke.py`, réutilisant les garde-fous de l’émulateur existant.

- [x] Préparer un atelier fictif avec imprimante à 42 %, imprimante hors ligne, alerte HMS et dates anciennes ; ajouter les fichiers caméra seulement si le lot 4 est retenu. Aucun nom, code ou image réels dans les fixtures.
- [x] Exécuter les suites concernées puis les suites complètes Core, Ui, Server et Estimator, chacune avec un binlog distinct. Les comptes des tests de la livraison précédente sont des références historiques, pas une validation de cette modification.
- [x] Construire l’APK ARM64 et x86_64 : `dotnet build src/MS3DPRINT.Manager.Android -c Release '-bl:outputs/android-monitoring-build-{}.binlog'`. Vérifier signature et package réellement produit avant copie.
- [x] Exécuter les smoke tests sur `emulator-5580` isolé, sans téléphone réel : navigation Plus → Surveillance, détails, actualisation, mode hors ligne, reprise, dates, ancienne version PC et retour Android. Rejouer les tests des tâches pour vérifier l’absence de régression.
- [ ] Sur téléphone ARM64 : vérifier lisibilité à petite largeur, rotation, retour au premier plan et comportement du fournisseur Nextcloud. Pour les images, vérifier image avant/après JSON, connexion caméra simultanée avec le PC et absence de secret exporté. Si le matériel est absent, marquer cette validation non effectuée dans le compte rendu.
- [x] Si une livraison est demandée, réserver les versions encore disponibles (proposition APK 1.4/code 5, PC 1.5.18), publier localement Windows et générer l’installeur selon `AGENTS.md`. Remplacer les fichiers habituels `MS3DPRINT Compagnon.apk` et `MS3DPRINTManager-win-Setup.exe` dans le dossier de livraison existant après vérification des empreintes SHA256.
- [x] Documentation finale : dire explicitement PC ouvert, délai de publication + Nextcloud, images fixes éventuelles, absence de notification instantanée et modèles réellement essayés. Ne pas annoncer la vidéo en direct comme livrée. Ne rien installer ni publier sur GitHub sans demande.

## Auto-relecture du plan

- La conception couvre consultation, horodatage, confidentialité, compatibilité, cache, cycles Android et validation ; les lots 1 à 5 les prennent en charge.
- Le choix caméra reste visible et conditionne le lot 4. La vidéo directe possède une frontière explicite plutôt qu’un engagement de compatibilité non vérifié.
- Versions locales réalisées après accord de lancement : APK 1.4/code 5 et Windows 1.5.18. Aucune publication GitHub.
- Réalisation des lots 1 à 3 le 5 décembre 2026 : 1 504 tests Core, 90 tests Ui, 148 tests Server et 73 tests Estimator réussis. APK 1.4/code 5 et installeur Windows 1.5.18 compilés. Validation Android et livraison détaillées dans `outputs/android-upgrade/delivery/validation.json`.


## Adaptations issues de la réalisation

- La capture demande explicitement la racine d’atelier pour refuser une observation provenant d’un autre atelier. La fabrique DI rafraîchit l’inventaire du moniteur existant avant capture ; elle ne crée pas une deuxième connexion.
- `MonitoringProblem = "ReadError"` distingue une erreur de capture d’un ancien PC sans capacité. Une lecture partielle de l’inventaire conserve les connexions PC mais interdit la publication d’une fausse liste complète.
- Le cache Android est associé à l’empreinte du signet du dossier. Un changement de sélection invalide immédiatement la vue précédente ; une génération de sélection empêche une ancienne lecture en cours d’être enregistrée sous le nouveau dossier. Le signet est obtenu avant de rendre la nouvelle sélection visible.
- Les caméras restent conditionnelles : leur mode n’a pas été choisi. Aucun code caméra ni notification en arrière-plan n’a été ajouté.
- Relecture indépendante du code effectuée ; deux problèmes d’inventaire/cache et une fenêtre de changement de sélection corrigés, puis relus sans autre anomalie majeure relevée. Aucun commit ni publication distante.

Validation Android finale : 11 contrôles de surveillance, 2 de changement de dossier, 6 de tâches et inspection aux résolutions 1080 × 2400 et 720 × 1280. Livraison locale remplacée après égalité des empreintes SHA256 ; version précédente conservée dans `outputs/backups/android-before-monitoring-1.3`. Matériel réel non testé.
