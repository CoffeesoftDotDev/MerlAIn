---
title: Architecture de Core
description: L'hôte applicatif, le contrôle d'accès, le stockage et la télémétrie sur lesquels s'appuie chaque module.
---

# Architecture de Core

MerlAIn est une seule application .NET 10 qui sert à la fois l'API HTTP et l'interface React
compilée. MerlAIn Core est la partie sur laquelle s'appuie chaque module. Le code n'est pas découpé
par module : Core et [Grimoire](../grimoire/architecture.md) s'exécutent dans le même processus, et
`Program.cs` câble les deux. La même image s'exécute aussi comme [worker d'import](#worker-dimport)
et comme [service de recherche](#service-de-recherche), chacun dans un conteneur à part.

## Composants

```mermaid
flowchart LR
    accTitle: Composants de MerlAIn Core
    accDescr: L'application web appelle l'API avec un cookie de session. Core l'authentifie, conserve le compte et les sessions dans PostgreSQL, héberge le module Grimoire et envoie la télémétrie à l'Aspire Dashboard. Grimoire utilise PostgreSQL et le stockage S3, et n'atteint Meilisearch que par le service de recherche, qui l'appelle. L'API publie les demandes d'import de livres vers un broker, d'où le worker d'import les prend ; le worker utilise PostgreSQL et le stockage S3, fait indexer les passages par le service de recherche et envoie sa propre télémétrie, comme le service de recherche.
    UI[Application web<br/>React] -->|/api/v1 + cookie| API[MerlAIn API<br/>ASP.NET Core]
    API --> AUTH[Compte et sessions]
    API --> G[Module Grimoire]
    AUTH --> PG[(PostgreSQL)]
    G --> PG
    G --> S3[(Garage ou S3)]
    G -->|recherche, Dapr| SS[Service de recherche<br/>même image]
    SS --> MS[(Meilisearch)]
    API -.->|OTLP| OT[Aspire Dashboard]
    API -->|demandes d'import| BR[(Broker Valkey)]
    BR --> W[Worker d'import<br/>même image]
    W --> PG
    W --> S3
    W -->|indexation, Dapr| SS
    W -.->|OTLP| OT
    SS -.->|OTLP| OT
```

Le schéma montre la valeur par défaut de Compose. Avec `Search__Transport=InProcess`, l'API et le
worker appellent eux-mêmes Meilisearch et le service de recherche ne s'exécute pas.

| Service | Contient | Utilisé par |
| --- | --- | --- |
| PostgreSQL | Compte et sessions ; livres, texte des pages, journaux d'import et conversations (chiffrées avec les clés du volume `app_keys`, [ADR 0012](../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)) | Core et Grimoire |
| Stockage S3 (Garage par défaut) | Fichiers PDF d'origine | Grimoire, avec les paramètres de stockage de la plateforme ([ADR 0001](../planning/adrs/0001-stockage-objet-s3.md)) |
| Meilisearch | Passages interrogeables | Grimoire, par le service de recherche |
| Service de recherche | Rien : c'est le seul processus qui appelle Meilisearch, pour l'API et le worker d'import, via l'invocation de service de Dapr | Recherches et imports du Grimoire ([ADR 0011](../planning/adrs/0011-service-de-recherche-invocation-dapr.md)) |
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
possède le schéma, et Compose ne démarre le worker qu'une fois l'application en bonne santé. Le
service de recherche n'a pas de base de données et rien ne l'attend : une recherche trop précoce
reçoit la réponse « indisponible », elle ne fait pas planter l'application.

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

## Service de recherche

Les appels au moteur de recherche se font depuis un conteneur à part, construit à partir de la même
image et démarré avec `--search-service`
([ADR 0011](../planning/adrs/0011-service-de-recherche-invocation-dapr.md)). L'API et le worker
d'import l'atteignent par l'invocation de service de [Dapr](https://dapr.io), chacun par le sidecar
de son propre conteneur, sous l'identifiant d'application `merlain-search`. C'est le seul processus
qui parle à Meilisearch ; il ne détient ni base de données, ni stockage, ni secret du broker, et n'a
ni connexion ni opération d'API publique. Chaque opération est idempotente ; quand le service ne
peut pas répondre, les appelants signalent « La recherche ne répond pas. », comme lorsque le moteur
lui-même est arrêté. Avec `Search__Transport=InProcess` (la valeur par défaut hors de Compose),
chaque processus appelle lui-même Meilisearch et rien de tout cela ne s'exécute : voir
[Service de recherche](../configuration.md#service-de-recherche). L'adressage et le comportement en
cas de panne sont décrits dans [Interactions Dapr](../architecture/first-campaign/dapr-interactions.md).

## Contrat d'API

Les fonctionnalités sont des opérations sous `/api/v1`, décrites par un contrat OpenAPI versionné
que les clients connectés peuvent aussi lire à `/openapi/v1.json`. Un test échoue quand le code et
le contrat diffèrent. Les erreurs sont en `application/problem+json`. Seuls la création et la
réinitialisation du compte, ainsi que l'outil de replay de la recherche, s'exécutent comme commandes
sur l'hôte ([ADR 0005](../planning/adrs/0005-api-first.md)) ; `--import-worker` et
`--search-service` démarrent seulement l'application dans le rôle du worker ou du service de
recherche, et n'ajoutent aucune opération. Le service de recherche a son propre contrat,
`contracts/internal/merlain-search-v1.json`, réservé aux services : le contrat public ne change
pas.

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
| `contracts/` | Contrats versionnés : l'API publique dans `openapi/`, celui entre les services dans `internal/` ; les règles sont dans son `README.md` |
| `compose.yaml`, `Dockerfile` | Déploiement |
| `infra/dapr/components/` | Fichiers de composants Dapr des sidecars : le broker pub/sub et la source de son mot de passe |
| `tests/MerlAIn.Api.Tests/` | Tests de l'API des deux modules |
