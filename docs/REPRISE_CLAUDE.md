# MS3DPRINT Manager — point de reprise pour Claude

État transmis le **7 décembre 2026**, branche **`feature/blazor-hybrid`**. Objectif utilisateur : **avoir son atelier dans la poche**, conserver l’atelier Nextcloud existant et travailler sur téléphone sans devoir laisser le PC ouvert pour les fonctions prises en charge.

## État livré localement

- Android **1.7**, versionCode **9** (onglets Projets · Tâches · Clients · Documents, connexion par identifiant et mot de passe Nextcloud ; APK Release signé vérifié sur l’émulateur le 7 décembre 2026, onglets non testés sans atelier connecté), application `fr.ms3dprint.compagnon`, Android 8/API26 minimum, ARM64 et x86_64.
- Windows **1.5.19**, application Blazor Hybrid WPF/WebView2.
- Sources et tests publiés pour reprendre le développement. Aucun tag, GitHub Release ou déploiement Play Store n’est inclus dans cette publication de branche.
- Les binaires, journaux de build, sauvegardes et résultats locaux restent sous `outputs/`, ignoré par Git. Dernière livraison locale : `outputs/android-upgrade/delivery/MS3DPRINT Compagnon.apk` et `MS3DPRINTManager-win-Setup.exe`, avec INSTALLATION.txt et validation.json.
- La signature APK est encore celle de débogage utilisée pour les installations directes précédentes. Préparer une stratégie de signature de production avant diffusion large, en tenant compte des mises à jour des installations existantes.

## Fonctions Android actuelles

### Connexion directe à Nextcloud

Dans Plus → Connexion directe Nextcloud, un assistant (7 décembre 2026, `Core/Workshop/NextcloudLoginFlow.cs`) demande seulement l’adresse du Nextcloud, fait valider l’accès dans le navigateur (Login Flow v2 : Nextcloud crée le mot de passe d’application), retrouve l’identifiant de compte WebDAV, puis fait choisir le dossier de l’atelier (reconnu s’il contient `.ms3dprint-manager` ou `01_CLIENTS`). Non validé contre un vrai Nextcloud. La saisie manuelle reste disponible : adresse **HTTPS WebDAV du dossier racine de l’atelier**, identifiant et mot de passe d’application. Les accès sont chiffrés dans le stockage privé Android avec Keystore ; aucun secret dans l’atelier partagé. Le compte réel de l’utilisateur n’a pas été configuré par l’agent.

Mon atelier autonome contient Clients, Projets, Tâches et Documents. Après connexion, les onglets Atelier/Projets pointent vers ces données. Création/modification clients et projets, tâches/sous-tâches et achèvement sont disponibles. Les chemins, UUID, codes et références des fiches existantes ne sont pas modifiables dans ce lot. Pas de suppression client/projet.

Documents parcourt les fichiers existants de l’atelier et ouvre/télécharge une copie jusqu’à 32 Mio. Le cache sert hors ligne après téléchargement. Fiche projet → Photographier / Ajouter des fichiers (7 décembre 2026) : le fichier est d’abord gardé dans le stockage privé du téléphone (`uploads/`), puis envoyé à la synchronisation dans `06_PHOTOS_RENDUS` (images) ou `02_FICHIERS_CLIENT` (autres), 32 Mio maximum, sans jamais écraser (« nom (2) ») ; une copie identique déjà présente compte comme envoyée. Pour un projet créé sur le téléphone, le fichier attend que le PC ait créé le dossier et publié la fiche. Pas encore : retirer un fichier en attente, ajout depuis le menu Partager Android ou l’onglet Documents ; une photo récupérée après fermeture de l’application par Android part vers la saisie d’achat. Non validé sur émulateur ni téléphone. Les dossiers historiques sans fiche sont parcourables, sans création automatique de profils.

### Fonctions historiques conservées

Le dossier Echanges mobile sert encore aux saisies achats/recettes avec tickets/PDF et reconnaissance, à la copie PC des projets/contacts/demandes/calendrier/activité, aux tâches de cette copie et à la surveillance différée des imprimantes. Le PC propose l’import des achats/recettes pour confirmation.

Surveillance : états, progression, couches, temps restant, températures et alertes HMS publiés par le PC toutes les trois minutes, puis délai Nextcloud. L’APK affiche l’ancienneté et conserve la dernière observation. **Pas de caméra Android, surveillance directe des imprimantes, ni notification instantanée en arrière-plan.**

