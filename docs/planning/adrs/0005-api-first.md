---
id: "0005"
title: "API first : toute capacité est une opération de l'API HTTP"
description: "Chaque capacité de MerlAIn est d'abord une opération de l'API HTTP décrite par un contrat OpenAPI ; l'interface web, une CLI et des MCP ciblés en sont des clients minces."
status: accepted
proposed_date: "2026-12-30"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - API backend (src/MerlAIn.Api)
  - Interface web (web/)
  - Tests d'intégration et CI
  - Outil MCP de l'agent (search_rules)
  - Documentation d'installation et d'utilisation
effort: L
tags:
  - module-core
  - architecture
  - api
  - openapi
  - cli
  - mcp
asr_triggers:
  - kind: evolvability
    evidence: "Demande du propriétaire du projet (2026-12-30) : pouvoir créer « une CLI ou des MCP ciblés demain » ; découverte campagne § 4.4 : contrats OpenAPI 3.1 versionnés."
    note: "Ajouter un client (CLI, MCP) ne doit pas demander de changement du backend, hors opérations manquantes."
  - kind: maintainability
    evidence: "Code actuel : la recherche n'est atteignable que par la conversation et la commande hôte --replay ; aucun contrat lisible par machine."
    note: "Une seule implémentation de chaque règle, côté serveur ; des clients minces sans logique métier."
  - kind: security
    evidence: "PRD livre de règles, NFR-MVP-002 et « Un appel MCP ne peut pas elargir cette portee en changeant un filtre »."
    note: "L'API reste le seul point d'application de l'authentification et de la portée pour tous les clients, y compris une CLI ou un MCP."
success_criteria:
  - metric: "Opérations HTTP absentes du contrat OpenAPI versionné"
    target: "Aucune"
    measurement_window: "À chaque pull request"
    source: "Test de dérive en CI (instantané comparé au document généré)"
  - metric: "Capacités accessibles seulement par l'interface ou par une commande hôte, hors exceptions listées"
    target: "Aucune"
    measurement_window: "À chaque pull request"
    source: "Revue de code"
  - metric: "Appels de l'interface web vers des routes absentes du contrat"
    target: "Aucun"
    measurement_window: "À chaque pull request"
    source: "Test web comparant les routes appelées au contrat"
  - metric: "Opérations du contrat accessibles sans authentification, hors santé, connexion et état de session"
    target: "Aucune"
    measurement_window: "À chaque pull request"
    source: "Test d'intégration parcourant le contrat"
  - metric: "Changements du backend nécessaires au premier client CLI ou MCP, hors opérations manquantes listées"
    target: "Aucun"
    measurement_window: "Au premier client CLI ou MCP"
    source: "Revue de la pull request du client"
related:
  - path: docs/planning/adrs/0002-protection-acces-comptes-locaux.md
    relation: influenced-by
    note: "Cookie de session et commandes hôte --admin-* ; l'accès des clients non navigateur reste à décider dans un ADR à venir."
  - path: docs/planning/adrs/0003-communications-internes-dapr.md
    relation: influenced-by
    note: "Interface interne et tests de contrat entre services ; cet ADR couvre la surface HTTP offerte aux clients."
  - path: docs/planning/adrs/0010-worker-import-pub-sub-dapr.md
    relation: influenced-by
    note: "La commande hôte --import-worker s'ajoute aux exceptions listées : un rôle de processus, pas une capacité."
  - path: docs/planning/adrs/0011-service-de-recherche-invocation-dapr.md
    relation: influenced-by
    note: "Proposé le 2027-01-01 : la commande hôte --search-service s'ajoute aux exceptions listées, comme --import-worker : un rôle de processus, pas une capacité."
  - path: docs/architecture/first-campaign/discovery.md
    relation: informational
    note: "Direction relue : OpenAPI 3.1 versionné et /api/v1 ; contrats du parcours campagne en attente de l'issue #4."
---

