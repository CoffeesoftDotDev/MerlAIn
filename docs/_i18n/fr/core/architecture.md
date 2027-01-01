---
title: Architecture de Core
description: L'hôte applicatif, le contrôle d'accès, le stockage et la télémétrie sur lesquels s'appuie chaque module.
---

# Architecture de Core

MerlAIn est une seule application .NET 10 qui sert à la fois l'API HTTP et l'interface React
compilée. MerlAIn Core est la partie sur laquelle s'appuie chaque module. Le code n'est pas découpé
par module : Core et [Grimoire](../grimoire/architecture.md) s'exécutent dans le même processus, et
`Program.cs` câble les deux. La même image s'exécute aussi comme [worker d'import](#worker-dimport),
dans un conteneur à part.

## Composants

```mermaid
flowchart LR
    accTitle: Composants de MerlAIn Core
    accDescr: L'application web appelle l'API avec un cookie de session. Core l'authentifie, conserve le compte et les sessions dans PostgreSQL, héberge le module Grimoire et envoie la télémétrie à l'Aspire Dashboard. Grimoire utilise PostgreSQL, le stockage S3 et Meilisearch. L'API publie les demandes d'import de livres vers un broker, d'où le worker d'import les prend ; le worker utilise les trois mêmes stockages et envoie sa propre télémétrie.
    UI[Application web<br/>React] -->|/api/v1 + cookie| API[MerlAIn API<br/>ASP.NET Core]
    API --> AUTH[Compte et sessions]
    API --> G[Module Grimoire]
    AUTH --> PG[(PostgreSQL)]
    G --> PG
    G --> S3[(Garage ou S3)]
    G --> MS[(Meilisearch)]
    API -.->|OTLP| OT[Aspire Dashboard]
    API -->|demandes d'import| BR[(Broker Valkey)]
    BR --> W[Worker d'import<br/>même image]
    W --> PG
    W --> S3
    W --> MS
    W -.->|OTLP| OT
```

| Service | Contient | Utilisé par |
| --- | --- | --- |
| PostgreSQL | Compte et sessions ; livres, texte des pages et journaux d'import | Core et Grimoire |
| Stockage S3 (Garage par défaut) | Fichiers PDF d'origine | Grimoire, avec les paramètres de stockage de la plateforme ([ADR 0001](../planning/adrs/0001-stockage-objet-s3.md)) |
| Meilisearch | Passages interrogeables | Grimoire |
| Broker Valkey | Demandes d'import en attente d'un worker, via le pub/sub de Dapr | Imports du Grimoire ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)) |
| Aspire Dashboard | Traces, métriques et journaux, en mémoire | Core |

## Contrôle d'accès

- Chaque opération de l'API exige une session, sauf la connexion, l'état de la session et la sonde
  de santé.
- Le cookie de session est `HttpOnly`, `Secure` et `SameSite=Lax`. La connexion exige HTTPS, ou
  `localhost` depuis la même machine lorsque `Auth__AllowHttpLocalhost` vaut `true`.
- La connexion est limitée à cinq tentatives par minute et par adresse.
- Les en-têtes `X-Forwarded-*` ne sont pris en compte que s'ils proviennent des proxies listés dans
  `Auth__TrustedProxies`.

## Démarrage

Les migrations EF Core sont appliquées au démarrage. Les commandes `--admin-setup` et
`--admin-reset` gèrent le compte, puis quittent. Le worker d'import ne migre jamais : l'application
possède le schéma, et Compose ne démarre le worker qu'une fois l'application en bonne santé.

## Worker d'import

L'import d'un livre s'exécute dans un conteneur à part, construit à partir de la même image et
démarré avec `--import-worker` ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)).
L'API publie l'identifiant du livre via le pub/sub de [Dapr](https://dapr.io) sur un broker Valkey,
chaque conteneur ayant son propre sidecar. Le worker prend la demande et détient un bail sur le livre
dans PostgreSQL pendant qu'il l'importe ; un balayeur remet à disposition les livres dont la demande
s'est perdue, pour qu'aucun ne reste `Queued` ou `Processing` pour toujours. Le worker ne sert que `/health`, n'a
ni connexion ni API, et plusieurs workers peuvent s'exécuter côte à côte. Avec
`Import__Queue=InProcess`, l'API importe dans son propre processus et rien de tout cela ne
s'exécute : voir [Worker d'import](../configuration.md#worker-dimport).

## Contrat d'API

Les fonctionnalités sont des opérations sous `/api/v1`, décrites par un contrat OpenAPI versionné
que les clients connectés peuvent aussi lire à `/openapi/v1.json`. Un test échoue quand le code et
le contrat diffèrent. Les erreurs sont en `application/problem+json`. Seuls la création et la
réinitialisation du compte, ainsi que l'outil de replay de la recherche, s'exécutent comme commandes
sur l'hôte ([ADR 0005](../planning/adrs/0005-api-first.md)) ; `--import-worker` démarre seulement
l'application dans le rôle du worker, et n'ajoute aucune opération.

## Télémétrie

Chaque service exporte sous un nom fixe, voir [Observabilité](../observability.md).

## Carte du code

| Chemin | Contenu |
| --- | --- |
| `src/MerlAIn.Api/Program.cs` | Composition des deux modules : services, authentification, télémétrie, routes |
| `src/MerlAIn.Api/Auth/` | Compte local, cookie de session, commandes d'administration |
| `src/MerlAIn.Api/Data/` | Modèle et migrations EF Core, partagés par les modules |
| `src/MerlAIn.Api/Telemetry/` | Export OpenTelemetry et noms des services |
| `web/src/App.tsx` | Connexion et mise en page, avec les écrans du Grimoire |
| `web/index.html` | Écran de démarrage |
| `contracts/openapi/` | Contrat d'API versionné |
| `compose.yaml`, `Dockerfile` | Déploiement |
| `infra/dapr/components/` | Fichiers de composants Dapr des sidecars : le broker pub/sub et la source de son mot de passe |
| `tests/MerlAIn.Api.Tests/` | Tests de l'API des deux modules |
