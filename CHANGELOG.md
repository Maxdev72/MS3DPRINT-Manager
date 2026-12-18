# Journal des modifications

## Prochaine version (non publiée)

## Version 1.17.3 — 18 décembre 2026

- **Estimations : frais de port sans marge** : nouveau champ « Frais de port facturés », ajouté au total sans marge ni remise, avec juste de quoi couvrir les charges ; le prix unitaire, la marge, le plancher et le conseillé sont hors frais de port, et les tarifs par quantité le comptent une seule fois.
- Estimations : icônes sur les postes de frais et les champs du prix ; à partir de 1600 px de large, les quatre étapes tiennent sur un écran, en deux colonnes à côté du total.
- Demandes : une demande saisie à la main ou venue du site se rattache à un client existant, depuis sa fiche.
- **Démarrage plus rapide** : la boîte mail se charge après l’ouverture de la fenêtre (8 s → 2 s avec une grosse boîte).
- Caméras : les cartes reçoivent une image à leur taille (moins de processeur sur Surveillance) ; les lecteurs vidéo arrêtés ne restent plus en mémoire.

## Version 1.17.2 — 18 décembre 2026

- **Demandes plus simples** : la fiche se lit de haut en bas sans onglets (étape, prochaine action, demande du client, contact et projet, puis « Suivi et historique » en bas).
- Demandes : l’étape s’affiche en une ligne avec « Corriger » pour la changer ; « Infos demandées » est toujours proposé pour une nouvelle demande.
- Demandes : après un geste qui termine le travail du jour (infos demandées, devis envoyé, perdue, relance), la fiche passe à la demande suivante ; « Annuler » la ramène.
- Demandes : la liste est la vue par défaut, avec la demande ouverte surlignée ; en-tête plus compact, « Site non relié » devient un petit lien ; la source n’apparaît que si la demande ne vient pas du site.
- Demandes : la liste « Source » est lisible en thème sombre.

## Version 1.17.1 — 18 décembre 2026

- **Plus léger** : le menu de gauche ne se redessine plus en boucle ; l'Accueil au repos demande dix fois moins de travail, Surveillance deux fois moins.
- Accueil : dans « Demandes du site », les trois étapes restent alignées sur une ligne.
- Demandes : la taille des fichiers joints s'écrit toujours à la française (140,5 Ko).

## Version 1.17.0 — 18 décembre 2026

- **Demandes en pipeline** : trois étapes affichées (À traiter, Devis envoyé, Gagnée), en colonnes (glisser une carte pour changer d'étape) ou en liste groupée par étape. Le choix est retenu. Les étapes du site ne changent pas.
- Demandes : bandeau « Aujourd'hui » (relances, réponses, chiffrages, devis à clôturer), filtre par source et bouton « Commencer » qui ouvre la plus urgente.
- Demandes : la fiche s'ouvre dans un panneau à droite, à côté du pipeline ; onglets « Demande » et « Suivi et historique ».
- Demandes : relances à J+3 puis J+7, puis « Classer perdue » proposé, jamais automatique. Un mail envoyé au client quand une relance est due compte comme relance.
- Demandes : on peut revenir à une étape précédente ; motifs de perte reformulés, « Autre » demande une précision.

## Version 1.16.0 — 16 décembre 2026

- **Email, nouveau message** : il s'écrit dans la colonne de lecture, dans une fenêtre flottante, ou dans sa propre fenêtre pour un second écran (bouton « Détacher » ; « Rattacher » le ramène). Le choix est retenu.
- Email : les trois colonnes se redimensionnent à la souris (double-clic pour revenir à la largeur d'origine, flèches du clavier aussi) ; les largeurs sont retenues.
- Email : chaque dossier a sa couleur (envoyés, brouillons, archives, indésirables, corbeille en rouge) ; dans la corbeille, la liste et la sélection prennent la teinte rouge.
- Email : la pastille « non lu » reste visible pendant une sélection de plusieurs mails.
- Email : les images intégrées au mail (logos, signatures) s'affichent, et les mails à fond coloré gardent leurs couleurs. Valable pour les mails reçus à partir de cette version.
- Demandes : la page a la même largeur que les autres.
- Accueil : le bandeau « Maintenant » ne déborde plus quand la case est basse.

## Version 1.15.0 — 15 décembre 2026

- **Demandes refaites** : une seule page en pleine hauteur, avec un bandeau de compteurs qui filtre, la liste et la fiche côte à côte, et des flèches pour passer d'une demande à l'autre.
- Fiche de demande simplifiée : frise d'étapes, étape suivante proposée quand le client a répondu, une ligne par conversation (le texte reste dans Email), mails à vérifier (**Rattacher** / **Ignorer**), historique replié, client reconnu, montant du devis gardé sur le PC.
- Une demande peut être supprimée, avec **Annuler**.
- Les mails se rattachent tout seuls à leur demande quand c'est sûr ; sinon l'application propose la demande probable en disant pourquoi. Un mail détaché ou ignoré ne revient pas.
- Email : un champ **Demande** par conversation (Rattacher, Ignorer, Changer, Détacher, Créer une demande), étiquettes dans la liste, onglet Demandes, « Ajouter la référence à l'objet » dans un nouveau message.
- Email : la fenêtre d'écriture s'ouvre en grand et retient sa taille ; la réponse cite le message précédent ; Répondre depuis une demande répond dans le même fil.
- Email : un texte collé depuis une page web ou ChatGPT est nettoyé, et ses tableaux sont gardés.
- Accueil : « Maintenant » peut tenir sur une seule bande.
- **Avis Google** : chaque client a son suivi (à demander, demandé, relancé, avis laissé, ne pas demander). Un client livré depuis moins de 30 jours et jamais sollicité est proposé ; une seule relance après 15 jours. Un client régulier qui a déjà été sollicité, ou qui a laissé son avis, n'est plus jamais reproposé.
- Avis Google sur le PC : filtre « Avis » et pastilles dans Clients, bloc « Avis Google » sur la fiche client (Demander par mail, Avis laissé…), rappel dans « Maintenant ». Un mail envoyé avec votre lien d'avis marque le client comme sollicité.
- Avis Google sur le Compagnon : bloc sur la fiche client (**Demander par SMS** ou par e-mail, avec le lien), clients à solliciter en tête de Clients et sur la Journée. Le lien d'avis se règle une fois sur le téléphone. **Mettez à jour le PC et le téléphone ensemble.**

## Version 1.14.0 — 15 décembre 2026

- **Plusieurs fenêtres, pour un second écran** : le bouton à côté du thème ouvre la page affichée dans une nouvelle fenêtre complète, avec son menu. **Ctrl + clic** (ou clic du milieu) sur un élément du menu fait de même. Les fenêtres partagent la messagerie, les imprimantes et les caméras : rien ne tourne en double.
- Un client, un projet ou une tâche enregistré dans une fenêtre apparaît dans les autres (Accueil, Projets, Clients, Tâches, Calendrier). La fenêtre où vous travaillez n'est jamais rechargée en plein formulaire.
- Les fenêtres ouvertes quand vous quittez reviennent au démarrage, sur leur page et leur écran.
- Accueil : « Devis en attente » compte les demandes au stade Devis envoyé (il comptait les projets à faire) et ouvre Demandes.
- Demandes : « Infos demandées » et « Devis envoyé » se regroupent sous **En attente du client**, sur le PC comme sur le téléphone ; un projet peut être créé dès le chiffrage.
- Projets : le filtre Terminés montre aussi les projets archivés. Aperçu des fichiers avec vignettes d'images.
- Compagnon : la synchronisation ne s'arrêtera plus au bout d'environ un an et demi. Le PC range dans un dossier d'archives les modifications du téléphone appliquées depuis plus de 30 jours ; les conflits restent. **Mettez à jour le PC et le téléphone ensemble.**
- Compagnon : une photo prise pendant qu'Android ferme l'application est gardée dans la galerie (album MS3DPRINT) au lieu d'être perdue.

## Version 1.13.2 — 14 décembre 2026

- Email : raccourcis sur le message ouvert — **R** répondre, **Maj + R** répondre à tous, **F** transférer, **E** archiver, **U** remettre en non lu. Ils sont rappelés dans les info-bulles.
- **N** écrit vraiment un nouveau message (et crée une nouvelle demande dans Demandes) au lieu de seulement sélectionner le bouton.
- La pastille de non-lus de l'onglet Principales ou Autres non affiché est visible.

## Version 1.13.1 — 14 décembre 2026

- Email : la liste « Principales / Non lues / Autres » devient deux onglets **Principales** et **Autres**, chacun avec son nombre de non-lus, et un bouton **Non lus** qui filtre l'onglet affiché.
- Le menu du clic droit s'ouvre à l'endroit cliqué.

## Version 1.13.0 — 14 décembre 2026

- Discussions s'appelle maintenant **Email**, partout dans le logiciel.
- **Messages plus anciens** : en bas de chaque dossier, « Charger les messages plus anciens » va chercher sur le serveur les 200 messages précédents, autant de fois que voulu. Ils restent dans le logiciel, même au-delà d'un an.
- Le nombre de messages non lus est le même dans le menu, sur l'accueil et dans Email ; les mails automatiques d'un client ou d'une demande y comptent.
- Archiver un mail Gmail le range sous le libellé « Archives » : il reste visible dans le dossier Archives du logiciel.
- Dans la liste, le badge orange d'une demande n'apparaît que si elle est rattachée ou en cours.
- Textes plus justes : « Boîte de réception vide », « Marquer ces messages comme lus », aide du clavier selon le dossier.

## Version 1.12.4 — 14 décembre 2026

- Tableau de bord fluide : le curseur n'y est plus ralenti. Les chiffres (« Chiffres » et étapes des « Demandes ») étaient dessinés par un compteur CSS qui, dans une case à la taille suivie, faisait recalculer toute la page à chaque image, même sans bouger : plus d'un cœur du processeur occupé en continu sur un grand écran. Ils sont maintenant du texte simple et ne défilent plus depuis zéro à l'ouverture.

## Version 1.12.3 — 14 décembre 2026

- Le curseur n'est plus ralenti sur le tableau de bord : ses signaux (reflet des barres d'impression, point « Maintenant », heure de « La journée », machine en pause) se jouent quelques fois quand l'état apparaît puis se posent. Ils tournaient sans fin, et la fenêtre recopiait chaque image de la page en continu.

## Version 1.12.2 — 14 décembre 2026

- Clic droit partout : sur une ligne qui a un menu « ⋯ », il ouvre ce même menu ; ailleurs, un menu au pointeur (Copier, Ouvrir le lien, les boutons de l'élément, page précédente ou suivante). Les champs de texte gardent le correcteur.
- Retour (flèche du haut, bouton de souris) : ferme d'abord une fiche ouverte dans la page (demande, vue d'une tâche), sinon revient en arrière, et depuis la première page, va à l'accueil.
- Logiciel plus fluide avec l'accueil ouvert : ses vignettes de caméra ne gardent plus la vidéo des imprimantes H2/X1 décodée en continu (image d'une minute au plus, en direct tant que la Surveillance est ouverte) ; l'accueil se redessine au plus une fois par seconde pendant les impressions, et ses listes ne sont réajustées que lorsqu'elles changent.
- Les signaux qui pulsent (machine en pause, heure de « La journée », cartes arrêtées de la Surveillance) ne repeignent plus l'écran en continu : même allure, bien moins de calcul.
- Une petite fuite de mémoire des caméras est corrigée.

## Version 1.12.1 — 14 décembre 2026

- L'accueil n'est plus écrasé : ses cases reprennent leur disposition et leur taille. La grille portait le même nom qu'un élément de la Surveillance, dont le style l'empilait en une colonne de lignes minuscules.
- Les « + N de plus » de l'accueil ne prennent plus l'allure d'un bouton de la Surveillance.

## Version 1.12.0 — 13 décembre 2026

- Accueil à disposer soi-même : « Disposer » fait glisser chaque case sur une grille de trois colonnes et six bandes. Lâchée sur une autre, les deux échangent leur place ; ailleurs, les cases gênantes descendent puis tout remonte, sans laisser de trou. Le coin d'une case passe d'une taille prévue pour elle à la suivante : « Maintenant », les chiffres et les demandes gardent une hauteur fixe (jamais coupés, jamais à moitié vides), les listes et les caméras grandissent. Au clavier : flèches pour déplacer, Maj + flèches pour changer de taille. « Rétablir » remet la disposition d'origine. La disposition est gardée sur ce PC.
- Vignettes caméra de l'accueil plus grandes et vivantes (une image toutes les 5 secondes, nom et état sur l'image, barre d'avancement), chiffres qui comptent à l'arrivée, cadre des chiffres retravaillé, petites animations au survol et à la coche d'une tâche.
- Un halo bleuté discret suit la souris dans tout le logiciel, seulement quand elle bouge, avec un petit cercle au clic. Rien si les animations sont réduites dans Windows.

- L'accueil ne clignote plus : les tâches étaient redessinées à chaque nouvelle d'une imprimante.
- Plus rien n'est coupé sur l'accueil : les textes passent à la ligne, le point de l'heure et les barres d'avancement s'affichent en entier, et une case trop petite défile au lieu de couper.

## Version 1.11.0 — 13 décembre 2026

- Nouvel accueil en tableau de bord, sur un seul écran sans défilement. « Maintenant » montre la seule chose à faire (machine arrêtée, tâche en retard, demande à répondre ou à chiffrer, projet en retard) et les deux suivantes. À côté : les demandes à traiter, les devis en attente, les projets en cours et les messages non lus. Dessous, trois colonnes encadrées : les machines avec une image de leur caméra toutes les 30 secondes, la journée (fins d'impression, ligne de l'heure) et la semaine, puis les tâches, les demandes du site par étape et les fichiers récents. Une liste trop longue n'est jamais coupée en deux : elle annonce « + N de plus ». En fenêtre étroite, une colonne qui défile.
- Bandeau de la Surveillance plus sobre : une barre de la même matière que les cartes, à la largeur de leur grille, plus petite sur l'écran d'atelier. La prochaine fin perd son cadre coloré et s'écrit comme une case de carte, avec sa barre d'avancement.

- Après une mise en veille, la fenêtre principale restée dans la zone de notification ne reste plus vide : elle se redessine à sa prochaine ouverture.
- La fenêtre de surveillance ne tremble plus quand une barre de défilement apparaît ou qu'un nom de fichier passe sur deux lignes.

## Version 1.10.1 — 13 décembre 2026

- Le haut de la Surveillance devient un bandeau : à gauche, chaque machine qui attend quelqu'un a son bouton (erreur, puis pause, puis hors ligne, puis alerte sur une machine qui imprime encore), avec depuis combien de temps elle attend ; un clic amène à sa carte. Quatre boutons au plus, puis « + 2 autres ». Quand rien n'attend : « Tout tourne, rien n'attend ». À droite, le nombre d'impressions en cours sur les imprimantes qui répondent, et la prochaine fin dans son cadre : l'heure en grand, la machine, le temps restant et sa barre. Dans la fenêtre de surveillance, le bandeau grandit avec l'écran.

- Surveillance : une machine en pause ou arrêtée sur une erreur s'allume. Le contour de sa carte pulse en orange ou en rouge, la raison s'affiche sur l'image de la caméra (le texte de l'alerte, sinon depuis quand elle attend), et un bandeau en haut de la page la nomme. Le signal reste fixe si les animations sont réduites dans Windows. Une machine en échec garde le nom de son fichier.

- Le plein écran n'est plus proposé que dans la fenêtre de surveillance.

## Version 1.10.0 — 11 décembre 2026

- La fiche d'un client rassemble tout ce qui le concerne : ses discussions, ses demandes, ses devis et ses projets dans des onglets, ses tâches ouvertes et les échéances de ses projets à droite, et ses notes. Chaque ligne ouvre la conversation, la demande, le devis ou le projet. « Écrire » ouvre un nouveau message déjà adressé au client.

- « Écrire » depuis une demande demande avant de remplacer un message déjà commencé dans la fenêtre « Nouveau message ».

- Les chiffres de l'accueil comptent comme la liste Projets qu'ils ouvrent : un devis archivé n'est plus compté dans « Devis en attente ».

- Les bords des champs de saisie se voient mieux, en thème clair comme en sombre.

- La copie locale des mails n'est réécrite que si quelque chose a changé, et elle est compressée : moins d'écriture disque à chaque relève. La relève des mails et des demandes reprend seule après une erreur imprévue au lieu de s'arrêter.

- Le journal d'erreurs ne note plus « hôte inconnu » toutes les cinq minutes quand le PC est hors ligne.

- La fenêtre « Nouveau message » reste ouverte sur toutes les pages : on peut aller voir un projet, un devis ou un prix et revenir, le texte, l'objet et les pièces jointes sont toujours là (plus de « Quitter sans envoyer ? »). Le message est enregistré seul dans Brouillons 30 secondes après la dernière modification, l'heure s'affiche au pied de la fenêtre.

