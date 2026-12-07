# Surveillance des imprimantes dans l’APK — proposition de conception

Date : 5 décembre 2026. Document de préparation ; aucune modification du programme n’est réalisée par ce document.

## Objectif et périmètre

Consulter sur le téléphone l’état des imprimantes, la progression, les couches, le temps restant, les températures et les alertes, en conservant l’atelier Nextcloud existant. Préparer également l’accès aux caméras. L’APK reste un outil de consultation des machines : aucun démarrage, arrêt, déplacement ou changement de température depuis le téléphone.

La demande actuelle porte sur le plan d’implémentation. La décision sur le mode caméra est en attente de réponse à la question présentée dans le chat. Les lots 1 à 3 du plan sont indépendants de cette décision ; le lot 4 décrit la proposition « images via Nextcloud » et reste conditionnel. La vidéo directe nécessite son propre plan avant réalisation.

## État du code vérifié

- Android : Avalonia 12.1.4, .NET 10 Android, version 1.3/code 4. Référence uniquement Core ; aucune surveillance ni bibliothèque de lecture vidéo intégrée.
- PC : application Windows Blazor Hybrid, version préparée 1.5.17. `Services/Printers/PrinterMonitor.cs` fournit déjà les états et annonces ; son namespace historique `Desktop.Printers` ne désigne pas le projet d’interface Avalonia abandonné.
- `Core/Printers/BambuReport.cs` contient les états, températures, couches, progression et codes HMS.
- `CameraFeed` et `CameraHub` mutualisent les connexions caméra du PC. JPEG pour les familles A1/P1 ; RTSP décodé par LibVLC pour les autres familles identifiées dans le code. Cette distinction devra être vérifiée sur les modèles réellement utilisés.
- Les connexions et codes d’accès restent dans `PrinterConnectionStore`, sur le PC. Ils ne sont pas présents dans l’atelier Nextcloud.
- `MobilePublisher` écrit `etat-pc.json` après 6 secondes au démarrage puis toutes les 3 minutes, uniquement si le partage mobile est activé et que le mode atelier local est utilisé.
- L’APK lit ce fichier par le dossier Android sélectionné ; il conserve une copie locale en cas de panne. La limite du JSON est de 4 Mio.

## Solutions comparées

| Solution | Avantages | Contraintes |
|---|---|---|
| États et images périodiques via Nextcloud | Réutilise l’atelier ; pas de codes imprimante sur le téléphone ; consultation à distance possible si Nextcloud synchronise les fichiers | PC ouvert et connecté aux imprimantes ; données différées ; images fixes |
| Connexion directe du téléphone aux imprimantes | État et caméra en direct ; indépendance du PC pendant la consultation | Même réseau ou VPN ; saisie et protection des accès sur Android ; transports vidéo et modèles à valider |
| Relais vidéo accessible sur Internet | Vidéo à distance | Nouveau service à exploiter, authentification et hébergement ; dépasse le besoin actuellement confirmé |

Recommandation : commencer par les états et alertes via Nextcloud. Ajouter les images périodiques si ce mode répond au besoin caméra. Préparer la vidéo directe seulement si elle est demandée ; ne pas présenter Nextcloud comme un transport de vidéo en direct.

## Contrat et exactitude de l’affichage

Ajouter `MonitoringVersion = 1` et `Printers` comme propriétés facultatives de `PcSnapshot`, sans changer `CurrentVersion = 1`. Un ancien APK ignore ces ajouts. Un nouvel APK explique qu’une mise à jour du PC est nécessaire si le bloc manque.

Chaque imprimante exportée a son identifiant, son nom, son modèle, un état de connexion explicite, l’état Bambu éventuel, la date de dernière réception du statut et les alertes traduites sur le PC. Exporter aussi les imprimantes actives sans connexion configurée : elles apparaissent « À configurer sur le PC ».

La date de dernière réception est capturée à la réception MQTT, pas au moment de la publication Nextcloud. Une dernière impression connue n’est jamais présentée comme une observation actuelle si les données ont vieilli. Après 10 minutes sans observation, afficher « Données anciennes » ; afficher les dates d’observation et de publication séparément. Une heure future de plus de 2 minutes affiche « Horloge à vérifier ».

