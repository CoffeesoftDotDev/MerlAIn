---
title: Architecture du Grimoire
description: Comment MerlAIn Grimoire importe les livres, les recherche et répond, et où le modifier.
---

# Architecture du Grimoire

MerlAIn Grimoire s'exécute dans l'application MerlAIn, à côté de
[MerlAIn Core](../core/architecture.md), qui fournit la connexion, l'API HTTP, le stockage et la
télémétrie. Chaque fonctionnalité du Grimoire est une opération d'API
([ADR 0005](../planning/adrs/0005-api-first.md)). Deux choses s'exécutent ailleurs, dans des
conteneurs de la même image : l'import d'un livre, dans le
[worker d'import](../core/architecture.md#worker-dimport), et les appels au moteur de recherche,
dans le [service de recherche](../core/architecture.md#service-de-recherche).

## Composants

```mermaid
flowchart LR
    accTitle: Composants de MerlAIn Grimoire
    accDescr: L'application web appelle les routes Grimoire de l'API, qui conservent les livres et le texte des pages dans PostgreSQL et les fichiers PDF dans le stockage S3, exécutent Tesseract pour l'OCR et appellent éventuellement un modèle distant. L'API atteint les passages dans Meilisearch par le service de recherche.
    UI[Application web<br/>React] -->|/api/v1| G[Grimoire]
    G --> PG[(PostgreSQL)]
    G --> S3[(Garage ou S3)]
    G -->|recherche, Dapr| SS[Service de recherche]
    SS --> MS[(Meilisearch)]
    G --> OCR[PDFium + Tesseract]
    G -.->|optionnel| LLM[Modèle de chat]
```

| Stockage | Contenu pour le Grimoire |
| --- | --- |
| PostgreSQL | Livres, texte des pages, journaux d'import |
| Meilisearch | Passages interrogeables et leurs titres, atteints par le service de recherche (ou directement avec `Search__Transport=InProcess`) |
| Stockage S3 (Garage par défaut) | Fichiers PDF d'origine |
| Mémoire du serveur | Conversations, jusqu'à la déconnexion, l'expiration ou le redémarrage ([ADR 0006](../planning/adrs/0006-conversations-limitees-a-la-session.md), remplacé par l'[ADR 0012](../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md), pas encore mis en œuvre) |

## Importer un livre

```mermaid
sequenceDiagram
    accTitle: Import d'un livre
    accDescr: L'API stocke le PDF envoyé et publie l'identifiant du livre vers le broker. Un worker d'import reçoit la demande, prend un bail sur le livre dans la base de données, lit chaque page depuis la couche de texte ou par OCR, l'enregistre, la découpe en passages et les fait indexer par le service de recherche.
    participant UI as Application web
    participant API
    participant BR as Broker (pub/sub de Dapr)
    participant W as Worker d'import
    participant S3
    participant DB as PostgreSQL
    participant SS as Service de recherche (invocation Dapr)
    participant MS as Meilisearch
    UI->>API: POST /api/v1/books (PDF)
    API->>S3: stocker le fichier
    API->>BR: publier l'identifiant du livre
    BR->>W: transmettre la demande
    W->>DB: prendre le bail sur le livre
    W->>S3: récupérer le fichier
    loop chaque page
        W->>W: couche de texte, ou OCR si la page est scannée
        W->>DB: enregistrer la page (point de reprise)
        W->>SS: indexer ses passages
        SS->>MS: écrire les passages
    end
    W->>DB: statut Ready, Partial ou Failed
```

- La demande ne porte que l'identifiant du livre. Un échec de publication ne fait pas échouer
  l'envoi : le livre reste `Queued` et le balayeur décrit plus bas le remet à disposition.
- Un livre n'est importé que par un worker à la fois, quel que soit leur nombre : le bail dans
  PostgreSQL est pris par une mise à jour conditionnelle et renouvelé tant que l'import travaille, et
  chaque écriture vérifie qu'elle le détient toujours. Un balayeur remet à disposition un livre que
  personne ne détient et que personne n'a demandé (la demande s'est perdue ou son worker est mort),
  pour qu'aucun ne reste `Queued` ou `Processing` pour toujours
  ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)).
- Avec `Import__Queue=InProcess`, la valeur par défaut hors de Compose, l'API garde la file d'attente
  en mémoire et importe dans son propre processus : ni broker, ni sidecar, ni worker, et les livres
  inachevés sont repris au démarrage.
