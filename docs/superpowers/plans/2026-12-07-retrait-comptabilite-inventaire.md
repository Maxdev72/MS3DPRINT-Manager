# Inventaire — retrait de la comptabilité (chantier 5)

Référence : spec `docs/superpowers/specs/2026-12-07-recentrage-pc-telephone-design.md`, section 7 bis. Indy fait foi ; le logiciel ne garde aucune fonction comptable. Les données comptables déjà présentes dans l’atelier sont **conservées, jamais supprimées ni réécrites**.

Relevé fait le 7 décembre 2026 sur `feature/blazor-hybrid` (commit `84b08d6`), par recherche des types comptables (`Core/Purchases`, `Core/Revenues`, `Core/Recognition`, `MobileRevenue`, `ProjectBalance`) dans tous les `*.cs`, `*.razor`, `*.axaml` de `src` et `tests`, puis des mots « achats », « recettes », « encaissement », « OCR », « Indy », « seuil ».

Légende des décisions :

- **Supprimer** : uniquement comptable.
- **Déplacer** : une partie sert hors comptabilité ; elle change de place, le reste est supprimé.
- **Garder — à modifier** : le fichier reste, seules ses lignes comptables partent.
- **Garder** : aucune modification ; listé pour éviter une suppression par erreur (faux positifs de la recherche).

Totaux : **95 à supprimer** (60 sources + 35 tests), **3 à déplacer**, **58 à garder** (24 à modifier, 34 inchangés).

## 1. Projets concernés

| Projet | Rôle | Touché par |
|---|---|---|
| `MS3DPRINT.Manager.Core` | modèles, registres, OCR, échange téléphone | Task 12 |
| `MS3DPRINT.Manager.Services` | `MobileSnapshotPublisher` | Task 12 |
| `MS3DPRINT.Manager.Ui` | pages Blazor livrées | Task 11 |
| `MS3DPRINT.Manager.Windows.Blazor` | hôte livré : enregistrement de l’OCR | Task 11 |
| `MS3DPRINT.Manager.Windows` | `WindowsOcrEngine` | Task 11 |
| `MS3DPRINT.Manager.Desktop` (Avalonia, non livré, compilé pour les tests) | fenêtres comptables | Task 12 |
| `MS3DPRINT.Manager.Windows.App` (non livré, compilé pour les tests) | OCR au démarrage, aperçu PDF | Task 11 (avec `WindowsOcrEngine`) |
| `MS3DPRINT.Manager.Linux` | aucune trace comptable | — |
| `MS3DPRINT.Manager.Server` | utilise la migration portable (voir §6) | indirect |
| `MS3DPRINT.Manager.Android` | restes de l’ancien mode, à garder (voir §8) | aucune tâche |

## 2. Core (`src/MS3DPRINT.Manager.Core`)