Les erreurs exportées sont des codes bornés (`NotConfigured`, `Connecting`, `Offline`, `ReadError`), sans message réseau brut. Aucun hôte, numéro de série d’authentification, code d’accès, URL authentifiée ou objet `PrinterConnection` dans les données mobiles.

Les alertes sont les alertes actives de la dernière observation. Les fins d’impression ou erreurs survenues entre deux synchronisations ne constituent pas un historique garanti. Aucune notification Android en arrière-plan ni notification instantanée promise dans cette première livraison.

## Interface Android

Entrée « Surveillance » dans Plus, avec accès également depuis Atelier. Garder les cinq onglets actuels. Cartes empilées : nom/modèle, état, progression textuelle, temps restant, couches, températures et alertes. Pas de valeur inventée pour les champs absents ; afficher « — ».

Afficher « Dernier état reçu le … » et « Dernière publication du PC … ». Actualiser relit le dossier choisi ; cela ne force ni le PC ni le fournisseur Nextcloud Android à synchroniser. Rafraîchissement local toutes les 60 secondes uniquement pendant l’affichage de la page, et au retour au premier plan. Une panne conserve les données précédentes avec un avertissement visible.

## Caméra : proposition conditionnelle par images

Option désactivée par défaut : « Partager des images des caméras avec le téléphone ». Expliquer que les images seront stockées dans l’atelier Nextcloud et pourront être synchronisées aux appareils qui y ont accès.

Une image par imprimante et par cycle de publication au maximum, sans enregistrement vidéo. Réutiliser `CameraHub` avec acquisition/libération équilibrées ; ne pas ouvrir une deuxième connexion si la surveillance PC utilise déjà la caméra. Attendre au plus 8 secondes une image nouvelle. Une image antérieure reste consultable avec sa vraie date, sans être annoncée comme nouvelle.

Fichiers JPEG indépendants, 1 Mio maximum, 1280 × 720 pixels maximum, nom immuable lié à l’atelier, à l’imprimante et au SHA256. Réduire l’image sur le PC avant export. Le JSON ne contient que le nom, l’empreinte, la taille et la date de réception. Ne jamais intégrer les octets au JSON.

Écrire l’image atomiquement avant la référence JSON. Nextcloud peut synchroniser dans un autre ordre : Android affiche « Image en cours de synchronisation » et réessaie sans effacer une image valide. Une image corrompue est rejetée. Cache Android : une image par couple atelier/imprimante, 32 Mio maximum au total. Ne pas réutiliser un cache d’un autre atelier.

Échange PC : conserver les deux dernières images par imprimante, plus les fichiers de moins de 24 heures ; retirer uniquement les fichiers reconnus du protocole qui ne sont plus référencés, sous verrou de publication. Les fichiers d’utilisateur ne sont jamais concernés. L’interface ne propose aucun retrait de données sans confirmation.

## Conditions de validation

- Compatibilité anciens/nouveaux PC et APK ; état périmé visible ; valeurs absentes et imprimantes hors ligne traitées.
- Aucun secret dans les JSON et JPEG publiés, noms de fichiers et journaux mobiles.
- Le partage désactivé n’écrit aucun fichier et n’acquiert aucune caméra.
- Erreur caméra sans blocage de la publication des tâches, projets et états.
- Tests isolés, reprise après interruption, ordre de synchronisation inversé, retour Android et changement d’atelier.
- Essai sur téléphone ARM64 et imprimantes réelles nécessaire avant de déclarer les caméras compatibles. Les tests simulés seuls ne prouvent pas cette compatibilité.

## Livraison prévue

Versions proposées si les lots sont livrés ensemble : APK 1.4/code 5 et Windows 1.5.18, à revérifier au moment de la réalisation. Produire les fichiers habituels de livraison, sans variante de nom. Pas de commit, installation, tag ou publication GitHub dans la demande de plan.
