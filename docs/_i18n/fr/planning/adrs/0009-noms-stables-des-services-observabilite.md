---
id: "0009"
title: "Noms stables des services dans l'observabilité"
description: "Chaque service logique de MerlAIn est exporté comme une ressource OpenTelemetry à nom fixe, de la forme MerlAIn.Api.<Capacité>, MerlAIn.Agent.<Capacité> ou MerlAIn.Worker.<Capacité>, avec un identifiant d'instance égal au nom, suivi d'un suffixe quand un service tourne en plusieurs réplicas."
status: accepted
proposed_date: "2026-12-31"
accepted_date: "2027-01-01"
deciders:
  - Propriétaire du projet
affected_components:
  - API (export OpenTelemetry)
  - Service de recherche
  - Agent (Microsoft Agent Framework)
  - Worker d'import (export OpenTelemetry)
effort: S
tags:
  - module-core
  - architecture
  - observabilite
asr_triggers:
  - kind: maintainability
    evidence: "Demande du propriétaire du projet : des services aux noms qui ne bougent pas, comme MerlAIn.Agent.Chat, MerlAIn.Api.Search, MerlAIn.Api.Campaign ou MerlAIn.Agent.Designer."
    note: "Le tableau de bord listait une ressource par démarrage, avec un identifiant aléatoire dans son nom."
  - kind: evolvability
    evidence: "Les capacités à venir (campagnes, conception de scénarios) ont déjà des noms de service prévus."
    note: "Ajouter un service ne doit pas obliger à renommer les autres."
  - kind: scalability
    evidence: "Issue #28 : « The worker is its own named telemetry service with a distinct instance id per replica »."
    note: "Plusieurs workers d'import peuvent tourner ensemble : chacun doit rester une ressource distincte, et la même à chaque redémarrage."
success_criteria:
  - metric: "Identifiant d'instance exporté par chaque service, à chaque démarrage"
    target: "Égal au nom du service, suivi de -<instance> pour un réplica du worker"
    measurement_window: "À chaque build"
    source: "Tests Each_service_exports_under_its_own_name_and_the_same_instance_id_at_every_start et The_import_worker_exports_under_its_own_name_with_an_instance_id_per_replica"
  - metric: "Texte d'une requête de recherche dans les spans du service de recherche"
    target: "Aucun"
    measurement_window: "À chaque build"
    source: "Test A_search_span_carries_counts_and_the_mode_but_never_the_query"
related:
  - path: docs/planning/adrs/0007-retrieval-agentique-multi-intention.md
    relation: influenced-by
    note: "L'agent et son outil de recherche sont les premiers services instrumentés."
  - path: docs/planning/adrs/0010-worker-import-pub-sub-dapr.md
    relation: influenced-by
    note: "Le worker d'import et ses réplicas viennent de l'ADR 0010."
  - path: docs/planning/adrs/0011-service-de-recherche-invocation-dapr.md
    relation: influenced-by
    note: "Avec le transport Dapr, MerlAIn.Api.Search est le processus du service de recherche, avec son identifiant d'application Dapr et son service Compose."
---

# Noms stables des services dans l'observabilité

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md). `MerlAIn.Api.Search` et
`MerlAIn.Agent.Chat` désignent des composants de [Grimoire](../../product/prd/merlain-grimoire-prd.md) ;
`MerlAIn.Worker.Import` est le worker d'import de ses livres ([ADR 0010](0010-worker-import-pub-sub-dapr.md)) ;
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

L'import des livres sort ensuite de l'API pour un worker, qui peut tourner en plusieurs réplicas
([ADR 0010](0010-worker-import-pub-sub-dapr.md)). L'issue #28 demande de le suivre dans le même
tableau de bord, sans confondre ses réplicas :

> « The worker is its own named telemetry service with a distinct instance id per replica (ADR 0009
> extended), and an import can be followed in the Aspire dashboard. »

## Decision Outcome