Plus → Calendrier et demandes (copie PC) conserve l’accès historique. L’accès Serveur est une connexion séparée et ne doit pas devenir la source principale à la place du Nextcloud choisi par l’utilisateur.

## Architecture à préserver

- Les données PC existantes restent sous `.ms3dprint-manager/clients`, `projects`, `tasks`. Leur identité d’atelier est `mobile-workspace-id.txt`.
- **Android ne remplace pas directement ces fiches canoniques.** Les verrous de fichiers locaux PC ne sont pas des verrous distribués Nextcloud.
- Le téléphone lit les fiches et le journal partagé `.ms3dprint-manager/mobile-workshop/changes/{id:N}.json`, puis en produit une projection de travail. Cette projection permet de continuer PC éteint ; un autre téléphone peut lire les changements synchronisés.
- Chaque intention est persistée atomiquement avant réseau, envoyée par création immuable et vérifiée à la relecture. Le hash de contenu ignore seulement UpdatedAt ; les changements successifs ont ParentId.
- Le PC reprend le journal à sa prochaine ouverture/cycle mobile, compare le contenu de départ et publie des reçus immuables. Il crée alors les dossiers des nouveaux clients/projets. Une divergence PC garde la proposition mobile en conflit.
- Les reçus partagés existants doivent rester immuables, y compris si le cache privé PC est neuf ou si l’atelier a été déplacé. Un journal arrivé avant son marqueur doit attendre ; ne pas inventer un nouvel identifiant à ce moment.
- Les sauvegardes et ouvertures de documents capturent l’identité de l’atelier **avant** d’attendre un verrou et la vérifient ensuite. Ne pas associer un brouillon A à un atelier B après une synchronisation concurrente.
- HTTPS obligatoire, aucune redirection de requête authentifiée, chemins et hrefs sous le dossier autorisé, lectures bornées. Métadonnée/changement 256 Kio ; listing 4 Mio/10000 entrées ; synchronisation 32 Mio ; document 32 Mio.
- Le protocole historique de tâches `Core/Mobile/MobileTask*` est conservé séparément. Ne pas le confondre avec le journal autonome.

## Fichiers principaux

| Partie | Emplacement |
|---|---|
| Contrats, codec, projection et session autonome | `src/MS3DPRINT.Manager.Core/Workshop/` |
| Transport WebDAV | `Core/Workshop/WebDavWorkshopRemote.cs` |
| Reprise PC | `Core/Workshop/WorkshopInboxProcessor.cs`, appelée par `Ui/Platform/MobilePublisher.cs` |
| Connexion, Keystore et intégration Android | `Android/Services/AppServices.Workshop.cs`, `NextcloudConnectionStore.cs`, `AndroidKeystoreProtection.cs` |
| Écrans autonomes | `Android/Pages/AutonomousWorkshopPage.cs`, `WorkshopClientEditor.cs`, `WorkshopProjectEditor.cs`, `NextcloudConnectionPage.cs` |
| Navigation et cycle de vie | `Android/MainView.cs`, `MainActivity.cs` |
| Documents | `Android/Services/WorkshopDocumentCache.cs`, `WorkshopDocumentOpener.cs` |
| Tests du nouveau lot | `tests/MS3DPRINT.Manager.Core.Tests/Workshop/`, `Ui.Tests/AutonomousWorkshopPublicationTests.cs` |

Les chemins abrégés du tableau partent de `src/MS3DPRINT.Manager.*`. Lire les sources et AGENTS.md avant de modifier les anciens projets Avalonia PC.

## Validation déjà effectuée

Le **6 décembre 2026**, les suites complètes ont passé : Core **1581**, Ui **92**, Server **148**, Estimator **73**, soit **1894 tests .NET**. Le filtre fonctionnel atelier a passé 95 tests. L’APK Release a passé sur émulateur isolé 16 contrôles historiques, 9 de navigation/validation directe et 6 de tâches, soit 31 contrôles Android.

Une revue indépendante a relevé 4 P1 et 6 P2, corrigés avec régressions : reçus, identité d’atelier, fourches, hash d’intention en attente, champs JSON inconnus, chargement de connexion après démarrage, changement de compte, copie de document interrompue et reprise de référence historique. Les sources finales ont été réinspectées par le coordinateur ; ne pas prétendre qu’une seconde approbation indépendante ou une validation de production a eu lieu.

