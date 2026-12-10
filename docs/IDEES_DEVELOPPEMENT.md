# Idées et décisions de développement

Point fait avec l'utilisateur le 7 décembre 2026. Rien ici n'est encore livré : chaque chantier sera discuté avant d'être codé.

## Principe directeur

Retrouver simplement ses données sur PC et sur mobile, avec une copie locale sur le PC pour travailler facilement avec les fichiers.

## Décisions prises

1. **Un seul stockage : Nextcloud sur la box (cloud.ms3dprint.fr).**
   - PC : copie locale complète du dossier de l'atelier, synchronisée par le client Nextcloud officiel.
   - Téléphone : connexion directe au dossier de l'atelier, copie hors ligne, envoi au retour du réseau.
   - Le serveur VPS (ms3dforge.fr) est mis de côté pour l'application : rien n'est effacé, ses accès seront retirés du PC et du téléphone.
   - Point d'attention : tout repose sur la box ; prévoir une sauvegarde régulière du Nextcloud (côté utilisateur).
2. **Oublier l'ancienne architecture du téléphone** (relais par snapshot du PC, dossier d'échange, file d'envoi, atelier serveur séparé, Activité).
3. **Comptabilité dans Indy** : Achats et Recettes restent mis de côté sur PC et téléphone.
4. **Surveillance des imprimantes retirée du téléphone** pour l'instant (elle dépendait de l'ancien relais).

## Idées à discuter avant de coder

### Téléphone recentré
- Barre du bas : **Projets · Tâches · Clients · Documents** ; Réglages par l'icône en haut.
- Brouillon déjà écrit (non commité, version 1.7) : ancienne architecture retirée, Réglages affichant serveur, compte, dossier, état de la synchro, avec *Synchroniser*, *Changer d'atelier ou de compte*, *Se déconnecter*. Correction incluse : « Recommencer » dans l'assistant de connexion faisait planter l'écran.

### Connexion Nextcloud en 2 gestes
- Bouton unique « Se connecter à cloud.ms3dprint.fr » (adresse préremplie).
- Validation dans le navigateur (« Autoriser »).
- Dossier de l'atelier trouvé automatiquement (celui qui contient `01_CLIENTS`) ; choix demandé seulement s'il y en a plusieurs ou aucun.
- Saisie WebDAV gardée cachée pour le dépannage.

### Mises à jour du téléphone comme sur le PC
- Une seule Release GitHub par version, avec l'installateur Windows et l'APK.
- Comportement voulu identique au PC : bandeau « Nouvelle version disponible » → *Mettre à jour* → téléchargement, installation, relance ; données et connexion conservées.
- Première fois : Android demande d'autoriser l'installation depuis le Compagnon et de confirmer. Ensuite, sur Android 12+, viser une mise à jour sans question (à vérifier sur l'émulateur).
- Prérequis : une vraie clé de signature de l'APK, sauvegardée par l'utilisateur et rangée dans les secrets GitHub ; une dernière réinstallation manuelle au changement de clé.

### Surveillance et alertes d'impression (mis de côté pour le téléphone, 7 décembre 2026)
- Besoin exprimé : surveiller les impressions à distance ; les notifications de Bambu Handy n'arrivent pas toujours.
- Le PC n'est pas toujours allumé : il ne peut pas servir de relais.
- Piste retenue pour plus tard : un petit relais MS3DPRINT dans une VM de la Freebox Delta (toujours allumée, sur le réseau des imprimantes, à côté du Nextcloud). Lecture seule en mode normal (Handy conservé, pas de Mode développeur) ; l'état est déposé dans Nextcloud.
- Alertes voulues : impression terminée, erreur ou pause, bientôt finie, imprimante injoignable.
- Canal d'alerte non tranché : Firebase dans le Compagnon (recommandé), connexion permanente au relais, ou appli ntfy séparée.

### Mail intégré et refonte de la page Demandes (à réfléchir plus tard)
- L'utilisateur veut gérer ses mails depuis le logiciel, **en lien avec la page Demandes**.
- Piste proposée, non tranchée : le fil de mails dans chaque demande (puis dans le projet) avec [Répondre], et une zone « À trier » pour les mails non rattachés (rattacher, ou créer une demande). Autre piste : une boîte mail complète reliée aux demandes (lourde).
- Comptes évoqués le 3 décembre : IONOS (ms3dprint.fr) et Gmail perso.
- La page Demandes du PC mérite une refonte ; à concevoir avec le mail. Exigence de l'utilisateur : « ça doit devenir beaucoup plus pratique ! »
- **Base retenue (7 décembre 2026) : une demande peut venir de n'importe quel canal**, garde sa source (Site, Mail, WhatsApp, SMS, Téléphone, Autre) et suit ensuite le même parcours (étapes, relances, devis, projet) :
  - Site : automatique (existant) ;
  - Mail : depuis « À trier » du mail intégré, bouton « Créer une demande » prérempli ;
  - WhatsApp / SMS : partage Android du message ou d'une capture vers le Compagnon → « Nouvelle demande » préremplie (pas d'API fiable et gratuite pour les lire automatiquement) ;
  - Appel, salon, bouche-à-oreille : bouton « Nouvelle demande » sur le PC et le téléphone.
  - Les demandes hors site sont rangées dans le dossier de l'atelier (Nextcloud), visibles sur PC et téléphone ; celles du site restent synchronisées avec le site.
  - L'onglet Demandes du téléphone fait partie de cette refonte.
- Existant : les demandes viennent du formulaire de ms3dprint.fr (API du site, jeton) ; le PC lit déjà la boîte mail pour rattacher les réponses.
- **Fait le 9 décembre 2026 (lot 1, PC)** : page Demandes refaite (liste « À traiter » puis par étape, fiche avec prochaine action et fil des échanges, réglages dans Paramètres › Connexions) ; « Nouvelle demande » avec source, et « Créer une demande » depuis un e-mail à trier. Stockage : `.ms3dprint-manager/demandes/D-AAMM-NNN.json` dans l'atelier ; les demandes du site restent dans l'état privé chiffré du PC.
- **Fait le 9 décembre 2026 (lot 2, Compagnon)** : 6e onglet Demandes, « Nouvelle demande » sur place, partage Android (texte) vers une nouvelle demande. Le PC recopie toutes les demandes (site compris) dans `.ms3dprint-manager/demandes/`. Le téléphone crée ses demandes directement (`D-AAMM-T001`, suffixe T pour ne jamais croiser les numéros du PC) et dépose ses changements d'étape/notes dans `demandes/intentions/` ; le PC les applique à sa synchro (toutes les 5 min) puis les efface. « Gagnée » reste sur le PC (création du client et du projet). Limite connue : deux téléphones créant une demande le même mois peuvent viser le même numéro T ; la seconde reste alors en attente avec une erreur.
- **Fait le 9 décembre 2026 (mail complet)** : page « Discussions » sur le PC ; IONOS et Gmail (mot de passe d'application) ; conversations par correspondant ; lu / non lu, archiver, corbeille, pièces jointes, « Créer une demande ». Copie locale chiffrée hors de l'atelier.
- **Fait le 10 décembre 2026** : compteur et alertes des nouveaux messages, tri Principales / Autres, signature et modèles (relance, commande prête, avis), brouillon protégé, copie locale limitée à un an.
