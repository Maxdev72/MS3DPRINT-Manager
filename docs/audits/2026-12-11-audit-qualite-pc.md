# Audit qualité de l’application PC — 11 décembre 2026

Périmètre : `src/MS3DPRINT.Manager.Windows.Blazor`, `Ui`, `Services`, `Core` (≈ 32 000 lignes), branche
`feature/blazor-hybrid` après 1.9.0 (commit `50b2d32`). Le Compagnon Android n’est pas audité.

**Ce que fait l’application :** le logiciel d’atelier de MS3DPRINT sur Windows : clients, projets, devis, tâches,
fichiers, imprimantes Bambu en lecture seule, demandes du site et messagerie IONOS + Gmail. Les données vivent
dans le dossier Nextcloud de l’atelier ; la copie des mails reste chiffrée sur le PC.

**Charge retenue :** un seul utilisateur, une fenêtre ouverte toute la journée, deux boîtes mail, une relève
toutes les 3 minutes, des centaines de projets et quelques milliers de mails sur un an.

**Skills utilisés :** `ponytail-audit` (bugs, sécurité, charge, code mort) comme grille principale ; lentilles
perf, a11y et UX de `audit-suite` appliquées à la main pendant la lecture. Le journal réel
(`%LOCALAPPDATA%\MS3DPRINT Manager\erreurs.log`) et la taille des fichiers locaux ont été lus, pas leur contenu.

Tests au départ : Core 1018, Ui 123, Estimator 73, tous verts.

---

## Grave : à corriger

### 1. La copie des mails (72 Mo) est réécrite à chaque relève et à chaque clic
`Services/Mail/MailCenter.cs:391` (`SaveBox` à chaque passage), `:614`, `:622`, `:709`, `:740`, `:758`, `:866-870`.
- **Ce que c’est :** chaque boîte a une copie locale chiffrée (`messagerie/<id>.boite`) avec le texte et le HTML
  des mails d’un an. Sur ce PC elle pèse **72 412 326 octets**.
- **Problème :** elle est sérialisée, chiffrée (DPAPI) puis réécrite en entier toutes les 3 minutes même sans
  nouveau mail, à chaque réveil IDLE, à chaque conversation lue (marquée lue après 1,5 s), à chaque
  déplacement et à chaque brouillon enregistré (automatique toutes les 30 s pendant la frappe). Environ 150 Mo
  de mémoire passagère et une pointe de processeur à chaque fois, pendant que le verrou `gate` bloque
  l’envoi et les autres actions.
- **Correction :** n’écrire la boîte que si la relève a changé quelque chose ; compresser le JSON (GZip, déjà
  dans .NET) avant de le chiffrer, avec lecture des anciens fichiers non compressés. Rien de visible.
- **Sinon :** ralentissements, ventilateur et disque sollicités toute la journée ; risque accru avec la
  croissance de la boîte.

### 2. Les relèves mail et demandes peuvent s’arrêter en silence jusqu’au redémarrage
`MailCenter.cs:290-303`, `QuoteInbox.cs:79-93` (boucles), `QuoteInbox.cs:57,439` (`unprotect` non rattrapé
par le filtre de `:164`), `Windows.Blazor/Program.cs` (aucun `TaskScheduler.UnobservedTaskException`).
- **Ce que c’est :** deux boucles de fond lancées par `_ = …RunAsync()` dans `MainWindow.cs:241,246`.
- **Problème :** elles ne rattrapent que l’annulation. Une exception imprévue (fichier `demandes` illisible →
  `CryptographicException`, échec de chiffrement à l’écriture, bogue) sort de la boucle ; la tâche est
  ignorée, rien n’est journalisé, l’erreur n’est pas affichée et plus aucun mail ni demande n’arrive.
- **Correction :** dans chaque boucle, rattraper toute exception, l’écrire dans `ErrorLog`, l’afficher comme
  erreur de relève et continuer après le délai. Brancher `TaskScheduler.UnobservedTaskException` sur
  `ErrorLog` au démarrage.
- **Sinon :** une demande client ou un mail peut rester invisible des heures sans aucun signe.

