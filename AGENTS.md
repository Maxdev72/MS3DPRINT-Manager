# Instructions persistantes — MS3DPRINT Manager

## Nom et remplacement de l’exécutable

*Remplacé depuis le 12 novembre 2026 par la section « Installeur et mise à jour » ci-dessous ; conservé pour l’historique.*

Préférence explicite de l’utilisateur, enregistrée le 7 octobre 2026 :

- Le nom de livraison est toujours `MS3DPRINT Manager.exe`.
- À chaque compilation destinée à l’utilisateur, remplacer la version précédente
  dans le dossier de livraison, au lieu d’ajouter une nouvelle variante.
- Le dossier de livraison ne doit contenir qu’un seul exécutable de l’application.
  Ne pas livrer de noms comportant `Material`, `v2`, `v3`, une date ou un numéro.
- La publication .NET produit en interne `MS3DPRINT.Manager.Windows.App.exe` dans
  `outputs/MS3DPRINT-Manager/`. Copier cette publication sous le nom de livraison
  `MS3DPRINT Manager.exe` dans le dossier parent de ce dépôt (`sources/`).
- Vérifier que les empreintes SHA256 du binaire publié et du binaire livré sont
  identiques avant d’annoncer la livraison.
- Si une sauvegarde de l’ancienne version est utile, la conserver uniquement
  dans `outputs/backups/`, jamais comme second exécutable dans le dossier livré.
- Conserver les dossiers `data`, les métadonnées `.ms3dprint-manager` et les
  documents de l’utilisateur pendant le remplacement.
- Ne pas lancer une instance supplémentaire à chaque livraison sans demande.
  Si un fichier est verrouillé, demander la fermeture normale du logiciel ;
  ne pas forcer l’arrêt au risque de perdre des modifications.

## Installeur et mise à jour silencieuse (12 novembre 2026)

Demande explicite : le logiciel Windows s'installe (Setup.exe) et se met à jour
seul après accord de l'utilisateur (une question à chaque nouvelle version, plus de mise à jour silencieuse). Cela remplace la livraison d'un exe portable.

- Livrable Windows : `outputs/velopack/MS3DPRINTManager-win-Setup.exe`, produit par
  le workflow `.github/workflows/release-windows.yml` au push d'un tag `vX.Y.Z` (les tests doivent réussir avant la publication),
  ou en local par `scripts/publish-windows-installer.ps1 -Version X.Y.Z` (Velopack, `vpk`).
- Les mises à jour sont les fichiers de `outputs/velopack` publiés dans une release
  GitHub `vX.Y.Z` de `Maxdev72/MS3DPRINT-Manager` ; publier demande l'accord de l'utilisateur.
- Incrémenter la version à chaque livraison. L'application installée télécharge
  après accord (`Dialogs.ConfirmUpdate`, composant `UpdateWatcher`), installe et redémarre (`Windows.Blazor/Program.cs` et `UpdateWatcher.razor` : au démarrage, toutes les 5 min, au retour sur la fenêtre (au plus toutes les 3 min ; question reposée dès que l’utilisateur est libre) et via Paramètres → Application ; la mise à jour est téléchargée avant la question et reste proposée dans la barre de gauche).
- Plus de livraison Linux.

## Confirmation des suppressions

Préférence explicite de l’utilisateur : toute action utilisateur de suppression,
d’envoi à la corbeille ou de retrait d’un élément doit demander une confirmation.
Utiliser `Dialogs.ConfirmTrash` pour la corbeille et `Dialogs.ConfirmRemoval` pour
les retraits de lignes ou de vues (`src/MS3DPRINT.Manager.Ui/Platform/Dialogs.cs`). Identifier l’élément et les conséquences.
Annuler doit recevoir le focus ; Entrée ne doit pas valider une action destructive
par défaut. Les nettoyages automatiques de caches et fichiers temporaires ne sont
pas des actions de suppression de données demandées par l’utilisateur.

## Organisation du code

L’application livrée est en Blazor Hybrid (`src/MS3DPRINT.Manager.Windows.Blazor`, fenêtre WPF + WebView2).
- Une page = un fichier `src/MS3DPRINT.Manager.Ui/Pages/<Page>.razor` ; ses composants dans
  `Components/<Domaine>/` ; la coquille (menu, barre du haut, garde d’erreur des pages) dans `Layout/Shell.razor` ;
  les entrées du menu dans `Navigation.cs` ; les styles dans `wwwroot/app.css` (jetons `--bg`, `--panel`, `--line`…).
- Le code sans interface va dans `src/MS3DPRINT.Manager.Services` ou `src/MS3DPRINT.Manager.Core`.
- Tout ce qui est propre à Windows passe par `IDesktop` (implémenté par `WpfDesktop`) : `Ui` ne dépend jamais de WPF.
- Tests des pages et composants : bUnit dans `tests/MS3DPRINT.Manager.Ui.Tests`.
- Les anciens projets Avalonia du PC (`Desktop`, `Windows.App`, `Linux`) ont été retirés le 9 décembre 2026. Des types de `Services` gardent l’espace de noms `MS3DPRINT.Manager.Desktop.*` hérité du déplacement ; l’exécutable s’appelle toujours `MS3DPRINT.Manager.Windows.App.exe` (Velopack).
- Une instance d’essai utilise `MS3DPRINT_WORKSPACE`, `MS3DPRINT_WINDOW_FILE` et `MS3DPRINT_ERROR_LOG`
  pour ne toucher ni l’atelier, ni les réglages, ni le journal d’erreurs réels.
