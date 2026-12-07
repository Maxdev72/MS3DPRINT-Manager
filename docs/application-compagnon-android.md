# Application compagnon Android

Mise à jour : 6 décembre 2026 (version 1.5, préparation locale).

## Mise à niveau 1.5 — mon atelier autonome

**Clients, projets et tâches peuvent désormais être consultés et modifiés depuis le téléphone sans PC ouvert.** L’APK lit les fiches et le journal de travail directement dans le dossier atelier Nextcloud. Elle conserve une copie privée et les changements hors ligne. Les dossiers historiques sans fiche restent accessibles dans Documents ; ils ne sont pas transformés automatiquement en fiches.

Dans **Plus → Connexion directe Nextcloud**, renseigner l’adresse HTTPS WebDAV du **dossier racine de l’atelier** (pas seulement Echanges mobile), l’identifiant et un mot de passe d’application. L’adresse WebDAV se trouve dans Nextcloud, Fichiers → Paramètres ; le mot de passe d’application se crée dans Paramètres personnels → Sécurité. Aucun accès n’est demandé dans le chat. Les accès sont chiffrés dans le stockage privé Android et ne sont jamais publiés dans Nextcloud.

**Mon atelier autonome** propose Clients, Projets, Tâches et Documents. Quand cette connexion est chargée, les onglets Atelier et Projets utilisent ces données. Créer/modifier un client permet le nom affiché, le contact, l’e-mail, le téléphone, l’adresse et les notes. Les projets proposent client à la création, titre, description, notes, statut, priorité et échéance. Les tâches réutilisent l’éditeur avec sous-tâches et achèvement. Les identifiants, codes, références et chemins existants restent fixes ; il n’y a pas de suppression client/projet dans ce lot.

Un enregistrement est d’abord durable sur le téléphone. La synchronisation transmet un changement immuable à Nextcloud ; un autre téléphone connecté au même atelier peut le lire sans attendre le PC. À sa prochaine ouverture, Manager PC 1.5.19 reprend ces changements et crée les dossiers des nouveaux clients/projets. Si une fiche PC a changé entre-temps, la proposition mobile reste disponible dans les conflits, sans écrasement silencieux. Une reprise de création projet évite les références déjà signalées en collision.

**Documents permet de parcourir et ouvrir/télécharger une copie des documents existants** du dossier atelier, jusqu’à 32 Mio par fichier. Les dossiers et fichiers déjà mis en cache restent accessibles hors ligne. Un fichier jamais téléchargé demande du réseau. L’ajout de photos ou fichiers aux nouveaux projets ne fait pas partie de cette livraison ; leurs dossiers standards apparaissent après la reprise par le PC. Aucun rendu ou lecteur 3D Android n’est ajouté.

Les achats/recettes, demandes, calendrier et surveillance gardent leur fonctionnement précédent via le dossier d’échange. **Plus → Calendrier et demandes (copie PC)** permet de retrouver la vue historique. Les caméras et notifications instantanées restent hors de ce lot. Le partage de la copie PC peut être désactivé sans bloquer la reprise du journal autonome ; si le journal arrive avant son identifiant d’atelier, le PC attend la synchronisation de cet identifiant.

Une déconnexion conserve les copies privées et intentions associées à l’ancienne connexion. Reconnecter le même compte et dossier permet de les retrouver. Changer de compte avec des intentions non envoyées demande confirmation. HTTPS est obligatoire, les redirections authentifiées sont refusées et les erreurs réseau ne remplacent pas la copie valide.

Validation de livraison : tests de transport WebDAV simulé, moteur hors ligne, conflits et reprise PC, contrôles headless des formulaires et essais de navigation sur émulateur isolé. Le compte Nextcloud réel, le fournisseur Android réel et un téléphone ARM64 restent à configurer et essayer ; ne pas assimiler les fixtures à un test du compte de production.

## Mise à niveau 1.4 — surveillance des imprimantes

Avec Manager PC 1.5.18, **Plus → Surveillance des imprimantes** et le raccourci dans **Atelier** affichent les dernières observations du PC : état, progression, couches, temps restant, températures et alertes HMS. Les imprimantes actives sans connexion apparaissent « À configurer sur le PC ». Les codes d’accès imprimante restent sur le PC.

