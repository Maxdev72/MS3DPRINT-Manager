# Parité Blazor — liste de contrôle

Garde-fou du passage à la v1.5.0 : chaque fonction de la version actuelle (Avalonia) doit exister dans la
nouvelle interface (Blazor, `src/MS3DPRINT.Manager.Ui`) avant la publication. Une page n'est terminée que
lorsque toutes ses lignes sont cochées. Le détail fonction par fonction d'une page est écrit au moment où
elle est reconstruite, en relisant ses fichiers sources ligne à ligne.

Légende : ✅ fait et vérifié · 🔶 partiel · ⬜ à faire

## Socle (lots 0 à 2)

| Fonction | Source actuelle | Blazor | État | Vérification |
|---|---|---|---|---|
| Démarrage : Velopack, une seule instance, attente après « Redémarrer » | `Windows.App/Program.cs` | `Windows.Blazor/Program.cs` | ✅ | lancement manuel |
| Deuxième lancement : ramène la fenêtre ouverte au premier plan | `Program.FocusRunningInstance` | idem | ✅ | relu |
| Lien `ms3dprint://surveillance` (notification restée dans Windows) | `WindowsToast`, `Program` | `Program`, `WpfDesktop.ShowPage` | ✅ | ouvre la page Surveillance |
| Migration des anciens réglages, OCR, lecture PDF, protection DPAPI | `Program` | idem | ✅ | relu |
| Réduire les animations (réglage Windows) | `ClientAreaAnimationsEnabled` | `prefers-reduced-motion` dans `app.css` | ✅ | WebView2 suit le réglage Windows |
| Mises à jour : 10 s après démarrage, toutes les 5 min, au retour sur la fenêtre (≥ 3 min), téléchargement avant la question, « Plus tard » → bouton dans la barre de gauche | `MainWindow.Updates.cs`, `ConfirmUpdateWindow` | `UpdateWatcher.razor`, `Dialogs.ConfirmUpdate` | 🔶 | test bUnit du dialogue ; manque le bouton « Rechercher une mise à jour » des Paramètres et la vérification « opération en cours » |
| Thème clair / sombre gardé entre les sessions, suivi par toutes les fenêtres | `MainWindow.Presentation.cs` | `UiPreferences`, `Shell.razor` | ✅ | test bUnit + essai 2 fenêtres |
| Confirmation corbeille / retrait : Annuler a le focus, Entrée ne valide pas, Échap annule | `ConfirmTrashWindow`, `ConfirmRemovalWindow`, `DialogWindow` | `Dialogs`, `DialogHost.razor`, `ui.js` | ✅ | tests bUnit + essai réel |
| Messages temporaires : 2 au plus, 4,5 s (8 s erreur), pause au survol / focus, pas de doublon, « Détails », action | `MainWindow.Notify` | `Toasts.razor` | ✅ | tests bUnit + essai réel |
| Centre de notifications : 200 dernières, filtres Toutes / Erreurs / Non lues, tout marquer lu, effacer (confirmé), copier les détails | `NotificationCenterWindow` | `NotificationCenter.razor` | ✅ | test bUnit + essai réel |
| Panneau latéral modal (focus gardé, Échap, retour du focus) | `MainWindow.SidePanel.cs` | `Drawer.razor` | ✅ | essai réel |
| Caméras en direct A1/P1 (JPEG) et X1/H2/X2 (RTSP), relance après 15 s sans image | `Printers/VlcCamera.cs`, `PrinterLiveCard` | `CameraFeed`, `camera.js` | ✅ | essai sur A1, H2D, H2S |
| Visionneuse 3D : STL, OBJ, 3MF avec les lecteurs C# | `Viewer/*` | `MeshPacket`, `viewer.js` (three.js) | ✅ | voir la page Visionneuse |
| Fichiers déposés depuis l'Explorateur (vrais chemins) | `FileBrowserView.Drop.cs` | `drop.js`, `IDesktop.FilesDropped`, `FileBrowser` | 🔶 | branché sur l'import ; à essayer à la souris |
| Glisser des fichiers vers l'Explorateur | `FileBrowserView.DragOut.cs` | `drop.js`, `MainWindow.OnMessage` | 🔶 | code en place, à essayer à la souris |
| Page dans sa propre fenêtre (Surveillance) | `MainWindow.Monitoring.Window.cs` | `IDesktop.OpenWindow`, routes `fenetre/…` | ✅ | essai réel |
| Placement des fenêtres gardé | `WindowPlacementStore` | `WindowPlacementFile` (mêmes fichiers) | ✅ | essai |
| Fermer : réduire ou quitter (zone de notification) | `ConfirmCloseWindow`, `MainWindow.axaml.cs` | `CloseChoice`, `NotifyIcon` | ✅ | essai |
| Recherche globale Ctrl K | `MainWindow.Search.cs` | `GlobalSearch` | ✅ | essai |
| Historique de navigation (précédent / suivant) | `MainWindow.Navigation.History.cs` | boutons et Alt+← / Alt+→ | ✅ | |
| Écran de démarrage, atelier indisponible, assistant de première installation | `SplashWindow`, `WorkspaceUnavailableWindow`, `WorkspaceSetupWindow` | `WorkspaceStartup` | ✅ | atelier indisponible essayé ; pas d’écran de démarrage séparé (la fenêtre s’ouvre directement) |
| Tableaux triables à tri mémorisé, menus « ⋯ », pagination | `ListToolbar`, `PagedRows`, `MainWindow.Controls.cs` | `.table`, popover `ms3d.popover`, pages de 50 | 🔶 | fait pour Clients ; repris page par page |
| Champ date, autocomplétion client sans accents | `DateBox`, `ClientPickerWindow` | champ date natif, `ClientSelect`, listes de suggestions | ✅ | |