Chaque service logique est exporté comme **sa propre ressource OpenTelemetry**, dont l'identifiant
d'instance est **égal au nom**. Les services de l'API n'ont qu'une instance à la fois : le nom suffit
à les identifier, et un redémarrage reste la même ressource. Le worker d'import peut tourner en
plusieurs réplicas : le réglage `Import__WorkerInstance` de chacun s'ajoute au nom
(`<nom>-<instance>`), et reste le même à chaque démarrage de ce réplica ; laissé vide, l'identifiant
est le nom seul.

Convention de nommage :

- `MerlAIn.Api.<Capacité>` : ce que fait l'API HTTP ;
- `MerlAIn.Agent.<Capacité>` : ce que fait un agent ;
- `MerlAIn.Worker.<Capacité>` : ce que fait un worker d'arrière-plan.

Arborescence :

```text
MerlAIn.Api                    Requêtes HTTP reçues par l'API
├── MerlAIn.Api.Search         Appels au moteur de recherche (le service de recherche, avec le transport Dapr)
└── MerlAIn.Api.Campaign       Prévu : campagnes
MerlAIn.Agent.*                Les agents (une famille de noms, pas un service)
├── MerlAIn.Agent.Chat         L'agent du Grimoire
└── MerlAIn.Agent.Designer     Prévu : l'agent de conception
MerlAIn.Worker.*               Les workers d'arrière-plan (une famille de noms, pas un service)
└── MerlAIn.Worker.Import      Imports de livres reçus du broker (un identifiant par réplica)
```

| Service | État | Contenu |
|---------|------|---------|
| `MerlAIn.Api` | Émis | Requêtes HTTP reçues par l'API, et tous les logs de l'application. |
| `MerlAIn.Api.Search` | Émis | Appels au moteur de recherche : recherche, indexation, suppression d'un livre. Avec le transport Dapr ([ADR 0011](0011-service-de-recherche-invocation-dapr.md)), c'est le service de recherche, un processus à part : ses requêtes reçues et ses appels au moteur. |
| `MerlAIn.Api.Campaign` | Prévu | Campagnes, quand cette capacité existera. |
| `MerlAIn.Agent.Chat` | Émis | L'agent du Grimoire : tour de conversation, appels au modèle, appels d'outil. |
| `MerlAIn.Agent.Designer` | Prévu | L'agent de conception, quand il existera. |
| `MerlAIn.Worker.Import` | Émis | Imports de livres reçus du broker, les appels d'indexation de ces imports, et tous les logs du worker. |

Avec Dapr, un processus a aussi un identifiant d'application et un service Compose
([ADR 0010](0010-worker-import-pub-sub-dapr.md), [ADR 0011](0011-service-de-recherche-invocation-dapr.md)).
Le nom de télémétrie, l'identifiant d'application Dapr et le service Compose d'un même processus se
correspondent ainsi :

| Service de télémétrie | Identifiant d'application Dapr | Service Compose (et son sidecar) |
|-----------------------|--------------------------------|----------------------------------|
| `MerlAIn.Api` | `merlain-api` | `app` (`app-dapr`) |
| `MerlAIn.Api.Search` | `merlain-search` | `search` (`search-dapr`), le service de recherche, avec le transport Dapr |
| `MerlAIn.Worker.Import` | `merlain-import-worker` | `import-worker` (`import-worker-dapr`) et, avec le profil `workers`, `import-worker-2` (`import-worker-2-dapr`) : les réplicas partagent l'identifiant d'application |
| `MerlAIn.Agent.Chat` | aucun | aucun : l'agent tourne dans le processus de l'API |

Les noms de télémétrie servent aux tableaux de bord et aux alertes ; les identifiants d'application
servent à l'invocation de service (l'appelant nomme `merlain-search`) ; les services Compose servent
aux commandes (`docker compose logs search`).

