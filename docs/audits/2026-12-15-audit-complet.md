# Audit et critique complets — PC et Compagnon (15 décembre 2026)

Méthode : lecture du code à risque (synchronisation Nextcloud, écritures disque, mail, connexion du téléphone),
recherche des motifs dangereux dans tout `src/` (erreurs avalées, `async void`, attentes bloquantes, HTML injecté),
tests lancés, puis l'application PC lancée en instance isolée (`MS3DPRINT_DATA_DIR`, atelier vide rempli à la main :
1 client, 1 projet, 3 tâches, 1 demande) et parcourue page par page (20 routes) avec contrôles automatiques
(titre, éléments sans nom, débordement). Compagnon 1.13.2 (build Debug) installé sur l'émulateur isolé et parcouru
en lecture seule (aucune synchronisation, aucune modification). Rien n'a été modifié dans le code.

Charge supposée : une personne, un PC, un ou deux téléphones, un atelier de quelques dizaines de clients et projets
qui grandit pendant des années.

**Ce que fait le logiciel :** MS3DPRINT Manager gère un atelier d'impression 3D : clients, demandes, devis
(estimations), projets et leurs fichiers, tâches, calendrier, mail IONOS/Gmail et surveillance des imprimantes Bambu.
Le PC est une application Blazor dans une fenêtre Windows ; le Compagnon Android lit et modifie le même atelier
directement sur Nextcloud, par un journal de changements que le PC reprend.

## État général

- **Tests : 954 (Core) + 140 (interface) réussis, 0 échec.** Compilation PC et Android sans erreur.
- **Sécurité solide.** Transport WebDAV strict (HTTPS seul, pas de redirection, chemins vérifiés, lectures bornées,
  XML sans DTD) ; mot de passe d'application chiffré par le Keystore Android (AES-GCM) ; mails HTML affichés dans
  une iframe sans script avec CSP `default-src 'none'` ; éditeur de mail nettoyé à l'entrée ; fichiers exécutables
  repérés ; liens et jonctions refusés dans l'espace de travail. Aucune faille trouvée.
- **Aucune erreur** dans le journal de l'instance de test, aucun élément interactif sans nom, aucun débordement
  horizontal à 1600 px sur les 20 pages.
- Les 36 `catch { }` relevés sont tous des nettoyages (fichiers temporaires, JS déconnecté) ou commentés : pas de perte
  de données cachée.

## À corriger d'abord

1. **Le téléphone cessera de synchroniser après environ 10 000 changements** (`Core/Workshop/WorkshopSession.cs:156-192`, `WebDavWorkshopRemote.cs:175`)
   - **Ce que c'est :** chaque modification faite sur le téléphone crée un fichier dans `mobile-workshop/changes/`,
     et le PC répond par un fichier dans `receipts/`. Chaque synchronisation liste ces deux dossiers en entier.
   - **Problème :** rien ne les vide jamais. Un listage est refusé au-delà de 10 000 entrées (ou 4 Mio de réponse).
     À 20 gestes par jour (tâches cochées, fiches modifiées), la limite tombe vers un an et demi ; dès lors toute
     synchronisation échoue avec « Le dossier dépasse 10 000 entrées », et un téléphone neuf ne peut plus se connecter
     (il télécharge tout le journal dans un budget de 32 Mio).
   - **Correctif :** le PC, après avoir publié un reçu, range les paires changement + reçu de plus de 30 jours dans un
     sous-dossier `archives/AAAA-MM/` que le téléphone ne liste pas. Le téléphone garde déjà sa copie privée.
   - **Si on ne fait rien :** panne du Compagnon sans retour possible côté téléphone, au pire moment.

2. **« Devis en attente » compte des projets, pas des devis** (`Services/Dashboard/WorkspaceDashboardReader.cs:63-64`, `Ui/Pages/Home.razor:107-111`)
   - **Ce que c'est :** la tuile de l'accueil montre le nombre de projets au statut « À faire ».
   - **Problème :** constaté dans l'instance de test : aucun devis, un projet tout neuf → « Devis en attente : 1 ».
     Le même projet compte aussi dans « Projets en cours ». Tout projet créé gonfle le chiffre des devis.
   - **Correctif :** soit compter les vraies estimations non acceptées, soit renommer la tuile « Projets à démarrer ».
   - **Si on ne fait rien :** le chiffre le plus commercial de l'accueil est faux dès le premier projet.

3. **Une photo prise sur le téléphone est jetée si Android ferme l'application pendant la prise** (`Android/CameraCapture.cs:43-56`)
   - **Ce que c'est :** pendant que l'appareil photo est ouvert, Android peut fermer le Compagnon pour libérer de la
     mémoire (fréquent sur les téléphones modestes).
   - **Problème :** au retour, la photo est retrouvée grâce au marqueur… puis supprimée (`file.Delete()`) car elle n'a
     plus de projet. Aucun message.
   - **Correctif :** écrire aussi l'identifiant du projet dans le marqueur, et au retour la mettre dans la file d'envoi
     de ce projet (`uploads/`) avec un message « Photo ajoutée à … ».
   - **Si on ne fait rien :** photos de pièces ou de livraisons perdues sans le savoir.

## À corriger ensuite

4. **Le travail en cours n'est pas enregistré dans Git** — 25 fichiers modifiés (+1 005 / −372 lignes) depuis
   v1.13.2, plus 2 nouveaux fichiers (`ImageThumbnailFiles.cs`, `ImageThumbnailTests.cs`). Les tests passent avec ces
   changements. Un commit sur `feature/blazor-hybrid` les met à l'abri.