## Pages (lot 3)

Pour chaque page : fichiers sources à relire et fenêtres associées. Le détail est ajouté à la reconstruction.

| Page | Sources actuelles | Fenêtres associées | État |
|---|---|---|---|
| Accueil | `MainWindow.Dashboard.cs` | — | ✅ chiffres, à reprendre (ouvre la fiche), aujourd’hui, échéances, fiches à compléter, fichiers récents |
| Recherche | `MainWindow.Search.cs`, `Settings.Search.cs` | — | ✅ Ctrl K : pages, clients, projets, fichiers (↑ ↓ Entrée Échap) |
| Tâches | `MainWindow.Tasks.cs`, `Tasks.ProjectSection.cs` | `TaskProjectPicker` | ✅ (détail ci-dessous) |
| Clients | `MainWindow.Clients.cs` | `CreateClientWindow`, `EditClientWindow`, `ChangeClientCodeWindow`, `ClientPickerWindow` | ✅ (détail ci-dessous) |
| Collections | `MainWindow.Collections.cs` | `CreateCollectionWindow`, `EditCollectionWindow` | ✅ sauf « Ouvrir » (Explorateur au lieu du dossier dans l'app, avec la page Dossiers) |
| Projets | `MainWindow.Projects*.cs`, `ProjectFiles.cs`, `Files.*.cs`, `Folders.cs`, `Imports.cs`, `ImportBatch.cs`, `Operations.cs` | `CreateProjectWindow`, `EditProjectWindow`, `DuplicateProjectWindow`, `ProjectDeadlineWindow`, `ProjectTemplateWindow`, `ProjectPriorityPicker`, `FolderPickerWindow`, `FolderBrowserWindow`, `ConfirmMoveWindow`, `ImportNameWindow`, `ImportBatchWindow`, `ConfirmImportSourceWindow`, `ImagePreviewWindow`, `FileBrowserView*` | ✅ sauf « Enregistrer un encaissement » (avec Recettes) et le mode serveur |
| Filaments | `MainWindow.Filaments.cs` | `CreateFilamentWindow`, `FilamentPickerWindow` | ✅ (`FilamentPickerWindow` avec Estimations) |
| Imprimantes | `MainWindow.Printers.cs` | `CreatePrinterWindow` | ✅ |
| Surveillance | `MainWindow.Monitoring*.cs`, `Printers/*` | fenêtre séparée | ✅ (détail ci-dessous) |
| Estimations | `MainWindow.Estimates*.cs` | `WorkshopEstimateWindow`, `QuantityPricingWindow`, `EstimateFieldHelp` | ✅ étapes 1 et 2, brouillons multiples, depuis la visionneuse |
| Recettes | `MainWindow.Revenues*.cs`, `JournalPointing.cs` | `RevenueEntryWindow`, `RevenueBatchWindow`, `InvoicePaymentWindow`, `InvoiceTrackingWindow`, `InvoicePreviewUi`, `JournalPointingControls`, `ThresholdsWindow` | ✅ livre, saisie lue sur facture, correction, annulation, historique, pointage, factures sans recette, suivi et paiements, exports, plafonds, téléphone |
| Achats | `MainWindow.Purchases*.cs` | `PurchaseEntryWindow`, `ExpensePlanWindow`, `ExpensePaymentWindow` | ✅ registre, justificatifs lus, correction, annulation, historique, pointage, exports, échéanciers, téléphone |
| Documents | `MainWindow.Documents.cs`, `DocumentReadingUi` | — | ✅ dossiers de l’entreprise ouverts dans l’app (page Dossiers) |
| Modèles 3D | `MainWindow.ModelSearch.cs`, `ModelSearch/*` | `DownloadDialog` | ✅ choix des sites, recherche ou adresse, navigateur à onglets (profil conservé), téléchargements proposés |
| Visionneuse 3D | `MainWindow.Viewer.cs`, `Viewer/*` | — | ✅ infos, unités, estimation rapide, faisabilité, affichage, orientation, mesures, coupe, parois ; ⬜ durée par le trancheur, plateaux 3MF |
| Rendu produit | `MainWindow.Render.cs`, `Rendering/*` | `RenderResultWindow` | ✅ aperçu Blender à la souris, orientation, matière, ambiance, caméras, rendu final, enregistrement ; ⬜ peinture par zones, dissociation 3MF, planche contact |
| Paramètres | `MainWindow.Settings*.cs`, `Presentation.cs`, `Brand.cs` | `RestoreBackupWindow`, `BrandResourcesWindow`, `ChangelogWindow`, `ConfirmRestartWindow`, `ConfirmHistoryWindow` | ✅ (sauf surlignage des correspondances de recherche) |
| Corbeille | `MainWindow.Trash.cs` | — | ✅ |
| Atelier distant / serveur, migration | `MainWindow.Remote*.cs`, `Migration.cs`, `Remote/*` | — | ✅ mode, connexion, session mémorisée, synchro 10 s des fiches et tâches, migration guidée ; ⬜ clients et projets présents seulement sur le serveur (sans dossier sur ce PC) non listés |
| Mobile (boîtes de réception) | `MainWindow.Mobile.cs` | `MobileInboxWindow`, `MobileRevenueInboxWindow` | ✅ publication de l’état, import des achats et recettes du téléphone, réglages |

## Détail — Tâches (`Pages/Tasks.razor`, `Services/Tasks/TaskSheet.cs`)

| Fonction | État | Vérification |
|---|---|---|
| Ligne d'ajout : aujourd'hui par défaut, projet du filtre, Entrée ajoute, Échap vide, 500 caractères max, messages d'erreur | ✅ | `TaskSheetTests` + essai atelier de test |
| Choix de date : Aujourd'hui, Demain, Dans une semaine, Sans date, autre jour | ✅ | essai |
| Choix du projet : recherche sans accents, derniers utilisés d'abord, tâches restantes, « aucun », Entrée prend le premier | ✅ | `TaskProjectPicker` déplacé tel quel, essai |
| Filtre « Afficher les tâches de… », retour à toutes (bouton, Échap) | ✅ | essai |
| Recherche (Ctrl+F) ; pendant une recherche, projets dépliés et pas de déplacement | ✅ | essai |
| Blocs par projet : nom, client · référence, « n à faire », En retard / Prochaine, repli, clic = ce projet seul | ✅ | essai |
| Projet archivé sans tâche restante retiré de la feuille | ✅ | relu |
| « Archiver le projet » quand tout est fait (Terminé + dossier aux archives) | ✅ | relu, non essayé (déplacerait un dossier) |
| Case à cocher, message « terminée » avec Annuler | ✅ | essai |
| Texte modifiable sur place (Entrée, Échap, sortie du champ) | ✅ | relu |
| Notes dépliables, enregistrées en quittant le champ | ✅ | relu |
| Important (drapeau) | ✅ | relu |
| Menu ⋯ : Notes, Rattacher / Changer de projet…, Supprimer… (confirmation, Annuler a le focus) | ✅ | essai |
| Déplacement à la poignée et ↑ ↓ au clavier | 🔶 | clavier relu ; glisser à essayer à la souris |
| « Terminées » repliée par défaut, compteur | ✅ | essai |
| Ouverture depuis l'Accueil : la tâche est mise en évidence | ✅ | lien `taches?tache=…` |
| Ouverture filtrée sur un projet (`taches?projet=…`) | ✅ | relu |
| Raccourcis N, Ctrl+F, Échap | ✅ | essai Échap |
| Erreur de lecture : message et « Réessayer » | ✅ | relu |

## Détail — Clients (`Pages/Clients.razor`, `Components/Clients/*`)

| Fonction | État | Vérification |
|---|---|---|
| Liste : nom + moyen de contact (e-mail, portable, téléphone), code, type, nombre de projets (« Aucun projet » discret) | ✅ | essai atelier de test |
| Filtres Tous / Professionnels / Particuliers / À compléter, recherche nom ou code | ✅ | essai |
| Tri par colonne, gardé pendant la session ; pages de 50 | ✅ | essai tri |
| États vide / aucun résultat (« Effacer les filtres ») / erreur de lecture (« Réessayer ») | ✅ | relu |
| Nouveau client : professionnel ou particulier, suggestions entreprise et adresse (annuaires publics, après 3 caractères), code attribué affiché, contrôles | ✅ | `ClientFormTests` + essai (particulier) |
| Compléter la fiche d'un client historique | ✅ | relu |
| Fiche client : identité, portable, téléphone, e-mail, adresse, notes, projets avec statut et échéance | ✅ | essai |
| Modifier la fiche (identité, contact principal, adresse, notes) | ✅ | essai |
| Changer le code : aperçu des dossiers renommés, majuscules, contrôle, confirmation | ✅ | essai |
| Menu ⋯ : Ouvrir le dossier, Modifier, Changer le code, Renommer, Déplacer, Corbeille (confirmée, Annuler a le focus) | 🔶 | « Ouvrir le dossier » ouvre l'Explorateur (l'actuel ouvre le dossier dans l'app, à reprendre avec la page Dossiers) ; Déplacer relu |
| « Nouveau projet » depuis la fiche client | ✅ | lien vers Projets |
| Ouvrir un projet depuis la fiche | 🔶 | lien vers la page Projets (encore à reconstruire) |
| Clients du serveur (mode atelier distant) | ⬜ | avec le lot Atelier distant |

## Détail — Collections (`Pages/Collections.razor`, `Components/Collections/CollectionForms.razor`)

| Fonction | État | Vérification |
|---|---|---|
| Liste : nom + description, type (Modèle 3D / Produit / Fournisseur), date de modification, pages de 50 | ✅ | essai atelier de test |
| Filtres Tout / Modèles 3D / Produits / Fournisseurs, état « Rien dans cette catégorie » | ✅ | essai |
| Liste vide : un seul bouton « Nouvelle collection » | ✅ | relu |
| Nouvelle collection : type, nom, aperçu du dossier normalisé, contrôles | ✅ | `CollectionFormTests` + essai |
| Fiche : nom, description, contact, adresse, téléphone, e-mail, site web, notes | ✅ | essai |
| Renommer, Déplacer, Corbeille (confirmée) | ✅ | essai corbeille ; renommer / déplacer relus |
| Ouvrir (clic sur la ligne ou menu) | 🔶 | ouvre l'Explorateur ; l'actuel ouvre le dossier dans l'app |

## Détail — Projets, étape 1 (`Pages/Projects.razor`, `Components/Projects/*`, `Services/Projects/ProjectActions.cs`)

| Fonction | État | Vérification |
|---|---|---|
| Liste : priorité (drapeau, choix au clic), nom + référence, client, statut (choix au clic, Terminé archive le dossier), échéance (« En retard · jj/mm »), créé le, modifier rapide, menu ⋯ | ✅ | essai atelier de test |
| Filtres statut (Tous / À faire / En cours / Terminés / Archivés / À compléter), priorité, recherche ; archivés seulement sous « Archivés » | ✅ | essai |
| Tri par colonne et « Trier par priorité », gardé entre les sessions ; pages de 50 ; compteur « n projets · n archivés » | ✅ | essai |
| Nouveau projet : client cherché sans accents, nom, priorité, échéance | ✅ | `ProjectFormTests` + essai |
| Nouveau projet depuis la fiche client (client imposé) | ✅ | lien `projets?nouveau=…` |
| Modifier la fiche : nom affiché, statut, échéance, priorité, description, notes | ✅ | relu |
| Compléter la fiche d'un projet historique | 🔶 | si le client n'a pas de fiche, message « complétez d'abord la fiche client » au lieu d'ouvrir le formulaire client |
| Menu ⋯ : ouvrir le dossier, modifier, 4 copies (nom, référence, nom + référence, chemin), dupliquer, renommer, déplacer, corbeille (confirmée) | ✅ | essai dupliquer, corbeille ; « Ouvrir le dossier » ouvre l'Explorateur |
| Dupliquer : nom « … — copie », fichiers en option | ✅ | essai + test |
| Déplacer vers un autre client (clients avec fiche) | ✅ | relu |
| Calendrier : mois, jours avec échéances, jour choisi, « À venir », Filtres, Aujourd'hui, mois précédent / suivant | ✅ | essai |
| Calendrier : Planifier / Modifier l'échéance, Retirer l'échéance (confirmé) | ✅ | essai planifier |
| « À planifier » : projets sans échéance | ✅ | essai |
| Fiche projet : statut, priorité, échéance, créé le, description, note enregistrée sur demande | ✅ | essai |
| Fiche projet : tâches ouvertes (8 premières) et « Gérer les tâches du projet » | ✅ | relu |
| Fiche projet : estimations liées | ✅ | liste ; chaque devis s'ouvre dans Estimations (`estimations?devis=`) |
| Fiche projet : « Préparer une estimation » | ✅ | essai : nouveau devis déjà associé au projet |
| Fiche projet : « Enregistrer un encaissement » | ✅ | ouvre Recettes avec client, référence et prix du dernier devis |
| Fiche projet : fichiers à classer (toutes les 10 s, Classer / Ignorer), bilan du projet (estimé, encaissé, reste, achats) | ✅ | bilan vérifié ; classement relu |
| Fiche projet : fichiers | ✅ | voir le détail des fichiers ci-dessous |
| Projets du serveur (atelier distant) | ⬜ | avec le lot Atelier distant |

## Détail — Fichiers d'un projet (`Components/Files/*`, `Services/Files/ImportPlanner.cs`)

| Fonction | État | Vérification |
|---|---|---|
| Fichiers à côté de la fiche ; sous-dossier : fichiers seuls, fil d'Ariane, « Dossier parent » | ✅ | essai atelier de test |
| Dossiers d'abord puis fichiers, format, taille, indication (Aperçu 3D, Afficher le document, Ouvrir dans l'application associée) | ✅ | `FileBrowserTests` |
| Recherche (Échap la vide), filtre par format, Effacer, Actualiser, compteur, pages de 50 | ✅ | test + essai |
| « Tous les fichiers » (tous les sous-dossiers à plat) | ✅ | essai |
| Sélection : case, Ctrl + clic, Maj + clic, Ctrl+A, Échap, F2 (renommer), Suppr (corbeille confirmée) | ✅ | test + essai |
| Barre de sélection : e-mail Thunderbird, Déplacer, Corbeille, Désélectionner ; lot sans arrêt au premier échec, échecs listés dans la notification | ✅ | relu ; la fenêtre « Bilan des fichiers » devient le détail de la notification |
| Menu ⋯ : Ouvrir avec… (fenêtre Windows), Joindre à un e-mail, Renommer, Déplacer, Corbeille (confirmée) | ✅ | relu |
| Nouveau dossier | ✅ | essai |
| Ouvrir : image et PDF dans l'app ; modèle 3D dans la visionneuse ; programmes refusés ; sinon application Windows, puis trancheur, puis « Ouvrir avec » | 🔶 | PDF vérifié (lecteur intégré avec zoom, recherche, impression) ; la reconnaissance de texte des PDF scannés de l'actuel est à reprendre avec Documents |
| Import (bouton ou dépôt) : nom proposé « nom__RÉFÉRENCE », dossier proposé selon le type à la racine du projet, « Garder les noms d'origine », noms vérifiés, aucun écrasement | ✅ | `FileBrowserTests` ; un seul formulaire pour 1 ou n fichiers (l'actuel posait la question fichier par fichier) |
| Import : progression, « Arrêter après ce fichier », bilan dans le centre de notifications | ✅ | test |
| Import : suppression des originaux seulement sur demande, après vérification de la copie (« Conserver les sources » a le focus) | ✅ | test |
| Glisser des fichiers (ou la sélection) vers l'Explorateur | 🔶 | à essayer à la souris |
| Fichiers récemment ouverts (Accueil : 4 puis « Afficher les n », réouvrir, voir le dossier) | 🔶 | essai ; « voir le dossier » ouvre l'Explorateur |
| Miniatures des modèles 3D, grand aperçu au survol | ✅ | miniatures (même cache) ; ⬜ grand aperçu au survol |