| Fichier | Décision | Raison / utilisateurs hors comptabilité |
|---|---|---|
| `Purchases/ExpensePlanStore.cs` | Supprimer | plans de dépenses |
| `Purchases/ExpensePlans.cs` | Supprimer | plans de dépenses |
| `Purchases/ExpenseScheduleImport.cs` | Supprimer | import d’échéancier |
| `Purchases/PurchaseExporter.cs` | Supprimer | export du registre des achats |
| `Purchases/PurchaseJournal.cs` | Supprimer | registre des achats ; seul usage hors compta : validation dans la migration portable (§6, Surprise 2) |
| `Revenues/ActivityThresholds.cs` | Supprimer | seuils de chiffre d’affaires (les taux de cotisation des devis sont ailleurs, dans `WorkshopEstimateSettingsStore`) |
| `Revenues/IndyInvoiceReader.cs` | Supprimer | import des factures Indy |
| `Revenues/InvoiceCatalog.cs` | Supprimer | lecture des factures pour le livre |
| `Revenues/InvoiceReceivables.cs` | Supprimer | suivi des encaissements |
| `Revenues/JournalPointing.cs` | Supprimer | pointage bancaire |
| `Revenues/RevenueInvoiceArchive.cs` | Supprimer | classement des justificatifs (achats, recettes, téléphone) |
| `Revenues/RevenueJournal.cs` | Supprimer | livre des recettes ; même remarque que `PurchaseJournal` |
| `Revenues/RevenueModels.cs` | Supprimer | modèles du livre (`RevenueEntry`…) |
| `Revenues/RevenueExporter.cs` | **Déplacer** | `RevenueHeader` + `RevenueHeaderStore` → `Core/Company/CompanyIdentity.cs` (nom de type libre, ex. `CompanyIdentity`/`CompanyIdentityStore`, **mêmes propriétés JSON, même fichier `.ms3dprint-manager/revenue-header.json`**). Utilisateurs gardés : `Ui/Pages/Settings.razor`, `Ui/Components/Settings/CompanyForm.razor`, `Services/MobileSnapshotPublisher.cs` (nom de l’atelier). Le reste (`RevenueExporter`, CSV/PDF, `Money`) est supprimé. |
| `Revenues/SimplePdfWriter.cs` | **Déplacer** | `SimplePdfWriter` + `PdfLine` → `tests/MS3DPRINT.Manager.Core.Tests/TestSupport/SimplePdfWriter.cs` : seul usage restant = fabrication d’un PDF de test dans `EstimateUiTests.Pdf_preview_lists_every_page_and_finds_text` |
| `Recognition/AmountReader.cs`, `DateReader.cs`, `DocumentReader.cs`, `DocumentReading.cs`, `InvoiceAnalyzer.cs`, `NumberReader.cs`, `OcrLayout.cs`, `PartyReader.cs`, `ReadingSummary.cs`, `TextTools.cs` (10) | Supprimer | lecture des tickets et factures ; seuls autres usages : enregistrement de l’OCR au démarrage et aperçu PDF de l’ancien `Windows.App` (§5) |
| `Mobile/MobileRevenue.cs` | Supprimer | `MobileRevenue`, `MobileRevenueExchange` : recettes saisies sur le téléphone |
| `Mobile/MobileExchange.cs` | Garder — à modifier | **garder** `MobileExchange.FolderName` (« Echanges mobile »), `MobileExchange.ProcessedFolderName` (« Traites »), `MobileInbox.FolderFor` : utilisés par `Mobile/MobileTaskProcessor.cs`, `Mobile/PcSnapshot.cs`, `Ui/Pages/Settings.razor`, `Desktop/MainWindow.Mobile.cs`, et leurs tests. **Supprimer** `MobilePurchase`, `PurchasePrefix`, `BaseName/Serialize/Parse/Validate/ToEntry`, `MobileInboxItem`, `MobileRevenueItem`, `MobileInboxScan`, `MobileInbox.Scan`, `MobileInbox.MarkProcessed` |
| `Projects/ProjectBalance.cs` | Supprimer | bilan financier du projet |
| `Migration/PortableWorkspaceMigrationService.cs` | Garder — à modifier | `ConvertJournals` (l. 148-204) : voir §6 et Surprise 2 ; retirer les `using` Purchases/Revenues |
| `Mobile/PcSnapshot.cs` | Garder | format de l’état PC lu par le téléphone : `SnapshotActivity`, `SnapshotThreshold`, `SnapshotProject.Quoted/Collected/Purchases` restent pour la compatibilité (le téléphone construit encore un `SnapshotActivity` vide dans `AutonomousWorkshopPage.cs`, et `MobilePrinterMonitoringTests` lit un ancien état) |
| `Mobile/MobileTaskProcessor.cs` | Garder | utilise `MobileInbox.FolderFor` et `ProcessedFolderName` |
| `Printers/PrinterStore.cs` | Garder | `PurchasePrice` = prix d’achat de l’imprimante (amortissement des devis) |
| `Estimates/EstimateCalculatorV2.cs`, `EstimateV2Models.cs`, `QuantityPricing.cs` | Garder | `PurchaseCost` = coût de sous-traitance du devis |
| `Tasks/TaskQuickAdd.cs` | Garder | « #Achats » = nom de liste de tâches |
| `Storage/WorkspaceBackupService.cs` | Garder | sauvegarde tout `.ms3dprint-manager`, donc les registres : c’est voulu |
| `Migration/WorkspaceMigrationService.cs`, `Migration/MigrationMetadataAudit.cs` | Garder | audit générique des `.jsonl` (un registre illisible bloque l’export, sans le modifier) |

## 3. Services (`src/MS3DPRINT.Manager.Services`)

