# Android Task Edits Implementation Plan

> **For agentic workers:** Exécuter dans ce chat avec tests et revue à chaque frontière métier. Pas de commit ni publication sans instruction utilisateur.

**Goal:** Modifier les tâches de l’atelier Nextcloud depuis l’APK avec confirmation d’application et protection contre les conflits.

**Architecture:** Intentions durables sur Android, fichiers d’échange, application par le PC avec version attendue, reçus durables puis publication de l’état actualisé.

**Tech Stack:** .NET 10, C#, Avalonia Android, Blazor Hybrid PC, JSON, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-05-android-task-edits-design.md`

## Contraintes

- Conserver les changements locaux de la livraison 1.2, les données réelles et l’atelier Nextcloud.
- Réutiliser TaskStore ; aucune nouvelle dépendance.
- Aucune suppression de tâche, aucun envoi d’e-mail, aucune publication distante.
- Vérifier l’atelier et la version ; toute suppression de sous-tâche est confirmée.

## 1. Protocole et traitement PC

- [x] Ajouter `Core/Mobile/MobileTaskChanges.cs` : modèles, validation, empreinte, noms de fichier.
- [x] Ajouter `Core/Mobile/MobileTaskProcessor.cs` : `Process(string root)` et `Apply(MobileTaskChange change)` avec reçus idempotents.
- [x] Ajouter des tests dans `Core.Tests/Mobile/MobileTaskChangeTests.cs` avant l’implémentation.
- [x] Vérifier notamment `Assert.Equal(version, store.Find(id)!.UpdatedAt)` après doublon et après reprise d’un état déjà atteint.
- [x] Publier identité d’atelier, capacité d’édition, version et rattachements des tâches ; appeler le processeur depuis MobilePublisher avant le snapshot.

## 2. File privée Android

- [x] Ajouter `Core/Mobile/MobileTaskOutbox.cs` : `Enqueue`, `Load`, `MarkSent`, `AcceptReceipt` ; un fichier atomique par intention.
- [x] Tester reprise après redémarrage, blocage d’une seconde édition de la même tâche et refus d’un reçu dont l’empreinte diffère.
- [x] Brancher la synchronisation dans AppServices ; seul le GUID d’atelier actuel est envoyé. Les erreurs gardent les fichiers.

## 3. Éditeur Android

- [x] Ajouter `Pages/TaskEditor.cs` et brancher la création/modification depuis WorkshopPage.
- [x] Montrer attente, réception et conflit ; laisser les anciens snapshots en consultation.
- [x] Rendre le retour sûr quand un formulaire contient des changements et garder les saisies après échec.

## 4. Livraison locale

- [x] Exécuter tests ciblés, tests Ui et compilation Android/Windows avec binlogs.
- [x] Vérifier création et édition avec reçu sur l’émulateur isolé ; contrôler aussi le conflit sans écrasement.
- [x] Faire relire le protocole et les reprises après crash, puis corriger les problèmes concrets.
- [x] Mettre à jour versions, documentation et fichiers de livraison avec empreintes vérifiées.