Les noms prévus sont réservés, pas encore émis : ils n'apparaissent pas dans le tableau de bord
tant que rien ne les utilise. Les services d'un même tour partagent l'identifiant de trace de la
requête, donc le tableau de bord les relie ; un import commencé par un envoi continue la trace de
cet envoi, car le contexte de trace traverse le broker (vérifié, voir Confirmation). Le tableau de
bord l'affiche à côté de l'envoi, pas dessous : le span parent de l'import, créé à la publication,
n'est exporté par personne.

Les logs de l'application, dont ceux des appels d'outil de l'agent, appartiennent tous à
`MerlAIn.Api` : les enregistreurs de l'hôte n'ont qu'une seule ressource. Chaque enregistrement
porte l'identifiant de trace et de span de la requête ou du tour qui l'a écrit. Dans le worker,
l'hôte n'a que la ressource `MerlAIn.Worker.Import`, qui reçoit donc ses logs.

Les services de recherche, de l'agent et du worker possèdent une source d'activité du même nom que
le service (et l'agent un compteur) ; les spans de `MerlAIn.Api` viennent de l'instrumentation
ASP.NET Core. `MerlAIn.Api.Search` a deux formes, selon le transport de la recherche
([ADR 0011](0011-service-de-recherche-invocation-dapr.md)) :

- en processus (le défaut du code), l'API, le worker ou la commande appellent le moteur eux-mêmes : le
  worker exporte les spans d'indexation sous sa ressource (la source `MerlAIn.Api.Search` y est
  écoutée), pas sous une seconde ressource `MerlAIn.Api.Search` qui doublerait celle de l'API ;
- avec le transport Dapr (le défaut de Compose), un processus à part, le service de recherche,
  possède la ressource `MerlAIn.Api.Search` : ses spans sont ses requêtes reçues et ses appels au
  moteur. L'API et le worker n'exportent alors aucun span de recherche, puisque deux processus ne
  partagent pas une ressource. Le contexte de trace traverse les sidecars : les spans du service
  restent dans la trace de la requête de l'API ou de l'import du worker.

Les spans du service de recherche portent des comptes et le mode de recherche, jamais le texte de la
requête, qui dérive des conversations ([ADR 0006](0006-conversations-limitees-a-la-session.md)).

### Consequences

- Positif : un nom lisible et constant dans le tableau de bord, utilisable dans des alertes ou des
  filtres.
- Positif : ajouter un service, c'est déclarer son nom, créer sa source et l'ajouter à la liste de
  l'export ; les autres ne changent pas.
- Positif : un worker de plus est une ressource de plus, `MerlAIn.Worker.Import-<instance>`, et le
  même réplica garde la sienne d'un démarrage à l'autre.
- Négatif : un tableau de bord qui a déjà reçu des ressources à identifiant aléatoire les garde
  jusqu'à son redémarrage (`docker compose restart aspire-dashboard`).
- Négatif : le suffixe des réplicas est un réglage à tenir (`Import__WorkerInstance` distinct pour
  chaque worker) ; deux réplicas qui le laissent vide se confondent. L'API reste à une seule
  instance et n'a pas de suffixe.
- Négatif : les logs de l'agent apparaissent sous `MerlAIn.Api`, pas sous `MerlAIn.Agent.Chat`. Les
  répartir par service demanderait un fournisseur de logs par ressource, jugé disproportionné pour
  l'instant.
- Négatif : avec le transport Dapr, les spans d'une recherche ne sont plus sous la ressource de
  l'appelant : ils sont sous `MerlAIn.Api.Search`, reliés à la requête ou à l'import par la trace.
- Neutre : le tableau de bord montre l'application sous la forme de ses services, plus comme un
  bloc unique.

### Confirmation

