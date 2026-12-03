# Audit complet : MS3DPRINT Manager

**Date** : 2 décembre 2026
**Mode** : santé du dépôt
**Source** : branche `feature/blazor-hybrid` (v1.5.11, commit adfa4d3)
**Lentilles appliquées** : 10/10
**Lentilles écartées** : aucune

Périmètre : application livrée (Blazor Hybrid : `Ui`, `Services`, `Windows.Blazor`, `Windows`), cœur métier `Core`, `Estimator`, serveur `Server`, tests, scripts et CI. L'ancienne application Avalonia (`Desktop`, `Windows.App`, `Linux`) est examinée seulement pour son poids sur le dépôt.

---

## Verdict global : À APPROUVER AVEC CORRECTIONS

Le logiciel est solide là où les données sont en jeu :
- les écritures passent par un fichier temporaire ;
- les secrets sont protégés par le compte Windows (DPAPI) ;
- le serveur est bien protégé (authentification, anti-CSRF, limite de tentatives) ;
- les suppressions sont confirmées partout.

Les points faibles sont autour du code, pas dedans :
- une release est publiée sans qu'aucun test ne tourne ;
- les pages livrées sont peu testées, alors que 54 fichiers testent l'ancienne interface gelée ;
- une erreur dans une page n'est ni contenue ni accessible à l'utilisateur ;
- la documentation décrit encore l'application Avalonia.

Aucun de ces points ne met les données de l'atelier en danger. Plusieurs augmentent le risque de livrer une régression sans s'en apercevoir, comme « Rendu produit ne fonctionne pas », toujours non reproduit.

## Verdict par lentille