### 3. « Écrire » depuis une demande efface sans prévenir le message en cours
`Ui/Pages/Discussions.razor:259-263` (`Compose.Fill` direct) ; comparer avec `:895` (Transférer) et
`:966` (Reprendre un brouillon) qui demandent « Remplacer le message en cours ? ».
- **Problème :** un message commencé dans la fenêtre flottante (même réduite) est remplacé par le mail au
  client ; le texte tapé depuis le dernier enregistrement automatique est perdu et l’ancien brouillon reste
  orphelin dans la boîte.
- **Correction :** poser la même question que Transférer avant de remplacer (même boîte de dialogue, Annuler
  par défaut). Seul changement visible : cette question, déjà connue ailleurs.

## Moyen : à corriger

### 4. Les chiffres de l’accueil ne correspondent pas à la liste qu’ils ouvrent
`Services/Dashboard/WorkspaceDashboardReader.cs:63` et `:67` contre `Ui/Pages/Projects.razor:470-477`.
- **Problème :** « Devis en attente » compte les projets archivés au statut À faire et oublie les projets sans
  fiche ; la liste `projets?statut=A_FAIRE` fait l’inverse. Même écart pour « N projets à compléter »
  (`projets?statut=TODO`) : les archivés sont comptés mais pas montrés. Exemple : 3 projets À faire dont 1
  archivé → l’accueil dit 3, la liste en montre 2.
- **Correction :** une seule règle de filtre, déplacée dans `Core` (`ProjectSummary`), utilisée par la page
  Projets et par l’accueil. Plus un test.

### 5. Discussions regroupe tous les mails une dizaine de fois par affichage
`MailCenter.cs:223` (`Conversations` regroupe et trie tout), appelée par `Discussions.razor:42`, `:54` (par
boîte), `:163`, `:328-343`, `:331` (`Current()`, plusieurs fois par rendu et dans `OnAfterRenderAsync`),
`ComposeWindow.razor:41` et `Shell.razor:95-100` (`Unread`).
- **Problème :** chaque rendu (un clic, une touche dans la réponse) relance le regroupement complet des
  milliers de messages d’un an, plusieurs fois.
- **Correction :** garder le résultat par (dossier, boîte) jusqu’au prochain changement de la copie
  (`Publish`). Une dizaine de lignes dans `MailCenter`, rien de visible.

### 6. Code mort hérité de l’ancienne liaison téléphone
`Core/Mobile/MobileAgenda.cs` (aucun usage), `Core/Mobile/MobileTransfer.cs` (utilisé seulement par
`MobileTransferTests.cs`). −40 lignes environ avec le test. `PcSnapshot.cs` sert encore à l’ancien stockage du
Compagnon (`Android/Services/LocalStore.cs`) : hors périmètre, à traiter avec le téléphone.

## Léger : à faire si le temps le permet

### 7. Hors ligne, le journal d’erreurs se remplit toutes les 5 minutes
`Ui/Components/UpdateWatcher.razor:56-58,67-69`. Le 10 décembre au matin : 13 lignes « Hôte inconnu
(api.github.com) ». Ne pas journaliser une vérification de mise à jour sans réseau (`HttpRequestException`).

### 8. Bordures des champs presque invisibles (accessibilité) — **changement de design, accord requis**
`wwwroot/app.css:6,12` (`--line` à 7-8 % d’opacité) utilisé par `:119` pour les champs. Contraste ≈ 1,1:1 ;
la règle WCAG 1.4.11 demande 3:1 pour repérer un champ. Proposition : une teinte `--field-line` un peu plus
marquée pour les seuls champs de saisie, dans les deux thèmes.

### 9. Lecture de la liste des comptes sans verrou
`MailCenter.cs:96,226,312` lisent `accounts` depuis l’interface pendant qu’`AddAccountAsync` /
`RemoveAccountAsync` la modifient sous verrou. Ajouter ou retirer une boîte pendant un affichage peut lever
« Collection was modified ». Rare ; corriger en publiant une copie (comme `view`).