## Détail — Filaments et Imprimantes (`Pages/Filaments.razor`, `Pages/Printers.razor`, `Components/Inventory/*`)

| Fonction | État | Vérification |
|---|---|---|
| Filaments : liste (marque · nom, matière + couleur avec pastille, variantes CF/GF/ESD, Abrasif, prix €/kg), recherche, famille, Effacer, pages de 50 | ✅ | essai atelier de test |
| Filaments : fiches illisibles signalées sans bloquer les autres | ✅ | relu |
| Filaments : ajouter / modifier (matières du guide ou personnalisée, couleur, prix, abrasif), corbeille confirmée | ✅ | `InventoryFormTests` + essai |
| Imprimantes : liste (nom, coût horaire, puissance, inactive), compteur actives, fiches illisibles | ✅ | essai |
| Imprimantes : ajouter / modifier (amortissement prix / années / heures ou taux manuel, maintenance, puissance), aperçu du coût horaire | ✅ | `InventoryFormTests` ; enregistrement relu (les connexions sont dans les réglages du PC, pas dans l'atelier de test) |
| Imprimantes : suivi en direct Bambu Lab (IP, numéro de série, code d'accès) gardé sur ce PC, contrôles | ✅ | test |
| Imprimantes : corbeille confirmée | ✅ | relu |

## Détail — Surveillance (`Pages/Surveillance*.razor`, `Components/Printers/*`, `Services/Printers/PrinterMonitor.cs`)

| Fonction | État | Vérification |
|---|---|---|
| Liens d'état démarrés avec l'application, partagés par toutes les fenêtres ; lecture seule, aucune commande envoyée | ✅ | essai A1, H2D, H2S |
| Annonces : impression terminée, en échec, en pause, nouvelle alerte (dans l'app, pas de notification Windows) ; rien au premier état ni au retour en ligne | ✅ | relu |
| Compteurs : Imprimantes, En impression, Hors ligne, Prochaine fin | ✅ | essai |
| Carte v1.0.51 : liseré et halo d'état, en-tête (pastille, nom, alertes, état), caméra bord à bord 16:9 « En direct », trait fin d'accent avec point, coche verte à la fin, Fin prévue / Restant / Couche | ✅ | `PrinterCardTests` + captures |
| Même taille dans tous les états : terminée / hors ligne = panneau à la place des faits, températures et AMS estompés | ✅ | test + mesure (764 px détaillées, 516 px compactes) |
| Températures (deux buses H2D, enceinte « non mesurée » A1/P1, jauge de chauffe), AMS (couleurs des bobines) | ✅ | essai |
| Alertes : liste détaillée (gravité, depuis, texte Bambu, code HMS) | ✅ | essai |
| Détaillées / Compactes, taille des cartes (colonnes selon la largeur), choix gardés et suivis par toutes les fenêtres | ✅ | essai |
| Caméra en plein écran (bouton ou double-clic ; Échap, clic) ; une seule connexion caméra par imprimante, partagée | ✅ | relu |
| Plein écran de la surveillance (bouton, F11, Échap) | 🔶 | code en place, à essayer |
| Fenêtre de surveillance séparée | ✅ | essai |
| Caméras seulement quand une carte est à l'écran | ✅ | les caméras s'arrêtent en quittant la page |
| Placement de la fenêtre séparée gardé | ✅ | surveillance-window.json |

## Détail — Estimations, étape 1 (`Pages/Estimates.razor`, `Components/Estimates/EstimatePrice.razor`, `Services/Estimates/EstimateForm.cs`)

| Fonction | État | Vérification |
|---|---|---|
| Calcul identique à l'actuel (même code déplacé dans `EstimateForm`) | ✅ | les 13 devis V2 de l'atelier de test recalculés au centime près (`EstimateFormTests`) |
| Nom, projet associé, type (impression, modélisation seule, les deux), fabrication sous-traitée (fournisseur, achat, transport) | ✅ | essai |
| Filament (+ nouveau filament), imprimante ou moyenne du parc, quantité, forfait, poids et durée par pièce ou par plateau / commande, pièces par plateau | ✅ | essai |
| Durée en heures + minutes (contrôle), électricité calculée avec la puissance, prix du filament, maintenance, puissance | ✅ | tests + essai |
| Supports et purges, répartition sur plusieurs machines (retrait confirmé) | ✅ | relu |
| Interventions et frais, prestations supplémentaires (retrait confirmé) | ✅ | relu |
| Remise, prix commercial, catégorie de recettes et répartition, résumé des charges et des réglages de l'atelier | ✅ | essai |
| Prix en direct : total, prix unitaire, production, résultat, marge réelle, plancher / conseillé, répartition du coût, détail complet ; récapitulatif du moteur historique | ✅ | essai |
| Devis du moteur historique : prix conservé, « Convertir ce devis en V2 » | ✅ | relu |
| Brouillon gardé pendant la saisie (même format que l'actuel), repris au retour | ✅ | brouillon de l'app actuelle repris |
| Enregistrer (nouveau, mise à jour, copie), le calculateur repart à zéro ; conflit de version signalé | ✅ | essai |
| Devis enregistrés : recherche, 20 puis « Afficher plus », ouvrir, dupliquer (« — copie »), corbeille confirmée, fichiers illisibles signalés | ✅ | essai |
| Import du fichier du trancheur (poids et durée), bouton ou dépôt sur le formulaire | ✅ | `EstimateFormTests` (plateaux, PLA 1,75 mm, 3MF non tranché) ; dépôt à vérifier à la souris |
| Tarifs par quantité (1/5/10/20/50, conserver les remises, copier la grille) | ✅ | `QuantityPricingFormTests` + essai |
| Aide des champs (textes partagés `EstimateHelpTexts`), « Créer un projet » depuis le devis (nom proposé, projet associé) | ✅ | essai |
| « Réglages de l'atelier » | ✅ | Paramètres → Atelier |
| Plusieurs brouillons dans la liste | ✅ | reprendre, supprimer (confirmé) |
| « Préparer une estimation » depuis la fiche projet, ouverture d'une estimation liée | ✅ | essai |
