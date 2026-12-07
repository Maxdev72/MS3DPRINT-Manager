# Édition des tâches Android via Nextcloud

## Périmètre

L’utilisateur demande la poursuite du portage et conserve l’atelier Nextcloud principal. Ce lot rend les tâches modifiables depuis l’APK : création, titre, notes, date, priorité, rattachement au projet, état terminé et sous-tâches. Il prolonge la livraison locale Android 1.2 / PC 1.5.16, sans publication ni installation sur le poste réel.

## Échanges

Le téléphone conserve chaque intention dans son stockage privé avant de déposer `modification-tache-{id}.json` dans Echanges mobile. L’intention nomme l’atelier par un GUID persistant et la version de tâche publiée par le PC. Le PC applique les changements lorsqu’il publie l’atelier, via TaskStore et ses validations ; les achats et recettes gardent leur import confirmé existant.

Chaque commande reçoit `resultat-tache-{id}.json` : Applied, Conflict ou Rejected. Le reçu privé du PC contient l’empreinte de la commande et reste conservé pour éviter un second traitement ; son export peut être répété. Une coupure après écriture de tâche mais avant reçu est reconnue par la comparaison de l’état demandé et de l’état actuel, sans changer à nouveau la version. Les commandes traitées sont archivées sous Traites. Une erreur de lecture/écriture conserve la commande pour la tentative suivante.

## Sécurité des données

Un autre GUID d’atelier, un identifiant incohérent, une taille supérieure à 512 Kio ou des champs invalides sont refusés. Une version différente n’est acceptée que si l’état souhaité est déjà atteint ; sinon le PC ne change rien et renvoie Conflict. Aucun chemin arbitraire, suppression de tâche ni message e-mail n’est transmis. Les champs non édités comme l’ordre et la date de création sont préservés.

Le téléphone conserve l’intention jusqu’au reçu, même après redémarrage. Une seule intention non résolue est autorisée par tâche. Les anciens snapshots restent consultables mais n’activent pas l’édition. Le PC est l’unique autorité qui applique ces commandes ; Nextcloud n’est pas un verrou distribué entre plusieurs PC indépendants.

## Interface et validation

L’éditeur utilise les composants Android existants et conserve les saisies si l’enregistrement échoue. La tâche reste explicitement en attente jusqu’au reçu du PC. Les sous-tâches se cochent dans l’éditeur ; toute suppression d’une sous-tâche demande confirmation. Les conflits conservent la proposition et nécessitent une nouvelle lecture avant nouvelle soumission.

Les tests couvrent création, modification, doublon, crash après écriture, conflit, mauvais atelier, reprise de file locale et reçu falsifié. Les builds .NET conservent leurs binlogs. L’émulateur utilise un atelier fictif isolé ; aucune donnée réelle n’est modifiée.
