# Audit critique du Compagnon Android — 9 décembre 2026

Version auditée : 1.8.1 et les corrections non publiées (`1b58d8a`).
Contexte : émulateur Android 16 (API 36), 1080×2400, thèmes clair et sombre, taille de texte 1,0 et 1,3.
Méthode :
- consultation de chaque écran sans rien enregistrer dans l'atelier ;
- lecture du code UI (`src/MS3DPRINT.Manager.Android`, environ 3 700 lignes).

## Note globale : 12/20 (acceptable, travail notable à faire)

| # | Aspect | Note | Constat principal |
|---|---|---|---|
| 1 | Accessibilité | 2/4 | Le clavier recouvre les champs ; la taille de texte d'Android est ignorée. |
| 2 | Performance | 3/4 | Fluide sur l'émulateur ; listes non virtualisées, mais petites (28 clients, 37 projets). |
| 3 | Apparence et thèmes | 3/4 | Palette cohérente en clair et en sombre, contrastes corrects. |
| 4 | Conformité Android | 2/4 | Aucune animation ; sélecteur de date « de bureau » ; pas de « tirer pour actualiser ». |
| 5 | Adaptation | 2/4 | Clavier non géré dans les formulaires ; rien de prévu pour tablette ou paysage. |

**Verdict.** L'application est propre et cohérente, mais elle ne se comporte pas encore comme une vraie application Android :
- rien ne bouge ;
- le clavier gêne la saisie ;
- certains contrôles viennent du bureau (sélecteur de date à roulettes, bouton « actualiser »).

C'est ce qui sépare « propre » de « pro ».

## Problèmes par priorité

### P1 — à corriger avant tout

1. **Le clavier recouvre les champs et le bouton Enregistrer.**
   - **Où :**
     - formulaires Tâche, Client, Projet et Événement ;
     - `TaskEditor.cs`, `WorkshopClientEditor.cs`, `WorkshopProjectEditor.cs`, `AgendaEventEditor.cs`.
   - **Constat :** le clavier occupe la moitié basse de l'écran. « Priorité », « Projet », les derniers champs et « Enregistrer » passent dessous. Sur Android 15 et plus, l'application est dessinée sous le clavier sans être réduite. Seule la page de connexion Nextcloud compense déjà (`NextcloudConnectionPage.KeyboardChanged`).
   - **Correction :**
     - une seule gestion dans `MainView`, pour tous les écrans ;
     - quand le clavier s'ouvre, le contenu est réduit de sa hauteur et la barre d'onglets est masquée ;
     - le champ actif défile au-dessus du clavier, et « Enregistrer » reste juste au-dessus.

2. **Le bouton + recouvre la fin des listes.**
   - **Où :** Journée (« Toutes les tâches »), Projets, Clients.
   - **Constat :** la dernière carte et le lien « Toutes les tâches » sont sous le bouton flottant.
   - **Correction :** une marge basse d'environ 96 px à la fin de chaque liste.

3. **Aucune animation.**
   - **Constat :** aucune transition dans le code. Les pages changent d'un coup, une tâche cochée change d'état instantanément, l'onglet actif saute. L'application paraît figée.
   - **Correction, des mouvements courts (150 à 250 ms) et utiles :**
     - les pages glissent légèrement et apparaissent en fondu à l'ouverture et au retour ;
     - le rond se remplit à la coche, la ligne se barre en douceur, avec une petite vibration ;
     - la pastille de l'onglet glisse vers le nouvel onglet ;
     - les boutons se compriment légèrement à l'appui ;
     - la feuille de confirmation et « Annuler » montent depuis le bas ;
     - les cartes de la Journée apparaissent en cascade très courte ;
     - tout est coupé si Android a « Supprimer les animations » activé.

4. **La taille du texte d'Android est ignorée.**
   - **Constat :** à 130 %, l'écran est identique. Une personne qui agrandit le texte de son téléphone n'en profite pas.
   - **Correction :** lire l'échelle de police d'Android et l'appliquer aux tailles du kit `Ui`. Vérifier que les cartes de la Journée et les lignes se replient correctement.

### P2 — rend l'application plus simple et plus pro

