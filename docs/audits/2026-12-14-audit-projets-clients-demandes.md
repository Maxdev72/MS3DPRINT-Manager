# Audit et critique — Projets, fiche client, Demandes, fiche demande (14 décembre 2026)

Méthode : deux revues de design indépendantes (A1 Projets + fiche client, A2 Demandes + fiche demande), plus une passe
détecteur impeccable et des mesures dans l'application (B). Atelier de test isolé : 3 clients, 5 projets, 3 demandes
saisies à la main, site et boîtes mail non reliés. Rien n'a été modifié dans le code pour cet audit.

## Notes

| Écran | Nielsen /40 | Spécificité |
|---|---|---|
| Projets (liste, calendrier, fiche) | 26 | Fond propre à l'atelier (références, dossiers normalisés, estimation en tête), forme générique |
| Fiche client | 25 | Faible : mise en page de CRM standard |
| Demandes + fiche demande | 25 (28 le 4 décembre) | Liste générique ; fiche à moitié métier |

Détecteur : 0 problème dans les fichiers .razor (il ne voit pas le CSS ni le rendu). Dans l'application, 2 vrais
problèmes : compteur d'onglet `.tab-count` à 4,2:1 (sous 4,5:1), et un toast resté affiché qui cachait le champ « Note »
de la fiche demande. Les autres « cartes imbriquées » relevées sont des faux positifs (toast flottant, encadrés posés sur la page).
Pas d'erreur console, pas d'élément interactif sans nom, pas de débordement horizontal à 1024 px.

## Projets

- **P1 — La note en cours de frappe est effacée.** `LoadSheetAsync` remet `note = Profile.Notes`
  (`Pages/Projects.razor:454`) après chaque écriture : changer la priorité, l'échéance ou le statut pendant la frappe efface
  la note ; quitter la page aussi, sans avertir. → ne réinitialiser qu'au changement de fiche, ou enregistrer à la sortie du champ.
- **P1 — « Terminé » depuis la pastille de statut fait disparaître la fiche.** Le dossier est archivé
  (`ProjectActions.cs:60-66`), la page retombe sur la liste avec un `?fiche=` périmé. Seul « Modifier » suit le dossier
  déplacé (`:779`). → même suivi par `Profile.Id` après la pastille.
- **P2 — L'onglet « Terminés » est presque toujours vide** : « Terminé » archive, et le filtre exclut les archivés
  (`ProjectSummary.cs:27-31`). → un seul onglet « Terminés », ou « Archivage échoué » affiché seulement s'il compte.
- **P2 — Chemin Windows complet dans l'URL** (`?fiche=C%3A%5C…`, `Projects.razor:517`, `Clients.razor:113,145`) :
  casse l'historique et le retour après un renommage ou un archivage. → `?fiche=<Id>`.
- **P2 — Recalculs** : `Shown` refiltre et retrie à chaque appel, environ une fois par ligne (`:235`, `:268`…).
  → calculer une fois par rendu.
- **P2 — Menus « ⋯ » et statut sans flèches au clavier** (seul le clic droit les gère, `ui.js:686`) ; focus initial pas
  sur le statut actuel.
- **P3** — drapeau « Aucune priorité » invisible hors survol (`app.css:314`) ; bouton de tri 20×24 px ; menu « ⋯ » de la
  fiche sans Corbeille/Renommer/Déplacer (code de retour après corbeille mort, `:815`) ; deux textes libres concurrents
  (« Description » et « Note du projet ») ; 9 dossiers vides dominent la fiche d'un projet neuf ; double défilement de la
  liste des fichiers ; `Directory.Exists` synchrone ~5 fois par rendu (`:379-381`) ; tâches de la fiche non cliquables (`:115`).

## Fiche client

- **P1 — Aucune action de dossier sur la fiche** : ouvrir le dossier, renommer, déplacer, corbeille n'existent que dans la
  liste (`Clients.razor:269-275`). → menu « ⋯ » comme la fiche projet ; y ranger « Changer le code ».
