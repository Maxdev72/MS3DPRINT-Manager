# Conception — recentrage PC et téléphone sur Nextcloud

Date : 7 décembre 2026. Branche : `feature/blazor-hybrid`. Statut : conception validée oralement, à relire avant le plan d'implémentation.

## 1. But

Retrouver simplement ses données sur le PC et sur le téléphone, avec une copie locale sur le PC pour travailler avec les fichiers. Une seule source, une seule façon de se connecter, des mises à jour identiques sur les deux appareils.

## 2. Décisions

| Sujet | Décision |
|---|---|
| Stockage | **Nextcloud sur la Freebox Delta** (VM, `cloud.ms3dprint.fr`), seule référence. |
| PC | Inchangé dans son principe : le client Nextcloud officiel synchronise le dossier de l'atelier ; MS3DPRINT Manager travaille dedans. |
| Téléphone | Connexion directe au dossier de l'atelier (`WorkshopSession`, WebDAV), copie hors ligne, envoi au retour du réseau. |
| Serveur VPS `ms3dforge.fr` | Mis de côté pour l'application : accès retirés, code et données conservés. |
| Ancienne architecture du téléphone | Supprimée (snapshot publié par le PC, dossier d'échange, file d'envoi, atelier serveur séparé, Activité, Saisie). |
| Comptabilité | Dans Indy uniquement : retirée du logiciel (code supprimé), données existantes conservées (chantier 5). |
| Surveillance sur le téléphone | Mise de côté. Piste future : relais dans une VM de la Freebox (voir `docs/IDEES_DEVELOPPEMENT.md`). |
| Mail intégré, refonte de Demandes | À concevoir plus tard (voir `docs/IDEES_DEVELOPPEMENT.md`). |
| Façon de travailler | Chaque chantier est discuté avant d'être codé. |

## 3. Préalable — débloquer la publication Windows

- Les tags `v1.5.20` et `v1.5.21` échouent dans l'étape **Tests** de `.github/workflows/release-windows.yml` ; rien n'est publié. Les 4 suites passent en local (Release).
- Il faut le journal GitHub (compte connecté) pour identifier le test. Hypothèses : test d'interface sensible au temps sur une machine plus lente, ou différence de culture (`en-US`) ou de fuseau (UTC) de l'agent GitHub.
- Correction : rendre le test indépendant de la machine (attente sur la condition réelle, culture ou fuseau explicites), puis publier une nouvelle version (`v1.5.22`). Ne jamais déplacer un tag existant.
- Fait : publication réussie et proposée par le PC installé.

## 4. Chantier 1 — Téléphone recentré

### Navigation
- Barre du bas, un onglet par type : **Demandes · Projets · Tâches · Clients · Documents**.
- L'appli s'ouvre sur **Tâches**.
- Icônes en haut : *Synchroniser* et *Réglages*. Sous le titre : état (« Synchronisé il y a 2 min », « Hors ligne · travail conservé », « N en attente »).
- Un bouton **« + »** dans chaque onglet crée l'élément du type affiché.
- Bouton retour Android : ferme la feuille ouverte, puis le formulaire ou le dossier, puis revient à Tâches, puis met l'appli en arrière-plan.

### Contenu des onglets
- **Projets, Clients, Tâches, Documents** : l'existant de `AutonomousWorkshopPage` (lecture, création, modification, sous-tâches, documents hors ligne, photos et fichiers dans la fiche projet, conflits à arbitrer).
- **Tâches** : ordre et filtres **identiques à la page Tâches du PC** (choix provisoire, à revoir à l'usage).
- **Demandes** : voir la section 4.1.

### 4.1 Demandes sur le téléphone — dépend de la refonte de Demandes
Constats dans le code :
- les demandes viennent du formulaire de `ms3dprint.fr` (API du site avec jeton, `QuoteInbox`), l'étape est enregistrée sur le site (`submissions/{ref}/stage`, version attendue) ;
- le PC garde l'état dans `data/quote-inbox/` du dossier de l'atelier ;
- **aucune demande ne peut être saisie à la main** aujourd'hui, ni sur le PC ni sur le site.

Besoin exprimé : créer (au choix une demande, ou un client et un projet), consulter, changer l'étape et ajouter une note.

Proposition : l'onglet Demandes arrive **avec la refonte de la page Demandes**, conçue à part, pour ne pas construire deux fois. Base retenue pour cette refonte : une demande peut venir de n'importe quel canal (site, mail, WhatsApp, SMS, appel) et garde sa source ; sur le téléphone, le partage Android d'un message WhatsApp ou SMS crée une demande préremplie (détail dans `docs/IDEES_DEVELOPPEMENT.md`). D'ici là, l'onglet n'est pas affiché ; le « + » de Clients et de Projets couvre la saisie rapide d'un nouveau contact. **À confirmer à la relecture.**

### Ce qui disparaît du téléphone
Pages `EntryPage`, `ProjectsPage` (copie PC), `ActivityPage`, `OutboxPage`, `SettingsPage`, `WorkshopPage` (copie PC), `MonitoringPage` ; services `ExchangeFolder`, `ShareInbox`, `MlKitOcrEngine`, `AppServices.TaskChanges` ; la vue serveur `RemoteWorkspaceView` ; le paquet ML Kit (APK plus léger) ; le partage de fichiers vers l'appli ; la reprise de photo après fermeture forcée (la photo n'a plus de destination).

