# Refonte de la page Demandes — spécification

Atelier mené le 17 décembre 2026 (feature-forge). Base de départ : la page Demandes actuelle avec ses changements non commités (barre d'étapes, retour en arrière, motifs de perte, onglets Demande / Suivi).

## 1. Vue d'ensemble et valeur

**Pour qui :** le gérant de l'atelier, qui reçoit 5 à 20 demandes de devis par semaine (site ms3dprint.fr et demandes saisies à la main : téléphone, e-mail, WhatsApp, SMS, salon, autre).

**Problèmes constatés :**
- on ne sait pas quoi traiter en premier ;
- il faut trop de clics ;
- des relances sont oubliées ;
- les étapes sont floues.

**Priorité :** une vue claire du pipeline, qui montre où en est chaque demande. Les montants ne sont pas affichés pour l'instant (décision du 17/12/2026).

**Ce que la refonte change :**
1. Trois étapes visibles au lieu de cinq : **À traiter → Devis envoyé → Gagnée**, plus Perdue et Spam. Les 7 codes restent inchangés pour le site.
2. Deux vues du pipeline au choix, **Colonnes** et **Liste**, sans montants.
3. La fiche s'ouvre dans un **panneau à droite** : le pipeline reste visible.
4. Les **relances suivent un calendrier** fixe : J+3, J+7, puis l'app propose « Perdue · Sans réponse du client ». Le mail de relance arrive pré-rempli.
5. La **source** de chaque demande est visible, et on peut filtrer dessus.

## 2. Modèle des étapes (métier)

| Étape affichée | Codes regroupés (inchangés, connus du site) | Marqueur dans l'étape |
|---|---|---|
| À traiter | `nouveau`, `infos_demandees`, `a_chiffrer` | « En attente du client » si `infos_demandees` ; « À chiffrer » si `a_chiffrer` |
| Devis envoyé | `devis_envoye` | Rang de la relance (1re, 2e, à clôturer) |
| Gagnée | `gagne` | Projet lié |
| Perdue | `perdu` | Motif (libellés pros déjà en place) |
| Spam | `spam` | — |

Les étapes Perdue et Spam ne s'affichent pas en colonne : on les retrouve par les filtres.

## 3. Exigences fonctionnelles (EARS)

### Étapes
- **E1.** L'app affiche les étapes À traiter, Devis envoyé et Gagnée. Elle n'écrit jamais d'autre code que les 7 codes existants, ni vers le site ni dans le fichier local.
- **E2.** Quand une demande est dans « À traiter », l'app affiche son marqueur de sous-état (« Nouvelle », « En attente du client » ou « À chiffrer »). Le marqueur se change depuis la fiche sans quitter l'étape.
- **E3.** Quand l'utilisateur fait passer une demande à « Devis envoyé », l'app fixe la première relance à J+3. Le champ montant facultatif qui existe déjà dans le panneau d'étape reste, mais le pipeline ne l'affiche pas.
- **E4.** Quand l'utilisateur fait revenir une demande à une étape précédente, l'app l'accepte. La règle actuelle reste : un retour à l'étape connue du site annule le changement en attente.
- **E5.** Après chaque changement d'étape, l'app propose « Annuler » pendant quelques secondes. Ce comportement existe déjà et reste.

### Bandeau « Aujourd'hui »
- **A1.** En haut de la page, dans les deux vues, l'app affiche ce qui est à faire aujourd'hui : relances dues, nouvelles demandes à répondre, demandes à chiffrer, devis à clôturer. Chaque compteur filtre la vue, et un compteur à zéro est masqué.
- **A2.** Le bouton « Commencer » ouvre la demande la plus urgente : d'abord les relances en retard, puis les devis à clôturer, puis les nouvelles demandes les plus anciennes.
- **A3.** Le filtre de source est un menu unique (« Source : toutes ▾ »), placé dans ce bandeau.

### Vue Colonnes
- **C1.** En vue Colonnes, l'app affiche une colonne par étape (À traiter, Devis envoyé, Gagnée ce mois). Chaque colonne indique son nombre de demandes.
- **C2.** Quand l'utilisateur glisse une carte vers une autre colonne, l'app change l'étape comme le ferait le menu « Passer à », y compris la demande de motif ou de projet quand elle est nécessaire.
- **C3.** Chaque carte affiche le nom du client, la description courte, l'âge ou l'échéance et la source.
- **C5.** Dans la colonne « À traiter », les cartes sont rangées en sous-groupes (Nouvelles à répondre, À chiffrer, En attente du client). Dans chaque sous-groupe, les plus récentes sont en haut.
- **C6.** Quand la fiche est ouverte, la colonne « Gagnées ce mois » se replie en une bande verticale qui garde son nombre de demandes.
- **C7.** Une carte qui demande une action aujourd'hui porte un filet orange à gauche. Ses actions s'ouvrent par « ⋯ » (visible au survol ou au focus) ou par clic droit.
- **C4.** On peut aussi changer l'étape d'une carte au clavier, par le menu « ⋯ » ou le clic droit, sans glisser.

### Vue Liste
- **L1.** En vue Liste, les demandes sont groupées par étape. Chaque groupe a un en-tête qui reste visible au défilement, avec son nombre de demandes et ses alertes.
- **L3.** Quand la fiche est ouverte, chaque ligne de la liste se réduit au nom, à la référence et à l'état.
- **L2.** L'app retient le choix entre Colonnes et Liste d'une ouverture à l'autre.

### Tri et priorité
- **T1.** Dans « À traiter », les demandes les plus récentes sont en haut.
- **T2.** Quand une relance est due aujourd'hui ou en retard, la demande porte un repère « À relancer » bien visible, quel que soit le tri.
- **T3.** Quand une demande a épuisé ses relances (J+7 après la 2e), elle remonte en tête de « Devis envoyé » avec un bouton « Classer perdue ».

### Fiche en panneau
- **F1.** Quand l'utilisateur ouvre une demande, l'app affiche sa fiche dans un panneau à droite, et le pipeline reste visible à gauche.
- **F2.** Quand l'utilisateur ouvre une autre demande alors que la fiche a des changements non enregistrés, l'app le prévient. Cet avertissement existe déjà et reste.
- **F3.** Échap ou le bouton Fermer referme le panneau.
- **F4.** Sous 1100 px de large environ, le panneau recouvre le pipeline au lieu de le pousser.
- **F5.** La fiche garde son contenu actuel : barre d'étapes, prochaine action, onglets Demande / Suivi, Contact, Client, Projet et Offre.

### Relances
- **R1.** Quand une demande passe à « Devis envoyé » ou « En attente du client », l'app fixe la prochaine relance à J+3.
- **R2.** Quand une relance est faite, l'app fixe la suivante à J+7. Après la 2e relance, elle fixe « Clôturer sans réponse » à J+7. La date de validité du devis reste une borne, comme aujourd'hui.
- **R3.** Quand l'utilisateur clique « Relancer », l'app ouvre le rédacteur de la messagerie avec le texte de relance de l'étape. Si la demande a déjà un fil de mails, le rédacteur répond dans ce fil.
- **R4.** Quand un mail part au client dans le fil d'une demande « Devis envoyé » ou « En attente du client », l'app enregistre « Relance faite » et passe à l'échéance suivante. Cela vaut pour tout mail du fil, pas seulement celui du bouton Relancer. Si l'envoi échoue ou est abandonné, elle n'enregistre rien.
- **R5.** L'app ne classe jamais une demande « Perdue » toute seule. Elle propose « Classer perdue · Sans réponse du client », et c'est l'utilisateur qui confirme d'un clic.
- **R6.** Le bouton « Relance faite » (relance passée par téléphone ou autre) reste disponible.

### Sources
- **S1.** Chaque demande montre sa source dans la liste et sur sa carte : Site, Téléphone, E-mail, WhatsApp, SMS, Salon ou Autre.
- **S2.** On peut filtrer par source. Le bilan affiche la répartition des demandes reçues par source.

## 4. Exigences non fonctionnelles

- **Performance :** le changement de vue et l'ouverture du panneau prennent moins de 150 ms, avec 200 demandes. La mesure se fait sur l'instance isolée, par CDP.
- **Hauteur :** la page tient dans la hauteur de la fenêtre (100vh). Chaque colonne et le panneau défilent séparément ; rien n'est coupé à 1280×720.
- **Accessibilité :** tout ce qui se fait en glissant se fait aussi au clavier ou par menu. Les colonnes sont des listes annoncées (nom, nombre). Le panneau est une région nommée et le focus y entre à l'ouverture. Le contraste respecte AA, en thème clair et en thème sombre.
- **Données :**
  - Les intentions hors ligne et les propositions en conflit sont conservées.
  - Un changement venu du site garde la logique Pending et StageVersion, et le verrou en cas de modification venue d'ailleurs.
  - Aucune migration de données.
- **Sécurité :**
  - Les mails partent seulement par la messagerie intégrée, sur l'action de l'utilisateur, et jamais tout seuls.
  - Le contenu du client (texte, nom de fichier) reste échappé à l'affichage, comme dans le rendu Blazor actuel.
- **Style :** style atelier épuré, aéré, avec des animations sobres qui ralentissent quand le système le demande (prefers-reduced-motion).

## 5. Critères d'acceptation

1. **Étapes regroupées.** *Étant donné* une demande `infos_demandees`, *quand* on ouvre la vue Colonnes, *alors* elle est dans « À traiter » avec le marqueur « En attente du client », et son code reste `infos_demandees`.
2. **Glisser vers Devis.** *Étant donné* une carte dans « À traiter », *quand* on la glisse dans « Devis envoyé », *alors* la demande passe dans « Devis envoyé » et la relance est fixée à J+3.
3. **Retour en arrière.** *Étant donné* une demande passée par erreur à « Devis envoyé », *quand* on la remet dans « À traiter », *alors* l'étape revient et le changement en attente est abandonné (cas d'une demande du site).
4. **Relance par mail.** *Étant donné* une relance due aujourd'hui, *quand* on clique « Relancer » puis qu'on envoie le mail, *alors* la relance est notée et la suivante passe à J+7. Si on ferme le rédacteur sans envoyer, rien n'est noté.
5. **Perdue proposée.** *Étant donné* une demande dont la 2e relance date de plus de 7 jours, *quand* on ouvre la page, *alors* elle est en tête de « Devis envoyé » avec « Classer perdue » et n'est pas classée sans clic.
6. **Panneau.** *Étant donné* la vue Liste, *quand* on clique une demande, *alors* sa fiche s'ouvre à droite, la liste reste visible et Échap referme le panneau.
7. **Préférence de vue.** *Étant donné* le choix Colonnes, *quand* on rouvre l'app, *alors* la page s'ouvre en Colonnes.
8. **Source.** *Étant donné* le filtre de source « Téléphone », *quand* on l'active, *alors* seules les demandes saisies avec la source Téléphone restent.
9. **Clavier.** *Étant donné* une carte qui a le focus, *quand* on ouvre « ⋯ » puis « Passer à → Devis envoyé », *alors* le résultat est le même qu'en glissant.

