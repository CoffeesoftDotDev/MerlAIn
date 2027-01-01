---
id: "0007"
title: "Retrieval agentique multi-intention dans l'application"
description: "L'agent découpe la question en intentions et appelle un outil MCP interne qui lance une recherche par intention et fusionne les résultats."
status: accepted
proposed_date: "2026-12-31"
accepted_date: "2026-12-31"
deciders:
  - Propriétaire du projet
affected_components:
  - Agent (Microsoft Agent Framework)
  - Outil MCP search_rules
  - Service de recherche partagé
effort: M
tags:
  - module-grimoire
  - architecture
  - agent
  - recherche
asr_triggers:
  - kind: evolvability
    evidence: "Le moteur de recherche n'est pas arrêté (issue #22) et le modèle distant doit rester configurable."
    note: "Le découpage et la fusion ne doivent dépendre ni du moteur ni d'un fournisseur."
  - kind: availability
    evidence: "LOC-04 : sans modèle distant, les passages restent consultables."
    note: "La recherche doit fonctionner sans l'agent."
success_criteria:
  - metric: "Une question à plusieurs intentions garde des passages pour chacune et liste les requêtes lancées"
    target: "Oui"
    measurement_window: "À chaque build"
    source: "Test Each_intent_keeps_its_passages_and_the_searches_are_listed"
  - metric: "Requêtes par appel de l'outil"
    target: "4 au plus"
    measurement_window: "À chaque build"
    source: "Test Only_four_intents_are_searched"
related:
  - path: docs/planning/adrs/0005-api-first.md
    relation: influenced-by
    note: "L'outil et l'opération de recherche de l'API partagent le même service."
---

# Retrieval agentique multi-intention dans l'application

**Module :** [MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md).

## Context

Une question de MJ peut porter sur plusieurs règles à la fois. Une seule recherche avec la phrase
entière favorise un sujet au détriment des autres. Le propriétaire du projet a demandé :

> « peux-tu mettre en place une mécanique d'agentic retrieval à la manière de ce qu'on fournit avec
> AI Search, sauf si Meilisearch gère déjà ce mécanisme (notamment le découpage de la question en
> plusieurs intent à envoyer au RAG pour retrouver des documents encore plus pertinents) »