Le PC doit être ouvert et connecté aux imprimantes. Il publie toutes les trois minutes ; le délai de synchronisation Nextcloud s’ajoute. La page Android relit les fichiers disponibles toutes les 60 secondes lorsqu’elle est visible et au retour au premier plan. Actualiser ne force pas la synchronisation du fournisseur Nextcloud Android.

La date de dernière observation est distincte de la publication. Après dix minutes, « Données anciennes » avertit que les valeurs peuvent avoir changé. En cas de panne ou de fichier incomplet, la dernière copie valide reste consultable avec un avertissement. Ce sont les alertes actives de la dernière observation, sans historique garanti entre deux publications et sans notification Android instantanée.

Le cache est désormais associé au dossier choisi : changer d’atelier ne réaffiche pas la copie de l’ancien. Après passage d’une version antérieure à 1.4, effectuez une première actualisation pour recréer ce cache ; les saisies et tâches en attente sont conservées.

Les caméras restent sur le PC dans cette livraison. Le choix entre images via Nextcloud et vidéo directe sur le réseau de l’atelier est encore à préciser.

## Mise à niveau 1.3 — modification des tâches

Avec Manager PC 1.5.17, **Atelier > Tâches** propose **Nouvelle tâche** et **Modifier la tâche** : titre, notes, échéance, priorité, projet, état terminé et sous-tâches. Enregistrer conserve d’abord l’intention sur le téléphone. Elle est envoyée au dossier Nextcloud, puis appliquée par le PC lors de sa publication suivante (au démarrage, toutes les trois minutes ou avec Publier maintenant). Le PC doit être ouvert ; le délai inclut la synchronisation Nextcloud.

Les états distinguent enregistrement local, transmission, attente du PC, application et conflit. Une seule modification est en attente par tâche. Les changements ne sont pas déclarés appliqués avant le reçu du PC. Une modification plus récente du PC bloque l’ancienne proposition ; **Revoir la proposition** conserve les champs souhaités et montre la version PC avant une nouvelle soumission. Les nouvelles tâches apparaissent dans la liste publiée après le retour du PC. Les tâches ne peuvent pas être supprimées depuis ce lot ; retirer une sous-tâche ou une date demande confirmation.

Le protocole lie chaque intention à un identifiant persistant d’atelier, à la version de tâche publiée et à une empreinte de contenu. Les reçus sont conservés dans `.ms3dprint-manager/mobile-task-receipts` ; les intentions traitées sont archivées sous `Echanges mobile/Traites/Modifications`. Il ne s’agit pas d’un verrou distribué entre plusieurs PC : un seul Manager PC applique les commandes de cet atelier. Les anciens PC et snapshots restent en consultation.

Le test `tools/android/task_edit_smoke.py`, après compilation de `tools/MobileTaskBridgeSmoke`, vérifie sur émulateur isolé la modification appliquée et son reçu, le conflit sans écrasement, puis la création sans doublon. Le petit outil PC refuse les dossiers réels et travaille uniquement dans un dossier fictif vide créé pour ce test.

## Mise à niveau 1.2 — atelier Nextcloud

L’atelier Nextcloud reste la source principale. La barre du bas contient **Saisir**, **Projets**, **Atelier**, **Activité** et **Plus**. Les envois et réglages se trouvent sous Plus. L’accès Serveur est conservé comme connexion séparée ; il ne modifie pas les projets du dossier Nextcloud.

**Atelier** permet de consulter les tâches et sous-tâches (notes, échéances et projet lié), un calendrier mensuel des échéances et relances, les demandes du site (étape, prochaine action, coordonnées et description) et les contacts clients. La recherche ignore les accents. Les éléments terminés sont masqués par défaut. La date de publication du PC reste visible. Les pièces jointes des demandes et les événements Google Agenda ne sont pas inclus ; les modifications des projets, tâches et demandes restent à faire sur le PC.

Les nouveaux champs sont publiés par Manager PC **1.5.16**. Installer seulement l’APK sur un atelier encore en 1.5.15 ou plus ancien conserve les fonctions historiques et affiche une explication dans les nouvelles vues. Une fois le PC mis à jour, publier l’état depuis **Paramètres → Application mobile**, puis actualiser le téléphone. Les anciennes APK continuent à lire les champs historiques.

