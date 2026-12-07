# Atelier dans la poche — premier lot autonome

## Demande et autorisation

L’utilisateur veut travailler sur le téléphone, accéder à son atelier Nextcloud et ne plus dépendre d’un PC ouvert pour les fonctions mobiles. Il a approuvé la proposition « clients, projets et tâches, avec accès aux documents Nextcloud » par « Go ». Réaliser ce lot, sans demander à nouveau l’accord sur les choix courants. Conserver les fonctions déjà livrées de l’APK 1.4 et les modifications locales non commitées.

## Périmètre

- Lire directement les fiches clients, projets et tâches de l’atelier Nextcloud existant, sans snapshot préparé par le PC.
- Créer/modifier clients et projets ; créer/modifier/terminer les tâches et sous-tâches. Garder les identifiants et chemins des fiches existantes. Pas de suppression de client/projet, déplacement de dossier ou renumérotation dans ce lot.
- Conserver les changements et la copie consultable hors ligne. Montrer les changements localement dès leur enregistrement, puis les synchroniser vers Nextcloud.
- Parcourir les documents du dossier atelier et télécharger/ouvrir une copie des formats pris en charge par Android. Les fichiers non mis en cache demandent une connexion. Aucun transfert de fichiers vers un service tiers.
- Les achats/recettes, demandes, calendrier et surveillance hérités restent disponibles par le dossier d’échange. Leur autonomie, les caméras, le stock et les rendus ne font pas partie de ce lot.

## Architecture retenue

Connexion HTTPS authentifiée WebDAV au dossier racine de l’atelier. L’adresse exacte du dossier et un mot de passe d’application sont saisis dans les réglages Android. Les accès sont chiffrés avec Android Keystore dans le stockage privé ; ils ne sont jamais placés dans les fichiers Nextcloud ni les journaux. Ne pas importer les sessions chiffrées Windows.

Sources existantes : `.ms3dprint-manager/clients/*.json`, `projects/*.json`, `tasks/*.json`. L’identifiant d’atelier est `.ms3dprint-manager/mobile-workspace-id.txt`. Les dossiers historiques sans fiche restent parcourables dans Documents ; ne pas leur inventer une fiche automatiquement.

Les mutex de fichiers du PC ne sont pas un verrou distribué. Pour ne pas prétendre qu’un PUT conditionnel protège contre toutes les écritures du client Nextcloud PC, ne pas remplacer directement les fiches PC depuis Android. Ajouter un journal immuable partagé sous `.ms3dprint-manager/mobile-workshop/changes/{id:N}.json`. Les téléphones lisent les fiches et ce journal pour produire le même état de travail, PC éteint. Quand le PC s’ouvre, il intègre le journal avec vérification de la version de contenu et publie des reçus. Il ne faut pas attendre ce reçu pour pouvoir continuer à travailler sur le téléphone.

Cette distinction doit être expliquée dans les réglages : « Enregistré sur le téléphone », « Synchronisé avec Nextcloud », puis éventuellement « Conflit à revoir ». Le PC reprend ce travail à sa prochaine ouverture. L’ancien protocole de tâches n’est pas utilisé pour les changements de l’atelier autonome.

Chaque changement contient UUID, atelier, type, UUID de fiche, hash du contenu de départ et valeur souhaitée. Un lien ParentId représente les modifications successives d’une même fiche. Les hashes de fiche ignorent uniquement UpdatedAt, dont la valeur peut être ajustée par le PC. Tous les autres champs sont conservés dans le calcul.

Le téléchargement des fiches/journaux est borné. Une erreur de lecture ou un JSON invalide ne remplace jamais le dernier cache valide. Les fichiers inexistants d’une catégorie représentent une catégorie vide ; une erreur d’authentification ou de droits ne doit pas être traitée comme une catégorie vide.

## Concurrence et reprise