- **P2 — Colonne Type vide pour les particuliers** (`:242`), alors que le filtre « Particuliers » existe (constaté).
- **P2 — Onglets qui sautent seuls** : bascule vers le premier onglet non vide après lecture, retour à « Projets » après
  chaque écriture (`:347`, `:360`, `:371`, `:422`). → choix automatique au premier affichage seulement.
- **P2 — Faux états vides** : une source illisible affiche « Aucun échange » (`:375-379`). → « Messages indisponibles ».
- **P2 — Statut des projets recalculé à part** (`:482-490`) au lieu de `ProjectVisuals.Status` ; archivés non distingués.
- **P2 — Coordonnées inertes** : téléphone brut `0611223344`, ni appel ni écriture au clic.
- **P2 — À 1024 px, la barre d'onglets Email/Demandes/Devis/Projets dépasse sa colonne** et touche « À faire ».
- **P3** — rôles d'onglets incomplets (flèches, `aria-controls`) ; « Toutes les tâches » sans filtre client (`:125`) ;
  « Retour aux clients » / « Tous les projets » : deux formulations ; colonne de droite vide sans tâches.

## Demandes et fiche demande

- **P1 — La fiche se contredit et une note seule ne s'enregistre pas.** Le bandeau affiche « Répondre à la demande »
  (`Demandes.razor:312`) mais le champ Prochaine action est vide pour une demande saisie à la main
  (`QuoteInbox.cs:215`) ; `ValidateFollowup` (`:724`) refuse alors d'enregistrer une simple note.
- **P1 — Une demande nouvelle ne vieillit pas** : sans échéance, elle passe après les relances (`:582`) et n'est jamais
  « en retard ».
- **P1 — Une demande saisie à la main ne peut pas être corrigée** (aucune édition dans `QuoteInbox`) : une faute dans
  l'e-mail bloque Écrire et le rattachement des mails.
- **P1 — « À chiffrer » ne mène nulle part** : Estimations ne s'ouvre que sur un projet, qui n'existe qu'à « Gagnée ».
  Les relances datées n'apparaissent ni dans Calendrier ni dans La journée.
- **P2 — Deux commandes d'étape** (boutons du bandeau `:326-348` et menu Étape `:361`) ; un clic du bandeau écrase sans
  prévenir ce qui était tapé dans Suivi (`:691-693`).
- **P2 — « Recharger la fiche » perd la note** (`:237-240`).
- **P2 — Entorses à « tout le mail dans Email »** : « Ouvrir la messagerie » en `mailto:` (`:231`, `:627`) ; « Ouvrir le
  projet » ouvre l'Explorateur (`:344`) au lieu de la fiche ; le journal montre la clé brute `a_chiffrer` (`QuoteInbox.cs:303`).
- **P2 — Le bilan du mois passe avant le travail**, avec des « — » démoralisants quand il y a peu de demandes.
- **P3** — `Items` retrié ~7 fois par rendu, `List.Contains` dans des boucles ; `BuildReport` recalculé à chaque rendu ;
  `FindClients` relit l'atelier en synchrone (`:680`) ; CSS mort `.demandes-composer*`, `.demandes-attach`,
  `.demandes-excerpt` ; lignes désactivées pendant `busy`, le focus saute.

Suivi du 4 décembre : h1, retour du focus, conflit 409 et note hors ligne toujours corrects ; le bilan « seulement
quand il est ouvert » est revenu en arrière ; le doublon bandeau/formulaire est nouveau.

## Refonte proposée pour Demandes (à valider avant de coder)

**Principe : une boîte à décisions, pas un pipeline à admirer.** Chaque matin : à qui répondre, quoi chiffrer, qui relancer.
Les étapes restent dans les données (site, téléphone, journal partagé) mais servent au tri.

Liste en trois blocs par geste :