## Points vérifiés sans problème
- **Liens entre pages** : `demandes?ref=`, `demandes?nouvelle=mail`, `discussions?ecrire=` / `modeles=1` /
  `message=`, `projets?fiche=` / `nouveau=` / `statut=` / `dossier=`, `estimations?projet=` / `devis=` /
  `modele=`, `taches?projet=` / `tache=`, `clients?fiche=` / `type=`, `dossiers?chemin=`, `rendu?modele=`,
  `visionneuse?fichier=`, `parametres?section=` : chaque paramètre est lu par la page visée et mène au bon
  élément, hormis le n° 4. `projets?nouveau=1` (accueil) fonctionne parce qu’aucun client n’a le chemin « 1 » :
  correct mais fragile.
- **Sécurité** : HTML des mails dans des `iframe` `sandbox` sans scripts ; liens externes limités à `https`
  et `mailto` (`WpfDesktop.cs:30-43`) ; mots de passe chiffrés DPAPI ; pièces jointes dans un dossier
  temporaire au nom haché.
- **Accessibilité** : `:focus-visible` global, focus visible sur les champs sans contour (`:focus-within`),
  `prefers-reduced-motion` respecté, aucun `div` cliquable sans rôle, contrastes de texte ≥ 4,5:1 dans les
  deux thèmes (`--faint` ≈ 4,9:1 clair, 5,7:1 sombre).
- **Minuteries et abonnements** : toutes libérées dans `Dispose` (PrinterCard, ProjectClassification,
  Estimations, Discussions, Shell).

## Pour les lots du plan `2026-12-11-messagerie-et-liens-entre-pages.md`
- Lot 4 « Écrire au client partout » : appeler `ComposeState` directement (la fenêtre est dans `Shell`) au
  lieu de passer par `discussions?ecrire=` qui fait quitter la page ; réutiliser la question du n° 3.
- Les paramètres de `Projects` (`statut`), `Tasks`, `Demandes` et `Discussions` ne sont lus qu’à l’ouverture
  de la page : un futur lien vers la même page déjà ouverte ne ferait rien. À traiter si un lot en ajoute.
- Lot 6 « Accueil À faire » : partir de la règle unique du n° 4.

## Lots de correction proposés

| Lot | Contenu | Visible ? | Tests |
|---|---|---|---|
| A | n° 1 et 5 : copie mail écrite seulement si changée, compressée ; conversations gardées en mémoire | non | lecture ancien format, pas d’écriture sans changement |
| B | n° 2 et 7 : relèves qui survivent à toute erreur, exceptions perdues journalisées, plus de bruit hors ligne | non | boucle qui continue après une erreur |
| C | n° 3 : question avant de remplacer le message en cours | question déjà connue | bUnit |
| D | n° 4 : une règle de filtre des projets pour l’accueil et la liste | chiffres corrigés | Core |
| E | n° 6 et 9 : code mort retiré, comptes lus sans risque | non | suites existantes |
| F | n° 8 : bordures des champs plus marquées | **oui, accord requis** | — |

**Verdict :** solide dans l’ensemble ; corriger d’abord la réécriture de la copie mail (n° 1) et les relèves
qui peuvent mourir en silence (n° 2).

**Non vérifié :** l’application n’a pas été lancée (aucune mesure réelle du temps de rendu) ; pages
RenderStudio, ModelViewer, Surveillance et imprimantes lues en surface ; projet Android hors périmètre.

## Suivi — 11 décembre 2026

Les six lots ont été acceptés par l’utilisateur et corrigés sur `feature/blazor-hybrid`, un commit chacun,
suites vertes avant chaque commit (Core 1014 après retrait de 4 tests de code mort, Ui 127, Estimator 73) :
A `e1e051c`, B `538dec3`, C `d4ee18e`, D `c0e2aa6`, E `38d758c`, F `63ae996`. Non publiés (pas de version).

Restent :
- L’application n’a pas été relancée en instance isolée : gain réel du lot A et rendu des bordures du lot F
  à constater à l’usage. La première relève réécrira la copie mail une fois, compressée.
- La copie mail garde le HTML d’un an en mémoire (≈ 140 Mo une fois chargée) : l’utilisateur la garde telle quelle.

Code devenu inutile retiré ensuite à la demande de l’utilisateur (−1 043 lignes, tests Core 1014 → 954) :
copie etat-pc pour le téléphone, méthodes jamais appelées du Compagnon, classes que seuls leurs tests
utilisaient et deux compteurs de l’accueil jamais lus. Windows et Compagnon compilent.
