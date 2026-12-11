# Messagerie et liens entre pages — plan de correction

État au 11 décembre 2026, après la v1.9.0. Né de l’audit du même jour : mails « invisibles »,
travail perdu en changeant de page, pièces jointes sans aperçu, pages qui ne se parlent pas.

Règles pour tous les lots : réutiliser ce qui existe (vignettes, visionneuse, brouillons IMAP),
tester dans une instance isolée (`MS3DPRINT_DATA_DIR`), ne jamais toucher aux vraies boîtes
pendant les essais, développer en local et publier par lots (pas de release à chaque lot).

---

## Lot 0 — Mails entre ses propres boîtes (fait, à livrer)

- `MailCenter.Group` jetait un mail dont expéditeur et destinataires sont tous à nous
  (formulaire du site contact@ → contact@, transfert IONOS → Gmail, note à soi).
  Corrigé : le mail reste, rattaché à son expéditeur.
- Test : `MailCenterTests.MessagesBetweenOwnBoxesAreShown`.
- Reste : vérifier dans l’app que « [MS3DPRINT] Jeton Instagram expiré » et le résumé
  « Demandes » apparaissent (vue « Autres », car automatiques).

## Lot 1 — Rédaction qui ne se perd plus (fait le 11 décembre, non publié)

Problème : la fenêtre « Nouveau message » vit dans `Discussions.razor` (≈ 50 usages de
`newTo/newSubject/newBody/newFiles/composing…`). Quitter la page demande « Quitter sans
envoyer ? » et tout est perdu. La réponse sous un fil est déjà gardée (`Replies` statique).

1. **État partagé** — `Ui/Services/ComposeState.cs` (singleton, enregistré dans
   `MainWindow.cs` comme les autres) : De, À, Cc, Objet, texte, pièces jointes, brouillon
   IMAP, parent, taille (normale / réduite / agrandie), ouvert ou non. Événement `Changed`.
2. **Fenêtre flottante** — sortir le bloc `<section>` de rédaction (lignes ≈ 160-200) et les
   méthodes `Send(null)`, `SaveDraft(null)`, `SizeCompose`, `CloseCompose`, `ComposeKey`,
   `Attach` dans `Components/Mail/ComposeWindow.razor`, posé une fois dans `Layout/Shell.razor`
   à côté de `<Toasts>`. Elle reste ouverte ou réduite en bas d’écran sur toutes les pages.
3. **Discussions l’utilise** — « Écrire », « Transférer », « Reprendre un brouillon » remplissent
   `ComposeState` au lieu des champs locaux. Retirer la garde `BeforeNavigate` pour le nouveau
   message (elle ne sert plus) ; la garder seulement à la fermeture de l’application.
4. **Sauvegarde automatique** — 30 s après la dernière frappe, `MailCenter.SaveDraftAsync`
   (existe) ; le brouillon IMAP remplace le précédent. Indication discrète « Brouillon
   enregistré à 10:42 ». Un plantage ne perd plus rien.
5. **Tests** (bUnit, `MS3DPRINT.Manager.Ui.Tests`) : texte tapé → navigation vers Projets →
   retour : texte et pièces jointes intacts ; envoi vide l’état ; fenêtre réduite visible sur
   une autre page.

Fait : `ComposeState` (Platform), `Components/Mail/ComposeWindow.razor` dans `Shell.razor`,
`TemplateMenu` et `AttachmentList` partagés avec la réponse, `MailLinks` (client, demande, projets,
variables), tests `ComposeWindowTests`. Reste : essai réel dans l’app (sauvegarde automatique
sur une vraie boîte), la garde à la fermeture de l’application n’a pas été ajoutée (le brouillon
automatique la remplace).

Point d’attention : la liste d’adresses (`datalist`) et les modèles (`Writing`) viennent de
`MailCenter` : les lire depuis le service, pas depuis la page.

## Lot 2 — Aperçu des pièces jointes (fait le 11 décembre, non publié)

Fait : `Components/Mail/AttachmentList.razor` (réponse et nouveau message) — vignette image ou 3D,
icône sinon, poids, total, alerte au-delà de 20 Mo, clic → `FileOpener`. Pas fait : première page
des PDF, pièces jointes reçues en vignettes (point 4), à reprendre si utile.