| Fichier | Décision | Raison |
|---|---|---|
| `MobileSnapshotPublisher.cs` | Garder — à modifier | retirer journaux, totaux, seuils, `MobileInbox.Scan`, liste des fournisseurs ; publier `SnapshotActivity(year, 0, 0, 0, [douze zéros], 0, [], 0)`, `Suppliers = []`, `Quoted` gardé (devis), `Collected = 0`, `Purchases = 0` ; nom de l’atelier lu par le store d’identité déplacé |
| `Estimates/EstimateForm.cs`, `Estimates/EstimateHelpTexts.cs` | Garder | « Purchase » = achat fournisseur du devis ; « Recettes concernées par ce devis » = rubrique de cotisations du devis, pas le livre |

Aucun enregistrement DI comptable dans Services.

## 4. Ui (`src/MS3DPRINT.Manager.Ui`) — Task 11

| Fichier | Décision | Raison |
|---|---|---|
| `Pages/Purchases.razor` (`@page "/achats"`) | Supprimer | page Achats |
| `Pages/Revenues.razor` (`@page "/recettes"`) | Supprimer | page Recettes |
| `Components/Purchases/ExpensePlanCard.razor`, `ExpensePlanForm.razor`, `PurchaseForm.razor` | Supprimer | uniquement `Purchases.razor` |
| `Components/Revenues/InvoiceBatchForm.razor`, `InvoiceTracking.razor`, `RevenueForm.razor` | Supprimer | uniquement `Revenues.razor` |
| `Components/Settings/ThresholdsForm.razor` | Supprimer | seuils ; déjà référencé nulle part |
| `Components/Projects/ProjectBalanceSection.razor` | Supprimer | bilan du projet ; déjà référencé nulle part |
| `Components/Mobile/PhoneInbox.razor` | Supprimer | import des saisies du téléphone (Achats/Recettes seulement) |
| `Components/PointingBar.razor` | Supprimer | pointage, utilisé seulement par Achats/Recettes |
| `Components/PointToggle.razor` | Supprimer | idem |
| `Platform/DocumentReadingHelper.cs` | Supprimer | OCR des formulaires d’achat/recette |
| `Navigation.cs` | Garder — à modifier | retirer le commentaire l. 27 « Recettes et Achats mis de côté… » ; les routes `achats`/`recettes` ne sont déjà plus dans `Groups` |
| `Pages/Settings.razor` | Garder — à modifier | `@using …Core.Revenues` → nouvel espace ; `RevenueHeader`/`RevenueHeaderStore` → types déplacés ; mots de recherche de la carte `company` (l. 238) : retirer « livre des recettes registre des achats » ; carte `mobile` (l. 84) : retirer « activité » de la liste partagée. Pas de section Seuils dans la page actuelle. |
| `Components/Settings/CompanyForm.razor` | Garder — à modifier | espace de noms et type déplacés ; textes l. 6 et l. 10 (« livre des recettes, registre des achats ») à reformuler (« Identité de l’atelier ») |
| `wwwroot/app.css` | Garder — à modifier | section « Recettes et achats » (l. 461) : retirer `.pointing`, `.batch-row`, `.batch-head`, `.plan-card` (aucun autre utilisateur) ; vérifier `tr.cancelled` et `td.actions-col.nowrap` avant retrait ; **garder** `.phone-row` et tout ce qui suit (recherche, rendu, vignettes) |
| `Pages/Estimates.razor`, `Components/Estimates/EstimatePrice.razor` | Garder | « Coût d’achat total », « Achat fournisseur » = sous-traitance du devis |
| `Pages/Printers.razor`, `Components/Inventory/PrinterForm.razor` | Garder | prix d’achat de l’imprimante (amortissement) |
| `Pages/Documents.razor` | Garder | dossier modèle `08_COMPTABILITE` de l’atelier : documents de l’utilisateur |
| `Pages/Demandes.razor` | Garder | mentionne seulement que les devis sont faits dans Indy |

Le brief de la Task 11 citait `Documents.razor`, `Estimates.razor`, `Printers.razor`, `EstimatePrice.razor`, `PrinterForm.razor` comme à modifier : le relevé montre qu’ils n’ont **rien de comptable**.

Navigation et routes à supprimer : `/achats`, `/recettes` (pages), plus aucune entrée de menu à retirer. Section de Paramètres à retirer : aucune (les seuils n’y sont plus) ; la carte « Mon entreprise » reste.