- Tests `Each_service_exports_under_its_own_name_and_the_same_instance_id_at_every_start`,
  `The_import_worker_exports_under_its_own_name_with_an_instance_id_per_replica` (spans d'import et
  d'indexation sous la ressource du worker, avec et sans suffixe),
  `The_application_exports_telemetry_when_an_otlp_endpoint_is_configured` (traces, métriques et
  logs sous `MerlAIn.Api`),
  `A_search_span_carries_counts_and_the_mode_but_never_the_query`,
  `A_failing_search_marks_its_span_without_recording_the_exception_message` et
  `The_search_service_exports_its_requests_and_its_engine_calls_under_its_own_name_and_nothing_else`
  (le service de recherche sous sa ressource, avec ses requêtes reçues et ses appels au moteur).
- Aspire Dashboard 17.0.1 sur la pile Podman de la recette de l'ADR 0010, lu par son API de
  télémétrie et dans son interface : cinq ressources, `MerlAIn.Api`, `MerlAIn.Agent.Chat`,
  `MerlAIn.Api.Search` (imports en processus) et deux réplicas de `MerlAIn.Worker.Import`
  (identifiants d'instance `MerlAIn.Worker.Import` et `MerlAIn.Worker.Import-2`, que l'interface
  affiche `<nom>-<instance>` puisque le nom a deux instances), sans doublon après les arrêts, les
  redémarrages et les `SIGKILL` du worker et de l'API ; une trace unique pour `POST /api/v1/books/`
  (API) et `import book` (worker) avec ses spans d'indexation.
- Aspire Dashboard sur la pile Podman de la recette de l'ADR 0011 (2027-01-01), lu par son API de
  télémétrie (lancé en accès ouvert pour la lire) : les ressources `MerlAIn.Api`,
  `MerlAIn.Api.Search`, `MerlAIn.Worker.Import` et `MerlAIn.Agent.Chat` ; pour chaque recherche, le
  span `POST /internal/search/v1/queries` du service a le même identifiant de trace que le span de
  l'API, qui est son parent direct ; les spans d'indexation du service sont dans la trace du span
  `import book` du worker ; l'API n'exporte que ses spans ASP.NET Core et le worker que `import book` :
  aucun span de recherche venant de l'un ou de l'autre.
- Non vérifié : l'API de télémétrie d'un tableau de bord protégé par clé (la recette l'a lancé en
  accès ouvert pour la lire).

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Renommer un service casse les filtres et alertes qui l'utilisent | Les noms sont déclarés en un seul endroit (`TelemetryServices`) et décrits ici. |
| Deux réplicas du worker confondus sous un même identifiant | Chaque worker supplémentaire déclare son `Import__WorkerInstance` dans le Compose (le second fourni : `2`) ; le code ne le contrôle pas. |

## Rollback / Exit Strategy

Revenir à une ressource unique `MerlAIn.Api` suffit : les sources d'activité gardent leur nom et les
traces restent reliées. Seuls les noms affichés par le tableau de bord changent.

## Affected Components

- Export OpenTelemetry : une ressource par service logique pour les traces et les métriques ; les
  logs gardent l'enregistreur de l'hôte, sous la ressource `MerlAIn.Api` (`MerlAIn.Worker.Import`
  dans le worker).
- Service de recherche : un décorateur qui crée les spans de `MerlAIn.Api.Search` quand la recherche
  se fait en processus ; avec le transport Dapr, le processus du service de recherche, qui exporte
  ses requêtes reçues et ses appels au moteur.
- Agent : la source d'activité et le compteur portent désormais le nom `MerlAIn.Agent.Chat`.
- Worker d'import : sa propre ressource `MerlAIn.Worker.Import`, avec un identifiant d'instance par
  réplica.

## More Information

- Documentation pour l'exploitation : [README, Agent diagnostics](../../../README.md#agent-diagnostics).
- Le worker d'import et son déploiement : [ADR 0010](0010-worker-import-pub-sub-dapr.md).
- Le service de recherche, son identifiant d'application et son service Compose :
  [ADR 0011](0011-service-de-recherche-invocation-dapr.md).
- Proposé le 2026-12-31 à partir de la demande du propriétaire du projet ; rédigé avec l'assistance
  d'une IA ; accepté le 2027-01-01 par le propriétaire du projet.