# API first : toute capacité est une opération de l'API HTTP

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md) (s'applique à tous les modules).

## Context

MerlAIn expose déjà une API HTTP dont l'interface web est le premier client. Le propriétaire du
projet veut que **chaque fonctionnalité** soit d'abord une opération de cette API, pour pouvoir
créer demain, s'il le souhaite, une CLI ou des serveurs MCP ciblés sans toucher au backend.

> « j'aimerais que toutes les fonctionnalités soient api first => Pour me permettre de créer une CLI
> ou des MCP ciblés demain si je le souhaite » (demande du propriétaire du projet, 2026-12-30)
>
> « Usable by anyone later: self-hostable, provider-neutral, under the MIT license. »
> ([document de passation](../../handoff.md))
>
> « describe HTTP interfaces in versioned OpenAPI 3.1 documents under the shared contracts
> directory, with shared synthetic request/response fixtures and schema validation. Use `/api/v1`
> for the first version; compatible additive changes stay in that version, while incompatible
> changes require a new major path and a migration note. »
> ([découverte d'architecture](../../architecture/first-campaign/discovery.md), § 4.4, relue mais non gelée)
>
> « Un appel MCP ne peut pas elargir cette portee en changeant un filtre. »
> ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md))
>
> « Aucun serveur d'index/MCP/parseur admin ouvert publiquement par defaut ; outils de lecture
> seuls cote agent » ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md), NFR-MVP-002)

**État actuel**, relevé dans le code le 2026-12-30 :

- Déjà conforme : l'interface web n'appelle que des routes `/api/*` (connexion, livres,
  conversations). L'authentification est exigée par défaut, les erreurs sont des `ProblemDetails`
  et la conversation de l'agent (`/api/agent/threads`) est déjà une ressource d'API sans interface
  dédiée.