## 5. Hôtes Windows

| Fichier | Décision | Raison |
|---|---|---|
| `src/MS3DPRINT.Manager.Windows.Blazor/Program.cs` | Garder — à modifier | retirer l. 41-43 (`WindowsOcrEngine`, `DocumentReader.Ocr`, `DocumentReader.Rasterizer`). Aucun enregistrement DI comptable dans `MainWindow.cs` |
| `src/MS3DPRINT.Manager.Windows/WindowsOcrEngine.cs` | Supprimer | contient `WindowsOcrEngine` et `WindowsPdfRasterizer` ; implémentent `IOcrEngine`/`IPdfRasterizer` de `Core/Recognition` ; l’aperçu PDF Blazor ne s’en sert pas |
| `src/MS3DPRINT.Manager.Windows.App/Program.cs` | Garder — à modifier | retirer l. 39-41 (même enregistrement) |
| `src/MS3DPRINT.Manager.Windows.App/DocumentPreviewWindow.cs` | Garder — à modifier | retirer `RecognizeAsync` (l. 409 et suivantes) : OCR des pages scannées dans l’ancien aperçu (Surprise 6) |

## 6. Ancien Desktop (`src/MS3DPRINT.Manager.Desktop`) — Task 12

| Fichier | Décision | Raison |
|---|---|---|
| `DocumentReadingUi.cs` | Supprimer | OCR des formulaires |
| `ExpensePaymentWindow.cs`, `ExpensePlanWindow.cs` | Supprimer | plans de dépenses |
| `InvoicePaymentWindow.cs`, `InvoicePreviewUi.cs`, `InvoiceTrackingWindow.cs` | Supprimer | suivi des factures |
| `JournalPointingControls.cs`, `MainWindow.JournalPointing.cs` | Supprimer | pointage |
| `MainWindow.Purchases.cs`, `MainWindow.Purchases.Schedule.cs` | Supprimer | page Achats |
| `MainWindow.Revenues.cs`, `MainWindow.Revenues.Invoices.cs` | Supprimer | page Recettes (contient aussi `EditRevenueHeader_Click`, `InitializeRevenueDrop`) |
| `MainWindow.Settings.Thresholds.cs` | Supprimer | carte Seuils + `BuildProjectBalanceSection` |
| `MainWindow.Settings.Company.cs` | Supprimer | sa modification passe par `RevenueHeaderWindow` (dans `RevenueEntryWindow.cs`) ; ancien projet, on n’y garde pas de fonction |
| `MobileInboxWindow.cs`, `MobileRevenueInboxWindow.cs` | Supprimer | import des saisies du téléphone |
| `PurchaseEntryWindow.cs`, `RevenueBatchWindow.cs`, `RevenueEntryWindow.cs`, `ThresholdsWindow.cs` | Supprimer | saisies et seuils |
| `MainWindow.axaml` | Garder — à modifier | boutons de menu « Recettes », « Achats » (l. 40-41), panneaux `RevenuesWorkspacePanel`, `PurchasesWorkspacePanel` (l. 350-360) |
| `MainWindow.axaml.cs` | Garder — à modifier | descriptions « Achats »/« Recettes » (l. 459-461) |
| `MainWindow.Navigation.cs` | Garder — à modifier | visibilité et chargement des deux pages (l. 50-51, 66, 167-170) |
| `MainWindow.Folders.cs`, `MainWindow.Presentation.cs`, `MainWindow.Workspace.Design.cs` | Garder — à modifier | listes de panneaux, décoration des deux pages, `InitializeRevenueDrop` |
| `MainWindow.Brand.cs` | Garder — à modifier | icônes « Recettes »/« Achats » |
| `MainWindow.Settings.cs` | Garder — à modifier | appels `BuildThresholdsSettingsCard` (l. 144) et `BuildCompanySettingsCard` |
| `MainWindow.Projects.Overview.cs` | Garder — à modifier | bouton « Enregistrer un encaissement », `BuildProjectBalanceSection`, `RevenueSuggestion` |
| `MainWindow.Mobile.cs` | Garder — à modifier | garder la carte Application mobile et la publication de l’état ; retirer l’import des recettes et le message « saisies à importer » |
| `Styles/Theme.axaml` | Garder — à modifier | style du pointage (l. 285) |
| `Remote/RemoteWorkspaceView.cs` | Garder — à modifier | texte l. 90 citant « achats et recettes du compagnon » |
| `CreatePrinterWindow.cs`, `MainWindow.Printers.cs`, `MainWindow.Estimates.Drafts.cs`, `MainWindow.Estimates.Subcontracting.cs`, `MainWindow.Estimates.V2.cs` | Garder | prix d’achat d’imprimante, sous-traitance et rubrique de cotisations des devis |