Avant le transfert du **7 décembre 2026**, les contrôles ont été relancés : **167 tests Core** ciblant atelier/mobile/imprimantes et **92 tests Ui**, tous réussis. Les décomptes des suites complètes ci-dessus restent ceux du 6 décembre.

**Restent non validés : le compte Nextcloud réel, son fournisseur Android et un téléphone ARM64 réel.** Les tests de transport/session utilisent des fixtures. Les contrôles natifs de connexion utilisent uniquement des identifiants fictifs et une adresse HTTP refusée avant réseau.

### Vérifications à relancer selon le changement

Depuis la racine du dépôt, PowerShell ; conserver un binlog unique pour les commandes MSBuild :

```powershell
dotnet test tests/MS3DPRINT.Manager.Core.Tests '-bl:outputs/core-{}.binlog'
dotnet test tests/MS3DPRINT.Manager.Ui.Tests '-bl:outputs/ui-{}.binlog'
dotnet test tests/MS3DPRINT.Manager.Server.Tests '-bl:outputs/server-{}.binlog'
dotnet test tests/MS3DPRINT.Estimator.Tests '-bl:outputs/estimator-{}.binlog'
dotnet build src/MS3DPRINT.Manager.Android -c Release '-bl:outputs/android-{}.binlog'
```

Android n’est pas dans la solution principale : il nécessite le workload .NET Android, le SDK et JDK21. Les tests Core incluent des contrôles Avalonia.Headless ; leurs tâches Dispatch doivent retourner une valeur pour éviter les assertions perdues dans un async void. Sérialiser les compilations partageant les mêmes sorties, ne pas reconstruire une assembly encore tenue par un testhost.

Les scripts `tools/android/smoke.py`, `autonomous_smoke.py`, `monitoring_smoke.py` et `task_edit_smoke.py` exigent l’émulateur isolé de référence, `ANDROID_SERIAL=emulator-5580`. Ils utilisent des données fictives et certains réinitialisent l’application/dossier fictif : **ne jamais les lancer sur le téléphone réel**. Le worker `tools/MobileTaskBridgeSmoke` refuse les ateliers non créés pour ses tests. Voir `docs/application-compagnon-android.md` pour les prérequis locaux.

## Suite souhaitée par l’utilisateur

1. Valider le lot actuel sur le téléphone et le compte Nextcloud réels, PC éteint, hors ligne puis synchronisation, conflits et reprise PC. Les identifiants doivent être saisis dans l’APK, pas transmis dans le chat.
2. Ajouter photos/fichiers/documents aux projets depuis le téléphone, en traitant aussi les nouveaux dossiers et les reprises d’envoi.
3. Compléter demandes/calendrier. **Achats et Recettes sont mis de côté (7 décembre 2026)** : la comptabilité se fait dans Indy. Menus, liens, indicateurs, seuils, bilan projet et saisie Android (onglets Saisir et Activité, partage Android) sont retirés ; les pages, le code et les données restent en place. Les scripts émulateur `smoke.py` et `monitoring_smoke.py` touchent encore ces onglets et sont à adapter.
4. Ajouter surveillance/caméras directement sur le réseau atelier ou via VPN, sans publier les codes d’accès imprimante dans Nextcloud.
5. Ensuite : filaments et estimation rapide ; production-signature/mises à jour/publication avant diffusion large.

Cette liste est une feuille de route, pas la preuve que tous ces lots ont été autorisés ou implémentés. La demande actuelle porte sur la publication des sources pour poursuivre dans Claude.

## Documents de conception

- `docs/application-compagnon-android.md` : état utilisateur actuel et fabrication.
- `docs/superpowers/specs/2026-12-05-autonomous-workshop-design.md` et plan correspondant : lot autonome.
- Specs/plans `android-task-edits` et `android-printer-monitoring` : lots précédents.
- `CHANGELOG.md` : versions 1.5.16 à 1.5.19 locales incluses dans ce transfert.

Les mentions historiques « pas de commit/push » décrivaient les demandes antérieures ; l’utilisateur a explicitement demandé cette publication des sources le 7 décembre 2026. Ne pas créer de release ou tag en déduisant une autorisation supplémentaire.