- Le worker n'appelle pas Meilisearch : il envoie les passages de chaque page au service de
  recherche, qui les écrit. Si ce service est injoignable, l'import se termine quand même : le livre
  est `Ready` avec une erreur d'index dans son journal d'import, et
  `POST /api/v1/books/{id}/reindex` reconstruit l'index à partir des pages enregistrées une fois le
  service revenu ([Interactions Dapr](../architecture/first-campaign/dapr-interactions.md)).
- Une page passe à l'OCR uniquement lorsqu'elle contient une image et peu ou pas de texte
  sélectionnable, ou lorsqu'un OCR forcé est demandé (à l'import via l'API, ou lors d'une relance).
- Les pages sont découpées aux niveaux de titre 1 à 3, relevés dans les signets du PDF, puis dans les
  tailles de police, ou dans les hauteurs de ligne sur les pages scannées
  ([ADR 0008](../planning/adrs/0008-import-pdf-et-decoupage-par-titres.md)).
- Chaque page enregistrée est un point de reprise : un import interrompu reprend à la première page
  non enregistrée lorsqu'un worker reprend le livre. Lorsqu'un import se termine, l'index du livre
  est réconcilié avec ses pages enregistrées : les nouveaux passages sont écrits avant que les
  anciens ne soient supprimés.
- Une relance avec OCR forcé conserve le texte précédent d'une page jusqu'à ce qu'elle ait été
  relue, et le conserve si la nouvelle lecture n'apporte rien.

## Répondre à une question

```mermaid
sequenceDiagram
    accTitle: Réponse à une question de règles
    accDescr: L'agent du Grimoire découpe la question en requêtes de recherche, appelle l'outil search_rules via MCP, qui fait exécuter par le service de recherche une recherche par requête, reçoit des passages numérotés et renvoie une réponse structurée dont la citation est vérifiée par rapport à eux.
    participant UI as Application web
    participant A as API et Grimoire
    participant T as search_rules (MCP)
    participant SS as Service de recherche
    participant MS as Meilisearch
    participant M as Modèle de chat
    UI->>A: question
    A->>M: instructions + question
    M-->>A: search_rules(1 à 4 requêtes)
    A->>T: appel d'outil
    T->>SS: une recherche hybride par requête, en parallèle
    SS->>MS: recherche
    T-->>A: passages P1, P2…
    A->>M: résultat de l'outil
    M-->>A: réponse structurée avec les identifiants de passages
    A-->>UI: forme, citation du livre, interprétation, citations
```

Le Grimoire est un agent Microsoft Agent Framework doté d'un seul outil en lecture seule, servi par
un serveur MCP local relié en mémoire
([ADR 0007](../planning/adrs/0007-retrieval-agentique-multi-intention.md)) :

- une requête par intention, quatre au maximum, recherchées en parallèle et fusionnées par rang ;
- au plus quatre tours d'outil au sein d'un même tour d'agent ;
- les citations sont extraites des passages récupérés, jamais du texte du modèle ;
- sans modèle, en cas de délai dépassé ou d'échec d'un outil, vous obtenez les passages au lieu
  d'une interprétation ;
- quand le service de recherche ne répond pas, la recherche échoue comme lorsque Meilisearch est
  arrêté, avec « La recherche ne répond pas. » et un 503 de `/api/v1/search`.

## Carte du code

| Chemin | Contenu |
| --- | --- |
| `src/MerlAIn.Api/Books/` | Envoi, file d'import (dans le processus ou Dapr), worker d'import, bail et balayeur, extraction du texte, OCR, titres, découpage, stockage des fichiers |
| `src/MerlAIn.Api/Search/` | Client Meilisearch, recherche multi-requêtes, `/search`, replay, et le service de recherche : ses routes, le client Dapr qui les appelle et le choix entre les deux |
| `src/MerlAIn.Api/Agent/` | Instructions de l'agent, client du modèle, passerelle d'outils MCP, filtres de télémétrie |
| `src/MerlAIn.Api/Answers/` | Conversations (en mémoire) et assemblage des réponses |
| `web/src/` | Chat, bibliothèque, journal d'import et visionneuse de pages PDF |

La connexion, le contexte de données et l'export de télémétrie se trouvent dans la
[carte du code de Core](../core/architecture.md#carte-du-code). Le jalon 1 correspond à ce chat sur
les livres de règles ; ce qu'il reste à faire est listé dans le
[PRD du Grimoire](../product/prd/merlain-grimoire-prd.md).