### Données conservées
Les fichiers de l'ancien mode (saisies non envoyées, changements de tâches, snapshot) **restent dans le stockage privé du téléphone**, jamais supprimés. Réglages indique « N anciennes saisies restent stockées sur ce téléphone, sans être envoyées » s'il y en a.

### Tests
- Tests sans écran (Avalonia headless) : navigation (ouverture sur Tâches, retour Android), onglet actif, « + » par onglet.
- Suppression des tests de pages retirées ; les tests de `TaskEditor`, de l'atelier autonome et de la connexion restent.
- Émulateur isolé (`emulator-5580`) : installation par-dessus la 1.6.1, ouverture, onglets, création d'une tâche hors ligne puis synchronisation. Jamais sur le téléphone réel sans instruction.

## 5. Chantier 2 — Connexion simple

### Écran (non connecté)
```
Connecter votre atelier
Cloud : cloud.ms3dprint.fr        (lien « Autre adresse »)
Identifiant   [__________]
Mot de passe  [__________]
[ Se connecter ]
lien discret : « Se connecter avec le navigateur »
```

### Déroulé
1. Adresse préremplie `https://cloud.ms3dprint.fr`, modifiable par « Autre adresse » (normalisée par `NextcloudLoginFlow.NormalizeServer`).
2. **Obtention d'un mot de passe d'application** : `GET {serveur}/ocs/v2.php/core/getapppassword` en authentification basique avec l'identifiant et le mot de passe saisis, en-tête `OCS-APIRequest: true`. La réponse donne `apppassword`. Le mot de passe saisi est effacé du champ et de la mémoire de la page aussitôt après, réussite ou échec ; il n'est jamais enregistré.
3. Identifiant utilisateur : `GET ocs/v2.php/cloud/user?format=json` (déjà fait par `NextcloudLoginFlow`), racine `remote.php/dav/files/{id}/`.
4. **Recherche automatique du dossier de l'atelier** : explorer la racine, puis un niveau de sous-dossiers, et retenir les dossiers contenant `.ms3dprint-manager` ou `01_CLIENTS` (dossiers cachés ignorés, exploration bornée).
   - un seul trouvé : connexion directe (`ConnectWorkshopAsync`), puis ouverture de Tâches ;
   - plusieurs ou aucun : l'explorateur de dossiers actuel de l'assistant, avec les dossiers reconnus en tête.
5. Erreurs : identifiants refusés (401) → « Identifiant ou mot de passe incorrect » ; cloud injoignable → « cloud.ms3dprint.fr ne répond pas. Vérifiez le réseau » ; double authentification active (refus spécifique) → bascule proposée vers « Se connecter avec le navigateur ».