- Les pièces jointes d'un message en cours s'affichent en vignettes : la photo pour une image, le rendu pour un modèle 3D, une icône sinon, avec le poids de chaque fichier et le total. Un clic ouvre le fichier (aperçu d'image ou de PDF, visionneuse 3D) ; au-delà de 20 Mo, un avertissement prévient que le message risque d'être refusé.

- Le clic droit sur un mot souligné en rouge propose enfin ses corrections, données par le correcteur de Windows, puis « Ajouter au dictionnaire », couper, copier et coller, dans tous les champs de texte : le menu ne s'affichait pas. Le menu prend les couleurs de l'app, en thème sombre comme clair.

- Les mails envoyés d'une de vos adresses à une autre (formulaire du site de contact@ vers contact@, transfert de IONOS vers Gmail, note à soi-même) s'affichent dans Discussions : ils étaient ignorés.

## Version 1.9.0 — 10 décembre 2026

- Demandes et Discussions ne font plus de doublons : les mails restent dans Discussions, une demande n'en garde que le lien et affiche leur texte depuis Discussions. « Créer une demande » depuis un mail y rattache toute la conversation (et ses réponses à venir) ; un expéditeur qui a déjà une demande en cours se voit proposer « Rattacher à D-… », et le formulaire prévient quand l'adresse a déjà une demande en cours. « E-mail à trier » disparaît de Demandes. « Écrire » et « Répondre » dans une demande ouvrent la fenêtre de rédaction de Discussions (modèles, signature, pièces jointes), la référence dans l'objet ; « Ouvrir dans Discussions » sur chaque mail. Les textes copiés par les anciennes versions restent affichés.

- Les boutons latéraux de la souris (précédent / suivant) changent de page comme les flèches de l'en-tête, y compris quand le pointeur est sur un mail affiché.

## Version 1.8.10 — 10 décembre 2026

- « Répondre » et « Répondre à tous » ouvrent la même fenêtre que « Écrire », déjà adressée : déplaçable, redimensionnable, réduite ou agrandie, Ctrl + Entrée pour envoyer. La réponse commencée reste gardée pour sa conversation ; ouvrir l'autre fenêtre réduit la première à côté, sans cacher ses boutons.

## Version 1.8.9 — 10 décembre 2026

- La signature collée depuis Thunderbird s'affiche telle quelle : l'aperçu prend toute sa taille (plus de signature coupée avec des barres de défilement), la page HTML complète (html, head, body) est réduite à ses styles et à son contenu dans le message, sans l'interligne du texte. Les images des brouillons s'affichent comme celles des messages envoyés.

## Version 1.8.8 — 10 décembre 2026

- La signature mail se colle en code HTML (tableau, logo, couleurs) dans Paramètres › Connexions, avec un aperçu tel que le client la verra. Une signature faite d'un seul logo n'est plus effacée, et un code HTML tapé dans l'ancien éditeur redevient du code.

- Les modèles de mail se gèrent dans Discussions › Modèles : liste avec recherche, création, duplication, ordre, suppression avec « Annuler », éditeur mis en forme avec boutons de variables ({prenom}, {client}, {reference}, {date}, {lien_avis}), objet pour un nouveau message et aperçu rempli d'un exemple. Enregistrement automatique.
- Le menu « Modèles » d'une réponse ou d'un nouveau message a une recherche et montre le début de chaque modèle ; le modèle choisi s'insère là où se trouve le curseur, et son objet remplit un Objet vide. Les anciens modèles sont repris.

## Version 1.8.7 — 10 décembre 2026

- Discussions ne perd plus une réponse commencée : elle est gardée pour sa conversation (étiquette « Brouillon » dans la liste) quand on change de message, de dossier ou de page ; « Annuler » l'efface avec « Rétablir » pendant quelques secondes. Plus de question « Abandonner ? ».
- Supprimer (bouton ou Suppr) ne demande plus confirmation : la conversation quitte la liste, le message suivant s'ouvre, et « Annuler » reste proposé 8 s avant le passage en corbeille.
- Un message passe en lu après 1,5 s dessus : parcourir la liste aux flèches ne marque plus tout comme lu. La relève ne grise plus l'écran, la réponse en cours reste modifiable pendant un envoi.
- Sous l'objet, le contexte de l'atelier : client, ses projets ouverts (cliquables) et « Créer une demande » visible.
- Une boîte en défaut affiche « Erreur de relève · Réessayer » ; « Autres » montre son nombre de non-lus ; un dossier vide ne propose plus de « choisir un message ».
- Lisibilité : trombone en icône, textes à 12 px minimum, case à cocher seulement au survol (le point non-lu prend sa place), texte d'aide des champs plus contrasté, non-lu annoncé au lecteur d'écran.

- « Écrire » ouvre une vraie fenêtre de rédaction, comme Thunderbird : déplaçable par sa barre de titre, redimensionnable par son coin, réduite en bas à droite (on continue à lire ses messages) ou agrandie sur toute la page (double-clic sur la barre). Champs De / À / Cc / Objet en lignes, éditeur qui occupe la place, Ctrl + Entrée pour envoyer, Échap pour réduire. Fermer garde le texte commencé.

- Envoyer un message est bien plus rapide : l'envoi n'attend plus la fin d'une relève en cours, et la copie dans Envoyés (IONOS) ainsi que le retrait du brouillon se font ensuite, sans faire patienter.

## Version 1.8.6 — 10 décembre 2026

- Discussions occupe toute la largeur et commence tout en haut : « Écrire » et la relève en tête des dossiers, la recherche en tête de la liste.
- « Toutes les boîtes » réunit la Réception IONOS et Gmail ; une boîte en défaut montre un point rouge, la raison au survol, au lieu d'un long bandeau.
- La réponse s'écrit sous le message, l'original reste sous les yeux.
- « Déplacer vers… » un dossier, sélection de plusieurs conversations (marquer lues, archiver, déplacer, supprimer d'un coup), « Tout marquer comme lu », et la Corbeille de chaque boîte apparaît.
- Liste plus compacte (deux lignes par message), filtre Principales / Non lues / Autres en petit menu, icônes dans la barre d'actions et devant chaque dossier, brouillons et messages envoyés reconnaissables à leur icône.
- Composant web Blazor passé en 10.0.16 (correctif de sécurité ASP.NET Core).

## Version 1.8.5 — 10 décembre 2026

- Discussions devient un vrai logiciel de mail, en trois colonnes comme Thunderbird : à gauche chaque boîte (IONOS, Gmail) avec ses dossiers et ses non-lus (Réception, Envoyés, Brouillons, Spam, Archives, dossiers de filtres) ; au milieu la liste des messages (trombone pour les pièces jointes, flèches pour passer de l'un à l'autre, Suppr pour la corbeille) ; à droite le message lu comme un document (De, À, Cc, date ; Répondre, Répondre à tous, Transférer, Archiver, Supprimer), les messages précédents du fil repliés. Répondre s'ouvre dans un panneau. Les pièces jointes d'un client se rangent dans un de ses projets, chacune dans le dossier de son type.

- Discussions plus lisible : le fil prend toute la hauteur, la réponse s'ouvre par « Répondre », « Répondre à tous » ou « Transférer » (objet repliable), l'historique cité est replié derrière « Afficher le message cité », les mails simples prennent les couleurs du thème au lieu d'un bloc blanc, un mail large est réduit à la largeur de la bulle.
- Images : affichées d'office pour vos propres mails et ceux de vos clients ; ailleurs, plus d'icônes cassées tant qu'elles ne sont pas demandées. Le « -- » des signatures, l'objet répété dans chaque bulle et « Marquer non lue » (passé dans le menu « … ») disparaissent ; « Créer une demande » est mis en avant pour un inconnu ; « Aa » devient « Sans style ».

## Version 1.8.4 — 10 décembre 2026

- Boîtes mail : la connexion n'échoue plus sur « La fonction de révocation n'a pas pu vérifier la révocation du certificat » (listes de révocation injoignables) ; le certificat et le nom du serveur restent vérifiés, comme dans Thunderbird.
- Signature mail en HTML : elle se met en forme dans Paramètres (gras, liens…) et part en HTML avec chaque message, de Discussions comme de Demandes. Une signature déjà saisie garde ses lignes.

## Version 1.8.3 — 10 décembre 2026

- Rangement des fichiers de projet par famille : maillages (STL, OBJ, PLY, AMF) dans 03_STL, CAO d'échange (STEP, IGES, Parasolid) dans 02_STEP, CAO source (Fusion, SolidWorks, Blender, FreeCAD, OpenSCAD, Rhino…) dans 01_MASTER, 3MF dans 02_3MF, documents (PDF, Word, Excel) dans les devis ; le reste dans les fichiers client.
- « Fichiers à classer » propose aussi les fichiers posés à la racine du projet ou rangés dans le dossier d'un autre type, avec « Tout classer » et « Tout ignorer ». Les fichiers client et les dossiers sans type ne sont jamais touchés.
- Import : les fichiers sont regroupés par famille ; un groupe ou une sélection change de destination ou de nom d'un coup, chaque fichier reste réglable. Déposés dans un dossier de type, les fichiers d'un autre type sont proposés dans le leur, avec « Tout mettre ici ».
- Fichiers : les modèles 3D de plus de 40 Mo ont de nouveau leur vignette (jusqu'à 400 Mo, comme la visionneuse) ; un aperçu impossible montre l'icône du fichier au lieu d'une image cassée.
- Discussions va plus loin : les conversations sont regroupées par sujet (réponses reliées entre elles), les autres dossiers des boîtes s'ouvrent (Spam, Archives, Brouillons et dossiers de filtres), les brouillons s'enregistrent dans la boîte et se reprennent ici ou dans Thunderbird, et les messages s'écrivent avec mise en forme (gras, italique, souligné, listes, liens).
- Discussions comme une vraie boîte mail : les e-mails HTML s'affichent avec leur mise en forme (images distantes seulement sur demande, aucun script), « Répondre à tous », Cc, et « Transférer » avec les pièces jointes. Les nouveaux messages arrivent tout de suite, sans attendre le passage des trois minutes.
- Une seule messagerie : Demandes écrit et lit ses e-mails par les boîtes de Discussions. La boîte IONOS envoie, avec votre signature, et les réponses arrivent toutes seules dans chaque demande. Le réglage « Messagerie IONOS » en double disparaît de Paramètres › Connexions ; la boîte déjà réglée est reprise d'elle-même dans Boîtes mail.
- Discussions plus pratique :
  - **Prévenu sans ouvrir la page :** compteur des messages non lus à côté de « Discussions » dans le menu. Une notification dans le logiciel, et dans Windows quand la fenêtre est derrière, signale un nouveau message écrit par une personne (pas les newsletters). Un clic ouvre Discussions.
  - **Tri automatique :** onglets **Principales**, **Non lues** et **Autres**. Les newsletters, notifications et expéditeurs « no-reply » vont dans Autres ; un client, une demande ou une conversation à laquelle vous avez répondu reste dans Principales.
  - **Rédaction :** signature ajoutée à chaque envoi, et modèles en un clic (relance du devis, commande prête, demande d'avis). `{prenom}` devient le prénom du correspondant (celui du contact pour un client connu) et `{lien_avis}` le lien de votre page d'avis. Tout se règle dans Paramètres › Connexions › Boîtes mail.
  - **Finitions :** quitter la page avec un message commencé demande confirmation. La copie locale garde un an de messages.
- Correctifs PC : dans Rendu produit, « Ouvrir un modèle » répond de nouveau (la zone d’image prenait le clic). Les fichiers glissés depuis l’Explorateur sont de nouveau acceptés partout (Rendu produit, Visionneuse 3D, Estimations, listes de fichiers), avec la zone de dépôt éclairée pendant le survol.
- PC : nouvelle page **Discussions** (menu, sous Accueil). Vos boîtes IONOS et Gmail réunies en conversations, une par correspondant, reçus et envoyés ensemble. On y lit, répond ou écrit un nouveau message, avec pièces jointes (20 Mo au plus). Lu / non lu, Archiver et Corbeille sont reportés dans la boîte elle-même ; à la corbeille, les messages restent récupérables. Les clients et les demandes connus sont signalés ; « Créer une demande » ouvre une demande préremplie. Les boîtes se relient dans Paramètres › Connexions › Boîtes mail (Gmail : mot de passe d’application). La boîte IONOS déjà réglée pour les demandes est reprise d’elle-même. La copie locale (90 derniers jours au départ, mise à jour toutes les trois minutes) et les mots de passe restent chiffrés sur le PC, hors de l’atelier.
- Compagnon : onglet **Demandes** dans la barre du bas. Toutes les demandes de l’atelier (site, téléphone, WhatsApp, salon…) groupées « À traiter » puis par étape, fiche avec Appeler / SMS / WhatsApp / E-mail, prochaine action, étapes en un geste, raison de perte et notes au journal. « + » crée une demande sur place (numéro `D-AAMM-T…`) ; un message partagé depuis WhatsApp, Messages ou une appli mail ouvre une nouvelle demande déjà remplie. Le rappel « N demandes à traiter » s’affiche dans Journée. Hors ligne, tout attend sur le téléphone.
- PC : les demandes du site sont recopiées dans l’atelier (`.ms3dprint-manager/demandes/`) pour le téléphone ; les changements d’étape et les notes faits sur le téléphone sont appliqués à la synchronisation suivante (et transmis au site pour ses demandes). Un changement fait sur une demande qui a bougé entre-temps n’est pas appliqué : il est noté au journal.
- Demandes de tous les canaux : bouton « Nouvelle demande » (touche N) pour un appel, un e-mail, WhatsApp, un SMS ou un salon ; la demande garde sa source et suit le même parcours que celles du site. Un e-mail à trier devient une demande en un clic (« Créer une demande », prérempli). Ces demandes sont rangées dans le dossier de l’atelier (`.ms3dprint-manager/demandes/`, un fichier chacune) et leurs étapes s’appliquent tout de suite.
- Demandes refaites au style actuel : liste groupée (« À traiter » en tête avec les réponses à rattacher, puis par étape, clôturées repliées), bilan du mois en haut, fiche avec bandeau « Prochaine action » et boutons directs (Devis envoyé, Relance faite, Gagnée, Perdue…), échanges e-mails et notes en un seul fil avec la réponse en bas. La synchronisation se fait seule ; la connexion du site et la messagerie passent dans Paramètres › Connexions.
- Compagnon : plus de vide au-dessus du clavier téléphone (la hauteur est remesurée quand Android change de clavier) ; le calendrier et l’horloge d’Android prennent l’accent choisi dans l’application.
- PC plus rapide : Accueil, Projets et Clients se chargent 4 à 8 fois plus vite (contrôle de sécurité des dossiers fait une fois par chargement au lieu de remonter jusqu’à la racine du disque à chaque dossier) ; recherche globale en deux temps : clients et projets s’affichent aussitôt, les fichiers suivent (« Recherche dans les fichiers… »). Une fiche projet ouverte ne relit plus son dossier toutes les 10 secondes : elle réagit quand un fichier y arrive.
- PC plus léger : 80 Mo de symboles de débogage de SkiaSharp ne sont plus livrés ; page d’essai de la visionneuse 3D retirée.
- PC : le logiciel n’écrit plus la copie de l’atelier destinée à l’ancien Compagnon ; il reprend toujours seul le travail fait sur le téléphone. Paramètres → Application mobile affiche la dernière reprise et un bouton « Reprendre maintenant ».
- Ménage : mode serveur (atelier en ligne, déjà désactivé) et projet Server retirés ; anciennes applications Avalonia du PC (Desktop, Windows.App, Linux) et outils de l’ancien échange par copie retirés ; documents périmés rangés dans `docs/archives/`.

## Version 1.8.2 — 9 décembre 2026

- Compagnon, saisie confortable : le clavier ne cache plus les champs ni « Enregistrer » (l’écran remonte au-dessus, la barre d’onglets se retire pendant la saisie) ; la flèche retour est dans l’en-tête.
- Compagnon, mouvement : pages et sections qui arrivent en fondu, lignes en cascade, coche qui se remplit avec une petite vibration, onglet actif qui glisse, feuilles qui montent du bas. Rien ne bouge si Android a « Supprimer les animations ».
- Compagnon, simplicité : tirer la liste vers le bas actualise l’atelier (le bouton actualiser disparaît, le point orange passe sur la roue) ; un seul + dans l’Agenda qui demande « Événement ou Tâche » ; lignes allégées (plus de « Dossier », nombre de projets en pastille, villes en casse normale).
- Compagnon, formulaires : calendrier et horloge d’Android en français, raccourcis Aujourd’hui / Demain / Dans une semaine, croix pour retirer une échéance ; formulaires en cartes, notes sur plusieurs lignes, boutons Professionnel / Particulier, clavier e-mail et clavier téléphone.
- Compagnon : la taille de texte d’Android agrandit toute l’application (jusqu’à 135 %).
- Compagnon, finitions : chiffres à zéro estompés sur la Journée, carte « Tout est à jour » quand rien n’attend, fiche tâche avec pastilles d’état, d’échéance et de priorité.
- Compagnon : la barre d’état d’Android prend la couleur de l’application en thème clair ; sur une fiche ou un formulaire, seul le grand titre de la page reste ; Réglages indique « Hors ligne » avec un point orange au lieu de « Connecté » quand Nextcloud ne répond pas.
- Compagnon : synchronisation invisible. Plus de ligne « Synchronisé… / Hors ligne » en haut, plus de « Enregistré sur le téléphone » ni de « en attente d’envoi » : le travail part tout seul. Un petit point orange sur la roue des réglages signale seulement du travail pas encore envoyé faute de réseau ; le détail reste dans Réglages → Atelier.
- Compagnon : les champs de date et d’heure vides affichent « jour / mois / année » et « heure / minute » en français, et le menu du texte Copier / Couper / Coller.

## Version 1.8.1 — 9 décembre 2026

- Compagnon : nouveau look terminé. Projets filtrés par statut (En cours, Devis, Terminés) en cartes avec avancement et prochaine tâche à cocher ; clients avec initiales, type, ville et nombre de projets ; dossiers aux noms lisibles (« Photos et rendus ») avec icônes et taille des fichiers.
- Compagnon : fiches Projet, Client et Tâche avec grand titre, rangée d'actions (Modifier, Tâche, Agenda ; Appeler, SMS, E-mail, Itinéraire) et sections en cartes.
- Compagnon : agenda, formulaires et Réglages (Atelier, Apparence, Application) dans le nouveau style ; bouton « Enregistrer » fixe en bas, explications répétées retirées.

## Version 1.8.0 — 8 décembre 2026

- Compagnon : nouveau look aux couleurs du PC. Thème clair, sombre ou automatique et couleur des actions au choix (bleu, vert, violet, rouge, orange, jaune) dans Réglages → Apparence, appliqués tout de suite ; titres en Bricolage Grotesque comme sur le PC.
- Compagnon : nouvel accueil « Journée » : quatre chiffres à toucher (en retard, pour aujourd’hui, projets en cours, à rendre cette semaine), les prochaines actions à cocher sur place avec « Annuler », les projets actifs avec leur avancement, et « Toutes les tâches ».
- Compagnon : nouveau cadre : ligne de synchronisation au-dessus du grand titre, engrenage des Réglages, onglets Journée · Projets · Agenda · Clients · Documents, bouton + carré arrondi.
- Compagnon : nouvel onglet Calendrier. Le mois avec un point par chose prévue, puis le jour choisi : événements Google Agenda, échéances des projets en cours et tâches à faire (à cocher d’un geste).
- Compagnon : Google Agenda dans les deux sens, par l’agenda du téléphone qu’Android synchronise avec Google (autorisation demandée une fois). Ajouter, modifier et supprimer un événement (suppression après confirmation) ; un événement répété s’ouvre dans l’application Agenda.
- Compagnon : « Ajouter à Google Agenda » sur la fiche d’un projet (journée de son échéance) et d’une tâche ; le formulaire s’ouvre rempli, on vérifie puis on enregistre.

## Version 1.7.1 — 8 décembre 2026

- Compagnon : la fiche projet montre « Fichiers du projet » : le dossier du projet sur Nextcloud, ses sous-dossiers et ses fichiers (avec leur taille) ; un appui ouvre le fichier dans l’application du téléphone. Un fichier déjà ouvert reste disponible hors ligne.
- Compagnon : les tâches sont rangées par projet comme sur le PC (nom du projet, client et référence, « n à faire », retard ou prochaine date) ; le titre du projet ouvre sa fiche. Une tâche cochée aujourd’hui reste à sa place, barrée.
- Compagnon : synchronisation encore plus courte : les cinq dossiers de l’atelier sont lus en même temps et une vérification en double est supprimée quand rien n’est envoyé (au plus huit demandes à la fois vers la box).

## Version 1.7.0 — 8 décembre 2026

- Compagnon : la synchronisation est environ dix fois plus rapide (environ 30 s → 3 s sur l’émulateur de test). Seules les fiches modifiées depuis la dernière fois sont téléchargées, plusieurs à la fois.
- Compagnon : l’application s’ouvre sur les tâches, groupées par échéance (en retard en rouge, aujourd’hui, demain…). Un rond à gauche termine une tâche d’un geste, avec « Annuler » pendant quelques secondes ; les tâches terminées de la semaine sont repliées en bas.
- Compagnon : les sous-tâches se cochent directement depuis la page de la tâche, qui mène aussi à son projet et à son client.
- Compagnon : la fiche client propose Appeler, SMS, E-mail et Itinéraire, et liste ses projets avec leur état.
- Compagnon : la fiche projet montre son client, son état et ses tâches à cocher, avec « Ajouter une tâche » déjà rattachée au projet.
- Compagnon : listes plus lisibles (lignes simples groupées ; projets classés En cours, Devis, Terminés).
- Compagnon : mise à jour sans deuxième appui après l’autorisation d’Android, sans message répété, et cases à cocher alignées.

## Version 1.6.5 — 8 décembre 2026

- Compagnon : Réglages → « Recevoir les versions d’essai » (désactivé par défaut). Une version d’essai du téléphone peut être essayée avant sa publication ; la version définitive la remplace ensuite toute seule. Le PC ne reçoit jamais les essais.

## Version 1.6.4 — 8 décembre 2026

- Compagnon : la connexion affiche son étape en direct (connexion, recherche du dossier de l’atelier avec le nombre de dossiers lus, chargement de l’atelier) : une longue attente ne ressemble plus à « il ne se passe rien ».
- Compagnon : la connexion par le navigateur n’abandonne plus quand le téléphone coupe le réseau de l’application en arrière-plan ; elle réessaie jusqu’à la validation.

## Version 1.6.3 — 7 décembre 2026

- Compagnon : l’adresse du serveur est de nouveau cherchée par Android. La 1.6.2 la cherchait elle-même et ne la trouvait pas sur certains téléphones (« hostname nor servname provided ») ; la mise à jour automatique en profite aussi.
- Compagnon : une adresse introuvable a son propre message au lieu de « ne répond pas ».

## Version 1.6.2 — 7 décembre 2026

- Compagnon : la connexion à l’atelier fonctionne enfin sur un vrai téléphone. Le réseau d’Android refusait la lecture des dossiers Nextcloud (WebDAV « PROPFIND ») ; le Compagnon utilise désormais le réseau de .NET, qui vérifie toujours les certificats.

## Version 1.6.1 — 7 décembre 2026

- Compagnon : la connexion à Nextcloud ne ferme plus l’application en cas d’erreur imprévue ; la cause s’affiche en rouge, et la dernière erreur reste lisible en bas de Réglages pour être transmise.
- Compagnon : un certificat refusé (date du téléphone, antivirus ou proxy qui intercepte la connexion) n’est plus confondu avec un serveur qui ne répond pas.
- Compagnon : le clavier ne cache plus le formulaire de connexion ; le champ en cours de saisie et le bouton « Se connecter » restent visibles.

## Version 1.6.0 — 7 décembre 2026

- La vérification automatique GitHub ne se bloque plus sur sa machine plus lente : les délais de garde des tests ne dépendent plus de la vitesse de la machine.
- Le Compagnon se met à jour tout seul depuis GitHub : un bandeau « Mettre à jour » apparaît, l’empreinte SHA-256 du fichier est vérifiée, et la mise à jour est refusée tant qu’il reste du travail non envoyé.
- Le fichier du Compagnon (MS3DPRINT-Compagnon.apk) est joint à chaque version dès que la clé de signature existe.
- Désormais, le Compagnon porte le même numéro de version que le PC : la 1.6.0 vient donc après le Compagnon 1.7 installé à la main. Une seule réinstallation manuelle sera nécessaire, à cause de la nouvelle clé de signature (voir INSTALLATION.txt).
- La page ne reste plus blanche après la sortie de veille : si l’affichage s’arrête, il se recharge ou se reconstruit seul ; au réveil, le logiciel vérifie que la page répond.
- Comptabilité retirée : Achats, Recettes, seuils d’activité, encaissements, lecture des tickets et carte « Mon entreprise » disparaissent. Indy fait foi. Les registres et fichiers comptables déjà présents dans l’atelier restent sur le disque, sans être lus, modifiés ni effacés ; une migration d’atelier les copie toujours.
- Serveur ms3dforge.fr retiré du PC : plus de bandeau serveur ni d’assistant de migration. Un PC resté en mode serveur repart sur l’atelier local ; aucune donnée n’est touchée.
- Paramètres s’ouvre sur « Tarifs ».
- Compagnon Android 1.7 : quatre onglets Projets · Tâches · Clients · Documents, ouverture sur Tâches avec le même ordre que le PC, bouton « + » de création ; connexion en un formulaire (cloud.ms3dprint.fr prérempli, identifiant et mot de passe Nextcloud, dossier de l’atelier trouvé seul). L’ancienne architecture (saisies, activité, relais PC, surveillance) est retirée du téléphone.

## Version 1.5.21 — 7 décembre 2026

- Publication de la 1.5.20, dont la vérification automatique avait échoué : les tests d’écrans attendent désormais la fin réelle des actions au lieu d’un délai fixe.
- Compagnon Android 1.6.1 : la saisie manuelle WebDAV est rangée derrière « Connexion avancée » ; l’assistant par le navigateur reste la voie normale.

## Version 1.5.20 — 7 décembre 2026 (non publiée)

- Première publication qui regroupe les versions locales 1.5.16 à 1.5.19 ci-dessous.
- Achats et Recettes mis de côté : la comptabilité se fait dans Indy. Le menu, le bouton « Encaissement » et les indicateurs d’encaissement de l’accueil, le bilan financier de la fiche projet, les seuils d’activité et la notification des saisies du téléphone sont retirés. Les pages, le code et les données restent en place.
- Compagnon Android 1.6 : photos et fichiers ajoutés aux projets depuis le téléphone, gardés hors ligne puis envoyés dans le dossier du projet sans jamais écraser un fichier ; assistant de connexion Nextcloud par le navigateur, sans adresse WebDAV ni mot de passe à recopier ; onglets Saisir et Activité retirés.

## Version 1.5.19 — 6 décembre 2026 (préparation locale)

- Compagnon Android 1.5 : connexion directe HTTPS à l’atelier Nextcloud et accès autonome aux fiches clients, projets, tâches et documents existants, sans snapshot préparé par le PC.
- Création et modification des clients/projets, tâches et sous-tâches ; travail conservé localement, synchronisation d’un journal partagé et protection des propositions concurrentes.
- Le PC reprend le travail mobile à son ouverture, avec reçus immuables, contrôle du contenu de départ et reprise après interruption. Les dossiers des nouveaux clients et projets sont créés à cette étape.
- Accès chiffrés sur Android avec Keystore, caches isolés par connexion et atelier, téléchargement de documents existants limité à 32 Mio et copie de lecteur vérifiée.
- Le mode historique demeure disponible pour les saisies achats/recettes, le calendrier, les demandes et la surveillance. Les caméras restent sur le PC.

## Version 1.5.18 — 5 décembre 2026 (préparation locale)

- Compagnon Android 1.4 : écran Surveillance depuis Plus et Atelier, avec états, progression, couches, temps estimé, températures et alertes HMS des imprimantes.
- Publication des observations via l’atelier Nextcloud existant, sans identifiant de connexion ni code d’accès imprimante. La dernière observation est datée séparément de la publication ; les données anciennes et machines hors ligne restent explicites.
- Actualisation limitée à la page visible, reprise au premier plan et maintien de la dernière copie valide si un fichier synchronisé est absent ou incomplet.
- Compatibilité avec les anciennes publications et isolation des observations par atelier. Les caméras et notifications Android instantanées ne font pas partie de cette livraison.

## Version 1.5.17 — 5 décembre 2026 (préparation locale)

- Compagnon Android 1.3 : création et modification des tâches via l’atelier Nextcloud, avec notes, priorité, échéance, rattachement au projet, état terminé et sous-tâches.
- Les modifications sont conservées sur le téléphone jusqu’au reçu vérifié du PC ; les doublons ne réappliquent pas une action et une version PC plus récente est préservée.
- L’APK distingue les changements à transmettre, en attente du PC, appliqués et en conflit. Les propositions refusées peuvent être revues après actualisation ; les anciens snapshots restent consultables.
- Les anciennes checklists de projet sont reprises par le traitement existant des tâches. Une commande incomplète n’empêche pas les autres d’être traitées.

## Version 1.5.16 — 4 décembre 2026 (préparation locale)

- Compagnon Android 1.2 : publication Nextcloud des contacts clients, tâches, sous-tâches et suivi des demandes ; calendrier mobile des échéances et relances. Consultation de la dernière copie publiée, sans modifier l’atelier depuis le téléphone.
- Navigation Android en cinq entrées, avec les envois et réglages sous Plus ; l’atelier serveur séparé reste un accès secondaire explicite.
- Saisies hors ligne conservées au-delà de 120 entrées ; contrôle du contenu transféré avant suppression locale, reprise des copies interrompues et remontée des erreurs de sauvegarde.
- Les anciennes publications restent lisibles. Les nouvelles vues indiquent lorsqu’une mise à jour du PC est nécessaire. Aucun identifiant de connexion ni secret de messagerie n’est publié.

## Version 1.5.15 — 4 décembre 2026

- Demandes : en cas de conflit de synchronisation, les saisies restent affichées et une alerte remplace le message de réussite.
- Ajout de notes au journal possible pendant qu’une étape attend la synchronisation, sans remplacer la modification en attente.
- Le modèle d’e-mail correspond à l’étape sélectionnée ; suivi, brouillon et préparation du lien d’accord affichent chacun leur état.
- Fiche demande avec le nom du demandeur en titre, retour et pagination accessibles au clavier, y compris après de nouvelles demandes.
- Liste avec défilement interne et titres de colonnes fixes ; suivi prioritaire en fenêtre réduite et réglages regroupés.
- Rapport mensuel calculé à son ouverture et calculs de la liste allégés.
- Tests de livraison : attentes de fin des opérations et protection de la préparation de migration alignées sur les parcours réels.

## Version 1.5.13 — 4 décembre 2026

- Nouvelle page **Demandes** pour suivre les demandes du site : récupération des pièces jointes, étapes, rappels et création du client et du projet après confirmation de la commande. Les devis restent préparés dans Indy.
- Interface intégrée aux thèmes clair et sombre : recherche, filtres, pagination, fiche de suivi et journal.
- Notes et brouillons protégés avant abandon ; conservation des saisies lors des changements distants, validation des rattachements d’e-mails et rappels tenant compte des modifications hors ligne.
- Messagerie IONOS configurable : préparation des e-mails, envoi et suivi des réponses. Sa validation réelle et la connexion de production restent à effectuer avant leur mise en service.

- Publication : tests de concurrence et d’interface fiabilisés sur les serveurs de compilation, avec vérification des prix dans les environnements français et anglais.

## Version 1.5.12 — 3 décembre 2026

- Une page qui rencontre une erreur ne bloque plus le logiciel : elle l’indique à la place de son contenu, avec **Réessayer**, **Copier le détail** et **Ouvrir le journal d’erreurs** ; le menu reste utilisable et les autres pages fonctionnent.
- Les champs de recherche s’entourent de la couleur d’accent quand on y arrive au clavier.
- Chaque nouvelle version n’est publiée qu’après la réussite de tous les tests.

## Version 1.5.11 — 2 décembre 2026

- Les pages tiennent dans la hauteur de la fenêtre : titre, onglets et filtres restent en place, seule la liste défile, avec les titres de colonnes toujours visibles.
- Surveillance : les cartes se dimensionnent pour que toutes les imprimantes tiennent à l’écran, en mode Détaillées comme Compactes, dans la fenêtre de surveillance et en plein écran ; le curseur « Taille » devient la taille maximale.
- Calendrier : le mois occupe toute la hauteur, le détail du jour s’affiche à côté.

## Version 1.5.9 — 2 décembre 2026

- Nouvelle page Calendrier : échéances des projets actifs, tâches datées et événements Google Agenda dans une grille du mois ; en fenêtre étroite, la liste des jours chargés.
- Google Agenda dans les deux sens : vos événements s’affichent (sans être modifiés) et les échéances des projets actifs sont tenues à jour dans un agenda « MS3DPRINT » de votre compte Google, à l’ouverture puis toutes les 5 minutes. Connexion par la page de Google dans le navigateur ; identifiants gardés sur ce PC, chiffrés avec votre compte Windows.
- Surveillance sur un écran d’atelier : dans la fenêtre de surveillance et en plein écran, la ligne de résumé grandit avec l’écran pour se lire de loin.

## Version 1.5.8 — 2 décembre 2026

- Surveillance épurée : plus de halo, de liseré ni de cases autour des chiffres ; l’état s’écrit avec un petit point de couleur, les alertes en rouge ; les compteurs du haut deviennent une seule ligne (« 2 en impression · 6 alertes · 0 hors ligne · prochaine fin 17:05 »).
- Projets : onglets Actifs, Terminés et Archivés ; les projets actifs sont groupés « En cours » puis « À faire » ; plus de colonnes Statut et Créé le, le statut se change depuis le menu « ⋯ » ; en fenêtre étroite, le client puis l’échéance passent sous le nom.
- Fiche projet : statut, priorité et échéance dans l’en-tête ; calendrier sans panneau de filtres.
- Fichiers : « Importer des fichiers » en premier, pluriels corrigés ; les dates vides s’affichent comme vides.

## Version 1.5.7 — 2 décembre 2026

- Surveillance : les compteurs donnent les impressions en cours (pauses comprises et nommées), les alertes et les imprimantes concernées, les imprimantes hors ligne (celles en connexion à part) et la prochaine fin ; plus de bandeaux colorés, deux colonnes en fenêtre étroite.
- Titre et boutons sur une même ligne, avec « N imprimantes suivies en direct · lecture seule ».
- Cartes : plus de soulèvement au survol ; le point « En direct », le halo et la coche s’arrêtent quand Windows demande moins d’animations ; bordures des tuiles et de l’AMS lisibles en thème clair ; coche verte une fois l’impression terminée.
- La fenêtre des alertes prend le focus, se ferme avec Échap et rend le focus au badge.

## Version 1.5.6 — 2 décembre 2026

- Accueil reconstruit pour l’atelier : le titre donne le nombre exact de projets en cours et ceux en retard ; boutons Nouveau projet, Nouvelle estimation et Encaissement.
- « À l’atelier » : l’état de chaque imprimante connectée (impression, pourcentage, heure de fin, alertes), en lecture seule, avec un lien vers Surveillance.
- Quatre compteurs qui mènent à une action : tâches en retard, devis en attente, factures à encaisser avec le reste dû, encaissé ce mois-ci.
- « À reprendre » indique le statut et la raison de chaque projet ; les tâches en retard ou du jour affichent leur projet et se cochent directement, avec « Annuler ».
- Fenêtre étroite : compteurs sur deux colonnes, tâches avant les projets.

## Version 1.5.5 — 2 décembre 2026

- Partout : les notifications apparaissent en bas à droite et ne cachent plus les boutons d’en-tête ; les menus « ⋯ » des lignes sont visibles au repos ; dates et montants en chiffres alignés dans la police du texte ; une tâche en retard n’est signalée qu’une fois par projet.
- Recettes et Achats : actions secondaires et exports réunis dans un menu « Plus » ; plafonds discrets tant qu’ils sont loin de leur limite ; numéro de pièce sous le libellé ; lignes regroupées par mois avec leur sous-total ; pointage par un bouton « À pointer / Pointé » distinct de la case de sélection.
- Paramètres : six rubriques (Entreprise, Tarifs, Projets, Connexions, Données, Application) ; chaque valeur est placée à côté de son libellé.
- Modèles 3D : les sites cherchés sont repliés sous une ligne de résumé. Rendu produit et Visionneuse 3D : titre de page, un seul bouton d’ouverture, zone d’image qui tient dans la fenêtre.
- Imprimantes : état de chaque machine (en ligne, hors ligne, non connectée), avec un lien vers Surveillance.
- Accueil, Projets, Clients, Tâches et fiche projet : moins de mentions répétées (« Sans échéance », « Aucun projet », « Particulier »), colonne Échéance masquée quand elle est vide, drapeaux de priorité vides visibles au survol seulement, « Enregistrer un encaissement » dans le menu « ⋯ » de la fiche.

## Version 1.5.4 — 2 décembre 2026

- Estimations : le devis se remplit en 4 étapes numérotées (la commande, fabrication, travail et frais, prix). Les coûts machine et matière repris des fiches sont repliés et résumés en une ligne ; les frais s’ajoutent seulement quand ils s’appliquent ; « À l’atelier / Chez un fournisseur » se choisit d’un clic ; la quantité n’est demandée qu’une fois.
- Estimations : la colonne du prix montre le total, le résultat et la marge, sans doublons ; une erreur de saisie s’affiche sous le prix. Brouillons et devis enregistrés sont rangés dans « Mes devis ».
- Notifications : alertes d’imprimante en orange avec « Voir sur Surveillance », messages répétés regroupés avec un compteur, filtres Non lues / Alertes / Erreurs, entrées classées par jour.
- Surveillance : la taille des cartes ne se règle que dans la fenêtre séparée ; la fenêtre principale garde la taille standard.

## Version 1.5.3 — 2 décembre 2026

- Atelier en ligne : l’état de la connexion s’affiche dans la barre du haut au lieu de se superposer au coin de la fenêtre.
- Fiche projet : colonne de droite plus large, dates des tâches alignées, montants du bilan plus lisibles.
- Fiche client : nom du projet avant sa référence, nombre de projets exact.
- Corbeille : type de chaque élément dans sa propre colonne, bouton Restaurer plus discret.
- Imprimantes : la colonne Volume n’apparaît que si une imprimante en a un.
- Tâches : plus de liseré jaune sur les projets en retard (le badge suffit).
- Fenêtre étroite : les boutons d’en-tête passent sous le titre, montants et dates ne se coupent plus, le bandeau Surveillance reste sur une ligne.
- Barres de défilement fines aux couleurs du thème.

## Version 1.5.2 — 2 décembre 2026

- Recettes : les plafonds du régime micro et de la franchise de TVA s’affichent en jauges, orange à 80 %, rouge une fois atteints.
- Recettes et Achats : les boutons Corriger, Historique et Annuler n’apparaissent qu’au survol de la ligne ; l’icône du justificatif reste visible.
- Imprimantes : volume d’impression et origine du tarif horaire (saisi ou amorti).
- Modèles 3D : sites cochés plus discrets.
- Pages encore un peu plus larges ; les champs de recherche affichent leur texte en entier.

## Version 1.5.1 — 2 décembre 2026

- Pages plus larges et plus aérées, avec des animations discrètes : entrée des pages et des listes, repère qui suit la page dans le menu, boutons qui réagissent au clic.
- Surveillance : quand la fenêtre de surveillance est ouverte sur un autre écran, les caméras ne sont plus affichées en double dans la fenêtre principale.
- Surveillance : le bandeau des 4 indicateurs suit la largeur de la fenêtre.
- Estimations : taux horaire des machines arrondi à 4 décimales.

## Version 1.5.0 — 1er décembre 2026

- Nouvelle interface, plus claire et plus rapide, sur toutes les pages. Vos données, réglages, connexions d’imprimantes et préférences sont repris tels quels.
- Recettes, Achats et Documents : livre des recettes, registre des achats avec lecture des factures et tickets, pointage, échéanciers, exports et saisies du téléphone.
- Modèles 3D : recherche sur plusieurs sites à la fois dans une fenêtre à onglets ; les fichiers téléchargés sont proposés pour le slicer ou un projet.
- Visionneuse 3D : dimensions, estimation du poids et de la durée, faisabilité, mesures, plan de coupe, comparaison de deux versions et analyse des parois.
- Rendu produit : l’aperçu Blender suit la souris ; rendu final rangé dans le dossier du projet.
- Atelier en ligne MS3DForge : connexion, synchronisation des fiches et des tâches, assistant de synchronisation de l’atelier.
- Recherche globale (Ctrl K), page précédente et suivante, miniatures des modèles 3D dans les listes de fichiers.
- La fenêtre retrouve sa taille et sa place ; la croix réduit dans la zone de notification ou quitte, selon votre choix.
- Surveillance plus économe : images des caméras limitées à 15 par seconde, rien n’est décodé quand la fenêtre est réduite.
- Le logiciel ne se ferme plus après une sortie de veille ou un changement d’écran.

## Version 1.4.5 — 1er décembre 2026

- Première version de la nouvelle interface, publiée pour essai.

## Version 1.0.54 — 30 novembre 2026

- Surveillance : la vidéo des H2S, H2D, X1 et X2 ne reste plus figée ; sans image pendant 15 secondes, elle se relance d’elle-même.

## Version 1.0.53 — 30 novembre 2026

- Surveillance : les cartes restent affichées quand un fichier d’imprimante ou le fichier des connexions est momentanément illisible (synchronisation en cours, par exemple).
- Imprimantes : enregistrer une imprimante après une lecture ratée du fichier des connexions n’efface plus les codes d’accès des autres imprimantes.
- Sécurité : le logiciel refuse d’ouvrir d’autres types de fichiers qui exécuteraient du code (aide .chm, images disque .iso/.vhd, modules Excel .xll, raccourcis Windows…).
- Réglages : la position de la fenêtre, les préférences de rendu, la vue Surveillance et le mode local ou serveur sont enregistrés sans risque de fichier vide après une coupure.
- Compagnon Android : compilation sans aucun avertissement, comme le reste du logiciel.

## Version 1.0.52 — 30 novembre 2026

- Surveillance : une courte coupure de la liaison avec l’imprimante n’affiche plus « Hors ligne » ; la carte se reconnecte aussitôt et ne passe hors ligne qu’après deux échecs de suite.

## Version 1.0.51 — 30 novembre 2026

- Surveillance : la vidéo en direct occupe toute la largeur de la carte.
- Surveillance : barre d’avancement minimaliste, en une seule couleur, avec un point qui suit la progression ; elle passe au vert avec une coche quand l’impression est terminée.
- Surveillance : impression terminée ou imprimante hors ligne : un panneau remplace Fin prévue, Restant et Couche ; en mode détaillé, températures et AMS restent visibles, estompés.
- Surveillance : toutes les cartes gardent la même taille, quel que soit l’état de l’imprimante.

## Version 1.0.50 — 30 novembre 2026

- Surveillance : nouvelle barre d’avancement, avec le pourcentage dans une pastille et des hachures sur la partie restante ; le chiffre défile quand il change.
- Surveillance : cartes plus premium et plus aérées (liseré et halo de couleur d’état, caméra en attente soignée, titres de section discrets).
- Surveillance : encadrés avec icône teintée, valeur plus lisible et jauge de chauffe vers la température cible ; les deux buses s’affichent sans coupure.
- Surveillance : compteurs du haut redessinés et animés (chiffre qui ressort quand il change, icône qui pulse s’il y a des impressions ou des imprimantes hors ligne).
- Surveillance : marque « En direct » sur la caméra et légère élévation des cartes au survol.

## Version 1.0.49 — 30 novembre 2026

- Tâches : une poignée en début de ligne permet de glisser une tâche à sa place (↑ ↓ au clavier).
- Tâches : le choix du projet liste tous les projets en cours, avec le client, la référence et les tâches restantes.
- Tâches : « Archiver le projet » apparaît quand toutes ses tâches sont faites.
- Tâches : survol, déplacement et nouvelle tâche s’animent en douceur.
- Thème : les menus déroulants reprennent les couleurs du logiciel.

## Version 1.0.48 — 30 novembre 2026

- Surveillance : les textes, icônes et la caméra grandissent avec la taille des cartes, en proportion.

## Version 1.0.47 — 30 novembre 2026

- Surveillance : les cartes compactes gardent la caméra ; seules les températures et l’AMS sont masquées.
- Surveillance : bouton « Plein écran » pour afficher la surveillance sur tout l’écran (Échap pour quitter).
- Surveillance : le choix entre cartes détaillées et compactes se fait par deux icônes.

## Version 1.0.46 — 30 novembre 2026

- Surveillance : choix entre cartes « Détaillées » et « Compactes » (nom, état, avancement et fin prévue, sans caméra).
- Surveillance : curseur « Taille » pour adapter les cartes à l’écran ; le nombre de colonnes suit la largeur de la fenêtre.

## Version 1.0.45 — 30 novembre 2026

- Tâches : les flèches ↑ ↓ de chaque ligne rangent les tâches d’un projet dans l’ordre voulu.
- Tâches : le drapeau « Important » s’allume en orange au clic.
- Tâches : le nom de chaque projet ressort davantage.

## Version 1.0.44 — 30 novembre 2026

- Sécurité : les codes d’accès des imprimantes Bambu sont chiffrés avec votre compte Windows.
- Site : bouton « Déconnecter tous les appareils » pour fermer toutes les sessions (PC, téléphone, navigateur) en cas de perte ou de vol.
- Application Android : un fichier partagé trop volumineux est refusé sans saturer la mémoire du téléphone.

## Version 1.0.43 — 30 novembre 2026

- Fiabilité : après une erreur imprévue du logiciel, il propose de redémarrer pour repartir des données enregistrées ; une erreur de fichier ou d’accès reste un simple message.
- Sécurité : les fichiers 3MF sont lus avec un plafond réel de taille et de sommets ; la copie hors ligne des clients est chiffrée avec votre compte Windows ; les dossiers temporaires des anciens rendus sont supprimés.
- Serveur : une connexion relayée par un proxy non déclaré est refusée.
- Paramètres : la carte « Application mobile » ne fige plus la page pendant la lecture du dossier d’échange.
- Lisibilité : les trois niveaux de texte (normal, atténué, discret) sont mieux distincts.
- Tâches : « Filtrer les tâches » et « Tout est fait » quand tout est coché.
- Antivirus : le logiciel et l’installeur indiquent leur éditeur ; le chiffrement passe par la bibliothèque signée de Microsoft.

## Version 1.0.42 — 26 novembre 2026

- Tâches : regroupées par projet, chaque projet avec un en-tête bien visible (nom, client, référence, nombre à faire, prochaine échéance ou retard) ; bouton « Tous les projets » et Échap pour revenir ; le choix du projet ne déborde plus de l’écran.
- Sécurité : « Ouvrir la facture » et « Ouvrir le justificatif » refusent d’ouvrir un programme.
- Sécurité : l’envoi d’installeur vers le site est retiré ; la page Téléchargements propose l’installeur officiel de la dernière version.
- Synchronisation : le serveur date les tâches qu’il reçoit, un appareil à l’heure décalée n’écrase plus une modification plus récente.
- Rendu : un Blender bloqué (5 minutes sans réponse) est arrêté avec un message.
- Publication : outils de construction figés sur des versions précises.

## Version 1.0.41 — 26 novembre 2026

- Tâches : les tâches d’un même projet sont regroupées sous « Client · Nom du projet » (un clic affiche ce projet seul).
- Tâches : une tâche cochée reste à sa place, barrée, jusqu’au lendemain.
- Tâches : choix du projet avec recherche (référence, nom ou client, accents ignorés) et les 5 projets récents ; le filtre ne propose que les projets qui ont des tâches en cours.

## Version 1.0.40 — 26 novembre 2026

- Tâches : nouvelle page sur une seule feuille. Une ligne pour ajouter (aujourd’hui par défaut), les tâches par date (en retard, aujourd’hui, cette semaine, plus tard, terminées), et chaque ligne se modifie sur place : case, texte, drapeau Important, date, notes, projet.
- Mises à jour : vérifiées toutes les 5 minutes et proposées dès que vous êtes disponible, sans passer par les paramètres.
- Calendriers : le jour même est marqué partout.
- Rendu : en quittant la page, l’aperçu se met en pause et Blender se ferme ; en pause, l’aperçu et le cadrage sont verrouillés.
- Rendu : bouton Grille au-dessus de l’aperçu (tiers ou quarts), lignes plus lisibles et points d’intersection.

## Version 1.0.39 — 26 novembre 2026

- Rendu : aperçu en direct un peu plus fluide (images d’aperçu écrites sans compression, environ 6 ms gagnées par image).

## Version 1.0.38 — 26 novembre 2026

- Rendu : l’aperçu net arrive en 1 s au lieu de 1,6 s (Cycles s’arrête là où l’image est déjà propre, sans différence visible) ; le rendu final garde la qualité la plus fine.

## Version 1.0.37 — 26 novembre 2026

- Rendu : la pièce cliquée s’éclaire sur sa forme exacte (silhouette et contour), plus sur une enveloppe approchée.
- Rendu : calcul automatique sur la carte graphique quand elle est utilisable, sinon sur le processeur ; le choix manuel disparaît.
- Rendu : aperçu en direct deux fois plus rapide (lissage fait une fois à l’ouverture) et image nette plus tôt (affinage en deux étapes).

## Version 1.0.36 — 26 novembre 2026

- Rendu : l’onglet Rendu quitte la page ; « Rendu final » ouvre la fenêtre de rendu avec tous les réglages (qualité, calcul, fichier, séries) et « Lancer le rendu ».
- Rendu : la passe rapide est limitée à 1024 px, l’image apparaît vite même en « Très haute ».
- Rendu : en pause, la pièce est figée (déplacer, tourner, poser et dissocier sont désactivés).
- Caméra : grille de composition en tiers (3 × 3) ou en quarts (4 × 4) ; bouton « Dissocier les pièces ».

## Version 1.0.35 — 26 novembre 2026

- Projets : repasser un projet terminé en « À faire » ou « En cours » depuis sa fiche le ressort aussi des archives.
- Recherche : un projet ou un client trouvé s’ouvre directement sur son dossier, sans écran intermédiaire.
- Notifications uniquement dans le logiciel (plus de notification Windows) ; « Ouvrir le dossier » ouvre le bon emplacement.
- Matières : finitions « Chargé carbone » et « Chargé fibre de verre », reconnues d’après le nom du filament.
- Rendu : fenêtre de rendu avec image qui s’affine et échantillons en direct, puis barre Enregistrer et zoom ; aperçu plus rapide ; pause bien visible.
- Rendu : séries dans un volet repliable, dissociation des pièces d’un 3MF, surbrillance de la pièce cliquée, onglet Caméra avec réglages précis et grille des tiers.

## Version 1.0.34 — 25 novembre 2026

- Gizmo complet de déplacement et de rotation, manipulation en direct, annulation avec Échap et maintien du cadrage.
- Onglet Pièce simplifié, réglages précis repliables et ajout de pièces accessible dans tous les onglets.
- Retour aux valeurs par défaut pour les ombres, lumières et rotation HDRI.
- Conservation des positions et pivots dans les scènes ; corrections de l’écrêtage GPU et du sol lors des déplacements verticaux.

## 25 novembre 2026

### Rendu produit : manipulation directe de la pièce
- Outil « Déplacer / tourner » dans la barre de l’aperçu : trois flèches X/Y/Z, trois poignées de plan, un déplacement libre au centre et trois anneaux de rotation. La pièce suit le glissement ; Maj applique le pas de déplacement choisi, Échap annule le geste et masque l’outil.
- Le pivot et le cadrage restent fixes pendant les transformations ; les autres pièces gardent leur position. Le déplacement vertical, le pivot et le cadrage sont conservés dans les scènes, avec lecture des anciennes scènes.
- Les commandes par boutons restent dans « Réglages précis ». « Poser au sol » reste directement accessible.

### Rendu produit : onglet Pièce compact
- Liste des pièces lisible, noms longs tronqués avec leur chemin en info-bulle ; menu par pièce pour réordonner ou retirer, avec confirmation avant retrait.
- Commandes précises de déplacement et de rotation regroupées chacune sur une ligne, dans un volet repliable.
- Les orientations supplémentaires et la disposition automatique se déplient à la demande. Ouvrir un modèle, ouvrir une scène et l’enregistrer sont regroupés dans « Fichiers de scène », au-dessus de l’aperçu.

### Rendu produit : anneaux de rotation à la demande
- Le gizmo est masqué par défaut. « Déplacer / tourner » l’active dans l’onglet Pièce ; changer d’onglet le désactive.
- La pièce suit les anneaux pendant le glissement, avec le pas choisi. L'aperçu 3D suit immédiatement ; les fichiers du rendu et l'affinage Blender sont actualisés au relâchement, sans appliquer la rotation une seconde fois.
- Bouton « Défaut » près de chaque curseur d'ombre, de lumière et de rotation HDRI ; remise à zéro groupée des ombres et de la lumière.
- « Ajouter une pièce à la scène » reste visible au-dessus de l'aperçu, quel que soit l'onglet choisi.

### Rendu produit avec Blender
- Nouvelle page Outils → Rendu produit : ouvrez ou déposez un STL, OBJ ou 3MF et obtenez une image produit sans préparer de scène. Blender (gratuit) doit être installé ; la page le détecte seule.
- Couleurs des filaments de l'atelier (finition déduite : Silk → soie, PETG → brillant) ou code #RRGGBB, finition mate, soie ou brillante, lignes de couche de 0,12 à 0,28 mm ou surface lisse.
- Ambiances studio clair, studio sombre, fond de couleur ou fond transparent avec ombre ; rotation du modèle, hauteur de vue et format (carré, 4:3, 3:4, 16:9). L'aperçu se met à jour à chaque réglage, le rendu HD (2048 px) se lance à la demande et s'enregistre dans le dossier photos du projet du modèle.
- Couleurs personnalisées : nuancier ou code #RRGGBB, bouton + pour garder la couleur (avec sa finition) dans « vos couleurs » ; clic droit pour la retirer, après confirmation. Les derniers réglages de la page sont retrouvés à la visite suivante.
- Vues rapides Face, Trois-quarts, Dessus et Arrière, temps écoulé affiché pendant le rendu HD, et bouton « Rendu produit » dans la barre d'outils du visualiseur 3D pour mettre en scène le modèle affiché.
- Éclairage revu : les filaments blancs et noirs restent lisibles sur le studio clair.
- Ambiance « Environnement (HDRI) » comme dans les logiciels de rendu : la pièce est éclairée par une image à 360° qui apparaît derrière elle, avec son ombre au sol. Les huit environnements fournis avec Blender sont proposés ; ajoutez vos propres images HDR ou EXR (Poly Haven par exemple) et tournez l'environnement pour choisir l'arrière-plan.

### Rendu produit : plusieurs pièces dans la scène
- « Ajouter une pièce à la scène » (onglet Pièce) : les produits sont posés côte à côte sur le sol, avec un espacement réglable et un ordre modifiable (← →) ; chaque pièce garde son orientation, sa couleur, sa finition et ses zones peintes. Retirer une pièce demande confirmation.
- Un clic sur un produit dans l'image le sélectionne : les onglets règlent alors cette pièce (orientation, couleur, peinture). Les séries de couleurs s'appliquent à la pièce sélectionnée, les autres gardent leurs couleurs.
- Position de chaque pièce sur le sol : flèches gauche, droite, avant, arrière par pas de 1, 5, 10 ou 50 mm, et « Remettre en place ».
- « Enregistrer la scène… » et « Ouvrir une scène… » (fichier .ms3dscene) : pièces, orientations, couleurs, zones peintes, positions, ambiance, ombres, format et cadrage ; une pièce dont le fichier a disparu est signalée.
- Correction : faire glisser un anneau d'orientation tournait la pièce deux fois de l'angle voulu.

### Rendu produit : fenêtre de rendu et séries en ZIP
- « Rendu final » s'ouvre dans une fenêtre à part : avancement en pourcentage avec Annuler, puis l'image et les choix d'enregistrement (nom, format, qualité, taille avec poids estimé) : dans le projet, « Enregistrer sous… », refaire le rendu, ou fermer (une image non enregistrée demande confirmation).
- Les séries sont rangées dans un seul ZIP : un dossier par vue s'il y en a plusieurs, une image par couleur, la planche couleurs et un récapitulatif des réglages (couleurs, codes, finitions, zones peintes).

### Rendu produit : retours d'usage
- Peindre ou tourner la pièce ne réinitialise plus la vue : le cadrage reste en place.
- Orientation plus simple : les anneaux s'affichent d'eux-mêmes dans l'onglet Pièce ; pas de rotation en un clic (Libre, 5°, 15°, 45°, 90°) ; boutons X, Y, Z pour tourner d'un pas ; angles actuels affichés.
- Groupes de couleurs fermés par défaut, un seul ouvert à la fois ; pastilles plus grandes.
- Le « changement de couleur en bas de la pièce » est retiré : la peinture par zones le remplace.

### Rendu produit : peinture par zones et pause
- Peinture sur la pièce (onglet Matière) : un clic colore tout l'élément (un pied, un bouton, un logo en relief), Alt + clic seulement la face, Ctrl + clic efface ; plusieurs couleurs, chacune avec sa finition ; zones retirables, mémorisées pour chaque pièce et conservées dans les séries de couleurs.
- Pause de l'aperçu comme dans KeyShot : bouton sur l'image ou touche Espace ; réglages et cadrage restent modifiables, rien n'est calculé jusqu'à la reprise, le rendu final reste disponible.
- Les moteurs de rendu se ferment en quittant la page Rendu produit et redémarrent au retour.

### Rendu produit : qualité, séries et fichiers de sortie
- Nouvel onglet Rendu : qualité Rapide (EEVEE, environ 1 s), Standard (Cycles 1024 px, environ 2 s), HD (2048 px, environ 11 s) ou Très haute (4096 px), calcul sur la carte graphique (nom affiché) ou sur le processeur.
- Avancement en pourcentage avec le temps restant, pour un rendu comme pour une série.
- Séries de rendus : caméras cochées × couleurs choisies (ou une palette entière), avec le total d'images et la durée estimée ; option « Planche couleurs » qui réunit les variantes et leur nom sur une image.
- Fichier enregistré en PNG (compression maximale sans perte), JPEG ou WebP (qualité réglable, poids du fichier affiché) ou TIFF 16 bits ; taille réduite au choix sans refaire le rendu ; métadonnées retirées ; fond blanc et avertissement pour un JPEG sur fond transparent.
- Notification « Image enregistrée » avec le nom du fichier seul et un bouton « Ouvrir le dossier », aussi pour les captures du visualiseur 3D.
- Correction : la carte graphique détectée n'était pas retenue, si bien que le débruiteur OptiX promis en 1.0.29 n'était pas utilisé ; il l'est maintenant (HD 2048 px mesuré à 10,6 s).

### Rendu produit plus rapide, aperçu progressif façon KeyShot
- Pendant le mouvement, aperçu EEVEE en temps réel ; dès l'arrêt, l'image s'affine en Cycles par étapes (8, 32 puis 128 échantillons) avec les vraies ombres, y compris sur fond transparent ou HDRI. Un mouvement relance aussitôt l'aperçu.
- Deux Blender restent ouverts (temps réel et Cycles) et démarrent dès l'ouverture de la page ; débruitage OptiX sur la carte graphique.
- Mesures sur RTX 5070 : aperçu Cycles 960 px de 1,7 à 3,8 s à 0,8 s ; première image propre 0,5 s après l'arrêt ; rendu HD 2048 px de 18 à 25 s à 11 s.
- Pendant le rendu HD, l'aperçu et la vue 3D sont en pause et la caméra verrouillée ; les réglages modifiés entre-temps s'appliquent ensuite.
- Changement de couleur à une hauteur, comme un changement de filament sur l'imprimante : par exemple des pieds noirs sous une pièce rouge (onglet Matière).
- Redressement automatique revu : la pièce est posée sur son appui le plus large ; une pièce sur pieds tient debout sur ses pieds. Pour une pièce déjà ouverte, cliquez « Redresser automatiquement ».
- Groupes de couleurs et cases de l'onglet Pièce au thème de l'application.

### Rendu produit : onglets, palettes, orientation et ombres
- Panneau en onglets comme KeyShot : Pièce, Matière, Ambiance, Caméra ; « Rendu HD » et « Enregistrer l'image » restent en bas.
- Pièce : anneaux d'orientation X, Y, Z à faire glisser sur l'image, pas de rotation libre, 5°, 15°, 45° ou 90° ; redressement automatique sur la plus grande face plane, « Poser sur une face » d'un clic, « Orientation du fichier » ; l'orientation de chaque pièce est retenue.
- Matière : palettes Mat (12), Brillant (10), Soie (6) et Phosphorescent (2), avec leur finition ; croix au survol pour retirer une couleur (avec confirmation) et « Rétablir les couleurs retirées » ; finitions Mat, Satiné / soie, Brillant et Phosphorescent, avec l'option « Dans le noir ».
- Ambiance : ombre au sol, intensité et douceur de l'ombre, direction et hauteur de la lumière.
- Caméra : vues prédéfinies et caméras enregistrées pour chaque pièce (ajouter, mettre à jour, renommer, retirer), verrouillage de la caméra, format et « Recentrer ».

### Rendu produit en direct
- La caméra se déplace à la souris directement dans l'image : glisser pour tourner, clic droit pour déplacer, molette pour zoomer, plus des vues Trois-quarts, Face, Côté, Dessus et Arrière. Le cadrage du rendu est exactement celui de l'écran.
- Aperçu en direct avec le moteur temps réel de Blender (EEVEE) : environ 0,1 s par image sur la carte graphique, mis à jour pendant le mouvement. Le rendu HD reste en Cycles sur la carte graphique (environ 20 s pour 2048 px) ; Blender reste ouvert entre deux rendus et se ferme après 3 minutes d'inactivité.
- Boutons « Basculer vers l'avant », « Basculer sur le côté » et « Orientation du fichier » pour redresser une pièce dessinée couchée (axe Y vers le haut).
- Avec un fond transparent ou un environnement HDRI, l'ombre au sol n'apparaît que dans le rendu HD.

### Surveillance dans sa propre fenêtre
- Bouton « Ouvrir dans une fenêtre » sur la page Surveillance, et entrée « Fenêtre de surveillance » dans le menu de l'icône de la zone de notification : les cartes des imprimantes passent dans une fenêtre à laisser sur un écran de l'atelier pendant que le logiciel sert ailleurs. F11 pour le plein écran, Échap pour en sortir ; la fenêtre rouvre sur le même écran. Fermer la fenêtre ou « Rappeler ici » remet les cartes sur la page.

## 2 novembre 2026

### Première candidate du compagnon distant
- Serveur privé MS3DForge et interface web pour les clients, projets et tâches, avec versions de fiches et reçus de commandes pour contrôler les envois interrompus.
- Accès au même atelier serveur depuis Paramètres → Atelier → Accès serveur sur PC et l'onglet Serveur sur Android. La session reste en mémoire ; HTTPS est obligatoire.
- Les ateliers local et distant restent distincts dans cette candidate. Les documents, modules métier supplémentaires et la synchronisation automatique ne sont pas encore disponibles à distance. Voir [le guide de la candidate](docs/compagnon-premiere-version.md).

### Pointage manuel des achats et recettes
- Une colonne « Pointé » permet de confirmer la présence d'une ligne sur le relevé bancaire. Les filtres Tous / À pointer / Pointés affichent les lignes correspondantes et les totaux excluent les annulations.
- La sélection à gauche permet de pointer ou dépointer plusieurs lignes, y compris sur plusieurs pages. Le retrait d'un pointage demande confirmation et conserve les écritures et leurs montants.
- Les pointages sont conservés dans l'historique des journaux annuels. Une correction remet la ligne à pointer; une annulation l'exclut. Une ligne modifiée depuis son affichage est refusée avant l'écriture du lot.

### Boutons allégés
- Contours retirés des boutons au repos, actions à icône et boutons discrets sans fond permanent. Les champs gardent leur délimitation et le focus clavier reste visible. La liste des tâches utilise des lignes simples.

## 1 novembre 2026

### Recherche du client dans les projets
- Création et déplacement de projet proposent une saisie avec suggestions, recherchées dans le nom et le code des clients enregistrés, sans distinction de casse ni d’accents. Les résultats restent sélectionnables à la souris et au clavier.
- Une sélection existante ne reste pas valable si son libellé est modifié. Le client prérempli depuis sa fiche reste verrouillé. Entrée choisit une suggestion sans valider le formulaire ; Échap ferme d’abord la liste. Redimensionner ferme les suggestions en conservant la saisie.

### Contraste des commandes et informations secondaires
- Boutons secondaires, actions à icône, filtres et onglets inactifs délimités par un contour lisible. Les champs de saisie et sélecteurs partagent ce repère, distinct des séparateurs de listes.
- Bleu de survol ajusté pour garder le texte blanc lisible ; libellés et icônes de suppression reprennent leur rouge. Les textes héritent de la couleur du composant au lieu d’être forcés en blanc.
- Textes discrets éclaircis, boutons et champs désactivés moins effacés, sans double opacité sur les icônes d’outils. Les lignes annulées gardent leur texte barré et utilisent une couleur secondaire lisible ; les coûts en attente de recalcul gardent leur lisibilité et leur mention d’attente.

### Lisibilité du calendrier des projets
- Sélecteur de date harmonisé avec le thème bleu nuit : états courant, sélectionné et hors mois, contraste des nombres et flèches horizontales nommées. La date retenue est lisible avant validation ; Annuler ne modifie pas l’échéance.
- Mois et commandes regroupés sur une ligne. Les jours avec échéance affichent le premier projet, les autres restent consultables en sélectionnant le jour. Les cellules d’une ligne restent alignées et le résumé n’affiche plus deux fois la même date.

### Import groupé et centre de notifications
- Messages en haut à droite plus compacts : deux visibles au maximum, le plus récent en premier, texte long limité à trois lignes avec accès direct au détail complet. La disparition est suspendue au survol et pendant le focus clavier. Les messages restent sous les formulaires ouverts.
- Bandeau d’import allégé à la fin : icône de résultat, résumé et accès direct au bilan ou aux erreurs. La barre de progression et le nom du fichier disparaissent une fois le traitement terminé. La croix masque seulement le bandeau ; les détails et le résultat des sources restent dans Notifications.
- Pour plusieurs fichiers, un écran présente tous les noms proposés et, à la racine d’un projet, les destinations propres à chaque fichier. Les noms restent modifiables ; une action conserve tous les noms d’origine. Une seule validation lance les copies. Les doublons de destination dans le lot sont signalés avant copie.
- Après les copies, une seule confirmation permet de conserver les sources ou de supprimer les originaux sélectionnés. Seuls les imports réussis sont proposés ; chaque copie est revérifiée avant suppression. Une source modifiée ou une copie indisponible interdit sa suppression. Annuler et le focus initial conservent les sources.
- Le menu Notifications conserve les 200 derniers messages de la session : filtres Toutes / Erreurs / Non lues, compteur, marquage global comme lu et détails copiables. Effacer l’historique demande confirmation. Les lots produisent un bilan unique avec destinations et erreurs, accessible après fermeture du bandeau.

## 30 octobre 2026

### Création des collections et glisser-déposer sortant
- Correction du dossier indisponible après renommage d’une collection : la vue ouverte, ses sous-dossiers et l’historique suivent désormais le nouveau chemin. L’import ne réutilise plus l’ancien dossier. Les retours depuis le visualiseur et les déplacements de dossiers sont également actualisés.
- À l’import dans une collection, un nom `fichier__NOM_COLLECTION.ext` est proposé, comme dans les projets. La référence utilise le nom normalisé de la collection, même dans ses sous-dossiers. On peut modifier le nom, conserver l’original ou arrêter l’import. La proposition fonctionne aussi lors d’un dépôt de fichiers et dans les anciennes collections.
- À la création d’un modèle 3D, produit ou fournisseur, le nom du dossier est normalisé et affiché en aperçu : « Pots décoratifs » devient `POTS_DECORATIFS`. Le nom lisible saisi est conservé dans la fiche et la liste Collections. Les noms sans lettre ni chiffre sont refusés ; un dossier existant n’est jamais écrasé.
- Les fichiers des listes peuvent être glissés vers l’Explorateur ou une application compatible. Cocher plusieurs fichiers puis glisser le nom d’un fichier sélectionné transmet toute la sélection. L’opération demande une copie ; les originaux restent en place.

## 28 octobre 2026

### Tarifs par quantité dans l’estimateur
- « Tarifs par quantité » ouvre une grille pour 1, 5, 10, 20 et 50 pièces, avec les remises par défaut de 0 %, 5 %, 10 %, 13 % et 25 %. Chaque pourcentage reste modifiable ; les remises validées sont conservées dans le devis et son brouillon. Annuler ne modifie pas la grille conservée.
- Chaque ligne affiche le prix unitaire, le total client, le résultat et la marge estimés, avec alerte sous le prix plancher. La référence est le prix commercial avant remise ramené à une pièce, s’il est saisi, ou le conseillé recalculé pour une pièce. La remise du devis ne se cumule pas avec celles de la grille.
- Les coûts des lots sont projetés selon les fréquences des postes et les plateaux complets si une capacité est connue. Sans capacité, les poids et durées de la commande sont extrapolés par pièce ; les prix fournisseur restent à confirmer. « Copier la grille » copie uniquement les quantités, prix, remises et totaux. La quantité et le prix du devis en cours ne changent pas automatiquement.

## 27 octobre 2026

### Échéancier des charges et financements
- Achats propose Registre / Échéancier. Chaque fiche affiche l’organisme, le libellé, le montant habituel, les prochaines et dernières échéances, le nombre restant et le total restant à payer. Les échéances se déplient pour consulter les montants et confirmer chaque paiement à sa date réelle.
- Financements saisis à partir des mensualités connues, ou tableau bancaire importé en CSV UTF-8 / collé depuis Excel. Capital, intérêts, assurance et capital restant dû sont conservés sans recalcul ; les lignes invalides sont refusées et un aperçu précède l’enregistrement. Pas d’extraction automatique depuis un PDF ou une image.
- Charges mensuelles, trimestrielles ou annuelles, avec fin facultative. Sans fin, la période de prévision est explicite ; le total ne représente pas une dette globale. Une date passée ne confirme aucun paiement et aucune écriture automatique n’est ajoutée au registre des achats.
- Annulation de paiement et archivage après confirmation, restauration des archives, protection des échéances payées lors d’une modification et contrôle des écritures concurrentes. Les fiches sont conservées dans les métadonnées de l’atelier.

### Sélecteur de destination des modèles téléchargés
- « Ranger dans un projet » masque temporairement la fenêtre des modèles reçus pour laisser le panneau de destination accessible. La fenêtre revient après validation ou annulation avec sa sélection conservée ; les nouveaux fichiers reçus pendant ce choix ne lui redonnent pas le premier plan.
- Une erreur du sélecteur réaffiche les fichiers avec un message explicite, sans déplacement. La fenêtre ne se rouvre pas si elle ou son propriétaire ont été fermés.

## 26 octobre 2026

### Vues des projets plus lisibles
- Liste, Suivi et Calendrier disposent de boutons distincts avec icônes : texte de 16 px en demi-gras, hauteur de 50 px et sélection avec fond bleu plein. Les autres vues restent discrètes pour mieux distinguer la sélection ; les filtres du catalogue conservent leur présentation compacte.

### Réorganisation directe des tâches
- Une poignée à gauche de chaque tâche permet de la glisser avant ou après une autre tâche du même projet. Un trait cyan indique la position de dépôt ; le nouvel ordre est enregistré et actualise la prochaine action. Échap annule le déplacement.
- Le raccourci Alt + Haut/Bas et les commandes Monter/Descendre restent disponibles. Les notes, cases cochées et tâches terminées masquées sont conservées ; le focus reste sur la tâche déplacée pour permettre plusieurs déplacements au clavier.

### Calendrier local des projets — troisième étape
- Projets propose une vue Calendrier avec un mois commençant le lundi, navigation entre mois, retour à aujourd’hui et nombre d’échéances par jour. Sélectionner un jour affiche les projets correspondants ; « À venir » réunit les échéances passées et futures dans une liste chronologique.
- « À planifier » retrouve les projets sans date. Planifier ou modifier une échéance ouvre un véritable calendrier ; la date est enregistrée dans la fiche projet et reprise par les alertes d’accueil. Le retrait d’une échéance exige confirmation. Les tâches, statuts et fichiers sont conservés, et un conflit de version laisse la date choisie disponible dans le formulaire.
- Recherche et filtres du catalogue restent applicables ; les filtres de statut et priorité se déplient sur demande pour laisser la place au mois. Les profils historiques doivent être complétés avant planification. Cette étape fonctionne localement ; la connexion Google Agenda n’est pas encore incluse.

### Prochaines actions sur le tableau de bord — deuxième étape
- « À reprendre » affiche la première tâche non terminée et la progression de chaque projet qui possède une liste. Un clic ouvre directement le projet déplié dans Suivi, en écartant les anciens filtres susceptibles de le masquer.
- Au retour sur l’accueil, les prochaines actions et les compteurs sont relus. Une liste entièrement cochée est distinguée d’un projet sans tâches ; elle ne termine pas automatiquement le projet. L’ordre des urgences, les priorités et les alertes d’échéance sont conservés.
- Les intitulés longs se limitent à deux lignes avec leur texte complet en infobulle. Le calendrier et les notifications Google Agenda restent les prochaines étapes.

### Suivi des tâches par projet — première étape
- La page Projets propose les vues « Liste » et « Suivi ». Dans Suivi, chaque projet se déplie pour ajouter des tâches, les cocher, modifier leur texte et leurs notes ou changer leur ordre depuis le menu d’actions. La première tâche non terminée est affichée comme prochaine action.
- Recherche dans les projets, les tâches et leurs notes, masquage des tâches terminées, filtres existants et tri par priorité. Les projets historiques proposent de compléter leur fiche avant d’ajouter des tâches.
- Les tâches sont enregistrées dans la fiche projet et conservées lors des autres modifications. Le retrait d’une tâche demande confirmation. Les écritures concurrentes sont refusées sans écraser la fiche ; les brouillons d’ajout restent disponibles pendant la session quand la vue se réaffiche. Cocher une tâche ne modifie ni le statut du projet ni le registre des encaissements.
- Les rappels sur l’accueil, le calendrier et la connexion Google Agenda constituent les étapes suivantes et ne sont pas encore inclus.

### Suivi des factures et paiements partiels
- Dans Recettes → Factures, le suivi affiche le montant facturé, déjà encaissé et restant, avec les états « À encaisser », « Partiellement encaissée » et « Soldée ». Recherche, filtres, aperçu PDF et historique des paiements restent accessibles, y compris pour les factures soldées.
- Une facture seule ne crée aucune recette. « Enregistrer un paiement » permet de saisir la date réelle, le montant reçu et sa nature, puis de revenir au suivi en conservant recherche et filtre. Les paiements partiels et la répartition mixte sont pris en charge ; le solde est revérifié avant écriture pour refuser une saisie devenue périmée ou excessive.
- Les encaissements de toutes les années, corrections et annulations alimentent le suivi sans nouveau registre. Les PDF du dossier fournisseurs sont exclus. L’import groupé reste accessible depuis le suivi, avec sa protection contre les doublons.

### Protection contre les doublons à l’import des recettes
- Juste avant d’écrire chaque facture importée, le logiciel revérifie son numéro dans toutes les années du livre, sans tenir compte de la casse ni des espaces en début ou fin. Les factures déjà présentes sont ignorées et leurs numéros sont indiqués dans le bilan, même si leur recette a été ajoutée pendant que l’import était ouvert.
- Une recette annulée peut être remplacée ; une référence corrigée est reconnue avec sa valeur actuelle. Un verrou partagé entre les écritures locales protège la vérification et l’ajout. Les encaissements partiels saisis manuellement restent possibles.
- Si le registre contient une ligne illisible et que la vérification ne peut pas être menée, l’import concerné est refusé avec un message explicite et aucun ajout à cette ligne.

### Import des factures mixtes
- Les factures mêlant marchandises et prestations sont sélectionnables dans « Factures sans recette ». La nature « Mixte » affiche une part marchandises à renseigner et calcule le reste en prestations en direct.
- L’enregistrement exige une part positive et strictement inférieure au total après arrondi au centime. Les erreurs restent auprès de la facture concernée et aucune sélection n’est enregistrée tant que le formulaire n’est pas valide. La répartition est conservée dans le livre des recettes et ses totaux.

### Aperçu des factures pendant l’import des recettes
- Chaque facture de « Factures sans recette » dispose d’un bouton « Voir la facture », y compris les factures mixtes. Le lecteur PDF intégré s’ouvre séparément avec zoom et navigation entre pages ; les cases, dates, natures et règlements saisis dans l’import restent conservés.
- Les lignes s’adaptent au panneau latéral : numéro, client, montant et accès au PDF restent visibles ; les champs passent à la ligne au besoin. Un fichier absent ou une erreur de lecture sont signalés sans fermer l’import ni enregistrer de recette.

### Justificatifs des achats classés par fournisseur
- Les nouveaux PDF et tickets en image sont copiés dans `06_FOURNISSEURS/NOM_DU_FOURNISSEUR/04_FACTURES/ANNÉE`, depuis une saisie PC comme depuis un import du téléphone. Le dossier fournisseur existant est réutilisé ; les différences de casse, d’espaces et d’accents ne créent pas un second dossier.
- Les fichiers d’origine sont conservés, un justificatif identique est réutilisé et aucun fichier existant n’est écrasé. Le registre conserve le lien vers le justificatif classé. Une correction du fournisseur reclasse aussi le justificatif joint, tout en préservant l’ancien pour l’historique.
- Les justificatifs déjà enregistrés dans le dossier commun ont aussi été copiés dans les dossiers fournisseurs, avec vérification des empreintes et conservation des originaux et du registre. La copie des PDF Nextcloud porte sur le contenu, sans recopier les attributs de stockage du fichier source.

### Mémorisation du tri des projets
- Le dernier tri choisi (projet, client, statut, échéance ou priorité) et son sens sont enregistrés automatiquement sur ce PC dès le clic et restaurés au prochain lancement. Le tri par priorité conserve ainsi le choix « haute d’abord » ou « basse d’abord ».

### Autocomplétion de l’identité de l’atelier
- « Mon entreprise » propose les mêmes recherches d’entreprises et d’adresses que les clients. Saisir un nom ou un SIRET dans « Entreprise », puis choisir une suggestion, préremplit le nom, le SIRET et l’adresse sans modifier l’entrepreneur, l’e-mail ou le téléphone.
- Les valeurs déjà enregistrées ne déclenchent pas de recherche à l’ouverture. Les réponses périmées sont ignorées ; sans connexion ou sans résultat, la saisie manuelle reste disponible.

### Notifications et copie des informations des projets
- Les notifications apparaissent en haut à droite, sous la barre de recherche.
- La fiche projet propose un bouton « Copier » ; le menu « ⋯ » de la liste offre les mêmes quatre commandes : nom affiché, référence, nom et référence, chemin du dossier. Le texte se colle directement dans Fusion 360 ou toute autre application.
- Le survol des lignes couvre toute leur largeur, y compris les marges latérales et la zone des actions.

## 25 octobre 2026

### Lecture automatique des factures, tickets et captures d’écran
- Le logiciel et l’application lisent maintenant n’importe quelle facture, ticket de caisse, capture d’écran ou photo : PDF avec texte, PDF numérisé, PNG, JPEG, BMP, WebP… Rien ne quitte l’appareil : reconnaissance de texte de Windows sur le PC, ML Kit (modèle intégré) sur le téléphone.
- Le moteur trouve le montant à payer (en écartant prix unitaires, TVA, rendu monnaie, acompte, volume de carburant…), la date du document (pas l’échéance), le numéro de facture, de commande ou de ticket, le fournisseur ou le client, le mode de règlement et la nature, vérifie que HT + TVA = TTC et signale les montants en dollars, les devis, avoirs et confirmations de commande. Chaque champ incertain est signalé « à vérifier ».
- Il distingue un achat d’une recette grâce à votre entreprise (Paramètres > Mon entreprise), aux fournisseurs et clients déjà connus et aux enseignes courantes. Captures sombres, minuscules, penchées ou ombrées : plusieurs traitements de l’image sont essayés et le meilleur est gardé.
- PC : pages Recettes et Achats, « Lire une facture (PDF, image) », « Coller une capture » (Ctrl+V), glisser-déposer d’un fichier. Les achats sont désormais préremplis comme les recettes (fournisseur, date, montant, pièce, libellé, règlement) et le justificatif est joint. Téléphone : photo, galerie, partage, y compris les captures d’écran.
- Correctif : « Impossible de supprimer le fichier à remplacer » lors d’un changement de priorité ou de toute modification d’une fiche : Nextcloud ou l’antivirus tenait le fichier un instant, l’enregistrement est maintenant retenté pendant quelques secondes.

### Application compagnon Android, version 1.1
- Design repensé : saisie avec montant en grand, date et règlement en puces, sections et bouton d’envoi toujours visible ; en-tête avec le cube MS3DPRINT et un voyant d’état du PC ; navigation à pastille ; projets avec bande de statut, barre d’encaissement et trois indicateurs (actifs, en retard, à encaisser) ; activité avec carte de synthèse ; envois regroupés par jour avec montants signés.
- Application refaite en cinq écrans : Saisir (achat ou recette, appareil photo, galerie, PDF), Projets (recherche, filtres, bilan, saisie préremplie depuis un projet), Activité (chiffre d’affaires, mois par mois, seuils), Envois (état de chaque saisie, renvoi) et Réglages. Même palette que le logiciel PC, icône du cube MS3DPRINT.
- Le PC publie l’état de l’atelier (projets, clients, activité, seuils, fournisseurs récents) dans le dossier « Echanges mobile » ; le téléphone le lit sans jamais écrire dans les registres. Paramètres > Atelier > « Application mobile » : publication automatique toutes les 3 minutes, publication immédiate, ouverture du dossier, désactivation.
- Les recettes saisies sur le téléphone s’importent depuis le bouton « Téléphone » de la page Recettes, comme les achats depuis la page Achats ; le PC signale l’arrivée de nouvelles saisies et leur nombre dans l’en-tête des pages.
- Une facture reçue par e-mail se partage vers l’application : le PDF est lu sur le téléphone et préremplit la recette. Saisie en cours et photo sont conservées si Android ferme l’application ; envoi hors ligne avec renvoi automatique ; messages d’erreur en clair.
- Vérifiée sur émulateur Android 16 : script `tools/android/smoke.py` (12 vérifications) et parcours manuels détaillés dans docs/application-compagnon-android.md.

### Fiche projet plus compacte
- Le bilan du projet tient sur une seule ligne de chiffres (estimé, encaissé, reste à encaisser, achats liés, encaissé moins achats ; les achats et le net n’apparaissent que lorsqu’ils existent), et la liste des estimations liées est repliée par défaut : les fichiers du projet remontent dans l’écran.

### Application compagnon Android (première version)
- Nouveau projet `src/MS3DPRINT.Manager.Android` : une application Android pour noter un achat (date, fournisseur, libellé, montant, règlement, pièce, projet), photographier le ticket avec l’appareil photo (image redressée et réduite à 1600 px) et l’envoyer dans le dossier d’échange « Echanges mobile », que le PC importe ensuite. Le dossier est choisi une fois et mémorisé ; les derniers envois et les fournisseurs récents sont rappelés.
- Corrigée après essai dans un émulateur : plantage au démarrage (option d’allègement du code incompatible avec le moteur .NET Android, thème Android inadapté) ; l’envoi d’un achat avec photo a été vérifié de bout en bout et les fichiers sont lus par le PC. Poids ramené à 34 Mo.
- Hors de la solution principale (charge de travail Android et JDK requis). Mode d’emploi et limites : docs/application-compagnon-android.md.

### Correctif des notifications
- Les notifications (« Estimation enregistrée… ») retrouvent leur fond opaque : le texte des lignes situées dessous ne se superpose plus. La règle de style avait été perdue lors de la synchronisation du 25 octobre ; un test en vérifie désormais l’opacité.

### Échange avec l’application mobile : réception des achats
- Préparation de l’application compagnon Android : le téléphone dépose ses saisies (un petit fichier et la photo du ticket) dans le dossier « Echanges mobile » de l’espace de travail, synchronisé par Nextcloud. Il n’écrit jamais dans les registres.
- Page Achats > « Téléphone » : liste les saisies reçues, avec un récapitulatif dans l’en-tête de la page. Après confirmation, chaque achat entre dans le registre avec la photo comme justificatif ; une référence absente devient « Ticket du jj/mm/aaaa ». Un achat déjà importé n’est pas dupliqué, les fichiers traités passent dans le sous-dossier « Traites » et les fichiers incomplets (photo pas encore synchronisée) sont signalés.

### Rattrapage du livre, seuils d’activité et bilan par projet
- Page Recettes > « Factures » : le logiciel parcourt l’espace de travail, lit les factures PDF (Indy, ancien modèle, modèle FAC-AAAA-NNN) et liste celles qui n’ont pas de recette. Rien n’est coché par défaut : on coche les factures payées, on vérifie la date d’encaissement, la nature et le règlement, puis on enregistre. La facture reste à sa place et devient le justificatif de la ligne. Une même facture classée à deux endroits n’apparaît qu’une fois ; les factures mixtes (vente et prestation) se saisissent avec « Ajouter » pour indiquer la part marchandises.
- Paramètres > Atelier > « Seuils d’activité » : on saisit les plafonds de son régime (micro et franchise de TVA, total et prestations). La page Recettes affiche le niveau atteint pour l’année affichée, en alerte dès 80 % et à nouveau une fois le plafond atteint. Aucun montant légal n’est imposé par le logiciel.
- Fiche d’un projet > « Bilan du projet » : prix du dernier devis, encaissé, reste à encaisser, achats liés et encaissé moins achats, d’après les recettes et achats rattachés à la référence du projet.

### Livre de recettes et registre des achats : corrections et totaux
- Corriger une ligne : le menu « ⋯ » propose « Corriger » sur chaque recette et chaque achat. Le formulaire est pré-rempli et demande un motif. Rien n’est effacé : la correction est ajoutée au journal avec son motif, la ligne affiche les nouvelles valeurs (« corrigée »), compte dans les totaux avec le nouveau montant, et « Voir l’historique » détaille les valeurs d’origine et chaque changement. La date reste dans la même année ; pour changer d’année, annuler puis ressaisir. Une ligne annulée ne se corrige plus.
- Les exports CSV et PDF indiquent le statut « Corrigée » avec le motif.
- Registre des achats : nouvel export « Totaux annuels » (total payé par mois et pour l’année, achats annulés exclus).
- Lecture des factures : un troisième modèle de facture (« FAC-2026-006 », date, total HT sans TVA, destinataire) est reconnu. Les 65 factures de l’espace de travail de l’atelier sont désormais lues entièrement.

### Classement des fichiers enregistrés par les logiciels externes
- La fiche d’un projet repère les fichiers `.3mf` enregistrés par Bambu Studio ou OrcaSlicer ailleurs que dans le dossier 3MF du projet (par exemple à côté du STL ouvert) et propose de les classer dans le dossier prévu par le modèle de projet, avec le nom `nom__RÉFÉRENCE.3mf`. L’origine est reconnue par le contenu du fichier ; le STL source est indiqué lorsqu’il est retrouvé dans le projet.
- Rien ne bouge sans clic sur « Classer » ; « Ignorer » mémorise le choix. Un fichier modifié depuis moins de 15 secondes, ouvert par un autre programme ou d’une autre origine (export CAO) n’est jamais proposé. Aucun écrasement : un nom déjà pris reçoit un numéro.
- L’analyse se relance toutes les 10 secondes tant que la fiche du projet est affichée. Sur l’espace de travail de l’atelier, 147 des 171 fichiers `.3mf` sont reconnus comme des projets Bambu Studio.
- Conception : docs/superpowers/specs/2026-10-25-classement-fichiers-externes-design.md.

### Livre de recettes et registre des achats
- Nouvelle page « Recettes » : registre chronologique des encaissements, avec date d’encaissement, client, libellé, nature (marchandises, prestations ou mixte), mode de règlement, numéro de facture et projet. Un sélecteur d’année et le total encaissé sont affichés en tête.
- Le journal est en ajout seul (`.ms3dprint-manager/revenues/AAAA.jsonl`, inclus dans les sauvegardes) : aucune ligne n’est supprimée ni modifiée. Une recette erronée s’annule avec un motif obligatoire ; elle reste visible, barrée, et sort des totaux. Une ligne illisible est signalée sans masquer les autres.
- Exports de l’année : PDF imprimable paginé, CSV/Excel (séparateur point-virgule, cellules protégées contre l’interprétation en formule) et synthèse des totaux de déclaration par mois et par nature. L’en-tête (entreprise, entrepreneur, SIRET) se règle depuis la page.
- Un numéro de facture déjà présent est signalé sans bloquer.
- Import d’une facture Indy : un PDF glissé sur la page, ou choisi depuis le formulaire, est lu localement (numéro, total TTC, client, nature vente/prestation, date d’émission) pour pré-remplir la saisie. Rien n’est enregistré sans confirmation et la date d’encaissement reste à indiquer. Le PDF est copié dans le dossier Documents du client (ou à défaut dans le dossier de pièces du livre), sans écraser ni déplacer l’original, et s’ouvre depuis le menu de la ligne.
- Depuis la fiche d’un projet, « Enregistrer un encaissement » propose le client, la référence du projet et le prix de la dernière estimation.
- Nouvelle page « Achats » : registre chronologique des achats de matières et fournitures (date, fournisseur, libellé, montant, mode de règlement, pièce justificative, projet), obligatoire pour la vente de marchandises. Même principe que le livre : journal en ajout seul (`.ms3dprint-manager/purchases/AAAA.jsonl`, inclus dans les sauvegardes), annulation avec motif, justificatif PDF ou image copié dans le dossier de pièces, exports PDF et CSV avec l’en-tête de l’atelier.
- Paramètres > Atelier : nouvelle carte « Mon entreprise » (entreprise, entrepreneur, SIRET, adresse, e-mail, téléphone), reprise dans l’en-tête des PDF du livre des recettes et du registre des achats.
- L’import des factures lit aussi les factures d’acompte et l’ancien modèle de facture (« FACTURE N° 25-10-31 », date en toutes lettres) : les factures d’acompte et l’ancien modèle sont lus.
- Conception : docs/superpowers/specs/2026-10-25-livre-de-recettes-design.md.

### Raccourcis de la liste des fichiers
- Ctrl+A sélectionne tous les fichiers du résultat filtré, sur toutes les pages ; Échap désélectionne. F2 ouvre le renommage d’un seul fichier sélectionné et Suppr reprend la confirmation de corbeille groupée.
- Ces raccourcis sont limités à la liste : les champs de saisie et menus conservent leur comportement. Les confirmations, imports, traitements et vues inactives bloquent les commandes de fichiers ; Maj+Suppr n’ajoute aucune suppression définitive.
- Après annulation de la corbeille, le focus revient à l’élément de la liste qui a ouvert la confirmation, après réactivation des contrôles.

### Import par glisser-déposer
- Les dossiers projet et génériques acceptent un ou plusieurs fichiers locaux déposés depuis l’extérieur. Une zone indique la destination et se colore pendant un dépôt accepté ; le nom du dossier reste visible même si le chemin complet est tronqué.
- Le dépôt reste une copie et reprend les imports existants : choix du nom/classement dans les projets, noms d’origine dans les dossiers génériques, progression et confirmation séparée avant toute suppression des originaux.
- Les dossiers, textes/liens, contenus non locaux et effets de déplacement seuls sont refusés. Un autre import, une action groupée, une confirmation ou une ancienne vue ne peuvent pas recevoir un nouveau lot.

### Sélection et actions groupées sur les fichiers
- Les dossiers projet et génériques permettent de cocher plusieurs fichiers, ou de les sélectionner avec Ctrl/Maj + clic. Le clic habituel conserve l’ouverture du fichier. Une barre contextuelle indique le nombre sélectionné et propose Déplacer, Corbeille et Désélectionner.
- La sélection suit la pagination ; changer le texte de recherche, le format ou le dossier efface la sélection. Les dossiers ne sont pas inclus et la sélection est désactivée pendant la lecture partielle.
- Le déplacement groupé choisit un seul dossier de destination, sans écrasement. La corbeille groupée exige une confirmation avec nombre, noms et dossier des fichiers ; Annuler reçoit le focus.
- Les traitements se font en arrière-plan, fichier par fichier, avec les services métier et journaux existants. Un échec n’arrête pas les suivants ; un bilan explique les fichiers non traités et les conflits.

### Chargement progressif des dossiers
- Les premiers fichiers apparaissent pendant la lecture du dossier, avec un statut indiquant les résultats partiels. La lecture s’arrête au changement de page, de dossier ou à la fermeture ; les résultats d’une ancienne lecture ne remplacent pas la vue active.
- Le retour dans un dossier retrouve la recherche, le format, la page et le défilement pendant la session. Une actualisation relit le disque en conservant ce contexte et ajuste les pages devenues inexistantes.
- Les métadonnées sont réutilisées depuis l’énumération du dossier. Les contrôles des chemins et des liens restent actifs, les espaces réservés Cloud Files restent admis. Une lecture impossible propose Réessayer.

### Correctifs Avalonia et navigation fichiers
- Le framework Avalonia, Desktop, Fluent et l’environnement de test Headless passent à 12.1.4. Les parcours de saisie, focus, menus, navigation et visualiseur conservent leur couverture de non-régression.
- Les dossiers de projet et les collections partagent une recherche par mots et un filtre de format : modèles 3D, CAO, PDF, images et autres. Les filtres utilisent l’inventaire en mémoire ; les dossiers restent accessibles et les résultats sont paginés par 50 lignes.
- Les noms sont contraints à leur colonne ; les miniatures 3D sont plus lisibles et leur grand aperçu répond depuis la ligne du fichier. Les actions d’import, classement, ouverture et corbeille confirmée sont conservées.
- L’accueil permet de retrouver jusqu’à 20 fichiers récents propres à l’espace de travail, de les rouvrir et d’atteindre leur dossier. Les fichiers disparus restent signalés sans suppression de données.
- Mesures headless Release : sur 1 000 entrées synthétiques, médiane chargement/mise en page 2 345,9 → 720,1 ms ; allocations gérées 557,3 → 29,1 Mio. Limites et protocole : docs/navigation-fichiers-et-fluidite-2026-10-25.md.

## 24 octobre 2026

### Sauvegarde et restauration
- Une carte dans Espace et stockage permet de créer une archive ZIP des données métier et réglages atelier, avec documents et corbeille au choix. Le registre historique des codes clients est inclus ; les préférences propres au poste restent locales.
- La restauration vérifie l’intégrité des fichiers et présente un aperçu avant confirmation. Elle produit une copie dans un nouveau dossier, sans remplacer l’espace actuel ni changer automatiquement l’espace actif.
- La dernière sauvegarde réussie est affichée. Les opérations se font en arrière-plan avec protection contre les doubles lancements. Détails et limites dans docs/sauvegardes.md.

### Recherche et choix des filaments
- L’Atelier permet de rechercher par marque, nom, matière et couleur, puis de combiner cette recherche avec une famille. Les mots se combinent et les accents/casse n’empêchent pas la recherche ; un état sans résultat permet d’effacer les filtres.
- Les variantes CF, GF et ESD sont repérées dans les lignes, à côté du caractère abrasif enregistré et du prix au kilo. Les formulations anciennes et personnalisées restent accessibles.
- L’estimateur propose un sélecteur avec la même recherche et les mêmes familles, sans ajouter de champs permanents au formulaire. Le devis garde sa bobine et son prix tant que le nouveau choix n’est pas confirmé. La sélection affiche aussi matière, couleur et prix.

### Matières alignées sur le guide du site
- Les suggestions des fiches filament reprennent les 26 matières de la bibliothèque technique actuelle de ms3dprint.fr, dont les variantes CF, GF, ESD et les TPU 90A/95A. Source et liste détaillées dans docs/catalogue-matieres.md.
- Les matières historiques hors liste et les saisies personnalisées sont conservées à l’édition. Le texte saisi est pris en compte ; une matière vide est signalée dans le formulaire. Aucune modification des bobines, marques ou prix déjà enregistrés.

### Actions longues et parcours complet
- La duplication de projet et la restauration affichent l’opération en cours dans un bandeau discret. Le bouton concerné indique l’attente ; la navigation reste utilisable.
- Une restauration ne peut plus être lancée deux fois pour le même élément. Un conflit conserve les fichiers et libère l’action pour réessayer. La fin d’une restauration ne recharge plus la corbeille si l’utilisateur a quitté ce contexte.
- La lecture du client préalable à une duplication est déportée hors du fil UI. Les protections existantes des imports et de l’enregistrement des devis sont conservées.
- Un test de parcours relie création du client et du projet, import avec conservation de source, estimation liée, double clic d’enregistrement et rechargement du devis sans doublon ni changement de prix.

### Catalogues après une erreur de lecture
- Dans Projets et Clients, les filtres attendent une lecture réussie. Une erreur reste visible avec son action de reprise ; une modification différée du filtre ne réaffiche plus un ancien catalogue.
- Les filtres saisis sont conservés et redeviennent disponibles après une reprise réussie. Le sous-titre distingue le chargement d’une lecture indisponible.

### Lecture des catalogues de l’atelier
- Les fiches matières et imprimantes illisibles sont signalées avec leurs détails, sans masquer les références saines ni effacer les fichiers. L’avertissement reste présent lors du changement de page et distingue un catalogue illisible d’un catalogue vide.
- « Réessayer » relit le catalogue après correction ou synchronisation. Les erreurs globales des pages Projets, Clients, Matières et Imprimantes reprennent la même présentation avec détail technique masqué au départ.

### États vides et reprise après erreur
- Une catégorie vide propose « Voir toutes les collections » et réinitialise aussi la puce de filtre. Un dossier vide propose directement d’importer des fichiers.
- Les erreurs de lecture des collections, dossiers et de la corbeille présentent un message simple, une action « Réessayer » et un détail technique sélectionnable, masqué au départ.
- Les entrées illisibles de la corbeille sont signalées sans annoncer à tort une corbeille vide. Leurs fichiers sont conservés et les autres éléments restent restaurables.

### Progression et bilan des imports multiples
- Un bandeau fixe affiche le fichier en cours, son numéro dans le lot, l’étape et le nombre de fichiers traités. L’arrêt attend la copie en cours et conserve les imports terminés.
- La confirmation de suppression de source reste individuelle, avec conservation par défaut. « Conserver et arrêter l’import » arrête les fichiers suivants sans supprimer l’original.
- Le bilan reste consultable jusqu’à sa fermeture : fichiers importés, échecs et fichiers non traités. Les détails des erreurs peuvent être dépliés et copiés. Une collision conserve le fichier existant et la source, puis le lot continue.

### Priorités sur l’accueil
- Les drapeaux de priorité des projets sont visibles dans « À reprendre » et « À surveiller », avec les mêmes couleurs que dans la liste des projets. Les infobulles et noms accessibles précisent priorité, référence et échéance.
- La file conserve d’abord les retards et échéances à sept jours, puis fait remonter les priorités hautes avant les fabrications sans urgence proche. À date égale, la priorité départage les projets. Les projets terminés et archivés restent exclus.

### Lisibilité de l’accueil, formulaires et aperçu des documents
- Les échéances affichent le nom du projet sur deux lignes, sa référence séparément et le badge en dessous, pour distinguer les projets proches sans survol.
- Les champs des formulaires exposent leurs unités et aides aux outils d’accessibilité. Une validation refusée ramène au champ concerné et affiche son erreur à proximité ; la correction efface ce message. Les résumés d’erreur utilisent une annonce non interruptive.
- La barre d’outils des documents passe sur plusieurs lignes en fenêtre étroite. Les commandes de zoom et de navigation ont un nom accessible explicite. Les images remplacées ou reçues après fermeture sont libérées.

### Vignettes, rendu 3D logiciel et téléchargements temporaires
- Lecture et décodage des vignettes en cache effectués en arrière-plan, avec le même plafond de concurrence que les nouveaux rendus. Une vignette corrompue est reconstruite ; une demande annulée ne réutilise pas le cache pour réafficher une ancienne image.
- Les cellules libèrent leurs images et annulent leurs demandes lorsqu’elles sont masquées ou détachées. Un résultat tardif est libéré au lieu d’être appliqué à une ancienne page.
- Le rendu 3D logiciel libère ses anciennes images au changement de résolution et à la sortie. Les rendus dépassés sont ignorés ; le retour au visualiseur conserve le modèle et la caméra.
- Les deux phases de nettoyage du tampon respectent les fichiers à conserver, les téléchargements actifs et les liens de dossiers. Les extractions et fichiers déjà annoncés restent protégés pendant l’attente de la fenêtre de téléchargement. Leur protection temporaire est levée à la fermeture de cette fenêtre.

### Fluidité des listes et des brouillons
- Projets, clients, collections, filaments et imprimantes affichent au maximum 50 lignes à la fois. Les boutons Précédent/Suivant et le compteur apparaissent uniquement sur les grands catalogues. Recherche et tri s’appliquent avant pagination ; une édition conserve la page tant que le filtre et le tri ne changent pas.
- La sauvegarde automatique capture les saisies puis écrit en arrière-plan. Les révisions déjà sauvegardées ne sont plus réécrites lors de chaque transition. Les écritures et retraits sont coordonnés pour empêcher un ancien travail de remplacer une saisie récente ou de recréer un brouillon consommé.
- La fermeture et les changements explicites de formulaire attendent toujours la dernière sauvegarde nécessaire. En cas d’échec, le formulaire reste protégé ; l’atelier indisponible n’est pas recréé.

### Suggestions clients et historique des devis
- Suggestions d’entreprises et d’adresses aux couleurs bleu nuit : survol cohérent, nom plus lisible et SIRET/adresse séparés. La sélection continue de compléter la fiche.
- Historique complet avec recherche par nom, client ou référence projet, insensible aux accents et à la casse. Affichage progressif par groupes de 20 ; les devis plus anciens restent accessibles.
- Création des devis par fichier temporaire, écriture vidée sur disque puis publication atomique sans écrasement. Une erreur de sérialisation ne laisse plus de devis partiel visible.
- Révision des devis vérifiée sous verrou avant modification : un ancien formulaire ne peut plus écraser une sauvegarde récente. En cas de conflit, les saisies restent dans le formulaire et le brouillon, et l’historique est actualisé pour recharger la version récente. La corbeille utilise le même verrou. Les anciens devis conservent leur moteur et leurs montants.

### Audit — premier lot de corrections de fiabilité
- Un atelier temporairement indisponible conserve son chemin. L’application propose de réessayer, de choisir explicitement un autre dossier ou de fermer ; elle ne bascule plus silencieusement sur le dossier historique. Un brouillon non sauvegardé reste protégé et son dossier absent n’est pas recréé par la sauvegarde automatique.
- Les réponses de chargement périmées sont ignorées pour les listes, les détails clients, les paramètres, l’accueil, l’inventaire de l’estimateur et son historique. Les contrôles vérifient le dossier actif, le dernier chargement demandé et, selon la page, la navigation.
- Les devis incomplets ou à l’identifiant incohérent sont écartés sans supprimer leur fichier. L’historique signale les fichiers illisibles et conserve les montants historiques. La mise à la corbeille d’un devis sain ne dépend plus de la lecture des autres devis.
- Les panneaux latéraux gardent le focus avec Tab et Maj+Tab, protègent les raccourcis de l’arrière-plan et rendent le focus à leur déclencheur. Les confirmations destructives conservent Annuler comme choix initial.
- Tests de régression : atelier déconnecté et reconnexion, réponses d’anciens ateliers dans les listes et détails, devis JSON incomplets, suppression en présence d’un autre JSON corrompu, navigation clavier et retour du focus.

## 23 octobre 2026

### Paramètres plus lisibles
- La recherche fait défiler directement jusqu’au libellé trouvé et repère les correspondances en cyan. Le résultat courant est souligné ; Entrée et Maj+Entrée parcourent les résultats sans quitter le champ de recherche. Effacer retire les repères et rétablit le haut de la rubrique ; une ancienne requête ne déclenche pas de défilement tardif.
- Recherche dans toutes les rubriques, insensible aux accents et à la casse, avec état sans résultat et effacement par bouton ou Échap. Effacer la recherche retrouve la rubrique précédente sans recharger ses contrôles.
- En-têtes de sections avec icônes, descriptions et actions mieux alignées ; adaptation des boutons à la largeur disponible, navigation latérale ou onglets selon la taille de fenêtre.
- Atelier regroupé en prix et rentabilité, production, cotisations et frais commerciaux, puis machines et matières. Les taux configurés et les postes désactivés sont explicitement visibles ; aucun changement des paramètres enregistrés.
- Le raccourci depuis l’estimateur ouvre directement l’atelier, même après une recherche dans une autre rubrique. Vérifications clavier, filtrage, retour à la rubrique et rendu normal / compact.

### Brouillons automatiques et duplication
- Sauvegarde des estimations en cours après 600 ms de pause et avant fermeture, avec indication d’état et reprise automatique du dernier brouillon de l’atelier. Les saisies incomplètes ou invalides, les fournisseurs, les affectations machine et les réglages sont conservés.
- Plusieurs brouillons distincts des devis enregistrés, accessibles dans l’historique. Chaque espace possède ses brouillons ; enregistrer un devis consomme uniquement son brouillon. Abandon et suppression demandent confirmation.
- Une erreur d’écriture conserve le formulaire et bloque son remplacement ou la fermeture. Les fichiers de brouillon sont remplacés atomiquement ; une erreur n’écrase pas la dernière sauvegarde complète.
- Icône « Dupliquer » dans l’historique : conserve les paramètres et les montants, prépare une copie indépendante, puis crée une nouvelle identité lors de l’enregistrement. Les snapshots des matières retirées et le moteur historique sont conservés.
- « Dupliquer le projet » dans les actions de liste et la fiche : nouveau nom, référence, statut À faire, échéance vide, description / notes / priorité reprises. Copie facultative des fichiers et sous-dossiers, sans écrasement ni suppression des originaux ; devis enregistrés non copiés.
- Contrôles des chemins et liens avant copie ; une création interrompue est conservée dans la corbeille de récupération. Tests des reprises, changements d’atelier, écritures verrouillées, confirmations, copies et erreurs de copie.

### Estimateur sur une seule page
- Suppression des onglets Saisie / Vérification et du code de navigation associé. Nom et projet côte à côte, données du slicer et capacité du plateau visibles dans la saisie principale.
- Prix actualisé pendant la saisie, prix commercial et remise directement dans la synthèse. Coûts, prix plancher et tableau de rentabilité restent repliables.
- « Enregistrer le devis » disponible en permanence dans le pied de la synthèse, avec raccourci Ctrl+Entrée. Validation et recalcul immédiats avant enregistrement ; les résultats historiques restent conservés sans modification.
- Protection contre le double-clic et la répétition du raccourci : après enregistrement, une nouvelle saisie, l’ouverture d’un devis ou la réinitialisation réarme la sauvegarde.
- Frais complémentaires accessibles via « Ajouter des frais » ; libellés poids / durée adaptés au périmètre et résumé de la production en pièces, plateaux, grammes et heures.
- Vérifications du calcul automatique, de l’enregistrement direct, des plateaux, des saisies invalides et du rendu en fenêtre large et compacte.

### Finitions visuelles et mouvement
- Survol continu et focus clavier des lignes métier, y compris les actions rapides ; même palette dans les recherches, champs, menus et accordéons.
- Ouverture des menus sur 160 ms et de leur opacité sur 120 ms ; la recherche apparaît une seule fois à l’ouverture, sans rejouer son animation à chaque saisie.
- Assombrissement progressif du fond à l’ouverture d’un formulaire sur 180 ms. Champs et commandes immédiatement disponibles, sans attente liée aux animations.
- Réduction des animations respectée également dans les menus détachés et le panneau latéral, avec vérifications automatisées de l’ouverture, fermeture et réouverture.

### Priorités des projets
- Quatre niveaux enregistrés : haute (rouge), moyenne (ambre), basse (bleu) et aucune (drapeau vide). Choix dès la création, dans la fiche et par clic sur le drapeau dans la liste.
- Filtre de priorité combinable avec le statut et le texte ; tri haute ou basse d’abord, projets sans priorité toujours à la fin. Effacement des filtres réinitialisant également la priorité.
- Anciennes fiches sans ce champ lues sans migration destructive ; modifications de statut, description, déplacement et autres informations conservant la priorité. Contrôle de version pour éviter d’écraser une modification concurrente.
- Tests de sauvegarde, ancien JSON, priorité invalide, création, édition annulée, retrait de priorité, filtres combinés et deux sens de tri ; captures en fenêtres normale et compacte.

### Import de plusieurs fichiers
- Sélection multiple depuis un projet ou un autre dossier. Parcours actuel conservé pour chaque fichier : nom et classement dans le projet, copie sans écrasement, puis confirmation distincte pour conserver ou supprimer sa source.
- Progression « fichier X sur Y » et commande « Arrêter l’import » dans le formulaire de nommage ; les imports déjà terminés restent conservés. Résumé du nombre importé et des échecs en fin de lot.
- Un conflit ou un fichier illisible conserve sa source et permet de traiter les suivants ; un seul lot à la fois, arrêt si la page ou l’espace de travail change. Aucun rafraîchissement tardif ne remplace le nouveau dossier affiché.
- Tests de deux imports successifs, nom d’origine / nom proposé, conservation / suppression confirmée des sources, arrêt partiel et conflit suivi d’un import réussi.

### Choix du fichier source après import
- Après chaque import réussi dans un projet ou un autre dossier, choix explicite entre conserver la source et la supprimer définitivement. Les chemins de l’original et de la copie importée sont affichés, y compris en cas de renommage.
- Conservation sélectionnée par défaut ; fermeture, Échap et absence de confirmation conservent l’original. Un import refusé ou échoué ne déclenche aucune suppression.
- Avant suppression : contrôle du fichier de destination, protection des métadonnées et des liens, comparaison des longueurs et empreintes SHA256. Sous Windows, la source est verrouillée contre les modifications et remplacements, puis supprimée par le même handle vérifié.
- En cas de verrouillage ou de changement de contenu, conservation des fichiers et message explicite. Tests du choix utilisateur, de la copie renommée, des fichiers différents, copie manquante/verrouillée et remplacement externe bloqué.

### Recherche et navigation plus fluides
- Recherche globale sur saisie ou collage, temporisée et annulable. États explicites de chargement, aucun résultat et lecture indisponible ; résultats plus larges, noms sur deux lignes et références / clients séparés.
- Ouverture directe des fiches clients depuis les résultats ; retour arrière vers la page de départ, sans passage par une liste jamais visitée.
- Premier résultat sélectionné, flèches pour parcourir, Entrée pour ouvrir, Échap et clic extérieur pour fermer. Bouton d’effacement et Ctrl+K pour remplacer rapidement la recherche.
- Annulation des résultats en cours lors de la navigation, de l’ouverture du visualiseur ou d’un dossier et de la fermeture de la fenêtre.
- Historique de devis limité à 112, 168 ou 220 px selon la hauteur disponible, avec marges compactes alignées ; davantage d’espace pour saisir dans les petites fenêtres.
- Vérifications des cas vides, texte collé, annulation, accès client, retour arrière et rendu en fenêtres normale et compacte.

### Menus d’actions harmonisés
- Menus « ⋯ » plus lisibles : fond bleu nuit, largeur minimale de 216 px, lignes de 42 px minimum, marges et icônes alignées.
- Survol et focus cohérents avec la palette ; suppression du survol gris natif. Actions de corbeille séparées, avec texte et icône rouges et fond de survol dédié.
- Même composant sur les clients, projets, fichiers, dossiers, collections, imprimantes et filaments. Fermeture à la sélection et confirmation des suppressions conservées.
- Tests des couleurs de survol, séparation de la corbeille, rendu normal et compact et ouverture du formulaire après sélection.

### Confirmation obligatoire des suppressions
- Audit des envois à la corbeille : clients, projets, collections, fichiers, dossiers, imprimantes, filaments et devis demandent une confirmation avant modification.
- Confirmation ajoutée aux retraits de postes de coûts, affectations de machines, dossiers du modèle de projet, comparaison 3D et rétablissement de l’arborescence standard.
- Annuler reçoit le focus dans les confirmations destructives. Échap annule ; une simple pression sur Entrée en dehors du bouton de confirmation ne valide plus la suppression.
- Tests de confirmation explicite et d’annulation, avec conservation des postes et affectations tant que le retrait n’est pas accepté.

### Menus déroulants et choix du projet
- Suppression de la limite de 620 px qui centrait les projets dans les grandes listes. Textes alignés à gauche, retours à la ligne des noms longs et largeur du menu limitée au champ.
- Palette des menus natifs harmonisée avec l’application : fond bleu nuit, survol et sélection bleus, états pressés et textes contrastés.
- Contrôle du menu réellement ouvert avec plusieurs projets en fenêtres de 960, 1 440 et 1 800 px, et test de la couleur et de l’alignement des éléments affichés.

### Historique sous l’estimateur
- Intégration à plat : mêmes bords et même fond que les panneaux de saisie, suppression du cadre interne, titre renforcé. Chaque ligne aligne le nom, la date d’enregistrement, le montant et « Reprendre » ; suppression toujours accessible séparément.
- Historique des estimations déplacé sous le formulaire et le panneau de prix, sur toute la largeur. Section repliable et liste défilante pour garder de la place à la saisie.
- Réouverture et mise à la corbeille conservées ; colonne de droite réservée au prix et à la rentabilité. Contrôle des fenêtres de 1 400 et 960 px et de la reprise d’un devis enregistré.

### Identifier le devis dès le début
- Largeur initiale de fenêtre et plafond de contenu portés à 1 400 px ; adaptation aux petites fenêtres et dimensions personnalisées conservées.
- Nom du devis et projet associé toujours visibles au début de la saisie, avant la prestation ; remise et cotisations regroupées séparément dans « Prix et remise ».
- Choix de projet sur deux lignes : nom du projet, puis référence et client. Même présentation conservée après sélection et infobulle complète.
- Vérification du placement, du lien au projet et de l’affichage en fenêtres normale et compacte.

### Présentation commune à l’atelier
- Style de l’estimateur étendu à l’accueil, aux listes, aux fiches et aux paramètres : surfaces plus sobres, titres hiérarchisés, filtres soulignés et lignes plus lisibles.
- Noms longs sur deux lignes, actions de fiche client adaptables à la largeur, notes repliables et coordonnées séparées pour une lecture rapide.
- Résumés du parc, des matières et de la corbeille fondés sur les données chargées ; rubriques des paramètres avec icônes et commande de modification alignée au titre de l’atelier.
- Formulaires communs agrandis, barres d’outils du navigateur et du visualiseur harmonisées ; contrôles visuels en fenêtres normale et compacte et 819 tests réussis.

### Fabrication sous-traitée
- Option « Fabrication confiée à un fournisseur » : quantité, coût d’achat total, transport fournisseur et nom facultatif. Les frais de préparation, finitions et livraison au client restent dans les compléments.
- L’achat externe remplace matière, machine et énergie internes. Les aléas d’impression internes ne sont pas appliqués à une commande fournisseur de pièces conformes. Protection du moteur contre le double comptage.
- Coût fournisseur distinct dans le détail, prix plancher et conseillé après charges et marge configurées, remise et alerte de déficit ; fournisseur et hypothèses sauvegardés avec le devis.
- Tests des quantités, frais par pièce, validation, absence de filament, conservation du prix enregistré au chargement et retour à une fabrication interne.

### Refonte visuelle de l’estimateur
- Éditeur sans contour, onglets avec repère mobile, champs agrandis et panneau de prix renforcé : prix final, prix unitaire, résultat et marge hiérarchisés.
- Décomposition du coût corrigé en matière, machine, énergie, travail, autres frais et échecs ; barre proportionnelle et correspondance au survol avec les montants de la légende.
- Vérification présentée comme une synthèse de devis, avec remise et total de commande ; détails de production et rentabilité repliables.
- Prix conservé pendant le bref recalcul avec un état explicite d’actualisation ; résultats effacés en cas d’erreur. Transitions natives interrompables, chiffres immédiats et réduction des animations respectée.
- Calculs, frais totaux, devis historiques et sauvegardes conservés ; contrôles des états zéro, remise sur prix manuel, validation et fenêtres compacte et normale.

### Frais complémentaires simplifiés
- Une seule règle de saisie : montants totaux pour la commande, sans multiplication supplémentaire par quantité ou plateau. Libellés courts : conception, main-d’œuvre, finitions, consommables, emballage / livraison, autres frais.
- Les choix « par commande / pièce / passage » sont remplacés dans l’atelier et les prestations supplémentaires par « à refaire si l’impression échoue ». La provision pour échecs reste distincte ; le forfait par pièce conserve son fonctionnement.
- Conversion à l’affichage des anciens montants unitaires V2 en totaux équivalents, sans modifier le prix enregistré. Format de sauvegarde explicitant les totaux, avec lecture compatible des anciens devis.

### Saisie numérique
- Alignement à gauche des champs numériques de l’estimateur et de l’atelier pour garder les chiffres et le point d’insertion au même endroit pendant la saisie.

### Navigation arrière / avant
- Boutons latéraux de souris et Alt + flèche gauche / droite pour retrouver les pages précédentes et suivantes, les fiches clients, projets, dossiers et le visualiseur.
- Historique limité à la session et à l’espace de travail courant ; une nouvelle destination remplace la branche d’avance, comme dans un navigateur.
- Retour aux fiches avec relecture des données actuelles, conservation du brouillon d’estimation et blocage de la navigation tant qu’un formulaire est ouvert ou qu’un retour est en cours.

### Nettoyage des champs de l’estimateur V2
- Fermeture des menus d’actions après sélection pour éviter leur superposition aux formulaires ; taux manuel affiché sur six décimales maximum sans arrondir le taux enregistré tant qu’il n’est pas modifié.
- Fiche imprimante : suppression de la durée de vie historique et du volume non utilisé. Un seul calcul automatique par années et heures productives annuelles ; taux manuel affiché uniquement lorsqu’il est activé.
- Correction de l’enregistrement des imprimantes avec amortissement annuel sans durée historique. Validation limitée aux paramètres actifs et coût horaire affiché en français.
- Anciens profils proposés en taux manuel à coût horaire conservé, sans inventer leur production annuelle ni modifier la pondération du parc ; anciennes données et devis préservés. Suppression du contrôle interne de sélection du moteur, V2 par défaut et conversion des anciens devis toujours explicite.

### Estimateur : saisie rapide et composition structurée
- Deux écrans : saisie, puis vérification et enregistrement. Accès direct aux données utiles, prix et rentabilité visibles pendant la saisie.
- Trois zones alignées avec icônes : prestation, données d’impression, compléments. Frais, options de fabrication et informations du devis regroupés dans trois accordéons.
- Durée saisie en heures et minutes, conversion décimale sans arrondi intermédiaire et restauration exacte des durées enregistrées ; validation des minutes inférieures à 60.
- V2 d’office sur les nouvelles estimations, suppression du menu de choix. Conversion explicite uniquement pour les devis historiques, sans modification de leur prix enregistré avant sauvegarde.
- Nom automatique facultatif, accès compact à l’ajout de filament, devis enregistrés repliables et raccourci Ctrl+Entrée pour vérifier puis enregistrer.
- Erreurs dans le formulaire et retours de focus ; correction du blocage sur une quantité d’impression masquée en modélisation seule.
- Transitions natives courtes des sections et du parcours ; préférence de réduction des animations respectée.

### Lisibilité et ergonomie des réglages
- Navigation des paramètres en colonne sur grand écran, en onglets sous 1250 px ; descriptions de rubriques et retour en haut lors d’un changement.
- Atelier présenté en lignes libellé / valeur, avec unités explicites, distinction marge / majoration et coût réel / supplément commercial.
- Bouton principal de modification, liens expliqués vers les imprimantes et filaments ; texte des paramètres agrandi et interligne augmenté.
- Aides de l’estimateur en 14 px ; noms de projets et de clients sur deux lignes, lignes de projets plus hautes pour limiter les troncatures.
- Captures des quatre rubriques en fenêtres normale et compacte ; vérification du changement de rubrique et de la position de défilement.

### Accueil et listes de travail
- File « À reprendre » limitée aux projets actifs : retards, échéances du jour, échéances à sept jours, puis fabrications en cours. Les projets terminés et archivés restent dans les listes de consultation.
- Chaque ligne indique la prochaine action, le statut et l’échéance ; noms complets disponibles au survol et libellés accessibles pour l’ouverture.
- Raccourci de modification dans les lignes de projets, visible au survol, au focus clavier et en fenêtre compacte, à côté du menu d’actions.
- Action « Effacer les filtres » dans les recherches sans résultat des projets et clients.
- Défilement de la colonne d’attention en petite fenêtre ; captures des quatre rubriques de paramètres.
- Tests du tri des priorités, de l’exclusion des archives et de la remise à zéro des filtres.

## 22 octobre 2026

### Parcours d’estimation et fiche projet
- Interventions et frais facultatifs regroupés dans une section repliable ; rappel du nombre de postes renseignés. Le repli ne change aucun montant du calcul.
- Accès direct aux coûts de conception pour les prestations de modélisation ; détail machine et énergie séparé des données essentielles du slicer.
- Synthèse de production en passages, grammes et heures machine ; confirmation après enregistrement d’une estimation.
- Fiche projet structurée autour du suivi, de l’échéance modifiable, des notes internes, des estimations liées et des fichiers.
- Préparation d’une estimation directement depuis un projet, avec liaison et nom préremplis ; consultation des devis valides même lorsqu’un autre fichier de devis est illisible.
- Tests de parcours et captures de la fiche projet en fenêtres normale et compacte.

### Identité MS3DPRINT et animations natives
- Palette du site ms3dprint.fr : bleu nuit, bleu électrique et cyan ; logo officiel et titres Bricolage Grotesque embarqués, sans chargement réseau.
- Accueil recomposé autour de « De l’idée à la pièce. », des actions de création et des étapes cliquables de production.
- Identité commune aux pages, listes, formulaires, paramètres et estimateur : icônes de rubrique, titres expressifs, surfaces plus nettes et accents contrastés.
- Repère de navigation animé, entrées de pages directionnelles, panneaux coulissants, réactions des boutons et confirmation discrète du prix recalculé.
- Animations courtes et interrompables ; option de réduction des animations respectée dans la fenêtre principale et les dialogues. Les montants restent immédiatement lisibles.
- Licence de la police et provenance des ressources accessibles dans Paramètres → Application → Identité visuelle et licences.
- Captures réelles des écrans en formats normal et compact, aperçu animé et test de navigation rapide sans instance native supplémentaire.

### Lisibilité et finition de l’interface
- Modernisation commune à toutes les pages : palette bleu nuit plus lisible, titres 30 px, navigation organisée en Activité / Atelier / Outils et nom réel de l’espace de travail.
- Projets, clients, filaments, imprimantes, collections et corbeille présentés sur une surface de travail cohérente ; en-têtes contrastés et lignes de 60 px. Projet présenté par son titre puis sa référence.
- Filtres des projets et clients placés sur une rangée dédiée ; actions de création explicites et recherche adaptée aux fenêtres compactes.
- Paramètres organisés en Atelier, Organisation, Espace et stockage, Application. Le raccourci de l’estimateur ouvre directement Atelier.
- Tous les formulaires DialogWindow bénéficient d’un en-tête et de boutons fixes, d’une fermeture explicite et de champs mieux espacés ; labels accessibles ajoutés par FormKit.
- Formulaire d’estimation et synthèse séparés : prix plancher, conseillé, final, résultat et marge visibles sur des lignes distinctes ; alerte dédiée sous le seuil de rentabilité.
- Champs numériques agrandis et alignés à droite, libellés plus contrastés, aides aérées et récapitulatif structuré en production, coûts et rentabilité.
- Réglages d’atelier décrits sous chaque section, intitulés longs des listes sur plusieurs lignes et compatibilité historique rangée dans une section dédiée.
- Thème sombre appliqué aux composants natifs et textes de recherche / espaces réservés plus contrastés. Petits libellés partagés agrandis.

### Paramètres de l’atelier, barèmes 2026 et aide
- Paramètres réutilisables regroupés dans **Paramètres → Atelier** : cotisations, CFP, commissions, kWh, marge, échec, forfait, frais généraux et natures des postes.
- Profils France 2026 sans ACRE, hors Cipav ou BNC Cipav, issus du catalogue annuel JSON et modifiables. Aucun régime n’est imposé aux autres utilisateurs.
- Préférences dans les métadonnées de l’espace de travail ; isolation entre ateliers, sans recalcul des anciens devis.
- Devis allégé : catégories de recettes par sélection simple et pourcentages uniquement en mode mixte. Les coûts rappellent leur nature dans leur libellé ; les montants historiques sont indiqués comme totaux de commande.
- Guide intégré « Comprendre chaque champ », aides au survol et aide accessible pour les champs principaux.

### Estimateur : thème et parcours de saisie
- Sections repliables harmonisées avec les surfaces bleu nuit, les bordures et les couleurs de survol / focus MS3DPRINT ; suppression des fonds noirs Fluent et des aplats derrière les titres ouverts.
- Titres accompagnés d’un descriptif court, chevrons explicites, ouverture au clavier et libellés accessibles.
- Champs essentiels présentés avant les options avancées ; marge, échec et remise regroupés avant les sections de configuration.
- Saisie désactivée pour les paramètres sans effet : capacité en mode une pièce, supports déjà compris dans le poids, charges désactivées et taux de référence remplacé par des affectations machine. Les valeurs restent conservées.
- Correction d’une course détectée par les tests dans la progression de l’orientation 3D : les notifications parallèles sont ordonnées jusqu’à 100 %.

### Estimateur V2 : production, charges et rentabilité
- Nouveaux devis calculés en V2 ; les devis déjà enregistrés conservent explicitement le moteur historique et leur résultat. Conversion uniquement en choisissant V2 dans l’assistant.
- Amortissement par imprimante : prix / (années × heures productives annuelles), taux manuel et maintenance séparée. Sans machine précise, moyenne pondérée du parc actif, jamais somme des taux.
- Pièces, ensembles et plateaux successifs ; affectations sur plusieurs machines avec leurs heures, taux et puissances propres. Supports et purges ajoutés uniquement si absents du poids slicer.
- Coûts classables par commande, pièce conforme ou tentative. Les échecs ne répètent que les postes par tentative ; la conception, l’expédition et les finitions conformes ne sont plus automatiquement majorées pour les échecs.
- Marge cible après charges sur le chiffre d’affaires, avec maintien du mode majoration. Forfait réel intégré au coût ou supplément commercial intégré au prix et à la rentabilité.
- Cotisations vente / services BIC / services BNC, répartition du CA, contributions et commissions paramétrables et désactivables ; aucun taux réglementaire prérempli.
- Prix plancher, conseillé et commercial ; remise et prix manuel recalculent charges, résultat estimé, marge réelle et résultats unitaires. Avertissement sous le seuil de rentabilité.
- Hypothèses sauvegardées dans le devis, calculs monétaires en decimal sans arrondis intermédiaires ; tests unitaires, de compatibilité et d’interface sans ouverture d’une application réelle.

### Estimations : quantité, forfait par pièce et amortissement du parc
- **Quantité de pièces** : le poids et la durée machine se saisissent pour une pièce (multipliés par la quantité) ou pour l'ensemble des pièces.
- **Forfait par pièce** (5 € par défaut) : ajouté au prix après la marge, quantité × forfait, avant la remise. Il n'est soumis ni aux aléas ni à la marge. Le récapitulatif l'affiche sur sa propre ligne.
- **Plus de choix d'imprimante** : le taux machine est l'amortissement horaire de toutes les imprimantes actives additionnées, et l'électricité utilise la puissance moyenne du parc.
- **Calculateur réinitialisé** après l'enregistrement et à l'ouverture depuis « Nouvelle estimation » ; « Réinitialiser » remet aussi projet et filament à zéro.
- L'électricité saisie à la main suit le même mode (par pièce ou ensemble) que le poids et la durée.

## 21 octobre 2026

### Projets terminés archivés, fiches historiques et finitions
- **Un projet passé à « Terminé » part à l'archivage** : son dossier est déplacé dans le `99_ARCHIVES` de son client, avec sa fiche. Le repasser à « À faire » ou « En cours » le ramène. Il reste visible dans la liste, et si le déplacement échoue le statut est quand même enregistré, avec un message.
- **Fiche client historique** : modifier la fiche ou changer le statut d'un projet dont le client n'a pas de fiche ouvre maintenant la complétion de la fiche client, au lieu d'un message sans issue.
- Un même message d'erreur n'est plus affiché deux fois dans les notifications.
- **Autocomplétion de la fiche client** : les listes d'entreprises et d'adresses ne s'ouvrent plus d'elles-mêmes à l'ouverture de la fiche ni après le choix d'une suggestion.
- **Liste des projets** : les références occupent une colonne fixe, les titres sont parfaitement alignés.
- Colonne STATUT alignée sur son en-tête et en-tête ACTIONS centré au-dessus des boutons (listes des projets et des clients).
- Toutes les listes : les pastilles (fiche, type) gardent leur largeur au lieu de remplir la colonne, l'en-tête ACTIONS est centré dans les listes compactes et l'en-tête de la corbeille compte les bonnes colonnes.
- **En-têtes de listes uniformisés** : même taille, même couleur et mêmes marges dans les listes triables et dans les listes compactes.
- **Filtre « Archivés »** dans la liste des projets : il n'affiche que les projets rangés dans `99_ARCHIVES`. Les autres filtres, « Tous » compris, ne listent que les projets actifs, et le compteur indique le nombre d'archivés.

## 16 octobre 2026

### Visualiseur 3D type découpeur : plateau et réorientation
- La pièce est **posée sur un plateau d'impression** : un rectangle plus clair avec contour dans la grille infinie, aux dimensions d'une imprimante de l'atelier (champ « volume d'impression » de la page Imprimantes), d'un plateau générique de 256 × 256 × 256 mm ou saisies à la main. Le contour passe en rouge et l'onglet Infos dit de combien la pièce dépasse ; la faisabilité signale « dépasse le volume d'impression ». La grille et le plateau sont affichés par défaut.
- **Réorientation** (onglet Outils) : rotations de ±90° autour de X, Y et Z, champs d'angles en degrés, retour à l'orientation d'origine, et **« Poser sur une face »** (touche F) : on clique la face qui doit devenir le dessous.
- **Orientation automatique** (touche O) : le logiciel essaie les six axes et les plus grandes faces planes, les évalue avec le moteur d'estimation et applique celle qui demande le moins de supports (ou la plus rapide, ou la plus stable) ; il indique le gain en supports et en durée. Sur le modèle de test du crâne (207 000 triangles), la recherche prend environ 1,6 seconde.
- Le poids, la durée, les supports, la faisabilité et la **découpe Bambu Studio** suivent l'orientation choisie. Le fichier d'origine n'est jamais modifié ; « Enregistrer le modèle orienté » écrit une copie STL en millimètres.
- Tourner la pièce efface les mesures, le plan de coupe et la comparaison, qui appartenaient à l'ancienne position.

### Visualiseur 3D : estimation instantanée et contrôle de faisabilité
- **Poids, durée et filament estimés tout de suite**, sans attendre le découpeur et même sans Bambu Studio installé : un moteur d'estimation maison découpe le modèle en couches et calcule les parois, le remplissage, les dessus et dessous. Il n'est calé sur aucune imprimante en particulier mais sur la **moyenne de cinq imprimantes** Bambu Lab (450 découpes de comparaison). Le poids est juste à 3 % près. Quand le découpeur a répondu, ses valeurs exactes remplacent l'estimation.
- La **durée** dépend de la rapidité réelle de la machine : la moyenne peut s'écarter d'environ 25 %. Le réglage **« Vitesse de la machine »** (moyenne, rapide, lente) ramène l'écart à environ 6 %. Le **débit maximal du matériau** (PLA, PETG, ABS, ASA, TPU, PA, PC, PVA) est pris en compte : le PETG et surtout le TPU sont plus lents que le PLA.
- Nouvelle case **« Avec supports »**, cochée par défaut : elle compte la matière des supports dans l'estimation et est transmise à Bambu Studio. Les pièces sans surplomb n'en reçoivent pas.
- Nouvelle section **Faisabilité** dans l'onglet Analyse, calculée dès l'ouverture du modèle : maillage non étanche, arêtes partagées par trop de faces, faces retournées, pièces séparées, parois trop fines pour la buse, surplombs (aire et matière de supports), base posée trop petite, unités probablement fausses. Chaque point a une gravité (erreur, avertissement, information) et un bouton **« Voir sur le modèle »** qui surligne les zones concernées.
- Le verdict (« Imprimable », « Imprimable avec réserves », « À corriger avant impression ») s'affiche aussi dans l'onglet Infos.
- « Créer une estimation avec ce modèle » reprend la durée estimée quand le découpeur n'a pas répondu.
- **Grille au sol infinie** : elle ne s'arrête plus à quelques longueurs de la pièce. Elle s'étend jusqu'à l'horizon à n'importe quel zoom, avec des lignes plus espacées qui prennent le relais quand on s'éloigne, et se fond dans le fond à l'horizon.
- **Zoom sans limite** dans le visualiseur : la molette zoome vers le **curseur** (le point visé reste sous le curseur) sans butée, de très loin jusqu'à l'intérieur de la pièce. Les plans de coupe de la caméra suivent la distance : le modèle n'est plus tronqué de près et ne scintille plus de loin. En mode « Logiciel (processeur) », les triangles passant derrière la caméra restent ignorés à très fort zoom.
- Limites : les supports sont sous-estimés sur les pièces organiques, une pièce flottante n'est pas détectée, et ce contrôle géométrique ne remplace pas un essai dans le découpeur. Détails et mesures dans `docs/estimateur-banc-de-comparaison.md`.

## 14 octobre 2026 (suite)

### Téléchargements : ZIP ouverts en silence et fenêtre centrée
- Un fichier **ZIP** téléchargé depuis la recherche de modèles est ouvert en arrière-plan : seuls les fichiers 3D (STL, 3MF, OBJ, STEP, AMF) sont gardés, le ZIP est supprimé. Les archives piégées sont neutralisées (aucun fichier n'est écrit hors du dossier du tampon, tailles et nombre de fichiers limités) ; une archive sans modèle ou protégée par mot de passe affiche un message clair.
- La bande de téléchargement est remplacée par une **fenêtre centrée sur le logiciel** : liste des fichiers avec case à cocher, rappel de licence, « Ouvrir dans le slicer », « Autre application… » et « Afficher le dossier ».
- **Jamais plusieurs fenêtres ni plusieurs slicers** : les fichiers qui arrivent pendant que la fenêtre est ouverte s'ajoutent à sa liste, et « Ouvrir » envoie tous les fichiers cochés dans **un seul** lancement du slicer ; le bouton reste grisé 3 secondes pour éviter un second clic.
- Les dossiers de ZIP ouverts sont supprimés du tampon après 7 jours, comme les fichiers.
- Le panneau « Téléchargements » du moteur web n'est plus désactivé : cet essai faisait apparaître un carré rouge sur la page.
- Le chargement à la suite va jusqu'à **8 pages** au lieu de 5 (huit sites cochés se chargent tous, un à un) ; au-delà, ou pour Yeggi, l'onglet se charge au clic. Plus de pages chargées, c'est plus de mémoire : environ 450 à 620 Mo par page.

### Page de démarrage des modèles 3D plus aérée
- Le choix des sites n'est plus enfermé dans une carte : il se pose directement sur la page, sous la recherche, qui reste le seul élément en relief.
- Le titre du choix affiche le nombre de sites cochés (« 3 sur 15 »), et les sites cochés portent une coche, plus seulement une couleur.
- Le bouton de recherche devient un vrai bouton d'action, la phrase d'aide est raccourcie, les espacements suivent le contenu (serrés dans un groupe, larges entre les groupes) et les raccourcis clavier s'affichent comme des touches.
- Deuxième passe sur cette page : titre plus grand avec sa phrase d'aide juste dessous, champ de recherche plus haut aux coins plus doux, un léger halo de la couleur d'accent derrière la recherche, et les quatre groupes de sites rangés deux par deux (le nom du groupe au-dessus de ses sites) au lieu d'une longue colonne. « Tout sélectionner » prend la couleur d'accent.
- Un clic sur un nom de site ne fait plus bouger la page : la place de la coche est toujours réservée (un « + » discret sur les sites décochés, une coche sur les sites cochés), donc les pastilles gardent leur largeur et les lignes ne se réorganisent plus.

### Même barre d'outils compacte sur tout le logiciel
- **Clients** et **Collections** reprennent la barre d'outils unique des Projets (filtre ou pastilles, nombre, actualiser, créer sur une seule ligne).
- **Filaments, Imprimantes, Collections, Corbeille, Estimations, Clients, Projets** : « Actualiser » devient un bouton-icône placé avant l'action principale (« Créer », « Ajouter ») ; la deuxième phrase de présentation, qui répétait celle du titre, disparaît.
- Le champ de recherche globale ne coupe plus son texte (« Projet, client, fichier… »).
- Sur l'accueil, les deux cartes prennent la hauteur de leur contenu au lieu de s'étirer jusqu'en bas de la fenêtre.
- Le sous-titre du visualiseur 3D cite aussi les fichiers 3MF.

### Page Projets plus dense et plus utile
- Une seule barre d'outils au lieu de deux lignes : filtre, pastilles de statut, nombre de projets, actualiser (icône) et « Créer » tiennent sur la même ligne, ce qui donne plus de place à la liste.
- Nouvelle colonne **Échéance**, triable. Une échéance dépassée sur un projet non terminé s'affiche « En retard · jj/mm » en couleur d'alerte.
- La référence du projet est écrite petite et discrète devant son nom, qui devient le texte qui ressort.

### Creality Cloud
- La recherche ouvre maintenant la page des modèles (`/fr/search/models?q=…`) : l'ancienne adresse affichait une page de résultats vide, sans aucun modèle.

### Page Paramètres remise en ordre
- Fini la phrase répétée sous le titre et le bouton « Actualiser » seul sur sa ligne : « Actualiser » est maintenant dans la carte « Stockage ».
- Le dossier de l'espace de travail s'affiche dans un champ dont on peut sélectionner le texte (pour le copier), les trois actions portent une icône, et quand l'espace est imposé par la variable `MS3DPRINT_WORKSPACE`, la raison est écrite sous les boutons au lieu d'être cachée dans une infobulle.
- Chaque lieu de stockage disponible indique son dossier, et la carte du bas affiche la **version et la révision** du logiciel installé (utile pour savoir quelle livraison tourne). Les cartes ne s'étirent plus sur toute la largeur d'une grande fenêtre.

### Fenêtre de téléchargement plus claire
- Le titre suit le contenu (« Modèle 3D reçu », « 3 modèles 3D reçus »), avec le nombre de fichiers et le poids total juste dessous.
- Chaque fichier est une ligne propre : icône, nom sans l'extension, pastille du format (STL, 3MF…) et taille ; les cases à cocher n'apparaissent que s'il y a plusieurs fichiers à choisir.
- Le rappel de licence devient une note à part, et les actions secondaires (« Ranger dans un projet », « Autre application », « Afficher le dossier ») passent sous la liste avec une icône ; le pied de fenêtre ne garde que « Fermer » et l'action principale.

### Barre d'adresse du navigateur
- Le champ d'adresse est « creusé » dans la barre (plus sombre qu'elle, coins plus doux, trait d'accent quand on y écrit) : il se lit comme un champ de saisie et non comme un bouton de plus.
- À gauche de l'adresse, un cadenas indique une page en https ; une page en http affiche un avertissement (« connexion non chiffrée ») ; la loupe revient dès qu'on écrit dans le champ.

### Barre d'onglets du navigateur
- L'onglet affiché porte un fin trait d'accent en haut et reste soudé à la barre d'adresse ; la croix de fermeture n'apparaît que sur l'onglet affiché et sous le pointeur (fini les huit croix alignées).
- Une infobulle sur chaque onglet donne son nom, le site et, pour un onglet en veille, « la page se charge au clic ». L'onglet choisi est toujours ramené dans la zone visible quand il y a beaucoup d'onglets.

### Tampon de téléchargement sous contrôle
- Le tampon garde **2 jours** (au lieu de 7) et **1 Go au plus** : quand il dépasse, les fichiers et dossiers de ZIP les plus anciens sont supprimés en premier. Les téléchargements en cours et les fichiers affichés dans la fenêtre de téléchargement ne sont jamais supprimés.
- Le nettoyage se fait à chaque téléchargement terminé, au chargement de la page et à la fermeture du logiciel.
- Nouveau bouton **« Ranger dans un projet… »** dans la fenêtre de téléchargement : les fichiers cochés sont déplacés du tampon vers un dossier de l'espace de travail (sélecteur intégré), sans jamais remplacer un fichier existant ; ils ne sont plus jamais nettoyés.

### Fichiers 3MF, déplacements et aperçu agrandi
- Les fichiers **3MF** (Bambu Studio, OrcaSlicer, PrusaSlicer, CAD) s'ouvrent maintenant dans le visualiseur 3D et ont une vignette dans les listes : tous les objets du plateau, avec leur position, les assemblages de composants et les unités du fichier ; les supports et objets non imprimables sont ignorés.
- « Déplacer » (fichier, dossier, client, collection) ne lance plus l'Explorateur Windows : un sélecteur de dossier intégré, limité à l'espace de travail, permet de parcourir et de choisir la destination.
- Quand le pointeur reste sur un fichier 3D dans une liste, un **aperçu agrandi** (360 px) s'affiche à côté ; il est calculé à la première visite puis gardé sur le disque.

## 14 octobre 2026

### Ouvrir un fichier sans application associée
- « Ouvrir avec… » affiche maintenant la vraie fenêtre « Ouvrir avec » de Windows, même quand le type de fichier n'a pas d'application (l'ancienne commande échouait avec « Aucune application n'est associée au fichier spécifié »). Cela arrivait pour les `.3mf` quand le choix par défaut de Windows pointait vers une application du Microsoft Store supprimée.
- Un double clic ou « Ouvrir dans le slicer » sur un modèle 3D sans application associée l'envoie directement à Bambu Studio ou OrcaSlicer s'ils sont installés, sinon affiche la fenêtre « Ouvrir avec ». Les erreurs affichent maintenant la cause au lieu d'un message générique.

### Corrections de la recherche de modèles 3D
- Plus de notification « Une erreur inattendue s'est produite (0x8007139F) » : le logiciel lit l'adresse de la page affichée toutes les 1,2 seconde, et le moteur web répond « état incorrect » pendant qu'une page démarre ou se ferme. Cette réponse est maintenant ignorée (elle ne servait qu'à rafraîchir la barre d'adresse), et la lecture n'est tentée que sur une page chargée. Les boutons précédent, suivant et actualiser et l'ouverture d'adresse sont protégés de la même façon.
- Un clic dans le champ de recherche de la page de démarrage arrête l'animation et affiche le texte fixe « Rechercher un modèle 3D ou saisir une adresse » ; elle reprend si vous quittez le champ sans rien saisir.

### Onglets chargés l'un après l'autre
- Après une recherche, le premier onglet s'affiche et les autres se chargent en arrière-plan, **un à la fois** (chacun démarre quand le précédent a fini, ou après 25 secondes), pour qu'un clic sur un onglet montre une page déjà prête. Un point bleu sur l'onglet indique qu'il charge ; un nom grisé, qu'il n'est pas encore chargé.
- Jusqu'à 5 pages restent chargées ; au-delà, la moins récemment vue se met en veille. Un onglet non regardé pendant 10 minutes se met en veille.
- **Yeggi n'est jamais préchargé** : sa page, très chargée en publicités, ouvre une trentaine de processus et pèse environ 2 Go à elle seule (Printables, MakerWorld et Thangs : 450 à 620 Mo chacun, moteur compris). Il ne se charge qu'à l'ouverture de son onglet. Thangs passe en tête des moteurs, et les sites cochés par défaut deviennent Thangs, Printables et MakerWorld.
### Page de démarrage des modèles 3D
- Les exemples animés sont tous en français et parlent d'impression 3D : « spatule mastic », « support de bobine de filament », « boîte de rangement vis », « organiseur de câbles », « pièce de rechange électroménager », « poignée de tiroir », « figurine articulée », « vase spirale », « porte-clés personnalisé », « support de casque audio ».
- Avant la première recherche, la page est centrée au milieu de la fenêtre, avec un grand champ de recherche intégré (la barre du haut n'apparaît qu'une fois des onglets ouverts). Une flèche à droite du champ lance la recherche, comme Entrée.
- Des exemples (« spatule mastic », « support casque audio »…) se tapent lettre par lettre dans le champ, puis s'effacent. L'animation s'arrête dès que vous saisissez quelque chose, ou quand la page n'est plus affichée, et reste fixe si Windows demande moins d'animations.

### Nozzlehub retiré, tampon pour les téléchargements
- Nozzlehub est retiré de la liste des sites (15 sites restent) ; Yeggi, Printables et MakerWorld sont cochés par défaut. Anycubic (Makeronline) n'a pas d'adresse de recherche directe et n'est donc plus proposé par ce biais.
- Les fichiers téléchargés dans le navigateur intégré ne vont plus dans vos Téléchargements : ils arrivent dans un tampon du logiciel (`%LOCALAPPDATA%\MS3DPRINT Manager\tampon`, vidé après 7 jours). Dès qu'un fichier STL, 3MF, OBJ, STEP ou AMF est complet, une bande « Fichier 3D reçu » propose **Ouvrir dans le slicer** (l'application que Windows associe au type de fichier), **Autre application…** et **Afficher le dossier**. Rien ne s'ouvre sans votre clic ; programmes et scripts restent bloqués.
- Le haut de la page devient une seule barre façon navigateur : un seul champ pour un mot-clé (recherche sur les sites cochés) ou une adresse (ouverte directement). Le choix des sites est sur la page de démarrage, puis dans le bouton « Sites ».
### Recherche de modèles 3D : mémoire et rapidité
- Les pages ne se chargent plus toutes en même temps : un onglet n'est créé que lorsqu'on l'affiche (une recherche sur 16 sites n'en charge qu'un). Mesure : 1,3 Go de mémoire pour le navigateur intégré avant, environ 1 Go après, avec 16 sites cochés.
- Trois pages au plus restent chargées ; les autres onglets passent « en veille » (nom grisé) et se rechargent à leur adresse quand on les ouvre.
- Un onglet non regardé depuis 3 minutes passe en veille, et toutes les pages se libèrent après 5 minutes passées sur une autre page du logiciel : la mémoire revient alors à celle du logiciel seul.

### Recherche de modèles 3D : plus de place pour le navigateur
- Le haut de la page tient en une ligne : champ de recherche, bouton « Sites · 3/16 » et « Rechercher ». Les sites se choisissent par pastilles groupées par catégorie dans un panneau qui se replie après la recherche (le bouton « Sites » le rouvre), avec « Tout sélectionner / Tout désélectionner ».
- Une recherche affiche d'abord l'onglet du premier site de la liste (au lieu du dernier ouvert).
- Barre d'onglets et barre de navigation façon navigateur : « + » juste après le dernier onglet, fermeture par la croix ou le clic du milieu, précédent et suivant grisés quand ils ne servent pas, barre de chargement, bouton « Ouvrir dans le navigateur de Windows » (utile pour une connexion ou une vérification « humain »).
- L'adresse affichée suit la page même quand le site change de page sans la recharger, et le titre de la page s'affiche en infobulle sur l'onglet.
- Raccourcis : `Ctrl+L` (adresse), `Ctrl+T` (nouvel onglet), `Ctrl+W` (fermer l'onglet), `F5` (actualiser).
- La page gagne de la hauteur et de la largeur : marges réduites et sous-titre masqué ; un état vide explique le fonctionnement.
### Recherche de modèles 3D : communautés des fabricants
- Quatre sites s'ajoutent : **Nozzlehub** (moteur qui réunit Printables, MakerWorld, Creality Cloud, Thingiverse, Cults3D, MyMiniFactory, Thangs, Nexprint, Snapmaker Space et Makeronline, avec un filtre sur les licences qui autorisent la vente), et les plateformes de fabricants **Creality Cloud**, **Nexprint** (Elegoo) et **Snapmaker Space**. MakerWorld (Bambu Lab) rejoint ce nouveau groupe « Fabricants d'imprimantes » : la liste compte 16 sites en 4 catégories.
- Anycubic (Makeronline) n'a pas d'adresse de recherche directe : ses modèles se trouvent via Nozzlehub. Aucune plateforme de modèles n'a été trouvée pour Flashforge, Qidi, Sovol ni Artillery.
- Nozzlehub est coché par défaut avec Printables et MakerWorld.
- Relancer une recherche réutilise l'onglet existant de chaque site au lieu d'en ouvrir un second.

### Recherche de modèles 3D : douze sites, par catégories
- Cinq sites s'ajoutent à la recherche : Sketchfab (modèles téléchargeables), GrabCAD, TraceParts, Smithsonian 3D et CGTrader. Les douze sites sont rangés par catégories (moteurs de recherche, communautés, besoins précis) avec une infobulle qui décrit chacun.
- Un bouton « Tout sélectionner / Tout désélectionner » coche ou décoche tous les sites d'un coup ; il propose l'action inverse une fois tous les sites cochés.
- Un rappel invite à vérifier la licence de chaque modèle avant de l'imprimer pour un client.
- Le site Smithsonian 3D peut demander une vérification « je suis humain » au premier accès ; elle reste à votre charge.

### Recherche de modèles 3D sur plusieurs sites
- Nouvelle page « Modèles 3D » (menu Outils) : une saisie, des cases à cocher pour Yeggi, MakerWorld, Printables, Thingiverse, Thangs, Cults3D et MyMiniFactory, et un onglet de navigateur intégré s'ouvre par site coché sur les résultats.
- Barre d'adresse (une adresse ou un texte à rechercher), précédent, suivant, actualiser, nouvel onglet, fermeture d'onglet ; un lien qui demande une nouvelle fenêtre s'ouvre dans un onglet.
- Le navigateur garde ses cookies et son cache dans `%LOCALAPPDATA%\MS3DPRINT Manager\webview` et non à côté de l'exécutable.
- Le logiciel déclare maintenant les versions de Windows qu'il prend en charge (manifeste), ce que le navigateur intégré exige pour s'afficher.
- La page occupe toute la largeur de la fenêtre, comme un navigateur (comme le visualiseur 3D), au lieu de la largeur de lecture des autres pages.
- `Ctrl+0` ouvre la dixième page (Paramètres), `Ctrl+9` la neuvième.

## 13 octobre 2026

### Audit : robustesse
- Le registre des codes clients ne garde que les cinq dernières sauvegardes archivées et n'attend plus indéfiniment s'il est verrouillé : au bout de 30 secondes, un message demande de réessayer.
- Le visualiseur 3D refuse avec un message clair un fichier de plus de 400 Mo, qui épuiserait la mémoire.
- Le journal `erreurs.log` est mis de côté (`erreurs.old.log`) au-delà de 1 Mo.
- Le découpeur automatique est arrêté s'il ne répond pas au bout de 10 minutes.
- Une estimation refuse un coût négatif ; le champ « Marge » devient « Marge sur coût », ce qu'il calcule réellement (prix = coût avec aléas × (1 + marge)), et le message d'erreur couvre le taux d'échec, la remise et la marge.

### Démarrage plus rapide
- L'écran de démarrage ne dure plus 5 secondes fixes : il se ferme dès que l'espace de travail est lu, au bout d'une seconde environ au minimum.

### Visualiseur 3D : grille au sol
- Nouvelle option « Grille au sol » (onglet Affichage, touche `G`) : une grille posée sous le modèle donne un repère de sol et d'échelle ; elle s'estompe dans le lointain et passe derrière le modèle.
- Les carreaux ont une taille ronde (1, 2, 5, 10, 20… mm) choisie pour en avoir une dizaine sur la plus grande dimension, et suivent l'unité du modèle ; leur taille est indiquée sous la case.
- Disponible avec le rendu par carte graphique ; elle apparaît aussi sur l'image enregistrée de la vue.

### Visualiseur 3D : cadre de focus
- Le cadre bleu autour de la vue 3D n’apparaît plus après un clic ni à l’ouverture d’un modèle : il ne s’affiche que lorsque la vue reçoit le focus au clavier (Tab).

### Espace de travail configurable
- Nouveau bouton « Changer d’espace de travail… » dans Paramètres : le dossier choisi est mémorisé (`data/workspace.json`) et remplace l’emplacement fixe d’origine, qui reste la valeur par défaut. Un dossier disparu ou un fichier illisible ramène à l’emplacement par défaut.

### Audit : sécurité et fiches illisibles
- Un programme ou un script (`.exe`, `.bat`, `.ps1`, `.lnk`, `.vbs`…) trouvé dans un dossier de projet n'est plus lancé par un double clic ni par « Ouvrir avec… » : le logiciel l'explique et invite à ouvrir son dossier dans l'Explorateur.
- Une fiche d'estimation, de filament ou d'imprimante illisible n'empêche plus d'afficher les autres ni de changer le code d'un client.
- L'enregistrement des estimations est protégé contre deux modifications simultanées, comme les autres fiches.

## 12 octobre 2026

### Audit : accessibilité et entretien
- Les onglets du visualiseur indiquent à un lecteur d’écran lequel est sélectionné ; la vue 3D est entourée de la couleur d’accent quand elle a le clavier, ce qui montre que les raccourcis (R, W, M, C, P) sont actifs.
- Les vignettes inutilisées depuis trois mois sont supprimées du disque au lancement.

### Image de la vue 3D et vignettes
- Nouveau bouton « Enregistrer une image » (touche `P`) dans la barre d’outils du visualiseur : la vue, telle qu’elle est à l’écran (coupe, comparaison, couleur), est enregistrée en PNG dans le dossier `06_PHOTOS_RENDUS` du projet du modèle ; hors d’un projet, le logiciel demande où l’enregistrer.
- Les fichiers STL et OBJ des projets et des dossiers s’affichent avec une vignette du modèle au lieu d’une icône ; les vignettes sont calculées en arrière-plan, gardées sur le disque jusqu’à ce que le fichier change, et ignorées au-delà de 40 Mo.

### Changer le code d’un client
- Nouveau bouton « Changer le code » dans la fiche client et dans le menu de sa ligne : il propose un code (initiales du nom, ex. FA pour Fell Agency) et montre, à mesure que vous tapez, les dossiers de projet qui seront renommés (F-2026-001_SAMURAI_70CM devient FA-2026-001_SAMURAI_70CM).
- Au changement, les dossiers, les fiches projet, les références réservées et les estimations liées suivent ; en cas d’erreur tout est remis en l’état. Rien n’est modifié avant la confirmation.

### Visualiseur 3D : rotation et découpage
- La rotation à la souris est inversée sur l’horizontale : faire glisser vers la droite tourne le modèle vers la droite.
- Les imprimantes à deux buses (H2D) ne peuvent pas être découpées en ligne de commande (erreur « multi-extruder ») : le logiciel découpe une H2D comme une H2S, à une seule buse, et l’indique ; un message clair remplace l’erreur du découpeur.

### Visualiseur 3D : nouvelle interface
- La vue 3D reste au centre ; une barre d’outils flottante en haut à gauche regroupe recentrer, filaire, mesurer, couper et comparer, chacun avec son icône et son raccourci.
- Le panneau de droite passe de neuf sections empilées à quatre onglets : Infos (modèle, unités, résultats, matière, durée d’impression), Affichage, Outils (réglages de l’outil actif) et Analyse.
- Les résultats sont présentés en lignes alignées, durée, poids et coût d’abord, puis volume, surface et filament ; le bouton « Créer une estimation avec ce modèle » reste toujours visible en bas du panneau.
- Activer un outil ouvre son onglet ; les réglages d’un outil inactif ne s’affichent plus.

### Accents des noms de projets et de clients
- Les noms de dossier perdent leurs accents (« EPEE_FOURREAU_REPLIQUE ») : l’affichage les retrouve pour les mots usuels (« Épée Fourreau Réplique », « Pions d’Échecs », « MV Créations », « Gâchette de Tronçonneuse »). Les dossiers sur le disque ne sont pas renommés.
- Un projet créé depuis le logiciel garde désormais le nom tel que saisi (accents, espaces, majuscules) dans sa fiche, au lieu de la version normalisée du dossier ; la fiche est créée dès la création pour un client qui a une fiche.
- « Modifier la fiche » propose le nom du projet lisible et permet de le corriger ; « Compléter la fiche » d’un projet historique propose le nom avec ses accents.

### Position de la fenêtre mémorisée
- La fenêtre se rouvre à l’endroit où vous l’avez laissée, sur le bon écran, avec sa taille ; fermée en plein écran, elle se rouvre en plein écran et revient à sa position d’avant en la réduisant.
- Si cet endroit n’est plus visible (écran débranché, résolution changée), elle est recentrée sur l’écran principal.

### Comparaison de deux versions
- « Comparer avec une autre version » charge un second fichier et le superpose au premier dans une autre couleur (rouge sur bleu) : les zones rouges montrent où la version B dépasse A, les bleues où A dépasse B.
- Tableau des écarts en mm : largeur, profondeur, hauteur, volume, surface et nombre de triangles ; affichage de A ou de B seul, alignement des centres.
- La comparaison utilise le rendu par carte graphique (le logiciel y repasse automatiquement).

### Plan de coupe
- Nouvelle section « Plan de coupe » (touche `C`) : une coupe horizontale (hauteur) ou verticale selon X ou Y, réglée au curseur, avec le choix du côté conservé et la position affichée en mm.
- La face coupée apparaît en orange pour lire les parois et les cavités ; mesures et sélection de points ignorent la partie coupée.
- Les boutons à bascule, curseurs et cases à cocher reprennent la couleur d’accent de l’application.

### Unités du modèle mémorisées
- Un seul choix d’unité (mm, cm, m, pouces ou personnalisée) remplace l’échelle à saisir et la case de confirmation ; il est mémorisé pour chaque fichier.
- Les dimensions s’affichent dans l’unité choisie et en mm, une alerte signale un modèle de taille improbable, et mesures, volume, poids, analyse des parois et découpage suivent l’unité.
- Le découpeur reçoit l’échelle : un modèle dessiné en pouces est découpé à la bonne taille.

### Découpage automatique (Bambu Studio / OrcaSlicer)
- Le logiciel détecte Bambu Studio ou OrcaSlicer et découpe le modèle ouvert dans le visualiseur sans afficher sa fenêtre : durée d’impression, longueur de filament et poids réels sont affichés au chargement.
- L’imprimante (profil machine) est choisie parmi vos imprimantes du logiciel, la qualité parmi les profils compatibles, et le filament selon la matière ; le remplissage et les parois du panneau sont transmis au découpeur.
- « Créer une estimation avec ce modèle » reprend maintenant la durée machine, le poids exact, l’imprimante et le filament : on passe du fichier au prix en un clic.

### Du visualiseur à l’estimation
- Bouton « Créer une estimation avec ce modèle » : ouvre une nouvelle estimation préremplie avec le nom du fichier, le poids estimé, le filament choisi et le projet auquel appartient le fichier.
- Une nouvelle estimation reprend le taux horaire de l’imprimante sélectionnée au lieu d’une valeur par défaut.

### Visualiseur 3D : volume et poids
- Le panneau indique le volume et la surface du modèle, puis le poids estimé selon la matière (PLA, PETG, ABS, ASA, TPU, Nylon, PC, PVA ou l’un de vos filaments), le remplissage et l’épaisseur des parois.
- Avec un filament de votre catalogue, le coût de matière est calculé ; un maillage ouvert est signalé.
- Correction : la rotation, le déplacement, le zoom et les clics de mesure fonctionnent de nouveau avec le rendu par carte graphique.

### Visualiseur 3D : mesures
- Nouvel outil « Mesurer des distances » (touche `M`) : cliquez deux points du modèle, la longueur s’affiche sur la vue et dans le panneau avec ses écarts en X, Y et Z.
- Les points s’accrochent aux sommets proches ; plusieurs mesures peuvent être gardées, `Échap` annule le point en cours.
- Les longueurs sont exprimées en mm avec l’échelle (mm par unité du modèle) indiquée dans le panneau.

### Visualiseur 3D : finition
- Le menu « Visualiseur 3D » est mis en évidence quand il est ouvert ; bouton « Ouvrir un fichier » au centre de la vue vide.
- Pastilles de couleur avec anneau de sélection, chemin du fichier abrégé (infobulle complète), résultat de l’analyse des parois résumé en une ligne avec le détail dessous.

### Visualiseur 3D accéléré
- Rendu par la carte graphique (OpenGL via ANGLE) : le modèle reste sur le GPU, rotation fluide même avec plusieurs millions de triangles, bords lissés (multi-échantillonnage 4x), points d’analyse des parois affichés par le GPU.
- Choix du rendu (carte graphique ou processeur) dans le panneau ; bascule automatique vers le processeur si aucun contexte graphique n’est disponible.
- Le visualiseur occupe toute la largeur de la fenêtre.

### Visualiseur 3D intégré
- Le visualiseur 3D s’ouvre dans la fenêtre du logiciel (plus de fenêtre séparée), avec un bouton Retour qui ramène à la page précédente.
- Vue plus grande, panneau latéral (modèle, affichage, analyse), pastilles de couleur, raccourcis `R` (recentrer) et `W` (filaire), dépôt de fichier directement sur la vue.

### Dossiers modifiables
- Dans le contenu d’un dossier de collection : **Nouveau dossier**, **Importer un fichier**, et pour chaque ligne un menu « ⋯ » (renommer, déplacer, corbeille, ouvrir avec…).
- Dans un projet, les sous-dossiers ont aussi leur menu d’actions.
- Ouvrir un dossier remplace la page affichée au lieu de se superposer à elle.

### Audit accessibilité et robustesse
- Boutons à icône et lignes de listes nommés pour les lecteurs d’écran ; boutons d’action agrandis (36 px).
- Textes de 10 et 11 px portés à 12 px ; couleurs restantes passées en jetons de thème.
- La page Estimations et le choix de dossier d’import ne figent plus la fenêtre pendant la lecture du disque.
- Les animations sont coupées quand Windows demande moins d’animations ; l’étape terminée de l’estimation affiche une icône dessinée.
- Ajout de `PRODUCT.md` et `DESIGN.md` pour cadrer les prochaines évolutions.

### Passe Impeccable
- Vraies icônes dessinées (menus d’actions, boutons, tri des colonnes, notifications) à la place des symboles texte.
- Menu actif sans liseré coloré ; pages posées directement sur le fond, sans cartes imbriquées ni titres répétés.
- Accueil : trois indicateurs réunis dans un seul bandeau ; plus de défilement qui masque les boutons des listes.

### Passe de finition
- Fiche client, explorateur de dossiers et corbeille repris dans le même style de tableau (icônes, badges, dates).
- Une erreur inattendue ne ferme plus le logiciel : elle s’affiche en bas à droite et est consignée dans
  `%LOCALAPPDATA%\MS3DPRINT Manager\erreurs.log`.
- Textes complets en infobulle quand une cellule est tronquée, noms accessibles pour les boutons à icône.
- README réécrit pour décrire le logiciel actuel (navigation, clients, projets, estimations, aperçus, dépannage).

### Deuxième passe sur l’interface
- Fil d’Ariane cliquable (Projets › Projet › sous-dossier, ou Clients › Client › Projet) pour remonter en un clic.
- Colonnes triables en cliquant sur l’en-tête (Projets et Clients), clic droit sur une ligne pour ouvrir ses actions.
- Accueil : bloc « À surveiller » (échéances proches ou dépassées, fiches projet et client à compléter) avec accès direct aux listes filtrées.
- Menu : compteurs sur Projets et Clients ; en dessous de 1100 px il se réduit à une barre d’icônes.
- Recherche : résultats avec icône et type, navigation au clavier (↑ ↓ puis Entrée).
- Le logiciel retient la taille de sa fenêtre ; transitions douces sur les boutons et les pages.
- Fiche projet épurée : plus de titre en double, statut et échéance sur une ligne.

### Refonte de l’interface
- Nouveau système de design : couleurs plus contrastées, typographie, boutons (principal, secondaire, discret, danger),
  champs, badges de statut colorés et cartes cohérents dans tout le logiciel.
- Menu latéral avec icônes, repère de la page active et raccourcis clavier : Ctrl+1 à Ctrl+9 pour changer de page,
  Ctrl+N pour créer un projet, Ctrl+K pour rechercher.
- Tableau de bord : indicateurs avec icônes, cinq projets récents (statut en badge), actions rapides
  (nouveau projet, client, estimation), mis à jour à chaque retour sur l’accueil.
- Filtres de recherche et de statut dans Projets et Clients, avec le nombre de résultats.
- Fenêtres de saisie unifiées : titre, aide, champs étiquetés, boutons en pied de fenêtre ; Entrée valide, Échap annule.
- Notifications discrètes en bas à droite à la place des messages sous le titre, et barre de chargement pendant les lectures.
- États vides explicatifs avec un bouton d’action, fiche projet en tableau (icônes, type, taille), page Paramètres en cartes.

### Nouveautés
- Écran de chargement au démarrage, avec le logo, le nom du logiciel et une barre de progression.
- Les projets récents du tableau de bord sont cliquables et ouvrent directement le projet.
- Nouvelle barre de recherche (Ctrl+K), plus lisible.
- Collections : filtre par type (Modèles 3D, Produits, Fournisseurs) et colonne « Type » dans le tableau.
- Visualiseur 3D accessible depuis le menu latéral.
- Journal des modifications accessible depuis Paramètres.
- Les PDF s’ouvrent dans une fenêtre aux couleurs du logiciel (pages, zoom, ajustement à la largeur).
- Nouveau visualiseur 3D intégré (STL et OBJ) : rotation, zoom, déplacement, mode solide ou filaire,
  couleur au choix et analyse indicative des parois fines.

- Création de client : recherche d’entreprise sur Internet pendant la saisie du nom (SIRET et adresse repris
  automatiquement), suggestions d’adresse, code client généré automatiquement (initiales, puis AL2, AL3… en cas de doublon) et dossier au format `NOM_CLIENT`.
- Import de fichier depuis la racine d’un projet : choix du dossier de destination (proposé selon le type de fichier) ; depuis un dossier, le fichier y est importé directement.
- Import de fichier : proposition de renommage `nom__RÉFÉRENCE-PROJET.ext` (modifiable), ou conservation du nom d’origine.
- Projets et Clients : le menu d’actions « ⋯ » (ouvrir, modifier, renommer, déplacer, corbeille) est sur chaque ligne
  de la liste ; dans un projet ou un client déjà ouvert il ne reste que « Modifier la fiche ».
- Fichiers d’un projet : action « Ouvrir avec… » (choix de l’application Windows) dans le menu « ⋯ ».
- Aperçu PDF : bouton « Imprimer… » qui ouvre la boîte d’impression de Windows (imprimante, propriétés, exemplaires, pages) ; la page est centrée dans la fenêtre.
- Page Projets : bouton « Créer » ; colonnes des tableaux Projets et Clients alignées sur toutes les lignes.
- Fiche client : bouton « Nouveau projet » (le client est déjà choisi).
- Clients : le code client est attribué automatiquement, affiché en direct dans la fenêtre de création, puis dans une
  colonne « Code » de la liste ; ajout de l’e-mail et du portable (fiche, création, recherche).
- Noms lisibles : « GUY_LALLEMAND » s’affiche « Guy Lallemand », « MPO_FRANCE » « MPO France » (les dossiers ne changent pas).
- Filaments : plus de clic sur la ligne, la modification est dans le menu « ⋯ ».

### Améliorations
- Projets, Clients, Collections, Filaments et Imprimantes s’affichent en tableau compact.
- Les fenêtres de saisie s’ouvrent au centre du logiciel.
- Chaque champ des fenêtres Imprimante et Filament indique son unité (€, h, W, €/kg…).
- Imprimantes : le volume d’impression est grisé pour l’instant et l’option « Imprimante active » est retirée.

### Corrections
- Création d’un client ou d’un projet : plus d’erreur « accès refusé » sur le dossier temporaire (la synchronisation
  Nextcloud retenait brièvement le dossier). Le renommage est réessayé quelques secondes, et l’interface ne se fige plus.
- Création de projet depuis une fiche client : plus d’erreur « le thread appelant ne peut pas accéder à cet objet »
  (même défaut corrigé pour le renommage, les dossiers, les collections et les fiches projet/client).
- Depuis une fiche client, ouvrir un projet affiche bien le projet (la page ne restait plus sur le contact),
  et « Retour » ramène à la fiche client. Les boutons « Créer » et « Actualiser » de la liste des clients ne
  s’affichent plus dans une fiche.
- Le logiciel ne plantait plus au démarrage (onglet Estimations).
- La création d’un projet depuis le tableau de bord ne plante plus.

### Retiré
- L’ancien moteur d’interface WPF a été entièrement supprimé : plus aucune fenêtre de l’ancien logiciel ne s’ouvre.
- « Classer un fichier » dans Paramètres (le classement se fait depuis les projets).

## 7 – 11 octobre 2026

- Refonte complète de l’interface sous Avalonia et .NET 10.
- Gestion des clients, projets, collections, filaments, imprimantes et estimations.
- Corbeille réversible, aperçu des images, documents et modèles 3D.