- Écart 1 : la recherche dans les livres n'est pas une opération d'API. Elle n'est atteignable que
  par l'envoi d'un message de conversation et par la commande hôte `--replay`. L'outil MCP
  `search_rules` de l'agent interroge un corpus synthétique
  ([issue #21](https://github.com/CoffeesoftDotDev/MerlAIn/issues/21)).
- Écart 2 : aucun document OpenAPI, aucun `operationId` ni résumé ; plusieurs réponses sont des
  objets anonymes (`/api/status`, `/api/auth/me`, réponse d'un message).
- Écart 3 : seul le cookie de session permet de s'authentifier, ce qui convient au navigateur mais
  pas à une CLI ou à un MCP non interactif.
- Écart 4 : routes non versionnées (`/api/...`), alors que la découverte campagne prévoit `/api/v1`.
- Écart 5 : rien n'empêche une capacité d'apparaître hors de l'API (interface ou commande hôte).

## Decision Drivers

- Pouvoir ajouter une CLI ou des MCP ciblés sans toucher au backend (demande du propriétaire).
- Une seule implémentation de chaque règle (recherche, citation, droits), côté serveur.
- Réutilisable par d'autres : auto-hébergé, contrat neutre vis-à-vis du langage des clients.
- Rester proportionné à un projet maison local : peu d'outillage, pas de gouvernance lourde.
- Rester cohérent avec les ADR 0002 et 0003, la découverte campagne (OpenAPI 3.1, `/api/v1`) et le
  PRD (aucun serveur MCP ouvert par défaut, portée appliquée par le service de recherche).

## Considered Options

1. **Statu quo** : l'API reste faite pour l'interface ; CLI et MCP s'y brancheront plus tard.
2. **API d'abord** : l'API HTTP et son contrat OpenAPI sont la seule surface du produit ;
   l'interface web, une CLI et des MCP sont des clients minces.
3. **MCP d'abord** : les outils MCP sont la surface principale ; l'interface et la CLI passent par eux.
4. **Bibliothèque applicative partagée en processus** : web, CLI et MCP sont des hôtes .NET qui
   appellent directement la couche applicative.

## Decision Outcome

Option retenue : **2**, d'après la demande du propriétaire du projet, qui a confirmé les
sous-décisions S1 à S3 (option a) puis accepté l'ADR le 2026-12-30.

| Critère | 1. Statu quo | 2. API d'abord | 3. MCP d'abord | 4. Bibliothèque partagée |
|---------|--------------|----------------|----------------|--------------------------|
| CLI ou MCP demain sans toucher au backend | Non | Oui | Partiel | Seulement sur l'hôte |
| Une seule implémentation de chaque règle | Risque de dérive | Oui | Oui | Oui |
| Réutilisable, neutre vis-à-vis du langage | Partiel | Oui | Partiel | Non (.NET) |
| Proportionné à un projet maison | Oui | Oui | Non | Oui |
| Cohérent avec les ADR et le PRD | Partiel | Oui | Partiel | Non |

### Règles

- Une capacité est une opération de l'API HTTP, décrite dans le contrat avant ou avec son
  interface. La logique (recherche, classement, citation, validation, droits) vit côté serveur ; un
  client ne calcule que de la présentation (surlignage d'un passage, mise en page).
- Web, CLI et MCP n'accèdent ni à PostgreSQL, ni à Meilisearch, ni au stockage S3 : ils passent par
  l'API.
- L'API applique seule l'authentification et la portée, quel que soit le client.
- Le contrat nomme ses réponses (pas d'objets anonymes) ; les erreurs sont en
  `application/problem+json`.
- Un serveur MCP est un client mince : optionnel, jamais ouvert publiquement par défaut, en lecture
  seule tant qu'un besoin d'écriture n'est pas décidé.
- Exceptions : `--admin-setup` et `--admin-reset` restent des commandes hôte (amorçage et
  récupération de l'authentification, ADR 0002), car elles doivent fonctionner sans compte ;
  `--replay` reste un outil d'opérateur tant qu'il sert à comparer des réglages de recherche
  ([issue #22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)). Tout autre outil hôte est
  refusé en revue.

### Sous-décisions confirmées

| Sous-décision | Décision | Alternatives écartées |
|---------------|-------------|-----------------------|
| **S1. Contrat** | Document OpenAPI généré par le code avec la prise en charge intégrée d'ASP.NET Core (`Microsoft.AspNetCore.OpenApi`), instantané versionné sous `contracts/` (sous-dossier fixé à l'implémentation), test de dérive en CI | Contrat écrit à la main d'abord : double maintenance pour un seul développeur. Pas de contrat formel : CLI et MCP écrits à la main, dérive silencieuse. |
| **S2. Versions** | `/api/v1` dès maintenant ; ajouts compatibles dans la même version, rupture = `/api/v2` avec note de migration (découverte § 4.4) | Sans version jusqu'à la première rupture : la rupture casserait des clients déjà écrits. |
| **S3. Accès non navigateur** | Jetons d'accès personnels (opaques, hachés, révocables, créés par l'API), décidés dans un ADR à venir avant le premier client CLI ou MCP | Cookie de session seulement : mot de passe gardé côté client et session qui expire, peu adapté à un MCP non interactif. À trancher au premier client : accès improvisé sous pression. |

Cet ADR ne crée ni CLI ni serveur MCP et ne décide pas du mécanisme de jetons : il impose
seulement qu'il soit décidé avant le premier client non navigateur.

### Travaux induits

À planifier séparément (par exemple avec `/rpi phase=plan`) :

1. Publier le contrat : `operationId` et résumés, réponses nommées, instantané versionné, test de
   dérive.
2. Ajouter l'opération de recherche dans les livres (plein texte, sémantique, hybride ; extrait et
   citation) et brancher l'outil `search_rules` de l'agent sur le même service de recherche
   ([issues #21](https://github.com/CoffeesoftDotDev/MerlAIn/issues/21) et
   [#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)).
3. Passer les routes en `/api/v1` : interface, tests, README.
4. Décider du mécanisme d'accès non navigateur (un ADR à venir) avant le premier client.
5. Ajouter les gardes : l'interface n'appelle que des routes du contrat ; toute opération du
   contrat exige l'authentification, hors santé, connexion et état de session.
6. Écrire une courte page « écrire un client » et trancher le sort de `--replay` (opération de
   diagnostic de l'API ou outil hôte).

```mermaid
flowchart LR
    WEB[Interface web] --> AUTH
    CLI[CLI, à venir] --> AUTH
    MCPC[Serveur MCP ciblé, à venir] --> AUTH
    subgraph API["API HTTP versionnée, décrite par un contrat OpenAPI"]
        AUTH[Authentification et portée] --> SVC[Livres, recherche, conversations]
    end
    SVC --> DATA[("PostgreSQL, Meilisearch, S3")]
    HOST["Commandes hôte d'administration"] -.->|exception| DATA
```

### Consequences

- Positif : une seule implémentation de chaque règle ; une CLI ou un MCP devient un client mince.
- Positif : le contrat sert de documentation et de base de tests, dans la direction OpenAPI 3.1 de
  la découverte campagne.
- Positif : la recherche dans les livres devient utilisable et testable sans passer par une
  conversation.
- Neutre : les commandes `--admin-*` restent hors API ; l'accès des clients non navigateur est
  renvoyé à un ADR à venir.
- Négatif : un contrat à relire à chaque changement d'API ; sa forme découle du code (S1).
- Négatif : du travail d'API passe avant les clients : opération de recherche, réponses nommées,
  métadonnées OpenAPI, renommage des routes (interface, tests, README).
- Négatif : un processus de plus à configurer par client (adresse de l'API, identifiants) et un
  saut HTTP, même pour une CLI sur la machine hôte.
- Négatif : un jeton d'accès (S3) est un secret de plus à protéger côté client, et la surface
  d'attaque grandit si l'API ou un client est exposé hors de l'hôte.

### Confirmation

- Test de dérive en CI : l'instantané OpenAPI versionné correspond au document généré, à chaque
  pull request.
- Test web : l'interface n'appelle que des routes présentes dans le contrat.
- Test d'intégration : toute opération du contrat exige l'authentification, hors santé, connexion
  et état de session.
- Revue de code : toute nouvelle capacité arrive avec son opération d'API ; tout outil hôte hors
  exceptions est refusé.
- Premier client CLI ou MCP : écrit sans autre changement du backend que des opérations
  manquantes, listées dans sa pull request.

## Pros and Cons of the Options

### Statu quo

- Positif : rien à faire maintenant.
- Négatif : la recherche et le contrat manqueront au moment du besoin ; la logique peut glisser
  dans l'interface ou dans des commandes hôte ; une CLI ou un MCP devrait copier les routes de
  l'interface.
- Meilleur argument pour : aucun client n'existe encore et « demain » est hypothétique, donc le
  contrat et `/api/v1` seraient du travail d'avance. Réponse : une partie de ce travail est déjà
  prévue par la découverte campagne, il coûte moins cher avant l'arrivée de clients, et
  l'opération de recherche comble un écart existant (la recherche ne se teste qu'à travers une
  conversation).

### API d'abord (HTTP et contrat OpenAPI)

- Positif : une surface, un contrat, des clients remplaçables, dans n'importe quel langage et à
  distance.
- Négatif : contrat à tenir à jour et accès non navigateur à construire (voir les conséquences).

### MCP d'abord

- Positif : un seul jeu d'outils pour les agents. L'ancien échafaudage, archivé, visait déjà
  « exactly one implementation of each behaviour » en partageant le domaine entre REST (interface)
  et outils MCP (agents) ([historique](../../history/scaffold-readme.md)).
- Négatif : MCP est pensé pour des outils d'agent ; l'interface web (envoi de PDF, fichiers,
  session par cookie) n'en est pas un client naturel et serait à réécrire ; s'écarte de la
  direction OpenAPI de la découverte campagne et du PRD, où les outils MCP sont des outils de
  lecture côté agent.

### Bibliothèque applicative partagée en processus

- Positif : pas de saut réseau ni de jeton ; plus simple pour un outil sur la machine hôte, comme
  le sont déjà `--admin-*` et `--replay`.
- Négatif : chaque client aurait besoin de la configuration et des secrets de PostgreSQL,
  Meilisearch et S3, et contournerait l'authentification et la portée appliquées par l'API ; seuls
  des clients .NET sur l'hôte seraient possibles ; contredit la cible polyglotte de l'ADR 0003.
- Meilleur argument pour : une CLI locale a déjà tout en processus, sans contrat ni jeton.
  Réponse : c'est précisément ce qui disperse l'application des droits et des règles, et ce qui
  empêche une CLI ou un MCP distant.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Le contrat dérive du code ou n'est plus relu | Instantané versionné et test de dérive en CI ; relecture dans la pull request. |
| Une capacité réapparaît hors de l'API (interface, commande hôte) | Règle de revue, exceptions listées, test « l'interface n'appelle que des routes du contrat ». |
| Un client non navigateur est lancé avant le mécanisme d'accès | ADR dédié requis avant le premier client ; aucun client non navigateur n'est publié d'ici là. |
| Le passage à `/api/v1` casse un client existant | Aucun client externe n'existe encore ; interface, tests et README migrent dans la même pull request. |
| Un serveur MCP ou une CLI exposés élargissent la surface d'attaque | Optionnels, jamais ouverts publiquement par défaut, lecture seule par défaut, aucun accès direct aux données, portée appliquée par l'API. |
| Un contrat v1 conçu trop vite fige un mauvais choix | Ajouts compatibles dans la version ; rupture = nouvelle version majeure avec note de migration. |

## Rollback / Exit Strategy

Le contrat et les clients minces n'imposent aucune migration de données. Si le coût dépasse l'intérêt,
on peut cesser de publier le contrat (retirer le test de dérive) et laisser les routes en l'état ;
`/api/v1` peut rester sans clients externes. Décision à réexaminer au premier client CLI ou MCP et à
l'introduction des contrats du parcours campagne
([issue #4](https://github.com/CoffeesoftDotDev/MerlAIn/issues/4)) et de Dapr
([issue #28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28)).

## Affected Components

- API backend : routes `/api/v1`, métadonnées OpenAPI, opération de recherche.
- Interface web : routes appelées.
- Tests et CI : test de dérive du contrat, gardes d'authentification et de routes.
- Agent : outil `search_rules`, à brancher sur le service de recherche réel.
- Documentation : README et page « écrire un client ».
- Commandes hôte `--admin-*` et `--replay` : exceptions listées.

## More Information

### Mise en œuvre au 2026-12-31

La décision ne change pas. Des travaux induits :

- 1, contrat publié : `contracts/openapi/merlain-api-v1.json` et test de dérive `ContractTests` ;
- 2, recherche : `POST /api/v1/search` et l'outil `search_rules` partagent le même service. L'outil
  MCP tourne dans le processus de l'application, ce n'est pas un client externe de l'API (voir
  l'[ADR 0007](0007-retrieval-agentique-multi-intention.md)) ;
- 3, routes passées en `/api/v1` ;
- 4, accès non navigateur : **reste à décider** ;
- 5, gardes : test web `contract.test.ts` et test `Every_operation_requires_a_session` ;
- 6, page [« écrire un client »](../../api/ecrire-un-client.md) ; `--replay` reste un outil hôte.

### Amendement du 2027-01-01

L'[ADR 0010](0010-worker-import-pub-sub-dapr.md) ajoute `--import-worker` aux exceptions de la
liste des règles : c'est un rôle de processus (le worker d'import), pas une capacité. L'import reste
déclenché par les opérations de l'API et le contrat OpenAPI ne change pas. Le texte de la décision
ci-dessus n'est pas modifié ; sur ce point, l'ADR 0010 fait foi.

### Complément du 2027-01-01 (ADR 0011, proposé)

L'[ADR 0011](0011-service-de-recherche-invocation-dapr.md) ajoute `--search-service` aux exceptions
de la liste des règles : c'est un rôle de processus (le service de recherche), pas une capacité. Le
service n'expose aucune opération publique et le contrat OpenAPI ne change pas. Le texte de la
décision ci-dessus n'est pas modifié ; sur ce point, l'ADR 0011 fera foi quand le propriétaire
l'aura accepté.

### Références

- Génération OpenAPI intégrée à ASP.NET Core : OpenAPI 3.1 à partir de .NET 10, génération possible
  à la compilation, `operationId` des API minimales via `WithName()`
  ([Microsoft Learn](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/aspnetcore-openapi),
  consulté le 2026-12-30).
- Rédigé avec l'assistance d'une IA le 2026-12-30. Le propriétaire du projet a confirmé les
  sous-décisions S1 à S3 et accepté l'ADR le même jour.