## 6. Gestion des erreurs

| Situation | Comportement |
|---|---|
| Site injoignable au changement d'étape | Le changement reste « En attente d'envoi » sur le PC (comme aujourd'hui) et l'étape affichée suit le changement local. |
| Demande modifiée ailleurs pendant l'édition (StageVersion) | Glisser et menus bloqués sur cette demande, message « Demande modifiée ailleurs, rechargez ». |
| Glisser lâché hors colonne | La carte revient à sa place ; rien ne change. |
| Glisser vers Gagnée sans projet | Le panneau Step s'ouvre (création ou lien du projet) ; si on annule, la carte revient. |
| Aucune boîte mail configurée | « Relancer » est remplacé par « Relance faite » et un lien vers les réglages de la messagerie. |
| Échec d'envoi du mail | Aucune relance notée ; l'erreur de la messagerie s'affiche. |

## 7. Liste d'implémentation

- [ ] Core : fonction qui regroupe les codes en étapes affichées et calcule le marqueur. Tests unitaires sur les 7 codes.
- [ ] Core : calendrier des relances J+3 / J+7 / clôture, en reprenant `NextReminder`. Tests aux bornes (validité du devis, relance en retard).
- [ ] UI : bascule Colonnes / Liste, mémorisée dans les préférences d'interface.
- [ ] UI : vue Colonnes. Cartes, compteurs, glisser-déposer (HTML5 drag and drop et un équivalent clavier ou menu), défilement par colonne.
- [ ] UI : vue Liste avec le bandeau de compteurs cliquables (il remplace les puces actuelles).
- [ ] UI : la fiche passe dans un panneau à droite (au lieu de la pleine page). Garder `Locked`, l'avertissement de changements non enregistrés et l'Annuler.
- [ ] UI : barre d'étapes de la fiche ramenée à 3 étapes, plus le sélecteur de marqueur dans « À traiter ».
- [ ] Relances :
  - [ ] « Relancer » ouvre le rédacteur pré-rempli (Compose existe) ;
  - [ ] l'envoi d'un mail lié à la demande enregistre la relance : vérifier comment la messagerie signale un envoi lié à une référence ;
  - [ ] bouton « Classer perdue » sur les relances épuisées.
- [ ] Source : visible sur les lignes et les cartes, filtre par source, répartition dans le bilan.
- [ ] Tests bUnit : critères d'acceptation 1 à 9. Les tests existants de Demandes sont à mettre à jour (étapes renommées, panneau).
- [ ] Vérification sur l'instance isolée (MS3DPRINT_DATA_DIR) : 1280×720 et 1920×1080, thèmes clair et sombre, mesure CDP des 150 ms.
- [ ] CHANGELOG et ligne dans REPRISE_CLAUDE seulement au moment d'une release demandée.

## Hors périmètre

- Changer les codes d'étape côté site.
- Le classement automatique en Perdue.
- L'envoi de mails sans relecture.
- L'affichage des montants et des totaux dans le pipeline (peut-être plus tard).
- Le rappel des relances sur l'Accueil (non retenu dans l'atelier).