## 7. Tests

### À supprimer (35)

- `tests/MS3DPRINT.Manager.Core.Tests/Purchases/` : `ExpensePlansTests.cs`, `PurchaseRegisterTests.cs`, `SupplierInvoiceArchiveTests.cs` (3).
- `tests/MS3DPRINT.Manager.Core.Tests/Revenues/` : les 11 fichiers (`CorrectionTests`, `IndyInvoiceReaderTests`, `InvoiceCatalogTests`, `InvoiceImportDeduplicationTests`, `InvoiceReceivablesTests`, `JournalPointingTests`, `RevenueExporterTests`, `RevenueInvoiceArchiveTests`, `RevenueJournalTests`, `RevenueTotalsTests`, `ThresholdsAndBalanceTests`).
- `tests/MS3DPRINT.Manager.Core.Tests/Recognition/` : les 5 fichiers (`DocumentReaderTests`, `DocumentReadingUiTests`, `InvoiceAnalyzerTests`, `OcrLayoutTests`, `WindowsOcrTests`).
- `tests/MS3DPRINT.Manager.Core.Tests/Estimates/` (classe partielle `EstimateUiTests`, fenêtres Desktop) : `CompanyIdentityUiTests`, `CorrectionUiTests`, `ExpensePlanUiTests`, `InvoiceBatchPreviewUiTests`, `InvoiceBatchUiTests`, `InvoiceImportDeduplicationUiTests`, `InvoiceTrackingUiTests`, `InvoiceTrackingWorkflowUiTests`, `JournalPointingUiTests`, `MixedInvoiceBatchUiTests`, `MobileInboxUiTests`, `MobileRevenueUiTests`, `PurchaseUiTests`, `RevenueUiTests`, `ThresholdAndBalanceUiTests` (15). Les aides `UiRevenue`/`UiPurchase` (dans `RevenueUiTests`/`PurchaseUiTests`) ne servent qu’à ces fichiers.
- `tests/MS3DPRINT.Manager.Core.Tests/Mobile/MobileExchangeTests.cs` : uniquement `MobilePurchase` et `Scan`.

### À déplacer ou adapter

- `Mobile/MobileRevenueAndSnapshotTests.cs` — **Déplacer** : garder `The_pc_snapshot_round_trips_through_the_exchange_folder_and_is_replaced_atomically` et `A_snapshot_from_a_newer_version_or_garbage_is_refused` dans `Mobile/PcSnapshotTests.cs` ; supprimer les 4 autres (le brief Task 12 supprimait le fichier entier).
- `Estimates/EstimateUiTests.cs` (l. 249-250) — à modifier : `SimplePdfWriter`/`PdfLine` pris dans `TestSupport`.
- `IntegratedServerWorkspaceUiTests.cs` (l. 43) — à modifier : naviguer vers une autre page locale que « Achats » (ex. « Imprimantes »).

### À garder sans changement

- `Mobile/MobileTaskChangeTests.cs` (utilise `MobileInbox.FolderFor`), `Mobile/MobilePrinterMonitoringTests.cs` (lit un ancien état avec `Activity`), `Mobile/CompanionStorageTests.cs` (stockage téléphone), `MS3DPRINT.Manager.Ui.Tests/MobileMonitoringSnapshotTests.cs`.
- `MS3DPRINT.Manager.Server.Tests/PortableMigrationTests.cs` (`Journal_paths_are_converted_…`) et `MigrationTests.cs` (cas `broken-jsonl`/`absolute-jsonl`) : ils prouvent que la source n’est pas modifiée ; à garder tant que la conversion reste (§8, Surprise 2).
- Faux positifs : `TaskCoreTests`, `ClientProfileStoreTests`, `WorkspaceProfileEditorTests`, `GlobalSearchServiceTests`, `ProfileSyncTests` (« Achats » = liste de tâches ou service du contact).