5. **Les fiches perdent le haut de l'écran.**
   - **Constat :** une rangée avec seulement les icônes actualiser et réglages, puis « Retour » sur sa propre ligne, puis le titre. Environ 200 px vides avant le contenu.
   - **Correction :** sur une fiche ou un formulaire, la flèche retour prend la place du titre de l'en-tête, sur la même ligne que les icônes.

6. **Le bouton actualiser n'a plus lieu d'être.**
   - **Constat :** la synchronisation est maintenant invisible. Sur Android, on actualise en tirant la liste vers le bas.
   - **Correction :** « tirer pour actualiser » sur les listes (`RefreshContainer` d'Avalonia) et retrait de l'icône. Le petit point orange du travail en attente passe sur l'icône Réglages.

7. **Trois boutons d'ajout dans l'Agenda.**
   - **Constat :** le bouton +, « Nouvel événement ce jour » et « Nouvelle tâche ce jour ».
   - **Correction :** un seul bouton +, qui ouvre une petite feuille « Tâche / Événement » préremplie au jour choisi.

8. **Sélecteur de date de bureau.**
   - **Constat :** les roulettes Fluent ne ressemblent à rien de connu sur Android.
   - **Correction :** ouvrir le calendrier natif d'Android (`DatePickerDialog`) et afficher la date choisie en clair (« mercredi 16 décembre »). Ajouter les raccourcis « Aujourd'hui », « Demain » et « Semaine prochaine ».

9. **Formulaires longs et plats.**
   - **Constat :** la fiche client aligne une quinzaine de champs sur une seule colonne. « Notes » est une seule ligne. « Type de client » paraît désactivé.
   - **Correction :**
     - regrouper en cartes (Client, Contact principal, Notes) ;
     - « Notes » sur plusieurs lignes ;
     - type de client en deux boutons (Particulier / Professionnel) ;
     - clavier adapté à chaque champ (téléphone, e-mail).

10. **Lignes de liste trop bavardes.**
    - **Documents :** « Dossier » est écrit sous chaque dossier. À retirer, ou à remplacer par le nombre d'éléments.
    - **Clients :** la ligne « Professionnel · ville · 1 projet » passe à la ligne. Le nombre de projets irait mieux à droite, en petit badge.

### P3 — finitions

11. **Fiche tâche aérée mais vide.** Afficher les notes et sous-tâches directement, et regrouper « Terminer » avec les actions.
12. **Cartes de la Journée.** Les chiffres à zéro pourraient s'estomper, pour que l'œil aille vers ce qui demande une action.
13. **État vide de la Journée.** Prévoir un message positif quand tout est fait (« Rien en retard, belle journée »).

## Ce qui fonctionne bien (à garder)

- Palette du PC bien transposée ; thème clair et sombre au même niveau ; accent au choix appliqué partout.
- Hiérarchie claire : grands titres Bricolage, surtitres en petites capitales, cartes sans imbrication.
- Zones tactiles d'au moins 48 px ; 62 contrôles nommés pour l'accessibilité.
- Le bouton Retour d'Android ferme dans l'ordre : feuille, formulaire, page, puis Journée.
- Tâches cochées d'un geste avec « Annuler » ; retards en rouge partout.
- Synchronisation désormais invisible ; le détail reste dans Réglages.

## Plan proposé par lots

| Lot | Contenu | Problèmes |
|---|---|---|
| A — Saisie confortable | Clavier géré partout, marge sous le bouton +, retour dans l'en-tête des fiches | 1, 2, 5 |
| B — Mouvement | Transitions de pages, coche animée avec vibration, onglets, appuis, feuilles | 3 |
| C — Simplicité | Tirer pour actualiser, un seul + dans l'Agenda, lignes Documents et Clients allégées | 6, 7, 10 |
| D — Formulaires pro | Calendrier natif et raccourcis de date, sections en cartes, notes multi-lignes, type de client en boutons | 8, 9 |
| E — Texte agrandi | Respect de la taille de texte d'Android | 4 |
| F — Finitions | Fiche tâche, chiffres à zéro, état « tout est fait » | 11–13 |

Ordre conseillé : A, puis B, C, D, E et F, chaque lot vérifié sur l'émulateur en clair et en sombre.