[Azure AI Search](https://learn.microsoft.com/azure/search/agentic-retrieval-overview) fait
planifier des sous-requêtes par un modèle, les lance en parallèle et combine les résultats.
Meilisearch propose une
[API `/chats` expérimentale](https://www.meilisearch.com/docs/capabilities/agentic_search/advanced/chats_api),
à activer, où le moteur appelle lui-même le modèle et ne répond qu'en flux. La page consultée ne
décrit pas de découpage de la question en plusieurs intentions.

## Decision Drivers

- Des passages pour chaque partie de la question, avec page et livre pour la citation.
- Auto-hébergeable et neutre vis-à-vis du moteur de recherche et du fournisseur du modèle.
- Passages consultables sans modèle.
- Peu de code à maintenir et une latence acceptable en partie.

## Considered Options

1. **API `/chats` de Meilisearch.**
2. **Retrieval agentique d'Azure AI Search.**
3. **Appel séparé à un modèle planificateur**, puis recherche, puis appel de réponse.
4. **L'agent découpe lui-même** et appelle un outil de recherche multi-requêtes.

## Decision Outcome

Option retenue : **4**. Elle reprend le principe demandé (planifier, chercher en parallèle,
fusionner) avec Microsoft Agent Framework, sans lier l'application à un moteur.

| Critère | 1. Meilisearch `/chats` | 2. Azure AI Search | 3. Planificateur séparé | 4. Agent et outil |
|---------|-------------------------|--------------------|-------------------------|-------------------|
| Auto-hébergeable | Oui | Non | Oui | Oui |
| Dépend d'un moteur | Oui | Oui | Non | Non |
| Appels au modèle pour une question simple | Gérés par le moteur | Planification, puis réponse | 2 | 2 |
| Maturité ou code à écrire | Expérimental | Service géré | Planificateur et réponse | Outil et consignes |

Fonctionnement :

- l'agent doit appeler `search_rules(queries[])` avant de répondre, avec une requête courte par
  intention, dans la langue du livre, 4 au maximum ;
- le service lance les requêtes en parallèle, écarte les scores trop faibles, garde une page une
  fois par requête, puis entrelace les résultats par rang pour qu'aucune intention n'écrase les
  autres ;
- le budget est d'environ trois passages par intention, borné entre 6 et 10 ;
- une seule recherche complémentaire est demandée s'il manque une partie de la réponse, et la boucle
  d'outils est limitée à 4 tours ;
- l'outil MCP tourne dans le processus de l'application et appelle le même service que
  `POST /api/v1/search` ; une panne de l'outil n'est jamais présentée comme une absence de règle ;
- sans modèle, ou si le modèle échoue ou dépasse 120 secondes, la question est cherchée telle quelle
  et les passages sont affichés.

### Consequences

- Positif : le découpage, la fusion et les citations restent sous le contrôle du projet.
- Positif : changer de moteur ne touche pas l'agent.
- Négatif : la qualité du découpage dépend du modèle configuré et n'est pas mesurée sur de vraies
  questions ([issue #22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)).
- Négatif : pas de reclassement sémantique après la recherche, contrairement à Azure AI Search.
- Négatif : la réponse attend au moins deux échanges avec le modèle.
- Neutre : sans modèle, il n'y a pas de découpage en intentions.

### Confirmation

- Tests `Each_intent_keeps_its_passages_and_the_searches_are_listed`,
  `Only_four_intents_are_searched` et `A_search_without_any_query_is_refused`.
- La réponse de l'API liste les requêtes tentées.

## Pros and Cons of the Options

### API /chats de Meilisearch

- Positif : presque aucun code de recherche ni de génération.
- Négatif : expérimentale, propre à Meilisearch, et le moteur détient l'accès au modèle.
- Négatif : la forme des citations et le repli sans modèle échappent à l'application.

### Retrieval agentique d'Azure AI Search

- Positif : planification, reclassement et journal d'activité fournis.
- Négatif : service géré, donc pas d'installation autonome pour un projet ouvert.

### Appel séparé à un modèle planificateur

- Positif : découpage testable à part, avec un petit modèle.
- Négatif : un appel de plus et une consigne de plus à maintenir.

### L'agent découpe lui-même

- Positif : réutilise l'agent et l'outil existants ; il peut compléter une recherche insuffisante.
- Négatif : le découpage n'est pas garanti, seulement demandé par les consignes et le schéma.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Le modèle n'envoie qu'une requête pour une question composée | Consignes et schéma de l'outil ; recherche complémentaire ; à mesurer avec l'issue #22. |
| Boucle d'outils trop longue | 4 tours au plus et 120 secondes. |
| Instructions cachées dans un passage | Les consignes traitent les passages comme des données ; l'outil est en lecture seule. |

## Rollback / Exit Strategy

L'outil accepte une seule requête aussi bien que plusieurs. Un planificateur séparé ou un moteur
fournissant ce découpage peut le remplacer derrière le même service, sans changer l'API. À
réexaminer après les mesures de l'issue #22, ou si les réponses deviennent trop lentes en partie.

## Affected Components

- Agent : consignes, schéma de l'outil et limites de la boucle.
- Outil MCP : requêtes multiples, dédupliquées et bornées.
- Service de recherche : recherches parallèles et fusion par rang.

## More Information

- L'agent et son client modèle sont instrumentés avec OpenTelemetry ; les spans de l'agent, des
  appels au modèle et de l'outil permettent de suivre un tour. Aspire Dashboard fournit un
  diagnostic local éphémère, et un autre backend OTLP peut être configuré sans changer l'agent.
  Le repli sans modèle ne lance pas l'agent. Voir le
  [README, Agent diagnostics](../../../README.md#agent-diagnostics). L'agent s'appelle
  `MerlAIn.Agent.Chat` dans le tableau de bord ([ADR 0009](0009-noms-stables-des-services-observabilite.md)).
- Ne tranche ni le moteur de recherche, ni les modèles, ni les embeddings.
- Documentations Meilisearch et Azure AI Search consultées le 2026-12-31.
- Proposé à partir de la demande du propriétaire du projet.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-31 par le propriétaire du projet.