Problème : `Attachments(...)` (`Discussions.razor` ≈ l. 968) n’affiche qu’une étiquette avec le nom.

1. Remplacer l’étiquette par une **vignette** de 64 px :
   - image (jpg, png, webp) : l’image elle-même ;
   - 3D (stl, 3mf, obj) : `ModelThumbnailFiles.GetAsync`, servi par `WebResources` comme dans
     `FileBrowser.razor` (l. 247) — extraire ce petit fournisseur pour ne pas le copier ;
   - PDF et autres : icône du type (`PreviewFileSupport.GetKind`) — première page du PDF
     plus tard si utile.
2. Sous la vignette : nom raccourci et taille ; **total** des pièces jointes affiché, avertissement
   au-delà de 20 Mo (limite courante des serveurs ; à confirmer pour IONOS).
3. Clic sur la vignette : `FilePreview` (image / PDF) ou la visionneuse 3D, déjà existants.
4. Même composant pour la réponse sous un fil, la fenêtre flottante du lot 1 et les pièces
   jointes **reçues** dans un mail lu.
5. Test : une image, un STL et un PDF joints → trois vignettes, total correct, retrait OK.

## Lot 3 — Fiche client complète (priorité 3, maquette d’abord)

> Fait le 11 décembre 2026 : maquette `docs/maquettes/2026-12-11-fiche-client.html` validée, puis codée. Les rendez-vous Google ne sont rattachés à aucun client : la colonne de droite montre les échéances des projets du client. Discussions s’ouvre sur la conversation avec le paramètre `message=` qui existait déjà.

Problème : `Clients.razor` ne connaît ni `MailCenter`, ni `QuoteInbox`, ni les devis.

1. **Maquette** (avant tout code, à valider) : en-tête client, puis onglets ou colonnes
   Discussions récentes · Demandes · Devis · Projets · Tâches · Rendez-vous.
2. Lien client ↔ mails par l’adresse (`PrimaryContact.Email` et adresses déjà vues dans les
   demandes) ; rien de nouveau à stocker.
3. Chaque élément ouvre sa page au bon endroit (`demandes?ref=`, `projets?projet=`,
   `estimations?devis=`, `discussions` sur la conversation — paramètre à ajouter).

## Lot 4 — « Écrire au client » partout

Bouton sur Projet, Devis, Tâche, Rendez-vous : ouvre la fenêtre flottante du lot 1 avec
destinataire, référence `[P-…]` / `[D-…]` dans l’objet et, pour un devis, son PDF joint.
Dépend du lot 1. Tests : chaque bouton remplit `ComposeState` comme attendu.

## Lot 5 — Un mail devient une action

Depuis un mail : « Créer une tâche », « Ajouter au calendrier » (date proposée si le texte en
contient une), « Faire un devis » (client et pièces jointes repris). Prolonge ce qui existe :
« Créer une demande », « Copier les pièces jointes dans le projet ».

## Lot 6 — Le reste de l’audit (à trier plus tard)

- **Accueil « À faire aujourd’hui »** : mails sans réponse, demandes à relancer, tâches dues ;
  remplace le résumé envoyé par mail à soi-même.
- **Recherche globale** étendue aux mails, demandes et devis (`GlobalSearchResultKind` ne
  connaît que Client, Project, File).
- **Bandeau de contexte** sur un mail : statut du projet en cours, dernier devis et montant.
- **Pages qui gardent leur état** (filtre, sélection, défilement) au retour.
- **Ouvrir une page dans une nouvelle fenêtre** (comme `fenetre/surveillance`).
- **Envoi différé** : en attente du choix du lieu d’envoi (box Nextcloud ou PC).

## Ordre et livraison

| Lot | Taille | Dépend de | Livraison |
|---|---|---|---|
| 0 | fait | — | avec le lot 1 |
| 1 | moyen | — | version 1.10 |
| 2 | petit | (1 conseillé) | version 1.10 |
| 3 | gros | maquette validée | version suivante |
| 4 | petit | 1 | avec le lot 3 |
| 5 | moyen | 1 | à décider |
| 6 | variable | — | à trier |

Vérification de chaque lot : tests verts, puis parcours réel dans une instance isolée
(rédiger → aller sur Projets → revenir → envoyer à une adresse de test).