### Nouveau test (Task 12)

`tests/MS3DPRINT.Manager.Core.Tests/Workspace/AccountingDataPreservedTests.cs` : l’exemple du brief utilise `purchases/journal.json` et `MigrationInventory().Build(_root)`, qui n’existent pas. Utiliser les fichiers réels de la §8 (`purchases/2026.jsonl`, `revenues/2026.jsonl`, `expense-plans/<guid>.json`, `activity-thresholds.json`, `revenue-header.json`, `purchases/pieces/2026/x.pdf`, `Echanges mobile/achat-….json`, `Echanges mobile/recette-….json`) et les services qui parcourent l’atelier : `WorkspaceBackupService.Create(root, archive, true)`, `WorkspaceMigrationService.Export(root, package)`, `PortableWorkspaceMigrationService.Prepare(...)` (la source doit rester identique), `MobileTaskProcessor.Process()`, `MobileSnapshotPublisher.Publish(root)`, `GlobalSearchService.Search(root, …)`. Le store d’identité déplacé lit `revenue-header.json` sans le réécrire.

## 8. Données de l’atelier — **jamais touchés**

Aucun code restant ne doit supprimer, déplacer ni réécrire ces chemins. Après le retrait, plus rien ne les lit sauf ce qui est indiqué.

| Chemin (relatif à la racine de l’atelier) | Écrit aujourd’hui par | Après le retrait |
|---|---|---|
| `.ms3dprint-manager/purchases/<aaaa>.jsonl` (lignes `entry`, `cancellation`, `correction`, `pointing`) | `PurchaseJournal` (ajout seul, verrou `ProfileMutationLock`) | plus lu ; copié tel quel par la sauvegarde ; migration : §Surprise 2 |
| `.ms3dprint-manager/purchases/pieces/<aaaa>/…` | `RevenueInvoiceArchive.Store(…, "purchases")`, import téléphone | plus lu ; sauvegardé |
| `.ms3dprint-manager/revenues/<aaaa>.jsonl` | `RevenueJournal` | comme les achats |
| `.ms3dprint-manager/revenues/pieces/<aaaa>/…` | `RevenueInvoiceArchive.Store` | plus lu ; sauvegardé |
| `.ms3dprint-manager/expense-plans/<guid>.json` | `ExpensePlanStore` (écriture atomique) | plus lu ; sauvegardé |
| `.ms3dprint-manager/activity-thresholds.json` | `ActivityThresholdStore` | plus lu ; sauvegardé |
| `.ms3dprint-manager/revenue-header.json` | `RevenueHeaderStore` | **toujours lu et écrit** par la carte « Mon entreprise » (store déplacé), même nom, même format |
| `06_FOURNISSEURS/<fournisseur>/04_FACTURES/<aaaa>/…` | `RevenueInvoiceArchive.StorePurchase` | documents ordinaires de l’atelier (explorateur, recherche) ; jamais supprimés automatiquement |
| `<dossier client>/Documents/…` (copies de factures) | `RevenueInvoiceArchive.Store` | documents ordinaires |
| `08_COMPTABILITE/…` (modèle de dossiers) | l’utilisateur | documents ordinaires (page Documents) |
| `Echanges mobile/achat-*.json` + photo, `Echanges mobile/recette-*.json` + photo/PDF | ancien Compagnon | **plus importés ni déplacés** (`MarkProcessed` supprimé) ; restent à leur place |
| `Echanges mobile/Traites/…` | `MobileInbox.MarkProcessed` (anciens imports), `MobileTaskProcessor` (`Traites/Modifications`) | inchangé ; seul le traitement des tâches y écrit encore |

Parcours de l’atelier vérifiés (aucun ne supprime ces fichiers) : `WorkspaceBackupService` (inclut tout `.ms3dprint-manager`, sauf la corbeille si sans documents), `GlobalSearchService` (ignore `.ms3dprint-manager`), `CollectionProfileStore.IsReserved`, synchronisation Nextcloud `Core/Workshop` (clients, projets, tâches seulement), `ManagedFileService`/`EntityManagementService` (leurs propres journaux). `PortableWorkspaceMigrationService` travaille sur une **copie** extraite de l’archive : la source n’est jamais modifiée (prouvé par `PortableMigrationTests`).