| # | Lentille | Verdict | Critiques | Recommandations |
|---|----------|---------|-----------|-----------------|
| 1 | Design | À approuver avec corrections | 0 | 4 |
| 2 | UX | À approuver avec corrections | 1 | 4 |
| 3 | Frontend (Blazor) | À approuver avec corrections | 0 | 5 |
| 4 | Backend (C#) | À approuver | 0 | 4 |
| 5 | Structure | À approuver avec corrections | 1 | 4 |
| 6 | Mainteneur du dépôt | À approuver avec corrections | 2 | 4 |
| 7 | Mise en production | À approuver avec corrections | 2 | 3 |
| 8 | Expérience développeur | À approuver avec corrections | 1 | 3 |
| 9 | Performance | À approuver avec corrections | 0 | 4 |
| 10 | Accessibilité | À approuver avec corrections | 1 | 3 |

## Points critiques (à corriger)

| # | Problème | Lentille(s) | Fichier(s) | Impact | Correction |
|---|----------|-------------|------------|--------|------------|
| C1 | La release est publiée sans lancer un seul test | Production, Dépôt, DX | `.github/workflows/release-windows.yml` | Une régression part chez l'utilisateur dès qu'un tag est poussé, et les postes la reçoivent en mise à jour | Ajouter `dotnet test` (au moins Core, Ui et Server) avant `dotnet publish` ; échec = pas de release |
| C2 | Une exception dans un composant Blazor tue toute l'interface (bandeau « Une erreur est survenue. Recharger ») sans dire quoi ni où | Production, UX, Frontend | `Windows.Blazor/wwwroot/index.html`, `Ui/Layout/*.razor` (aucun `ErrorBoundary`) | Saisie en cours perdue ; l'utilisateur ne peut rien rapporter de précis (cas « Rendu produit ne fonctionne pas ») | `<ErrorBoundary>` autour de `@Body` avec un message, l'erreur écrite dans `erreurs.log` et un bouton « Copier le détail » ; garder le rechargement en dernier recours |
| C3 | Un test écrit dans le vrai journal d'erreurs de l'utilisateur | Dépôt, Production | `tests/MS3DPRINT.Manager.Core.Tests/Estimates/UnexpectedErrorUiTests.cs` → `%LOCALAPPDATA%\MS3DPRINT Manager\erreurs.log` | Le journal réel contient de fausses erreurs (« fichier verrouillé », « état incohérent »), ce qui brouille tout diagnostic | Rediriger `ErrorLog` vers un dossier temporaire dans les tests (comme `MS3DPRINT_WINDOW_FILE`) |
| C4 | Les pages livrées sont presque sans tests ; 54 fichiers testent l'interface Avalonia qui n'est plus livrée | Structure, Dépôt | `tests/MS3DPRINT.Manager.Ui.Tests` (13 fichiers) contre `Core.Tests/*UiTests.cs` | Projets, Calendrier, Paramètres, Recettes, Achats, Estimations et Surveillance peuvent casser sans qu'un test échoue | Tests bUnit de fumée : chaque page s'affiche sur un atelier de test, plus les règles métier de chaque page ; retirer les tests Avalonia avec l'ancienne app |
| C5 | Le focus clavier est invisible dans les deux champs de recherche | Accessibilité, Design | `Ui/wwwroot/app.css` (`.search`, `.search-box` : `outline: none`, sans `:focus-within`) | Au clavier, on ne voit pas qu'on est dans la recherche (WCAG 2.4.7) | `.search:focus-within, .search-box:focus-within { outline: 2px solid var(--accent); outline-offset: 2px }` |
| C6 | La documentation décrit encore l'application Avalonia | DX, Dépôt | `README.md` (`dotnet run` sur `Windows.App`), `AGENTS.md` (partiels `MainWindow` Avalonia, `ConfirmTrashWindow`) | Toute personne (ou agent) qui suit le README lance et livre la mauvaise application | Mettre à jour README et AGENTS.md pour `Windows.Blazor`, `Dialogs.ConfirmRemoval` et les pages `Ui/Pages` |

## Problèmes transverses

| Problème | Signalé par | Cause | Correction commune |
|----------|-------------|-------|--------------------|
| Code mort Avalonia toujours compilé et testé (26 000 lignes, 54 fichiers de tests, projets Linux) | Structure, Dépôt, DX, Production | La bascule v1.5.0 est faite, mais le lot 4 du plan (suppression de l'ancien code) ne l'est pas | Supprimer `Desktop`, `Windows.App`, `Linux` et leurs tests, après avoir déplacé dans `Services` ce qui sert encore (`VlcCamera` en double de `CameraFeed`) |
| Les erreurs sont invisibles pour l'utilisateur | UX, Production, DX, Backend | `erreurs.log` n'est pas accessible depuis l'app, il n'y a pas d'`ErrorBoundary`, et 35 tâches lancées sans attente perdent leurs exceptions | Un point « Journal d'erreurs » dans Paramètres → Application (ouvrir / copier), plus C2 et `TaskScheduler.UnobservedTaskException` → `ErrorLog` |
| Les pages font tout elles-mêmes (31 `new WorkspaceLocation()`, stores créés dans les pages, processus Blender gardé dans une page) | Structure, Frontend, Performance | Aucune couche de services injectés pour les données d'atelier | Extraire progressivement des services injectés (atelier courant, projets, rendu) en commençant par `RenderStudio` |
| Les rendus redessinent tout | Frontend, Performance | Un message MQTT redessine tout le tableau Surveillance ; `Shown` (Projets) est recalculé environ 10 fois par rendu ; pas de `@key` sur les listes | Redessiner seulement la carte concernée, mettre `Shown` en cache par rendu, ajouter `@key` |
| `render.json` grossit sans limite | Performance, Production | Peintures par triangle (11 Mo) gardées pour des modèles supprimés et réécrites en entier à chaque sauvegarde | Purger les entrées dont le fichier n'existe plus et stocker les peintures à part, compressées |

## Toutes les recommandations

| # | Recommandation | Lentille | Fichier(s) | Correction |
|---|----------------|----------|------------|------------|
| R1 | Le tag v1.5.10 existe sans release | Dépôt, Production | GitHub | Le supprimer ou le documenter dans le CHANGELOG |
| R2 | Pas de branche `main` : les releases partent de `feature/blazor-hybrid` | Dépôt | Git | Créer `main` depuis la branche actuelle et tagger depuis `main` |
| R3 | Fichier parasite `nul` (une capture PNG de 120 Ko) à la racine | Dépôt | `nul` | Le supprimer |
| R4 | Namespaces `MS3DPRINT.Manager.Desktop.*` dans le projet `Services` | Structure, Dépôt | `src/MS3DPRINT.Manager.Services/**` | Renommer en `MS3DPRINT.Manager.Services.*` au moment de supprimer Avalonia |
| R5 | `Run(...)` (ferme le menu, puis lance l'action) recopié dans 6 composants | Dépôt, Frontend | `Clients.razor`, `FileBrowser.razor`… | Un composant `RowMenu` commun |
| R6 | Composants géants | Frontend, Structure | `RenderStudio` (1 196 lignes), `Estimates` (912), `Projects` (841) | Découper par panneau |
| R7 | `Tasks.razor` : `ShouldRender()` appelle `Arrange()` (effet de bord) | Frontend | `Pages/Tasks.razor` | Réorganiser dans le gestionnaire d'événement |
| R8 | Workers Blender sans Job object Windows | Backend, Production | `RenderStudio.razor`, `ProductRenderer.cs` | Rattacher les processus à un Job « kill on close » pour qu'un plantage de l'app ne laisse pas Blender tourner |
| R9 | `BambuHmsTexts` crée un `HttpClient` à chaque appel | Backend, Performance | `Services/Printers/BambuHmsTexts.cs` | Un `HttpClient` statique |
| R10 | `ClientCatalog.ReadLegacyCode` avale toutes les exceptions | Backend | `Core/Clients/ClientCatalog.cs` | Attraper seulement `IOException` / `JsonException` |
| R11 | Contraste des bordures de champ ≈ 1,2:1 | Accessibilité, Design | `app.css` (`--line`) | Une bordure de champ dédiée d'au moins 3:1 (WCAG 1.4.11) |
| R12 | `.ibtn` désactivé sans style | Design | `app.css` | `.ibtn:disabled { opacity: .4; cursor: default }` |
| R13 | `app.css` s'empile en couches de correctifs : `.page`, `.settings-cards` et `.topbar-actions` sont définis 3 fois | Design, Frontend | `app.css` (884 lignes) | Fusionner les doublons et découper en fichiers par page |
| R14 | Rayons de bordure sans échelle (7, 8, 9, 10, 12, 14 px) | Design | `app.css` | Trois jetons `--r-s`, `--r-m`, `--r-l` |
| R15 | Le curseur « Taille » de Surveillance est devenu un maximum, mais son libellé ne le dit pas | UX | `SurveillanceBoard.razor` | « Taille maximale des cartes » |
| R16 | Connexion Google lourde (5 étapes Cloud, jeton de test valable 7 jours) | UX | `Pages/Calendar.razor` | Le dire dans l'aide et prévenir avant l'expiration |
| R17 | Erreurs WebView2 D3D répétées dans `erreurs.log` | Performance, Production | `Program.cs` | Ne plus les journaliser (déjà ignorées), pour garder le journal lisible |
| R18 | Pas de lien d'évitement ni de raccourci vers le contenu | Accessibilité | `Layout/MainLayout.razor` | Lien « Aller au contenu » visible au focus |

---

# Rapports par lentille

---

## 1. Design

**Verdict** : à approuver avec corrections

### Fichiers examinés
| Fichier | Rôle visuel | Risque |
|---------|-------------|--------|
| `Ui/wwwroot/app.css` (884 lignes) | Jetons, coquille, toutes les pages | Moyen : couches de correctifs |
| `Ui/wwwroot/surveillance.css` | Cartes et résumé mural | Faible |
| `Ui/Components/*` | Boutons, tiroirs, dialogues, toasts | Faible |

### Points critiques
Aucun propre à cette lentille. Le focus invisible de la recherche (C5) est partagé avec l'accessibilité.

### Recommandations
R11, R12, R13, R14.

### Conformité au système de design
Les jetons (`--bg`, `--panel`, `--line`, `--text`, `--muted`, `--faint`, `--accent`, `--ok`, `--warn`) sont bien employés, et les deux thèmes sont complets. Les 13 couleurs en dur sont justifiées (caméra, fonds de visionneuse, bandeau d'erreur Blazor). Il manque deux choses :
- une échelle de rayons ;
- une discipline de cascade : une règle plus loin dans le fichier a déjà annulé une media query.

### États visuels
| Élément | Survol | Focus | Actif | Désactivé | Chargement | Vide | Erreur | Sombre |
|---------|--------|-------|-------|-----------|------------|------|--------|--------|
| `.btn` | oui | oui | oui | oui | oui | – | – | oui |
| `.ibtn` | oui | oui | oui | **non** | – | – | – | oui |
| Recherche (barre du haut, listes) | oui | **non** | – | – | – | oui | – | oui |
| Tableaux | oui | oui | – | – | oui | oui | – | oui |
| Cartes Surveillance | – | oui | – | – | oui | oui | oui | oui |
| Toasts | oui | oui | – | – | – | – | oui | oui |

### Détail du verdict
- Fidélité aux jetons : OK
- Couverture des états : réserves (`.ibtn` désactivé, focus de la recherche)
- Thème sombre : OK
- Animations : OK (5 blocs `prefers-reduced-motion`)
- Cohérence visuelle : réserves (rayons, doublons CSS)

---

## 2. UX

**Verdict** : à approuver avec corrections

### Parcours utilisateur
| Étape | État |
|-------|------|
| Ouvrir l'app → Accueil, puis Ctrl K | OK |
| Créer ou modifier un projet, un client, une estimation | OK, brouillons d'estimation conservés |
| Supprimer ou mettre à la corbeille | OK, confirmation explicite, Annuler a le focus |
| Surveillance sur écran séparé | OK, résumé lisible de loin |
| Connecter Google Agenda | À surveiller : 5 étapes Cloud, expiration après 7 jours en mode test |
| Une page plante | **Échec** : bandeau générique, aucune information, saisie perdue (C2) |
| Signaler un problème | **Échec** : pas d'accès au journal d'erreurs depuis l'app |

### Point critique
C2 (erreur non contenue, sans détail).

### Recommandations
R15, R16, accès au journal d'erreurs (problème transverse), et des messages d'erreur qui disent quoi faire. Aujourd'hui on lit « Export impossible : » suivi du message technique brut.

### Cohérence des interactions
Elle est bonne : menus « ⋯ », tiroirs, confirmations et toasts suivent le même modèle partout. Exception : le Calendrier ajoute un tiroir de réglages à lui, alors que les autres connexions vivent dans Paramètres.

### Détail du verdict
- Découvrabilité : OK
- Parcours complets : OK
- Reprise après erreur : réserves
- Retours et état : OK
- Cohérence : OK

---

## 3. Frontend (Blazor / Razor / JS)

**Verdict** : à approuver avec corrections

### Fichiers examinés
| Fichier | Rôle | Risque |
|---------|------|--------|
| `Pages/RenderStudio.razor` (1 196 lignes) | Rendu produit, sessions Blender statiques | Élevé |
| `Pages/Estimates.razor` (912) | Estimations | Moyen |
| `Pages/Projects.razor` (841) | Liste et fiche projet | Moyen |
| `Pages/ModelViewer.razor` (690), `Settings.razor` (624) | Visionneuse, réglages | Moyen |
| `Pages/Tasks.razor` | Réordonnancement | Moyen |
| `wwwroot/ui.js`, `camera.js`, `drop.js` | Interop | Faible |

### Recommandations
R5, R6, R7, `@key` sur les listes dynamiques (lignes de tâches, cartes d'imprimantes), et la mise en cache de `Shown` dans Projets.

### Analyse des rendus
- **Surveillance** : chaque message MQTT d'une imprimante déclenche `PrinterMonitor.Changed`. Le tableau entier se redessine, avec toutes ses cartes. Avec 4 imprimantes qui émettent environ 1 message par seconde, cela fait 4 rendus complets par seconde.
- **Projets** : la propriété `Shown` (filtre puis tri) est réévaluée environ 10 fois par rendu (comptes, pagination, groupes).
- **Tâches** : `ShouldRender()` réorganise la liste, donc un rendu modifie l'état.
- Sans `@key`, Blazor réutilise les éléments DOM par position. Après un réordonnancement, le focus ou une saisie peuvent passer sur la mauvaise ligne.

### Typage
`Nullable` est activé et les avertissements sont traités comme des erreurs (`Directory.Build.props`). Il n'y a ni `async void` ni `#pragma` de complaisance. Seuls points faibles : les retours JS (`IJSRuntime`) ne sont pas typés.

### Détail du verdict
- Architecture des composants : réserves (taille)
- Gestion d'état : réserves (`ShouldRender`, `Shown`)
- Typage : OK
- Performance de rendu : réserves
- Poids des ressources : OK (three.js et polices embarqués)

---

## 4. Backend (C# : Core, Services, Server)

**Verdict** : à approuver

### Fichiers examinés
| Fichier | Rôle | Risque |
|---------|------|--------|
| `Core/Storage/AtomicFile.cs`, stores `*Store.cs` | Persistance | Faible |
| `Services/Agenda/GoogleAgenda.cs` | OAuth et synchronisation | Faible |
| `Services/Printers/*` | MQTT Bambu en lecture seule, caméras | Moyen |
| `Services/Rendering/ProductRenderer.cs` | Processus Blender | Moyen |
| `Server/*` | API distante | Faible |

### Recommandations
R8, R9, R10, et un journal pour `TaskScheduler.UnobservedTaskException`.

### Chemins d'erreur
- Les écritures de fichiers passent par un fichier temporaire puis un remplacement : tâches, modèles, réglages, connexions, Google, rendu. Une coupure en pleine écriture ne corrompt pas le fichier.
- Les exceptions du fil d'interface WPF sont écrites dans `erreurs.log`. Celles de WebView2 sont ignorées volontairement, les autres ferment l'app.
- Les 35 lancements sans attente (`_ = ...`) perdent leurs exceptions. Aucun gestionnaire `UnobservedTaskException` n'est installé.
- `ClientCatalog.ReadLegacyCode` attrape `Exception` et renvoie vide : une vraie panne disque passe pour une absence de code.
- Google : `invalid_grant` efface le jeton et oblige à reconnecter, ce qui est correct.
- Serveur : authentification obligatoire, anti-CSRF, limite de tentatives de connexion, taille de requête plafonnée (8 Ko par défaut), identifiants en Guid. Rien à signaler.

### Cycle de vie des ressources
| Ressource | Créée dans | Libérée dans | En cas d'erreur | Risque |
|-----------|-----------|--------------|-----------------|--------|
| Worker Blender | `RenderStudio` (dictionnaire statique) | Inactif 3 min, ou `Kill(entireProcessTree)` | Plantage de l'app = Blender orphelin | Moyen |
| Écoute TCP OAuth | `GoogleAgenda.ConnectAsync` | `finally` | Délai de 5 min | Faible |
| Connexions MQTT | `PrinterMonitor` | `app.Exit` → `Dispose` | Reconnexion | Faible |
| Minuteries (25) | Services | `Dispose` | – | Faible |
| `HttpClient` HMS | à chaque appel | GC | Épuisement de sockets possible | Faible |

### Détail du verdict
- Gestion des erreurs : réserves (lancements sans attente)
- Concurrence : OK
- Ressources : réserves (Blender)
- Échanges JS ↔ C# : OK
- Fichiers : OK

---

## 5. Structure

**Verdict** : à approuver avec corrections

### Carte des dépendances
```
Estimator ◄──────────────┐
Core ◄── Services ◄── Ui ◄── Windows.Blazor (livré) ──► Windows ──► Core
  ▲        ▲
  │        └── Desktop (Avalonia, gelé) ◄── Windows.App, Linux
  ├── Server, Android
Tests : Ui.Tests ──► Ui
        Core.Tests ──► Core, Desktop, Windows, Windows.App   ⚠ tests attachés à l'app non livrée
        Linux.Tests ──► Linux                                 ⚠ plus de livraison Linux
```
Le sens des dépendances est sain : `Ui` ne dépend pas de WPF, et la plateforme passe par `IDesktop`. Il n'y a pas de cycle.

Deux flèches posent problème :
- `Core.Tests → Windows.App/Desktop` ;
- `Services`, qui porte encore les namespaces `Desktop.*`.

### Point critique
C4 : la couverture de tests suit l'ancienne structure et non l'app livrée.

### Recommandations
R4, R6, la suppression du code Avalonia, et une couche de services injectés pour l'atelier (31 `new WorkspaceLocation()` dans `Ui`).

### Franchissements de frontières
| Franchissement | De → Vers | Propre ? | Remarque |
|----------------|-----------|----------|----------|
| Pages → plateforme | `Ui` → `IDesktop` (WPF) | Oui | Interface injectée |
| Pages → données d'atelier | `Ui` → stores `Core` instanciés dans les pages | Non | Pas de point d'injection, donc pages difficiles à tester (une des causes de C4) |
| Page → processus | `RenderStudio` → Blender | Non | Le cycle de vie des processus vit dans un composant |
| `Services` → `Core` | – | Oui | |
| `Desktop` → `Services` | ancienne → nouvelle | Oui | Temporaire |
| `CameraFeed` / `VlcCamera` | copie | Non | Code dupliqué, signalé par un commentaire `shortcut:` |

### Détail du verdict
- Sens des dépendances : OK
- Couplage : réserves
- Cohésion : réserves (`RenderStudio`)
- Frontières de couches : réserves
- Propagation des changements : réserves (double code Avalonia)

---

## 6. Mainteneur du dépôt

**Verdict** : à approuver avec corrections

### Points critiques
C3 (un test écrit dans le journal réel) et C6 (documentation obsolète).

### Recommandations
R1, R2, R3, R5.

### Conformité aux conventions
| Convention | État | Remarques |
|-----------|------|-----------|
| Emplacement des fichiers | OK | Pages dans `Ui/Pages`, composants par domaine |
| Nommage | Réserves | Namespaces `Desktop.*` dans `Services` |
| Exports | Sans objet | C# |
| Avertissements traités comme des erreurs | OK | `Directory.Build.props` |
| Suppressions d'avertissements | OK | 3 seulement |
| Pas de code mort | **Non** | Avalonia (26 000 lignes), Linux, scripts `publish-linux.sh` |
| Journalisation structurée | OK | `ErrorLog` ; 4 `Console`/`Debug` |
| Fichiers parasites | **Non** | `nul` à la racine, `.claude/` non suivi |
| Documentation à jour | **Non** | README et AGENTS.md (Avalonia) ; DESIGN.md et PRODUCT.md ne parlent pas de Blazor |
| Actions CI épinglées | OK | Épinglées par SHA |
| CHANGELOG | OK | Tenu à chaque version |

### Réutilisation possible
- `Run(...)` recopié dans 6 composants.
- `CameraFeed` et `VlcCamera`.
- `AtomicFile` existe déjà, mais 5 stores refont leur propre « temporaire puis déplacement » : le factoriser.

### Détail du verdict
- Organisation : OK
- Nommage : réserves
- Hygiène : réserves
- Réutilisation : réserves
- Lint : OK

---

## 7. Mise en production

**Verdict** : à approuver avec corrections

### Points critiques
C1 (release sans tests) et C2 (erreur de page non contenue).

### Recommandations
R1, R8, R17.

### Modes de défaillance
| Scénario | Ce qui casse | Impact | Reprise | Traité ? |
|----------|-------------|--------|---------|----------|
| Coupure de courant pendant une sauvegarde | Écriture JSON | Aucun | Fichier temporaire, puis remplacement | Oui |
| Exception dans une page | Toute l'interface Blazor | Saisie perdue | « Recharger » | **Non** |
| Tag poussé avec une régression | Release et mise à jour auto | Tous les postes | Nouvelle version | **Non** (pas de tests en CI) |
| Push de tag ignoré par GitHub (v1.5.10) | Release | Version manquante | Nouveau tag | Partiel |
| Imprimante injoignable | Carte Surveillance | Carte « hors ligne » | Reconnexion | Oui |
| Jeton Google expiré | Synchronisation | Agenda figé | Reconnecter | Oui (message) |
| Plantage de l'app pendant un rendu | Blender | Processus orphelin (CPU) | Manuel | **Non** |
| Atelier sur un disque absent | Lecture | Écran « Atelier indisponible » | Choisir un dossier | Oui |
| Changement d'écran ou mise en veille | Surface D3D WebView2 | Aucun | Ignoré, réaffiché | Oui (journal pollué) |

### Environnement
| Point | Développement | Production | Écart ? |
|-------|--------------|------------|---------|
| Chemins | Variables `MS3DPRINT_*` | `%LOCALAPPDATA%`, atelier choisi | Non |
| Réseau | Imprimantes LAN, Google | Idem | Non |
| Droits | Utilisateur | Utilisateur (Velopack) | Non |
| Signature du code | – | **Absente** (SmartScreen et Avast bloquent) | Oui, connu, en attente du certificat |
| Build | `dotnet build` | CI sans tests | Oui (C1) |

### Détail du verdict
- Parcours complet : OK
- Reprise sur erreur : réserves
- Intégrité des données : OK
- Parité d'environnement : OK
- Observabilité : réserves

---

## 8. Expérience développeur (maintenance du projet)

**Verdict** : à approuver avec corrections

### Point critique
C6 : le README envoie vers `Windows.App` (Avalonia) pour lancer et publier.

### Recommandations
- Un script unique `scripts/test-instance.ps1` qui lance une instance de test isolée (atelier de test, préférences de test, port de débogage). Aujourd'hui, il faut recomposer la procédure à la main.
- Tests complets en environ 5 minutes, dont la majorité pour l'ancienne interface : supprimer Avalonia divise ce temps.
- Des messages d'erreur avec une action à faire.

### Messages d'erreur
| Scénario | Message actuel | Ce qu'il faut | Proposition |
|----------|---------------|---------------|-------------|
| Exception de page | « Une erreur est survenue. Recharger » | Où, quoi, comment signaler | « La page Rendu produit a rencontré une erreur. Le détail est dans le journal. [Copier le détail] [Revenir à l'accueil] » |
| Export | « Export impossible : » + message .NET | Cause, quoi faire | « Export impossible : le fichier est ouvert dans une autre application. Fermez-le puis réessayez. » |
| Mise à jour | « Impossible de vérifier les mises à jour. Vérifiez votre connexion. » | – | OK |
| Atelier | « Impossible de lire l'espace de travail. » | Le chemin | Ajouter le chemin et un bouton « Choisir un autre dossier » |

Au total, 115 messages affichent `ex.Message` brut.

### Parcours développeur
- **Premier lancement** : le README mène à la mauvaise app.
- **Au quotidien** : build rapide, tests longs.
- **Livraison** : bien documentée dans les notes, mais pas dans le dépôt.

### Détail du verdict
- Qualité des erreurs : réserves
- Valeurs par défaut : OK
- Clavier : OK (Ctrl K, Alt+Haut/Bas, Échap)
- Découvrabilité : OK
- Intégration au flux de travail : réserves (CI)

---

## 9. Performance

**Verdict** : à approuver avec corrections

### Recommandations
- Rendus Surveillance ciblés.
- Purge et stockage séparé des peintures de `render.json` (problème transverse).
- R9, R17.

### Budget de ressources
| Ressource | Actuel | Problème ? |
|-----------|--------|------------|
| Rendus Surveillance | 1 rendu complet du tableau par message MQTT | Oui, sur l'écran mural allumé en permanence |
| `render.json` | 9,8 Mo (peintures 11 Mo non compressées), réécrit en entier | Oui |
| Notifications | Plafonnées à 200 | Non |
| Minuteries | 25, toutes libérées | Non |
| Workers Blender | Arrêtés après 3 min d'inactivité | Non, sauf en cas de plantage |
| Démarrage | Connexions MQTT et serveur lancées sans bloquer | Non |

### Chemins chauds
1. Messages MQTT → `Changed` → `StateHasChanged` du tableau entier. C'est le plus fréquent, et il tourne toute la journée sur l'écran séparé.
2. Projets : filtre et tri recalculés à chaque accès à `Shown`.
3. `ms3d.fitCards` : un ResizeObserver et un MutationObserver par tableau, sans souci.

### Détail du verdict
- Mémoire : OK
- Échanges : réserves (Surveillance)
- Entrées-sorties : réserves (`render.json`)
- Démarrage : OK
- Longues sessions : OK

---

## 10. Accessibilité

**Verdict** : à approuver avec corrections

### Point critique
C5 : focus invisible dans les champs de recherche (WCAG 2.4.7).

### Recommandations
- R11 : contraste des bordures de champ (WCAG 1.4.11).
- R18 : lien d'évitement (WCAG 2.4.1).
- Une alternative clavier au glisser-déposer de fichiers : `FileBrowser` a déjà des menus « Déplacer », à vérifier pour la visionneuse et le Rendu produit.

### Parcours clavier
| Étape | Action | Focus attendu | Annonce | Traité ? |
|-------|--------|---------------|---------|----------|
| 1 | Tab depuis le haut | Menu latéral | « Navigation principale » | Oui |
| 2 | Ctrl K | Recherche | Champ de recherche | Oui, mais focus invisible |
| 3 | Ouvrir un tiroir | Premier champ, Tab piégé | Titre du tiroir | Oui |
| 4 | Échap | Retour au déclencheur | – | Oui |
| 5 | Supprimer | Dialogue, focus sur Annuler | Titre et conséquence | Oui |
| 6 | Réordonner une tâche | Alt+Haut/Bas | – | Oui |
| 7 | Toast | Pas de vol du focus | `role=status`, `aria-live=polite` | Oui |

### ARIA
| Élément | Rôle | Libellé | États | Clavier | Remarques |
|---------|------|---------|-------|---------|-----------|
| Boutons icône | button | `aria-label` (11 sur 11) | – | Oui | OK |
| Onglets de filtre | button | Texte | `aria-pressed` | Oui | OK |
| Menu « ⋯ » | menu / menuitem | Oui | – | Oui | OK |
| Liste de tâches | list | – | – | Alt+flèches | OK |
| Toasts | status | – | live polite | – | OK |
| Landmarks | `nav`, `main` | « Navigation principale » | – | – | Pas de lien d'évitement |

### Détail du verdict
- Lecteurs d'écran : OK
- Clavier : OK
- Focus : réserves (recherche)
- Contraste : réserves (bordures ; texte faible ≈ 5,6:1, OK)
- Animations : OK