5. **Le bouton Réglages du téléphone ressemble à un soleil** (`Android/Ui/Ui.cs`, `Glyph.Gear`)
   - Le dessin « Gear » est un cercle avec 8 rayons : c'est l'icône de luminosité, celle qui change le thème sur le PC.
     Constaté sur les six onglets. → un vrai engrenage (dents), ou le mot « Réglages ».

6. **Le bouton + du téléphone cache la fin des listes** (Journée, Projets, Clients)
   - Le bouton flottant recouvre la flèche ou le compteur de la dernière ligne visible (constaté sur l'émulateur), même
     en fin de défilement. → marge basse de ~88 dp sous chaque liste.

7. **Accueil du Compagnon : quatre tuiles géantes avant le travail**
   - « 8 en retard / 0 / 6 projets / 0 » prennent 60 % de l'écran ; la première tâche n'apparaît qu'en bas. Les zéros
     prennent autant de place que les urgences, et « 6 projets en cours » est en vert comme une bonne nouvelle.
     → une ligne de résumé (« 8 en retard · 6 projets ») et les prochaines actions tout de suite.

8. **Mêmes mots, sens différents entre PC et téléphone**
   - Le téléphone a un onglet Projets « Devis · 3 », le PC « Actifs / Terminés » seulement. Le téléphone dit « Agenda »
     et « Journée », le PC « Calendrier » et « La journée ». Les références de demandes mélangent trois formats
     (`MS3-2412-018`, `D-2612-T001`, `D-2612-001`) dans la même liste. → un seul vocabulaire et un seul format affiché.

9. **Estimations affiche une erreur avant toute saisie** (`Ui/Pages/Estimates.razor`)
   - À l'ouverture d'un atelier sans filament : message rouge « Choisissez un filament… » sous un total « — ». Le titre
     dit « Préparer votre devis » alors que le menu dit « Estimations ». → message neutre (« Ajoutez un filament pour
     calculer le prix ») et même nom partout.

10. **Chaque action crée une notification non lue**
    - Créer un client, un projet puis une demande fait monter la cloche à « 3 non lues » : l'utilisateur est averti de
      ce qu'il vient de faire lui-même. Le toast suffit. → garder la cloche pour ce qui arrive sans lui (mail, demande
      du site, imprimante, mise à jour).

11. **Les tâches sans date n'existent pas pour l'accueil**
    - Trois tâches créées depuis la page Tâches (sans date, la valeur par défaut) : l'accueil dit « Rien en retard ni
      prévu aujourd'hui » et « 1 chose à faire ». → dans la tuile Tâches, afficher « 3 tâches sans date » en dessous.

12. **`AutonomousWorkshopPage.cs` fait 1 387 lignes** (plus 5 fichiers partiels)
    - Une seule classe gère navigation, listes, fiches, synchronisation et envoi de fichiers. Les sections sont déjà en
      fichiers partiels ; sortir la logique sans interface (filtres, regroupements, textes de statut) dans `Core` la
      rendrait testable comme le reste.

## Utile mais pas pressé

13. **La déconnexion du téléphone laisse le mot de passe d'application valide sur Nextcloud**
    (`Android/Services/AppServices.Workshop.cs:86`). Effacé du téléphone seulement. → appel `DELETE ocs/v2.php/core/apppassword`
    avant d'oublier la connexion (sans bloquer si le réseau manque), sinon l'utilisateur le révoque à la main dans
    Nextcloud → Sécurité.

14. **`AtomicFile.WriteAllText` ne réessaie pas** (`Core/Storage/AtomicFile.cs:9-18`) alors que `Replace` réessaie
    12 fois parce que Nextcloud et l'antivirus bloquent le fichier un instant. Même boucle à mettre autour du `File.Move`.

15. **Fichier parasite `nul` à la racine** du dépôt (reste d'une redirection `> nul` sous Git Bash). À supprimer.

16. **Page Dossiers sans titre quand le dossier est introuvable** (`/dossiers` : aucun `h1`). Les lecteurs d'écran
    n'ont pas de repère.

## Ce qui est bien

- Accueil PC clair : une seule action « Maintenant », chiffres lisibles, états vides qui disent quoi faire.
- Demandes après la refonte du 14 décembre : liste Répondre / Chiffrer / Relancer immédiatement compréhensible.
- États vides partout utiles (« Tapez une tâche dans la ligne ci-dessus, puis Entrée »), saisie rapide des tâches.
- Défense en profondeur dans la synchronisation : identité de l'atelier revérifiée avant et après chaque envoi,
  écriture immuable relue, cache remplacé seulement si la projection est valide.

**Verdict :** application saine et bien protégée ; à faire d'abord : l'archivage du journal mobile (1), puis le chiffre
« Devis en attente » (2) et la photo perdue (3).

**Lean :** −1 fichier (`nul`) ; pas de dépendance superflue repérée.

**Pas vérifié :** fonctions qui demandent du matériel ou des comptes réels (imprimantes Bambu, caméras, boîtes mail,
Google Agenda, connexion Nextcloud) ; Rendu produit, Visionneuse et Modèles 3D avec de vrais fichiers ; reprise du
journal par le PC (`WorkshopInboxProcessor`) lue en partie seulement ; `MailCenter` (1 030 lignes) et
`RenderStudio.razor` lus seulement autour de l'affichage HTML ; thème clair ; écrans plus petits que 1600 px.