- Enregistrer chaque intention atomiquement dans le stockage privé avant toute tentative réseau.
- Envoyer les changements par création conditionnelle (`If-None-Match: *`) ; un fichier existant est relu et comparé, jamais remplacé.
- Garder les intentions envoyées et les reçus liés au hash du changement. Un changement d’adresse, de compte ou d’identifiant d’atelier ne réaffecte pas les intentions à un autre atelier.
- L’état mobile est une projection déterministe : les branches qui partent du même contenu avec des valeurs différentes sont des conflits, pas une sélection selon l’horloge du téléphone.
- Une réception hors ordre attend son parent ; elle n’est pas rejetée définitivement parce que Nextcloud a synchronisé le fils avant le père.
- Le PC vérifie sous les verrous existants le contenu de départ, les relations client/projet et les doublons de codes, références et chemins. S’il diverge, il conserve sa fiche et publie un conflit avec la proposition mobile intacte.
- Un redémarrage après écriture de la fiche mais avant écriture du reçu reconnaît le contenu souhaité et ne crée pas une deuxième fiche.
- Les modifications d’identité technique (Id, FolderName, RelativePath, ClientCode, Reference, ClientId d’un projet existant) sont interdites dans ce lot. Les noms affichés, contacts, notes, descriptions, statut, échéance et priorité sont modifiables.
- Les références de nouveaux projets suivent `ProjectReferenceGenerator`. Une collision indépendante entre appareils reste un conflit explicite ; ne pas écraser ou renuméroter un projet existant.

## Fichiers et limites

Un changement : 256 Kio maximum. Une lecture de métadonnée : 256 Kio. Listage WebDAV : 4 Mio et 10 000 entrées au maximum ; synchronisation de métadonnées/journaux : 32 Mio au total. Document : 32 Mio maximum. Les dépassements arrêtent la lecture avec un message et conservent le cache et les intentions. Pas de suppression automatique des journaux partagés dans ce lot.

Valider chaque chemin relatif : pas de racine absolue, traversée, antislash, lien externe ou saut hors du dossier autorisé. Les URL listées doivent être de même origine et sous le dossier demandé ; refuser les redirections des requêtes authentifiées. HTTPS obligatoire en production ; aucun contournement de certificat.

## Interface

Dans Plus : « Connexion directe Nextcloud » pour les réglages et « Mon atelier » pour le travail autonome. Quand un atelier autonome est chargé, les onglets Atelier et Projets donnent accès aux données autonomes. Garder un accès explicite à la copie PC pour calendrier/demandes et au serveur séparé existant.

Quatre sections dans Mon atelier : Clients, Projets, Tâches, Documents. Recherche, détails et formulaires adaptés au téléphone ; date de synchronisation et état hors ligne visibles. Les formulaires conservent le brouillon en cas d’erreur et confirment l’abandon d’un brouillon ou tout retrait utilisateur. Aucun bouton destructif ne reçoit le focus par défaut.

Les conflits présentent la proposition conservée et permettent de la reprendre après lecture de l’état actuel. L’enregistrement n’est annoncé qu’après persistance locale ; « Synchronisé » exige la lecture de vérification du fichier Nextcloud.

## Validation et livraison

Tests de transport avec serveur/handler WebDAV simulé, y compris authentification, redirection, limites, chemins malveillants et reprise. Tests de projection/fourches, hors ordre, échec réseau, cache et changement d’atelier. Tests de reprise PC clients/projets/tâches et des dossiers créés. Tests headless des formulaires et navigation Android sur émulateur isolé. Aucune connexion au vrai compte Nextcloud sans configuration par l’utilisateur.

Versions proposées : APK 1.5/code 6 et Windows 1.5.19. Livrer localement sous les noms habituels, comparer les SHA256, conserver les versions précédentes dans outputs/backups. Pas de commit, tag, publication distante, installation sur téléphone réel ou instance supplémentaire du PC.

## Sources techniques consultées

- [WebDAV Nextcloud : fichiers et dossiers](https://docs.nextcloud.com/server/stable/developer_manual/client_apis/WebDAV/basic.html) : accès authentifié, listing et opérations de fichiers.
- [Accès WebDAV utilisateur](https://docs.nextcloud.com/server/stable/user_manual/en/files/access_webdav.html) : adresse WebDAV et mot de passe d’application.