Téléphone (stockage local de l’appli, hors atelier) : `compagnon.json` (`History`, `Draft`, `Suppliers`, `DefaultPayment`) et le dossier `outbox/` (saisies jamais envoyées de l’ancien mode) — **jamais touchés** (Surprise 4).

## 9. Téléphone (Android)

Il n’y a plus de saisie comptable dans l’APK (Compagnon 1.7). Ce qu’il reste :

- `Services/LocalStore.cs` : `HistoryItem` (« achat »/« recette »), `EntryDraft`, `LocalData.Suppliers`, `DefaultPayment`, `EnqueueAsync` (n’est plus appelé que par `CompanionStorageTests`), `Remember`. **Garder** : `Save()` réécrit tout `compagnon.json`, donc retirer une propriété de `LocalData` effacerait les anciennes saisies au prochain enregistrement.
- `Services/AppServices.cs` / `MainView.cs` : `LegacyUnsent` compte les saisies jamais envoyées et l’affiche. Garder.
- `CameraCapture.cs` : sert maintenant aux photos de fichiers de l’atelier (`WorkshopFilePicker`) ; le préfixe de nom `ticket-` est un reste cosmétique. Garder.
- `Pages/AutonomousWorkshopPage.cs` : construit un `PcSnapshot` avec un `SnapshotActivity` vide. Garder (format).
- Aucune trace de `MobileRevenue`/`MobileRevenueExchange` côté Android. Ni la Task 11 ni la Task 12 ne touchent Android.

## 10. Vérification finale (Task 12, Step 5)

La recherche `Recette|Achats|chiffre d’affaires|Encaissement` (insensible à la casse) gardera des résultats légitimes : `Core/Tasks/TaskQuickAdd.cs` (« #Achats »), `Ui/Pages/Documents.razor` (`02_FACTURES_ACHATS`), `Services/Estimates/EstimateHelpTexts.cs` et `Desktop/MainWindow.Estimates.V2.cs` (« Recettes concernées par ce devis », rubrique de cotisations), `Core/Mobile/PcSnapshot.cs` (champs du format). Ce ne sont pas des fonctions comptables.

## 11. Surprises et décisions pour l’utilisateur

1. **L’identité d’entreprise ne sert à aucun devis.** Les devis sont faits dans Indy (`Demandes.razor`) ; `RevenueHeader` n’est utilisé hors comptabilité que par la carte « Mon entreprise » des Paramètres et par le nom de l’atelier envoyé au téléphone. Proposition : la garder (déplacée, fichier inchangé). Alternative : retirer aussi la carte (le fichier reste sur le disque).
2. **La migration portable réécrit les chemins des registres** (sur la copie, jamais sur la source) et **bloque la migration si un registre est illisible**, en s’appuyant sur `PurchaseJournal`/`RevenueJournal`. Proposition : garder la conversion des chemins en JSON pur (`JsonNode`), sans les types comptables ni le rechargement du registre. À décider : un ancien registre abîmé doit-il encore bloquer la migration ?
3. **Le dossier « Echanges mobile » reste utile** (tâches, état PC, Paramètres) : seules les parties achats/recettes de `MobileExchange.cs` partent. Les fichiers `achat-*`/`recette-*` qui y attendent ne seront plus jamais importés et restent en place.
4. **Téléphone** : ne pas « nettoyer » `LocalData` — `Save()` effacerait les anciennes saisies non envoyées. Aucune tâche ne touche Android.
5. **Tests utiles dans des fichiers comptables** : deux tests de l’état PC dans `MobileRevenueAndSnapshotTests.cs`, et `SimplePdfWriter` qui fabrique le PDF du test d’aperçu. À déplacer, pas à supprimer. `CompanyIdentityUiTests` (seul test du formulaire d’entreprise, recherche SIRET comprise) part avec la fenêtre Desktop : la Task 11 peut ajouter un test bUnit de `CompanyForm`.
6. **OCR** : en supprimant `WindowsOcrEngine`, l’ancien aperçu PDF de `Windows.App` ne pourra plus chercher du texte dans un PDF scanné. L’appli livrée (Blazor) n’utilise pas l’OCR pour l’aperçu. `ProjectBalanceSection.razor` et `ThresholdsForm.razor` n’étaient déjà plus affichés.
