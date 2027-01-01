---
id: "0009"
title: "Noms stables des services dans l'observabilité"
description: "Chaque service logique de MerlAIn est exporté comme une ressource OpenTelemetry à nom fixe, de la forme MerlAIn.Api.<Capacité> ou MerlAIn.Agent.<Capacité>, avec un identifiant d'instance égal au nom."
status: proposed
proposed_date: "2026-12-31"
deciders:
  - Propriétaire du projet
affected_components:
  - API (export OpenTelemetry)
  - Service de recherche
  - Agent (Microsoft Agent Framework)
effort: S
tags:
  - module-core
  - architecture
  - observabilite
asr_triggers:
  - kind: operability
    evidence: "Demande du propriétaire du projet : des services aux noms qui ne bougent pas, comme MerlAIn.Agent.Chat, MerlAIn.Api.Search, MerlAIn.Api.Campaign ou MerlAIn.Agent.Designer."
    note: "Le tableau de bord listait une ressource par démarrage, avec un identifiant aléatoire dans son nom."
  - kind: evolvability
    evidence: "Les capacités à venir (campagnes, conception de scénarios) ont déjà des noms de service prévus."
    note: "Ajouter un service ne doit pas obliger à renommer les autres."
success_criteria:
  - metric: "Identifiant d'instance exporté par chaque service, à chaque démarrage"
    target: "Égal au nom du service"
    measurement_window: "À chaque build"
    source: "Test Each_service_exports_under_its_own_name_and_the_same_instance_id_at_every_start"
  - metric: "Texte d'une requête de recherche dans les spans du service de recherche"
    target: "Aucun"
    measurement_window: "À chaque build"
    source: "Test A_search_span_carries_counts_and_the_mode_but_never_the_query"
related:
  - path: docs/planning/adrs/0007-retrieval-agentique-multi-intention.md
    relation: influenced-by
    note: "L'agent et son outil de recherche sont les premiers services instrumentés."
---

# Noms stables des services dans l'observabilité

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md). `MerlAIn.Api.Search` et
`MerlAIn.Agent.Chat` désignent des composants de [Grimoire](../../product/prd/merlain-grimoire-prd.md) ;
les noms Campaign et Designer sont réservés à des modules envisagés.

## Context

Le tableau de bord Aspire listait la ressource de l'application sous des noms comme
`MerlAIn.Api-1a2b3c4d`, différents à chaque démarrage. Le SDK OpenTelemetry génère en effet un
identifiant d'instance (`service.instance.id`) aléatoire à chaque lancement, et le tableau de bord
distingue les ressources par nom et identifiant. Le propriétaire du projet a demandé des services
aux noms qui ne bougent pas :

> « possible pour toi de faire en sorte que les services aient des noms qui ne bougent pas
> (MerlAIn.Agent.Chat, MerlAIn.Api.Search, MerlAIn.Api.Campaign, MerlAIn.Agent.Designer, etc.) »

Il a ensuite accepté de garder un identifiant d'instance, à condition qu'il soit stable :

> « Gardons la mécanique d'instanceID dans ce cas, c'est ok ! Je veux juste que tu documentes
> l'arborescence que je t'ai demandée »

## Decision Outcome

Chaque service logique est exporté comme **sa propre ressource OpenTelemetry**, dont l'identifiant
d'instance est **égal au nom**. Une seule instance de chaque service tourne à la fois : le nom suffit
à l'identifier, et un redémarrage reste la même ressource.

Convention de nommage :

- `MerlAIn.Api.<Capacité>` : ce que fait l'API HTTP ;
- `MerlAIn.Agent.<Capacité>` : ce que fait un agent.

Arborescence :

```text
MerlAIn.Api                    Requêtes HTTP reçues par l'API
├── MerlAIn.Api.Search         Appels au moteur de recherche
└── MerlAIn.Api.Campaign       Prévu : campagnes
MerlAIn.Agent.*                Les agents (une famille de noms, pas un service)
├── MerlAIn.Agent.Chat         L'agent du Grimoire
└── MerlAIn.Agent.Designer     Prévu : l'agent de conception
```