Les saisies non envoyées ne sont plus supprimées de la liste quand l’historique dépasse 120 lignes. Les transferts sont relus et comparés avant suppression de l’original local ; une copie interrompue est réécrite si elle correspond au début du fichier attendu. Un fichier différent n’est pas écrasé. Un échec de sauvegarde est signalé, et un état local illisible n’est jamais remplacé automatiquement par un historique vide.

La compilation ne publie ni n’installe automatiquement une mise à jour. La signature de débogage reste destinée à l’installation directe ; aucun passage au Play Store n’est inclus.

## Rôle
Le téléphone sert à **noter sur le terrain** (achats, recettes, photos de tickets, factures PDF) et à **consulter** l’atelier (projets, activité, seuils). Il n’écrit jamais dans les registres du PC :

- il dépose de petits fichiers (`achat-….json`, `recette-….json` et leur photo ou PDF) dans le dossier « Echanges mobile » de l’espace de travail, synchronisé par Nextcloud ;
- le PC lit ces fichiers et propose de les importer (boutons « Téléphone » des pages Achats et Recettes) : rien n’entre dans le livre ou le registre sans confirmation ;
- en sens inverse, le PC publie `etat-pc.json` dans le même dossier (projets, clients, activité de l’année, seuils, fournisseurs récents). Le téléphone le lit, sans jamais le modifier.

## Fonctions historiques
Les composants visuels communs (cartes à section, puces, indicateurs, logo, carte de synthèse) sont dans `Ui/Look.cs`.

- **Saisir** : Achat ou Recette. Date, fournisseur ou client (suggestions), libellé, montant (clavier numérique), règlement, pièce, projet, pièce jointe (appareil photo, galerie ou PDF). Les erreurs s’affichent sous le champ concerné. Une recette peut être mixte (part marchandises).
- **Projets** : recherche, filtres (Actifs, Devis, En cours, Terminés, Archivés), fiche avec échéance, priorité et bilan (estimé, encaissé, reste, achats). Depuis la fiche, « Noter un encaissement » ou « Noter un achat » préremplit la saisie (le reste à encaisser est proposé comme montant).
- **Activité** : chiffre d’affaires encaissé de l’année, marchandises et prestations, achats payés, graphique mois par mois, seuils d’activité (barres de progression), nombre de saisies à importer.
- **Envois** : historique avec l’état de chaque saisie (Envoyé, En attente, À renvoyer), bouton « Réessayer l’envoi », suppression d’une saisie non envoyée (avec confirmation).
- **Réglages** : choix du dossier d’échange, test d’accès, actualisation de l’état du PC, explications.

## Lecture des documents
Une photo, une capture d’écran, une image de la galerie ou un PDF (par la galerie ou « Partager ») est lu sur le téléphone : ML Kit (modèle intégré à l’application, pas de réseau) reconnaît le texte, puis le même moteur que sur le PC (`Core/Recognition`) trouve montant, date, numéro, fournisseur ou client, règlement. Achat ou recette est choisi selon le document quand il est identifiable. Seuls les champs vides, ou remplis par une lecture précédente, sont renseignés : ce que vous avez tapé n’est jamais écrasé. Un bandeau indique ce qu’il faut vérifier en priorité.

## Fonctions utiles
- **Hors ligne** : une saisie est d’abord enregistrée sur le téléphone puis envoyée. Si le dossier est injoignable, elle attend et repart toute seule (au démarrage, au retour dans l’application ou avec « Réessayer »).
- **Facture reçue par e-mail** : depuis une autre application, « Partager » puis « MS3DPRINT Compagnon ». Le PDF est lu sur le téléphone (même lecteur que sur le PC) : numéro, montant, client et nature sont préremplis, il reste à indiquer la date de paiement.
- **Robustesse** : la saisie en cours est conservée si Android ferme l’application (par exemple pendant que l’appareil photo est ouvert), et la photo prise est retrouvée au retour.
- **Bouton retour** : ferme une feuille, puis une fiche projet, puis revient à « Saisir », puis met l’application en arrière-plan.

