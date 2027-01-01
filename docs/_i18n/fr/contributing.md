---
title: Contribuer
description: Où aider, comment proposer un changement, principes du projet et licence.
---

# Contribuer

MerlAIn est un projet personnel, conçu pour que chacun puisse l'utiliser sur sa propre machine. Les
rapports de bug, les correctifs, la documentation et les idées sont les bienvenus.

Il est modulaire : [MerlAIn Core](core/index.md) est la base obligatoire, et
[MerlAIn Grimoire](grimoire/index.md), le module des livres de règles, est pour l'instant le seul
module fonctionnel. Précisez celui que concerne votre issue ou votre pull request.

## Où aider

- Parcourez les [issues ouvertes](https://github.com/CoffeesoftDotDev/MerlAIn/issues). Commentez-en
  une avant de commencer un changement plus important, pour éviter de dupliquer le travail.
- Signalez un bug avec les étapes, ce que vous attendiez et les lignes de journal pertinentes.
  Retirez d'abord les secrets, le contenu des livres et les données personnelles.
- Essayez MerlAIn avec vos propres livres et dites-nous où la recherche ou l'OCR déçoit, en
  décrivant la mise en page plutôt qu'en citant le texte.

## Proposer un changement

1. Forkez le dépôt et créez une branche à partir de `main`.
2. Configurez votre [environnement de développement](development.md).
3. Gardez le changement ciblé et ajoutez un test quand le comportement change.
4. Exécutez les [vérifications](development.md#tests-et-vérifications) et mettez à jour la
   documentation concernée par le changement, en [anglais et en français](development.md#langues).
5. Ouvrez une pull request qui indique ce qui change, pourquoi et comment vous l'avez vérifié.
   Lorsqu'elle touche la documentation, une
   [relecture automatisée](development.md#workflows-de-la-documentation) la commente là où elle est
   configurée.

## Tests et isolation

Les tests de l'API utilisent une base SQLite temporaire et des faux en mémoire : ils n'ont besoin
d'aucun service et ne touchent jamais à vos données. Le test d'OCR est ignoré sans Tesseract, et les
tests de contrat S3 ne s'exécutent que si leurs variables d'environnement sont définies. Les tests
web s'exécutent avec Vitest et `web/tests/contract.test.ts` vérifie que l'interface n'appelle que
des routes du contrat d'API. Voir [Développement](development.md#tests-et-vérifications) pour les
commandes.

## Architecture

| Chemin | Module | Responsabilité |
| --- | --- | --- |
| `src/MerlAIn.Api/Auth/`, `Data/`, `Telemetry/` | Core | Compte local et sessions, modèle et migrations EF Core, export OpenTelemetry |
| `src/MerlAIn.Api/Books/`, `Search/` | Grimoire | Import, OCR et découpage ; recherche Meilisearch, et le service de recherche qui l'appelle pour l'API et le worker d'import |
| `src/MerlAIn.Api/Agent/`, `Answers/` | Grimoire | L'agent de règles, les conversations et l'assemblage des réponses |
| `web/src/` | Les deux | Connexion et mise en page (Core) ; bibliothèque, journal d'import, chat et visionneuse PDF (Grimoire) |
| `contracts/` | Les deux | Contrats versionnés : l'API publique (`openapi/`) et celui entre les services (`internal/`) |

Core et Grimoire forment une frontière de produit, pas une frontière de code : ils s'exécutent dans
un seul processus et `Program.cs` câble les deux. Lisez les pages d'architecture de
[Core](core/architecture.md) et de [Grimoire](grimoire/architecture.md) avant de modifier l'un ou
l'autre.

## Intégration continue

`ci.yml` s'exécute à chaque push et pull request. Le job `api` construit et teste l'API en mode
Release ; le job `web` exécute `npm ci`, les tests, le linter et le build. `pages.yml` construit ce
site en anglais et en français, avec les avertissements traités comme des erreurs, et le publie
depuis `main` ; voir [Développement](development.md#workflows-de-la-documentation).

## Principes

- **Auto-hébergeable :** les valeurs par défaut s'exécutent en local ; les services externes restent
  facultatifs et remplaçables.
- **Proportionné :** c'est une application artisanale, pas une plateforme d'entreprise. Préférez la
  solution simple.
- **Ancré dans les sources :** les réponses citent le livre ; rien n'est présenté comme une règle
  sans passage.
- **Privé :** les conversations ne sont pas conservées (dans le code actuel ;
  l'[ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md) propose de les
  garder 30 jours, chiffrées par utilisateur), et la capture de contenu reste à activer
  explicitement.
- **Accessible :** les changements d'interface visent WCAG 2.2 AA (clavier, contraste, libellés).

## Licence

Les contributions sont publiées sous
[licence MIT](../LICENSE). N'ajoutez jamais de livres de règles ni d'autre contenu de jeu au dépôt.