| Service | État | Contenu |
|---------|------|---------|
| `MerlAIn.Api` | Émis | Requêtes HTTP reçues par l'API, et tous les logs de l'application. |
| `MerlAIn.Api.Search` | Émis | Appels au moteur de recherche : recherche, indexation, suppression d'un livre. |
| `MerlAIn.Api.Campaign` | Prévu | Campagnes, quand cette capacité existera. |
| `MerlAIn.Agent.Chat` | Émis | L'agent du Grimoire : tour de conversation, appels au modèle, appels d'outil. |
| `MerlAIn.Agent.Designer` | Prévu | L'agent de conception, quand il existera. |

Les noms prévus sont réservés, pas encore émis : ils n'apparaissent pas dans le tableau de bord
tant que rien ne les utilise. Les services d'un même tour partagent l'identifiant de trace de la
requête, donc le tableau de bord les relie.

Les logs de l'application, dont ceux des appels d'outil de l'agent, appartiennent tous à
`MerlAIn.Api` : les enregistreurs de l'hôte n'ont qu'une seule ressource. Chaque enregistrement
porte l'identifiant de trace et de span de la requête ou du tour qui l'a écrit.

Les services de recherche et de l'agent possèdent une source d'activité du même nom que le service
(et l'agent un compteur) ; les spans de `MerlAIn.Api` viennent de l'instrumentation ASP.NET Core. Les
spans du service de recherche portent des comptes et le mode de recherche, jamais le texte de la
requête, qui dérive des conversations ([ADR 0006](0006-conversations-limitees-a-la-session.md)).

### Consequences

- Positif : un nom lisible et constant dans le tableau de bord, utilisable dans des alertes ou des
  filtres.
- Positif : ajouter un service, c'est déclarer son nom, créer sa source et l'ajouter à la liste de
  l'export ; les autres ne changent pas.
- Négatif : un tableau de bord qui a déjà reçu des ressources à identifiant aléatoire les garde
  jusqu'à son redémarrage (`docker compose restart aspire-dashboard`).
- Négatif : si l'application tourne un jour en plusieurs réplicas, l'identifiant égal au nom les
  confondrait ; il faudra alors ajouter un suffixe par réplica.
- Négatif : les logs de l'agent apparaissent sous `MerlAIn.Api`, pas sous `MerlAIn.Agent.Chat`. Les
  répartir par service demanderait un fournisseur de logs par ressource, jugé disproportionné pour
  l'instant.
- Neutre : le tableau de bord montre l'application sous la forme de ses services, plus comme un
  bloc unique.

### Confirmation

- Tests `Each_service_exports_under_its_own_name_and_the_same_instance_id_at_every_start`,
  `The_application_exports_telemetry_when_an_otlp_endpoint_is_configured` (traces, métriques et
  logs sous `MerlAIn.Api`),
  `A_search_span_carries_counts_and_the_mode_but_never_the_query` et
  `A_failing_search_marks_its_span_without_recording_the_exception_message`.
- Non vérifié : l'affichage dans un vrai Aspire Dashboard (Docker n'est pas disponible sur l'hôte de
  développement).

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Renommer un service casse les filtres et alertes qui l'utilisent | Les noms sont déclarés en un seul endroit (`TelemetryServices`) et décrits ici. |
| Plusieurs réplicas confondus sous un même identifiant | Hors périmètre d'une application locale ; à revoir si le déploiement change. |

## Rollback / Exit Strategy

Revenir à une ressource unique `MerlAIn.Api` suffit : les sources d'activité gardent leur nom et les
traces restent reliées. Seuls les noms affichés par le tableau de bord changent.

## Affected Components

- Export OpenTelemetry : une ressource par service logique pour les traces et les métriques ; les
  logs gardent l'enregistreur de l'hôte, sous la ressource `MerlAIn.Api`.
- Service de recherche : un décorateur qui crée les spans de `MerlAIn.Api.Search`.
- Agent : la source d'activité et le compteur portent désormais le nom `MerlAIn.Agent.Chat`.

## More Information

- Documentation pour l'exploitation : [README, Agent diagnostics](../../../README.md#agent-diagnostics).
- Proposé à partir de la demande du propriétaire du projet ; rédigé avec l'assistance d'une IA, à
  valider par le propriétaire.
