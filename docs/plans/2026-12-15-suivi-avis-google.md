# Suivi des avis Google — 15 décembre 2026

Décidé avec l’utilisateur : un client ne laisse qu’un avis Google, donc l’état vit **sur la fiche client** ; le projet passé en « Terminé » (= livré) ne fait que déclencher la proposition. PC et Compagnon.

## Données

- `ClientProfile.Review` (`ClientReview?`), omis du JSON quand vide : une fiche sans suivi s’écrit exactement comme avant, donc les empreintes du journal mobile ne changent pas.
- `ClientReview(State, At, ProjectId, Reminded)` ; `State` = `Asked` (demandé), `Left` (avis laissé), `Declined` (ne pas demander). `null` = jamais demandé.
- Règles dans `Core/Clients/ReviewFollowUp.cs` :
  - **À demander** : jamais demandé et un projet terminé depuis moins de 30 jours (date = `UpdatedAt` du projet : il n’y a pas de date de livraison). Les anciens clients ne remontent pas tous d’un coup.
  - **À relancer** : demandé il y a 15 jours ou plus, sans avis, pas encore relancé. Une seule relance.

## PC

- Clients : filtre « Avis » (Tous, À demander, À relancer, Demandés, Laissés, Ne pas demander), pastille d’état dans la liste.
- Fiche client : bloc « Avis Google » dans la colonne de droite, avec Demander (mail du modèle), Marquer demandé, Avis laissé ✓, Ne pas demander, Relancer.
- Accueil, « Maintenant » : « Demander un avis à N clients » / « Relancer N avis » (rang des fiches à compléter). Pas de nouvelle case : la disposition enregistrée de l’accueil reste valable.
- Envoi d’un mail depuis l’appli : s’il contient le lien d’avis réglé et part vers l’adresse d’un client jamais sollicité, le client passe à « demandé ».

## Compagnon

- Fiche client : même bloc, « Demander » ouvre le SMS (ou le mail) avec le lien ; le lien d’avis est gardé sur le téléphone (fichier privé `lien-avis`), demandé la première fois.
- Liste Clients : groupe « Avis à demander / à relancer » en tête quand la recherche est vide.
- Journée : bouton « N avis à demander » vers la liste Clients.

## Risque

Un Compagnon plus ancien qui modifie la fiche d’un client suivi produit un conflit (proposition gardée), pas une perte. Publier PC et Compagnon ensemble.
