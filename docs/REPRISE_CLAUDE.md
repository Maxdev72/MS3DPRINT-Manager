# MS3DPRINT Manager — point de reprise pour Claude

État transmis le **8 décembre 2026**, branche **`feature/blazor-hybrid`**. Objectif utilisateur : **avoir son atelier dans la poche**, conserver l’atelier Nextcloud existant et travailler sur téléphone sans devoir laisser le PC ouvert pour les fonctions prises en charge.

## État livré localement

- **1.6.2 → 1.6.5 publiées** les 7 et 8 décembre 2026 : connexion du Compagnon validée sur le vrai téléphone (1.6.4 : étapes affichées, connexion navigateur qui survit aux coupures). **1.6.5 : canal d’essai** (voir « Mises à jour du Compagnon »). **1.8.0 publiée le 8 décembre : nouveau look du Compagnon, lots 1 à 3 de `docs/superpowers/plans/2026-12-08-compagnon-nouveau-look.md` (palette du PC, thème et accent au choix, cadre, accueil Journée). 1.8.1 publiée le 9 décembre : lots 4 à 7 (listes, fiches, agenda, formulaires, Réglages, nettoyage) ; nouveau look terminé. 1.8.2 publiée le 9 décembre : lots A à F de `docs/audits/2026-12-09-audit-compagnon.md` (clavier, mouvement, simplicité, formulaires natifs, texte agrandi, finitions), dates en français, synchronisation invisible. Grand ménage le 9 décembre (après 1.8.2) : projets Desktop, Windows.App et Linux supprimés avec leurs tests ; le PC n’écrit plus la copie « etat-pc » pour le téléphone mais reprend toujours son journal ; documents périmés rangés dans `docs/archives/`. Le mode serveur (VPS, ms3dforge) et le projet Server sont ensuite retirés : ils étaient déjà désactivés dans le PC. 1.8.3 publiée le 10 décembre : messagerie intégrée (Discussions IONOS + Gmail : fils par sujet, dossiers, brouillons sur le serveur, mise en forme, HTML, Cc, transfert, arrivée immédiate ; Demandes passe par ses boîtes), vignettes des gros modèles, reclassement par famille de fichiers et import groupé. 1.8.4 publiée le 10 décembre : boîtes mail reliées sans vérification de révocation (elle échouait sur ce PC), signature en HTML. 1.8.5 publiée le 10 décembre : Discussions en trois colonnes comme Thunderbird (boîtes et dossiers, liste, lecture en document, réponse en panneau, pièces jointes rangées dans un projet). 1.8.6 publiée le même jour : pleine largeur, toutes les boîtes, erreur par boîte, réponse sous le message, Déplacer vers, sélection multiple, corbeille, icônes. 1.8.7 publiée le même jour : envoi sans attendre la relève, fenêtre de rédaction déplaçable, critique impeccable P1-P2 (réponse gardée par conversation, corbeille avec Annuler 8 s, lu après 1,5 s, bandeau client). 1.8.8 publiée le même jour : signature mail collée en code HTML avec aperçu, modèles de mail dans Discussions, panneau d’import plus lisible, aperçu de Rendu produit à taille fixe. 1.8.9 publiée le même jour : signature Thunderbird (page HTML complète) affichée et envoyée telle quelle, rendu final qui ne semble plus recommencer. 1.8.10 publiée le même jour : Répondre ouvre la même fenêtre flottante que Écrire. 1.9.0 publiée le même jour : Demandes et mails sans doublons (Discussions garde seul les mails, une demande n’en retient que les liens ; Rattacher à D-… ; Écrire/Répondre d’une demande ouvrent la fenêtre de Discussions) et boutons latéraux de la souris. 1.10.0 publiée le 11 décembre : fenêtre « Nouveau message » flottante sur toutes les pages, vignettes des pièces jointes, correcteur au clic droit, corrections de `docs/audits/2026-12-11-audit-qualite-pc.md` (copie mail compressée, relèves qui survivent, chiffres de l’accueil, bords des champs, code mort retiré) et fiche client complète (lot 3 de `docs/plans/2026-12-11-messagerie-et-liens-entre-pages.md`). 1.10.1 publiée le 13 décembre : Surveillance, signal lumineux des machines en pause ou en erreur (contour qui pulse, raison sur l’image) et bandeau « ce qui attend / prochaine fin » (maquettes `docs/maquettes/2026-12-11-signal-surveillance.html` et `-bandeau-surveillance.html`), plein écran réservé à la fenêtre de surveillance. 1.11.0 publiée le même jour : accueil en tableau de bord sur un seul écran (maquette `docs/maquettes/2026-12-13-tableau-de-bord-v3.html` : « Maintenant », quatre chiffres, machines avec image caméra, journée et semaine, tâches, demandes par étape, fichiers récents), bandeau de Surveillance v4, fenêtre vide après la veille et Surveillance qui tremble corrigées. 1.12.0 publiée le même jour : accueil à disposer (grille 3 × 6, tailles permises par case, échange, poussée et remontée sans trou ; maquette `docs/maquettes/2026-12-13-tableau-de-bord-v6-tailles.html`, disposition dans `interface.json` clé `Board`), vignettes caméra et micro-animations, halo de la souris, clignotement de l’accueil corrigé. 1.12.1 publiée le 14 décembre : la grille de l’accueil (classe `dash-board`, ex-`board`) n’est plus écrasée par `surveillance.css`, chargée après `app.css` ; `.more` de la Surveillance limité à `.board`. Les rendus de contrôle doivent charger les deux feuilles. 1.12.2 publiée le 14 décembre : clic droit et retour (autre session) ; fluidité — vignettes de l’accueil en `&still=1` (`CameraFeed.NextAsync` ne réveille la vidéo que pour une image de plus d’une minute), rapports d’imprimante regroupés (un rendu par seconde au plus), `fitLists` sur changement des listes seulement, animations sans fin en opacité/transform, spectateurs de caméra oubliés après une minute. 1.12.3 publiée le 14 décembre : plus aucune animation sans fin sur l’accueil. BlazorWebView WPF (.NET 10) héberge WebView2 en mode composition (`WebView2CompositionControl`) : chaque image de la page est recopiée côté .NET, donc toute animation infinie coûte en continu (mesuré 12 % d’un cœur contre 1 %) et ralentit le curseur. Mesurer avec une instance isolée Debug + `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=…`. 1.12.4 publiée le 14 décembre : vraie cause de la lenteur du tableau de bord — `content: counter()` (chiffres animés par `@property --n`) dans un conteneur `container-type: size` relançait une mise en page à chaque image (Chromium), 119 % d’un cœur à 3424 px de large ; chiffres en texte simple. Ne pas remettre de compteur CSS dans une `.tile`. Diagnostic : `Performance.getMetrics` (LayoutCount) par CDP, puis retrait des éléments un à un. Instance de test : `MS3DPRINT_DATA_DIR` obligatoire (vraies boîtes mail sinon).** Refonte du téléphone (1.7.0 puis 1.7.1 le 8 décembre : tâches par projet comme sur le PC, synchronisation des cinq dossiers en parallèle, fichiers du projet dans sa fiche) : tâches groupées par échéance à cocher d’un geste avec « Annuler », fiches client/projet avec actions et listes liées, synchronisation qui ne retélécharge que les fiches dont l’ETag a changé (≈ 30 s → 3 s). Audit complet du 8 décembre : priorités = refonte du téléphone (tâches à cocher, fiches avec actions, listes lisibles), puis grand ménage (code `Desktop` encore utilisé par le PC Blazor, instantané PC devenu inutile, projets Windows.App/Linux/Server, documents périmés), puis tri des 17 pages du PC.
- **Émulateur de test** : son Compagnon est signé par la clé de développement (debug), pas par la clé de publication ; les APK de la CI ne s’y installent pas par-dessus. Y installer le code courant avec `-p:ApplicationDisplayVersion=X.Y.Z -p:ApplicationVersion=<code>` (adb install -r garde les données).
- **1.6.1 publiée** le 7 décembre 2026 (tag `v1.6.1`) : connexion du Compagnon sans fermeture, toute erreur affichée (`NextcloudFailure`) et enregistrée (`Services/LastError.cs`, fichier privé `derniere-erreur.txt`, visible en bas de Réglages) ; certificat refusé distingué de « ne répond pas » ; formulaire défilant au-dessus du clavier (le clavier recouvre l’écran sans le réduire). En cours : la fermeture constatée sur le vrai téléphone après saisie des identifiants n’est pas encore expliquée (l’émulateur s’arrête avant, car Avast intercepte le HTTPS du PC) ; attendre la dernière erreur affichée par la 1.6.1. Le « jeton non autorisé » de la connexion par navigateur attend le texte exact.
- **Windows 1.6.0 publiée** le 7 décembre 2026 (tag `v1.6.0` sur `21b130f`, run #76 réussi) : application Blazor Hybrid WPF/WebView2. La Release contient aussi `MS3DPRINT-Compagnon.apk` 1.6.0 (versionCode 10600) signé par la clé de publication (fichier et mot de passe chez l’utilisateur, dans Bitwarden ; trois secrets `ANDROID_*` dans GitHub). Comptabilité (achats, recettes, seuils, encaissements, lecture des tickets, carte « Mon entreprise ») et serveur ms3dforge.fr retirés du code ; les fichiers comptables existants de l’atelier restent sur le disque, jamais lus ni réécrits (`AccountingDataPreservedTests`). Page reprise seule après la veille (`WebViewRecovery`).
- **Téléphone : Compagnon 1.7 fabriqué à la main**, versionCode **9**, application `fr.ms3dprint.compagnon`, Android 8/API26 minimum, ARM64 et x86_64 (onglets Projets · Tâches · Clients · Documents, connexion par identifiant et mot de passe Nextcloud ; vérifié sur l’émulateur, onglets non testés sans atelier connecté). Il est signé avec l’ancienne clé.
- **Signature par une clé externe** : l’utilisateur crée la clé de publication ; elle n’entre jamais dans le dépôt, seulement dans trois secrets GitHub (voir « Mises à jour du Compagnon »). Sans ces secrets, la release ne contient que Windows.
- **Une seule réinstallation manuelle** : passer du 1.7 fait à la main (ancienne clé) à l’APK de la CI (nouvelle clé) exige de désinstaller puis réinstaller le Compagnon, car Android refuse un changement de signature. Ensuite les mises à jour sont automatiques. Prévenir l’utilisateur que le travail non envoyé est perdu à la désinstallation : envoyer d’abord.
- Les binaires, journaux de build, sauvegardes et résultats locaux restent sous `outputs/`, ignoré par Git. Dernière livraison locale : `outputs/android-upgrade/delivery/MS3DPRINT Compagnon.apk` et `MS3DPRINTManager-win-Setup.exe`, avec INSTALLATION.txt et validation.json.

## Mises à jour du Compagnon

- `Android/Services/AppUpdater.cs` interroge la dernière release GitHub (`AppUpdateCheck` dans `Core/Mobile`), au plus **une fois par heure** (et au retour sur l’application). Si une version plus récente porte l’APK, le bandeau « Mettre à jour » apparaît ; l’installation passe par `InstallResultReceiver`.
- Fichiers de la release : `MS3DPRINT-Compagnon.apk` et `MS3DPRINT-Compagnon.apk.sha256`. L’empreinte SHA-256 est vérifiée avant l’installation ; les téléchargements ne quittent que les hôtes GitHub. La mise à jour est refusée tant que du travail reste à envoyer. Une release sans APK est tolérée par le téléphone.
- Règle de version depuis 1.6.5 (`tools/release/android-version.ps1` = `AppUpdateCheck.VersionCode`, vérifiés ensemble par `AppVersionTests`) : versionCode `(X*10000 + Y*100 + Z)*100 + 99` pour `vX.Y.Z`, `+ N` pour l’essai `vX.Y.Z-essai.N` (N de 1 à 98). Tous au-dessus de l’ancienne règle (1.6.4 → 10604). Tout autre format de tag est refusé.
- **Canal d’essai** : un tag `vX.Y.Z-essai.N` lance les tests puis construit seulement l’APK, publié en pré-version GitHub (pas de Windows ; le PC ignore les pré-versions). Le téléphone lit les dix dernières releases ; il ne propose les essais que si Réglages → « Recevoir les versions d’essai » est coché (fichier privé `versions-essai`). La version définitive remplace ses essais. Un essai doit viser la **prochaine** version (après 1.6.5 : `v1.6.6-essai.1`).
- Trois secrets GitHub : `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` (alias `compagnon`). L’APK n’est construit que si le premier existe, **après** la publication Windows : un échec de l’APK fait échouer le job mais ne bloque jamais Windows (JDK 21 imposé). Ne jamais écrire ces valeurs ni un fichier `*.keystore` dans le dépôt ou le chat.
- Conflit de signature (`FailureConflict` / `FailureIncompatible`) : message « réinstallation manuelle », pas de nouvel essai.

## Fonctions Android actuelles

### Connexion à Nextcloud

Réglages (roue dentée) : un seul formulaire, `cloud.ms3dprint.fr` prérempli (« Autre adresse » pour le changer), identifiant et mot de passe Nextcloud. Le téléphone échange le mot de passe contre un mot de passe d’application (`NextcloudLoginFlow.SignInAsync`, OCS `getapppassword`), efface le mot de passe saisi, puis trouve seul le dossier de l’atelier (`WorkshopFolderFinder` : racine et deux niveaux, dossier reconnu s’il contient `.ms3dprint-manager` ou `01_CLIENTS`) ; plusieurs dossiers → choix dans l’explorateur. « Se connecter avec le navigateur » (Login Flow v2) reste en secours. Formulaire WebDAV retiré. Non validé contre le vrai cloud. Accès chiffrés par Keystore ; aucun secret dans l’atelier partagé.

Mon atelier autonome contient Clients, Projets, Tâches et Documents. Après connexion, les onglets Atelier/Projets pointent vers ces données. Création/modification clients et projets, tâches/sous-tâches et achèvement sont disponibles. Les chemins, UUID, codes et références des fiches existantes ne sont pas modifiables dans ce lot. Pas de suppression client/projet.

Documents parcourt les fichiers existants de l’atelier et ouvre/télécharge une copie jusqu’à 32 Mio. Le cache sert hors ligne après téléchargement. Fiche projet → Photographier / Ajouter des fichiers (7 décembre 2026) : le fichier est d’abord gardé dans le stockage privé du téléphone (`uploads/`), puis envoyé à la synchronisation dans `06_PHOTOS_RENDUS` (images) ou `02_FICHIERS_CLIENT` (autres), 32 Mio maximum, sans jamais écraser (« nom (2) ») ; une copie identique déjà présente compte comme envoyée. Pour un projet créé sur le téléphone, le fichier attend que le PC ait créé le dossier et publié la fiche. Pas encore : retirer un fichier en attente, ajout depuis le menu Partager Android ou l’onglet Documents ; une photo récupérée après fermeture de l’application par Android n’est pas rattachée au projet (à traiter). Non validé sur émulateur ni téléphone. Les dossiers historiques sans fiche sont parcourables, sans création automatique de profils.

### Ancienne architecture retirée (Compagnon 1.7)

Saisies achats/recettes, Activité, copie PC (snapshot), relais par Echanges mobile, accès Serveur et surveillance sont retirés du téléphone. Le téléphone parle seulement à Nextcloud. La surveillance reste sur le PC (Bambu Handy pour les alertes). Les anciennes saisies jamais envoyées restent dans les données locales du téléphone, non effacées.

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

Au dernier contrôle (9 décembre 2026, après le ménage), les suites ont passé : Core **1008**, Ui **90**, Estimator **73**. Le filtre fonctionnel atelier a passé 95 tests. L’APK Release a passé sur émulateur isolé 16 contrôles historiques, 9 de navigation/validation directe et 6 de tâches, soit 31 contrôles Android.

Une revue indépendante a relevé 4 P1 et 6 P2, corrigés avec régressions : reçus, identité d’atelier, fourches, hash d’intention en attente, champs JSON inconnus, chargement de connexion après démarrage, changement de compte, copie de document interrompue et reprise de référence historique. Les sources finales ont été réinspectées par le coordinateur ; ne pas prétendre qu’une seconde approbation indépendante ou une validation de production a eu lieu.

Avant le transfert du **7 décembre 2026**, les contrôles ont été relancés : **167 tests Core** ciblant atelier/mobile/imprimantes et **92 tests Ui**, tous réussis (contrôle intermédiaire du 7 décembre). 

**Restent non validés : le compte Nextcloud réel, son fournisseur Android et un téléphone ARM64 réel.** Les tests de transport/session utilisent des fixtures. Les contrôles natifs de connexion utilisent uniquement des identifiants fictifs et une adresse HTTP refusée avant réseau.

### Vérifications à relancer selon le changement

Depuis la racine du dépôt, PowerShell ; conserver un binlog unique pour les commandes MSBuild :

```powershell
dotnet test tests/MS3DPRINT.Manager.Core.Tests '-bl:outputs/core-{}.binlog'
dotnet test tests/MS3DPRINT.Manager.Ui.Tests '-bl:outputs/ui-{}.binlog'
dotnet test tests/MS3DPRINT.Estimator.Tests '-bl:outputs/estimator-{}.binlog'
dotnet build src/MS3DPRINT.Manager.Android -c Release '-bl:outputs/android-{}.binlog'
```

Android n’est pas dans la solution principale : il nécessite le workload .NET Android, le SDK et JDK21. Les tests Core incluent des contrôles Avalonia.Headless ; leurs tâches Dispatch doivent retourner une valeur pour éviter les assertions perdues dans un async void. Sérialiser les compilations partageant les mêmes sorties, ne pas reconstruire une assembly encore tenue par un testhost.

Les scripts `tools/android/smoke.py` et `autonomous_smoke.py` exigent l’émulateur isolé de référence, `ANDROID_SERIAL=emulator-5580`. Ils utilisent des données fictives et certains réinitialisent l’application/dossier fictif : **ne jamais les lancer sur le téléphone réel**. Voir `docs/application-compagnon-android.md` pour les prérequis locaux.

## Suite souhaitée par l’utilisateur

1. Réinstallation manuelle unique du Compagnon (1.7 clé de débogage → APK 1.6.0 de la Release, clé de publication), puis premier contrôle de la mise à jour automatique à la prochaine Release.
2. Valider le lot sur le téléphone et le compte Nextcloud réels, PC éteint, hors ligne puis synchronisation, conflits et reprise PC. Les identifiants doivent être saisis dans l’APK, pas transmis dans le chat.
3. Photos/fichiers : retirer un fichier en attente, ajout depuis le menu Partager Android ou l’onglet Documents ; rattacher une photo récupérée après fermeture par Android.
4. Compléter demandes/calendrier. **Achats et Recettes sont mis de côté** : la comptabilité se fait dans Indy.
5. Surveillance/caméras directement sur le réseau atelier ou via VPN, sans publier les codes d’accès imprimante dans Nextcloud ; filaments et estimation rapide.

Cette liste est une feuille de route, pas la preuve que tous ces lots ont été autorisés ou implémentés.

## Documents de conception

- `docs/application-compagnon-android.md` : état utilisateur actuel et fabrication.
- `docs/superpowers/specs/2026-12-05-autonomous-workshop-design.md` et plan correspondant : lot autonome.
- Specs/plans `android-task-edits` et `android-printer-monitoring` : lots précédents.
- `CHANGELOG.md` : versions 1.5.16 à 1.5.19 locales incluses dans ce transfert.

Les mentions historiques « pas de commit/push » décrivaient les demandes antérieures ; l’utilisateur a explicitement demandé cette publication des sources le 7 décembre 2026. Ne pas créer de release ou tag en déduisant une autorisation supplémentaire.
