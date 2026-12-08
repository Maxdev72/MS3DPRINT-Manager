# Nouveau look du Compagnon — plan écran par écran

Décidé avec l'utilisateur le 8 décembre 2026. Maquette d'accueil choisie : « C · Tableau de bord » (`.impeccable/mocks/decision/trois-ecrans.png`, `c-bord.html`).

## But

Le Compagnon prend le style de l'application PC (design B épuré) et cesse de « faire amateur ». Tous les écrans sont redessinés, rien n'est perdu : synchronisation, hors ligne, conflits, Google Agenda, mises à jour.

## Règles communes

- **Couleurs** : celles du PC (`src/MS3DPRINT.Manager.Ui/wwwroot/app.css`), en clair et en sombre : gris neutres, un seul accent, vert / ambre / rouge pour les états. L'ancien bleu nuit et le dégradé disparaissent.
- **Thème au choix** dans les Réglages : Automatique (suit le téléphone), Clair, Sombre. **Accent au choix** : bleu, vert, violet, rouge, orange, jaune. Le choix s'applique tout de suite, sans redémarrer.
- **Typographie** : titres en Bricolage Grotesque (la police du PC, embarquée dans l'APK), texte courant en police système Android. Grands titres de 28 à 30 px, texte 15 px, détails 13 px.
- **Formes** : cartes arrondies (rayon 18), lignes séparées par un trait fin, cases à cocher rondes, bouton + carré arrondi en couleur d'accent. Une seule couleur pour les actions.
- **Mots** : pas de jargon ni de noms de dossiers en MAJUSCULES ; dates « Aujourd'hui », « Demain », « mar. 2 déc. », en rouge si dépassées.
- **Identifiants d'automatisation** conservés quand l'écran garde la même fonction, pour que les tests existants restent valables.

## Lot 1 — Fondations (thème, police, composants)

- `Ui/Ui.cs` : la palette devient deux jeux de couleurs (clair / sombre) et un accent modifiable ; les pinceaux sont mis à jour en place, donc tout l'écran change d'un coup.
- Composants redessinés : boutons (principal, discret, danger), carte, ligne de liste, pastille d'état, case ronde, champ de saisie, en-tête de section, barre d'avancement fine.
- Police Bricolage ajoutée aux ressources Android.
- Choix du thème et de l'accent enregistrés dans les préférences du téléphone (`LocalStore`), séparés du PC.
- Barre d'état Android accordée au thème.
- `Ui/Look.cs` : dégradé, tuiles et pièces inutilisées retirés.

## Lot 2 — Cadre de l'app

- **En-tête** : point et texte de synchronisation au-dessus, grand titre de l'écran, boutons Actualiser et Réglages (icône d'engrenage, plus celle du filtre).
- **Barre du bas** à cinq onglets : **Journée · Projets · Agenda · Clients · Documents**, icône dans une pastille d'accent pour l'onglet actif.
- **Bouton +** carré arrondi, couleur d'accent ; il ajoute ce qui correspond à l'onglet.

## Lot 3 — Journée (nouvel accueil, maquette C)

- Titre « Bonjour » avec la date du jour en dessous.
- **Quatre grands chiffres touchables** :
  - *en retard* (tâches dépassées) ;
  - *pour aujourd'hui* (tâches du jour et événements de l'agenda) ;
  - *projets en cours* ;
  - *à rendre cette semaine* (projets dont l'échéance tombe dans les 7 jours).
  Toucher un chiffre ouvre la liste correspondante.
  Remarque : « en impression » de la maquette n'est pas possible, le téléphone ne lit plus les imprimantes ; il est remplacé par « projets en cours ».
- **Prochaines actions** : les 5 premières tâches (retards d'abord), cochables sur place avec « Annuler ».
- **Projets actifs** : bande horizontale de cartes (nom, avancement, échéance) ; une carte ouvre la fiche.
- Lien **« Toutes les tâches »** vers la liste complète actuelle (groupée par projet), restylée.
- Si l'agenda est autorisé, les événements du jour apparaissent en tête des prochaines actions.

## Lot 4 — Listes

- **Projets** : filtres en pastilles (En cours · Devis · Terminés) avec leurs nombres, recherche, cartes avec client, échéance colorée, barre d'avancement et prochaine tâche cochable.
- **Clients** : lignes avec nom, type (particulier / professionnel), ville et nombre de projets ; recherche.
- **Documents** : dossiers avec noms lisibles (« Photos et rendus » au lieu de `06_PHOTOS_RENDUS`) et fichiers avec icône par type, taille et date.

## Lot 5 — Fiches

- **Projet** : grand titre, référence et client, pastille de statut, rangée d'actions (Modifier, Ajouter une tâche, Ajouter à Google Agenda), puis sections Tâches, Fichiers du projet, Notes.
- **Client** : nom en grand, rangée Appeler / SMS / E-mail / Itinéraire, coordonnées, puis ses projets.
- **Tâche** : titre, projet lié, échéance, notes, actions Terminer / Modifier / Ajouter à Google Agenda.
- La vue de conflit garde ses deux versions, dans le nouveau style.

## Lot 6 — Agenda, formulaires, Réglages, connexion

- **Agenda** : grille du mois et liste du jour dans le nouveau style (pastille d'accent pour aujourd'hui, points d'événements).
- **Formulaires** (tâche, projet, client, événement) : libellés au-dessus des champs, champs hauts de 48 px, bouton Enregistrer fixe en bas. Les paragraphes d'explication répétés sont retirés. « Quitter sans enregistrer » perd sa poubelle.
- **Réglages** : sections Apparence (thème, accent), Atelier (serveur, compte, dossier, synchro), Application (version, mises à jour).
- **Connexion Nextcloud** : mêmes étapes, nouveau style.

## Lot 7 — Nettoyage

- L'éditeur de tâche n'utilise plus le faux « instantané » rempli de zéros.
- Les pièces d'interface devenues inutiles sont supprimées.
- Un dernier passage sur les mots et les dates de tous les écrans.

## Vérification

- Tests : les 1446 tests existants restent verts. De nouveaux tests couvrent les quatre chiffres de l'accueil, le changement de thème et d'accent, et les dates lisibles.
- Émulateur (atelier réel en lecture seule, sans rien cocher ni créer) : captures de chaque écran en clair et en sombre.
- **Point de validation** : après les lots 1 à 3, envoi des captures de l'accueil et du cadre, pour validation avant de continuer.
- Rien n'est publié ; la version sortira quand tu le demanderas.

## Hors de ce plan

- Les demandes multi-canaux (prochain chantier, dans ce nouveau style).
- Le PC (il reste tel quel).