```
Demandes                                   [/ Rechercher]  [+ Nouvelle]
─ Répondre · 2 ─────────────────────────────────────────────────────
 Sophie Renaud   40 marque-places, mariage 14/02  Tél.  reçue il y a 3 j
 Thomas Girard   Figurine · Salon                       reçue aujourd’hui
─ Chiffrer · 1 ─────────────────────────────────────────────────────
 Menuiserie Pallu  Pièce technique · 2 fichiers STL     depuis 2 j
─ Relancer · 0 ─────────────────── rien aujourd’hui ────────────────
 En attente du client (4) ›          Clôturées (12 · 5 gagnées) ›
 Bilan de décembre ›
```

Fiche : un bandeau avec **une** action principale selon l'étape (Nouvelle → Répondre ; À chiffrer → Chiffrer, qui ouvre
Estimations préremplie ; Devis envoyé → Relancer ; Gagnée → Ouvrir le projet dans Projets), au plus deux secondaires, le
reste dans « ⋯ » (Spam, Rouvrir, Modifier). Plus de formulaire Suivi permanent : la date de la prochaine action s'édite dans
le bandeau ; acompte, nom du projet, raison de perte n'apparaissent qu'au geste concerné. Fil : message d'origine, fichiers
avec aperçu, mails et journal, puis « Ajouter une note… » qui n'exige jamais de prochaine action. Colonne : client reconnu,
estimations liées, relance au calendrier. Supprimés : avatars, bilan en tête, « Copier l'e-mail », mailto, menu Étape
permanent, CSS mort.

Risque : les validations de `ValidateFollowup`, les intentions hors ligne et les conflits doivent passer dans les
nouveaux gestes, sans perte.

Questions ouvertes : fusionner « Infos demandées » et « Devis envoyé » en « En attente du client » ? Créer le projet dès
« À chiffrer » (brouillon) plutôt qu'à « Gagnée » ?

## Corrections du 14 décembre 2026

- Projets : note enregistrée en quittant le champ, onglet Terminés, fiche par identifiant (survit au renommage et à l'archivage), suivi du projet après changement d'étape, menu ⋯ complet, tâches cliquables, contraste des compteurs.
- Fiche client : menu ⋯ dans l'en-tête, type toujours affiché, onglet choisi conservé, sources illisibles signalées (« indisponibles ») au lieu d'un faux vide, statut et archivage des projets, téléphone lisible et cliquable, e-mail vers Email, onglets au clavier (← →) et qui passent à la ligne, fiche par identifiant.
- Demandes (hors refonte) : action « Répondre à la demande » datée du jour à la création, note seule enregistrable sans prochaine action, nouvelles demandes de la plus ancienne à la plus récente avec leur ancienneté (orange à 2 jours), demande saisie à la main modifiable, rechargement qui garde la note, journal lisible (« Étape demandée : À chiffrer »), « Ouvrir le projet » vers la page Projets, plus de mailto (renvoi vers Paramètres pour relier une boîte), CSS mort retiré.
- Reste : refonte Demandes (en attente de deux décisions), points P3 de Projets (Description/Note, dossiers vides, double défilement), toast bloqué au survol.

## Refonte Demandes appliquée (14 décembre 2026)

Décisions : « Infos demandées » et « Devis envoyé » s'affichent ensemble en « En attente du client » ; le projet est créé dès « À chiffrer ».

- Les deux étapes restent distinctes dans les données (site, fichiers de l'atelier, téléphone) ; le journal garde le nom du geste (« Étape : Devis envoyé »).
- Liste : Répondre / Chiffrer / Relancer, puis En attente du client, Clôturées et Bilan du mois repliés. Plus d'avatars ni de bilan en tête.
- Fiche : une action principale par étape dans le bandeau, date de la prochaine action modifiable sur place, détails demandés seulement au geste (expiration, acompte, raison, projet), note toujours possible dans le fil, « ⋯ » pour Modifier, Copier l'e-mail, Perdue, Spam. Encart Projet avec accès à Estimations.
- Projet : créé au geste « À chiffrer » (ou « Créer le projet… » pour une demande déjà plus avancée) ; jamais automatiquement pour une demande existante.
- Accueil : tuiles Nouvelles / À chiffrer / En attente du client. Téléphone : un seul groupe « En attente du client ».