### Réglages (connecté)
« Connecté à cloud.ms3dprint.fr », compte, dossier de l'atelier, état de la synchronisation ; boutons *Synchroniser maintenant*, *Changer d'atelier ou de compte* (rouvre l'écran de connexion), *Se déconnecter* (confirmation ; copies et changements en attente conservés). Version de l'appli affichée.

### Supprimé
La saisie WebDAV manuelle (adresse, identifiant, mot de passe d'application) et le mot « WebDAV » dans l'interface.

### Sécurité
HTTPS obligatoire, pas de redirection suivie, réponses bornées (règles actuelles de `NextcloudLoginFlow` et `WebDavWorkshopRemote`). Le mot de passe d'application est scellé par le Keystore Android (`NextcloudConnectionStore`). Aucun mot de passe dans le dépôt, les journaux ou le chat.

### Tests
Faux serveur HTTP (comme `NextcloudLoginFlowTests`) : mot de passe d'application obtenu, mot de passe saisi effacé, 401, cloud injoignable, un seul atelier trouvé, plusieurs, aucun ; test sans écran du parcours complet jusqu'à `connect`.

## 6. Chantier 3 — Mises à jour du téléphone comme sur le PC

### Publication
- Le workflow de release construit aussi l'APK signé et l'ajoute à la même Release GitHub que l'installateur Windows (nom stable, par ex. `MS3DPRINT-Compagnon.apk`), avec sa version dans le nom de la Release.
- Version Android dérivée du tag (versionName = version du tag, versionCode croissant calculé).

### Clé de signature
- Nouvelle clé de publication Android créée sur le PC de l'utilisateur. Copie de sauvegarde : **gestionnaire de mots de passe** de l'utilisateur (fichier et mot de passe). Copie chiffrée dans les secrets GitHub, saisie par l'utilisateur lui-même.
- Passage de la clé de debug à la nouvelle clé : **une dernière réinstallation manuelle**, données Nextcloud intactes ; avant de désinstaller, vérifier que rien n'attend d'envoi.

### Dans l'appli
- À l'ouverture et au retour au premier plan (au plus une fois par heure) : lecture de la dernière Release publique (`api.github.com/repos/Maxdev72/MS3DPRINT-Manager/releases/latest`), comparaison de version.
- Bandeau « Nouvelle version X disponible » + **Mettre à jour** : téléchargement de l'APK (HTTPS, taille bornée, SHA-256 publié dans la Release vérifié), puis installation par `PackageInstaller`.
- Première fois : Android demande d'autoriser l'installation depuis le Compagnon, puis confirme l'installation. Ensuite, sur Android 12+, demander une installation sans action de l'utilisateur (`USER_ACTION_NOT_REQUIRED`) ; si Android l'exige quand même, la confirmation s'affiche.
- Avant d'installer : si des changements attendent d'être envoyés, tenter une synchronisation ; ils restent de toute façon dans le stockage privé, conservé par la mise à jour.

### Tests
Comparaison de versions et lecture de la Release (tests unitaires, faux serveur) ; vérification du SHA-256 ; installation réelle sur l'émulateur isolé de la version N vers N+1 signées avec la même clé.

## 7. Chantier 4 — Retrait de ms3dforge.fr côté PC

- Retirer de l'interface Blazor la barre « Serveur » (`ServerBar.razor`) et l'assistant de migration vers le serveur (`MigrationWizard.razor`), ainsi que leurs entrées de navigation ou boutons.
- Le code serveur (`MS3DPRINT.Manager.Server`), les documents et les données restent dans le dépôt, sans accès depuis l'application livrée.
- Tests bUnit : plus de mention de ms3dforge.fr dans l'interface ; les tests des composants retirés sont supprimés ou rattachés aux anciens projets de test.

## 7 bis. Chantier 5 — Retrait de la comptabilité

Indy gère la comptabilité ; le logiciel n'en garde rien (décision du 7 décembre 2026, qui remplace la simple mise de côté).

- **Supprimé** du PC et du téléphone, code et tests compris : pages Achats et Recettes, seuils de chiffre d'affaires, encaissements et bilan financier des projets, lecture des tickets et factures (OCR) et import téléphone des saisies, export comptable, plans de dépenses.
- **Conservé** : les données existantes dans le dossier de l'atelier (registres, pièces jointes), jamais supprimées ni modifiées ; les devis, estimations de prix et identité de l'entreprise utilisée sur les devis (vérifier ce qui est partagé avec les recettes avant de supprimer, ex. `RevenueHeader`).
- Méthode : supprimer par couches (interface, services, Core), en compilant et en lançant les 4 suites à chaque étape ; tout code encore utilisé par les devis est déplacé, pas supprimé.
- Tests : plus aucune entrée comptable dans l'interface (bUnit) ; un dossier d'atelier temporaire contenant des registres reste intact après ouverture et utilisation du logiciel.

## 8. Ordre de réalisation

0. Préalable : publication Windows débloquée.
1. Chantier 2 (connexion) puis chantier 1 (téléphone recentré), livrés ensemble en Compagnon 1.7 sur l'émulateur puis à l'utilisateur.
2. Chantier 4 (PC sans ms3dforge.fr) puis chantier 5 (retrait de la comptabilité), publiés comme mise à jour Windows.
3. Chantier 3 (mises à jour du téléphone), avec la réinstallation unique.

Plus tard : refonte de Demandes et mail intégré (puis l'onglet Demandes du téléphone), surveillance et alertes via la Freebox.

## 9. Hors périmètre

Comptabilité ; commande des imprimantes ; serveur VPS ; site web ; double authentification Nextcloud au-delà de la bascule vers le navigateur.