## Première utilisation
1. Installer `MS3DPRINT Compagnon.apk` (autoriser l’installation depuis la source utilisée ; sur Samsung, désactiver temporairement Auto Blocker).
2. Vérifier dans Nextcloud que le dossier « Echanges mobile » de l’espace de travail est synchronisé sur le téléphone.
3. Dans l’application : Réglages > « Choisir le dossier d’échange », sélectionner ce dossier. Le choix est mémorisé.
4. Sur le PC : laisser MS3DPRINT Manager ouvert quelques minutes pour qu’il publie l’état de l’atelier (Paramètres > Atelier > Application mobile permet de le publier tout de suite ou de désactiver la publication).

## Fabrication
Le projet `src/MS3DPRINT.Manager.Android` n’est volontairement pas dans `MS3DPRINT.Manager.sln` : il demande la charge de travail .NET Android et un JDK. Installés le 25 octobre 2026 : `dotnet workload install android`, JDK 21 (Microsoft OpenJDK), plateforme Android SDK 36.

```bash
dotnet build src/MS3DPRINT.Manager.Android -c Release -p:JavaSdkDirectory="C:/Program Files/Microsoft/jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="C:/Users/<utilisateur>/AppData/Local/Android/Sdk" -p:AcceptAndroidSDKLicenses=True
```

Fichier produit : `src/MS3DPRINT.Manager.Android/bin/Release/net10.0-android/fr.ms3dprint.compagnon-Signed.apk` (arm64 et x86_64, signé avec la clé de débogage : suffisant pour une installation directe, pas pour une publication).

## Test sur émulateur
Image Android 16 (x86_64, Google APIs) créée avec `avdmanager` sous le nom `compagnon_test`.
Le test automatisé utilise la résolution de référence 1080 × 2400 ; les vues ont aussi été inspectées sur un écran 720 × 1280, avec un envoi d’achat vérifié manuellement.

```bash
python tools/android/smoke.py
```

Le script installe l’application à neuf, choisit le dossier d’échange avec le sélecteur Android, vérifie la lecture de l’état du PC (`tools/android/etat-pc-exemple.json`, données fictives), les tâches, le calendrier, les demandes et les clients, note un achat et contrôle le fichier déposé : 16 vérifications. Il vérifie aussi le bouton retour. Il refuse un téléphone réel, car il réinitialise son atelier fictif ; utiliser un émulateur isolé avec `ANDROID_SERIAL`. Limites de `adb` : le texte saisi doit être sans accent.

Autres parcours vérifiés à la main sur l’émulateur : appareil photo, envoi avec photo, facture PDF réelle lue et préremplie (par la galerie et par « Partager », y compris application fermée), dossier devenu inaccessible puis retrouvé, saisie et photo récupérées après un arrêt forcé, validations, suppression avec confirmation.

## Pièges rencontrés
- `AndroidLinkMode=None` fait avorter le moteur Mono au démarrage (« class-init … instance_size ») : ne pas le remettre.
- L’activité d’Avalonia exige un thème AppCompat (`Theme.AppCompat.NoActionBar`).
- Le projet ne peut pas avoir un espace de noms `MS3DPRINT.Manager.Android` : il masque les types `Android.*` ; l’espace de noms est `MS3DPRINT.Manager.Companion`.
- Les icônes sont tracées en contour (un remplissage cache les lignes ouvertes).
- Android 13+ n’appelle plus `OnBackPressed` : le bouton retour passe par `OnBackPressedDispatcher`.
- Les applications Java de l’émulateur ne voient pas les certificats que Windows accepte (antivirus qui inspecte le trafic) : lancer `sdkmanager` avec `JAVA_TOOL_OPTIONS=-Djavax.net.ssl.trustStoreType=Windows-ROOT`.

## Limites connues
- La version 1.5 est vérifiée sur émulateur x86_64 ; l’essai sur téléphone arm64 et le compte Nextcloud réel reste à effectuer.
- Les saisies de type « devis » et la modification d’une ligne déjà envoyée se font sur le PC.
- Dans le mode historique par dossier d’échange, les projets et clients restent une copie publiée par le PC. La connexion directe de la version 1.5 donne accès aux fiches et au journal de travail sans PC ouvert.
