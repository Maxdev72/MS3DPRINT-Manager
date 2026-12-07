# Reprise du développement

Lire d’abord `AGENTS.md`, puis `docs/REPRISE_CLAUDE.md` : ce sont les contraintes du projet et le point de reprise de l’atelier mobile autonome.

Le PC livré est Blazor Hybrid (`src/MS3DPRINT.Manager.Windows.Blazor` + `src/MS3DPRINT.Manager.Ui`). L’APK est Avalonia Android (`src/MS3DPRINT.Manager.Android`). Les anciens projets Desktop/Windows.App/Linux ne sont plus les applications livrées ; ils servent encore à certains tests.

Préserver les données de l’atelier, les intentions hors ligne et les propositions en conflit. Utiliser des ateliers temporaires et l’émulateur isolé pour les tests. Ne pas demander ni enregistrer les mots de passe Nextcloud dans le dépôt ou le chat.

La publication des sources sur la branche de développement a été demandée le 7 décembre 2026 pour cette reprise. Les mentions « aucun commit/push » dans les anciens plans décrivent leurs livraisons locales ; elles ne contredisent pas cette publication ultérieure. Une fusion, un tag de version, une release ou une installation sur le téléphone réel demandent leur propre instruction utilisateur.
