---
id: "0010"
title: "Import des livres dans un worker séparé, par pub/sub Dapr"
description: "L'import d'un livre sort de l'API : l'API publie l'identifiant du livre par Dapr pub/sub, un worker de la même image le reçoit, et un bail en base garantit un seul importeur par livre."
status: accepted
proposed_date: "2026-12-31"
accepted_date: "2027-01-01"
deciders:
  - Propriétaire du projet
affected_components:
  - API (publication des demandes d'import, bail, balayeur)
  - Worker d'import (commande --import-worker)
  - Docker Compose (broker Valkey, sidecars Dapr, worker)
  - Export OpenTelemetry (service MerlAIn.Worker.Import)
effort: M
tags:
  - module-core
  - architecture
  - dapr
  - import
asr_triggers:
  - kind: scalability
    evidence: "Issue #28 : « several workers can run as competing consumers »."
    note: "L'OCR d'un livre dure des minutes dans le processus qui sert aussi les requêtes HTTP, et un seul processus le fait."
  - kind: availability
    evidence: "Issue #28 : « A book is never left Queued or Processing for good »."
    note: "Mesuré : le message d'un worker tué n'est jamais redélivré, et la redélivraison par défaut rejoue un import déjà réussi."
  - kind: maintainability
    evidence: "AC-MVP-034 : le profil local documenté fonctionne « sans Dapr ou service agent heberge obligatoire »."
    note: "L'import doit rester possible dans le processus de l'API, sans broker, sidecar ni worker."
success_criteria:
  - metric: "Livres importés en même temps par deux importeurs"
    target: "Aucun : le bail en base réserve chaque livre à un seul importeur"
    measurement_window: "À chaque build"
    source: "Tests ImportLeaseTests (deux importeurs en course, bail perdu, bail renouvelé)"
  - metric: "Livres laissés Queued ou Processing sans bail valide ni message"
    target: "Aucun au-delà du délai de balayage"
    measurement_window: "À chaque build, et à la recette manuelle avec un worker tué"
    source: "Tests du balayeur (ImportLeaseTests) ; recette manuelle du 2026-12-31 (section Confirmation)"
  - metric: "Ports publiés sur l'hôte par le broker, les sidecars et les workers"
    target: "Aucun"
    measurement_window: "À chaque modification du fichier Compose"
    source: "Modèle rendu par docker compose config"
  - metric: "Import sans Dapr"
    target: "Fonctionnel : dans le processus (tests, dotnet run) et dans Compose avec IMPORT_QUEUE=InProcess"
    measurement_window: "À chaque build, et à la recette manuelle"
    source: "Tests BookImportTests ; recette manuelle du 2026-12-31 (section Confirmation)"
related:
  - path: docs/planning/adrs/0003-communications-internes-dapr.md
    relation: influences
    note: "Amende l'ADR 0003 : pub/sub pour l'import, sidecars avant l'acceptation du jalon, un sidecar par conteneur sous forme de service Compose."
  - path: docs/planning/adrs/0009-noms-stables-des-services-observabilite.md
    relation: influences
    note: "Le worker devient le service MerlAIn.Worker.Import, avec un identifiant d'instance distinct par réplica."
  - path: docs/planning/adrs/0005-api-first.md
    relation: influences
    note: "Ajoute la commande hôte --import-worker aux exceptions listées : un rôle de processus, pas une capacité."
  - path: docs/planning/adrs/0008-import-pdf-et-decoupage-par-titres.md
    relation: informational
    note: "Le contenu de l'import ne change pas, seul le processus qui l'exécute."
  - path: docs/planning/adrs/0011-service-de-recherche-invocation-dapr.md
    relation: influenced-by
    note: "Proposé le 2027-01-01 : l'invocation de service synchrone, « non applicable ici » faute d'appelant, a son premier appelant (le service de recherche)."
---

# Import des livres dans un worker séparé, par pub/sub Dapr

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md). L'import concerne les livres de
règles de [Grimoire](../../product/prd/merlain-grimoire-prd.md).

## Context

L'import d'un livre (lecture du PDF, OCR, découpage par titres, indexation ;
[ADR 0008](0008-import-pdf-et-decoupage-par-titres.md)) tourne dans le processus de l'API : une file
en mémoire et un service d'arrière-plan le traitent, un livre à la fois. Un import peut durer des
minutes et occuper le processeur du processus qui sert aussi les requêtes HTTP ; il ne se répartit
pas sur plusieurs processus ; et c'est un balayage au démarrage qui le reprend après un arrêt.

Le 2026-12-31, le propriétaire du projet a demandé de commencer le travail Dapr par ce consommateur
([issue #28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28)) :

> « On 2026-12-31 the owner asked to start the Dapr work now and to begin with the import worker,
> which is the first identified asynchronous consumer: the API queues an import, a separate worker
> container answers it, and several workers can run as competing consumers. »

> « Je veux maintenant que tu implémentes l'issue 28 Github, pour séparer le worker des imports. »

L'[ADR 0003](0003-communications-internes-dapr.md), accepté, ne le permet pas encore :

> « Pas de pub/sub, d'acteurs ni d'événements sans consommateur asynchrone identifié. »
>
> « Un sidecar par service applicatif (`network_mode: "service:<app>"`) et des identifiants de
> service stables ; invocation synchrone uniquement. »

L'import est ce consommateur asynchrone identifié. Le PRD du livre de règles garde cependant une
contrainte, que cet ADR ne modifie pas :

> « Quand un profil local documente est lance, les deux parcours fonctionnent avec parseur, index
> et recuperation locaux sans Dapr ou service agent heberge obligatoire. »
> ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md), AC-MVP-034)

L'issue #28 demande que cet ADR soit accepté par le propriétaire avant tout code. Le propriétaire a
demandé directement l'implémentation : le code a été livré avec cet ADR, encore `proposed`, et le
propriétaire l'a accepté le 2027-01-01. Un retour en arrière se fait en désactivant la file Dapr
(voir Rollback).

## Decision Drivers

- Sortir l'OCR du processus qui sert les requêtes HTTP, et permettre plusieurs workers (issue #28).
- Un livre n'est jamais perdu ni importé deux fois, quoi qu'il arrive à un worker, à un sidecar ou au
  broker.
- Rester utilisable sans Dapr : `dotnet run`, les tests et le profil local documenté (AC-MVP-034).
- Rester open source et auto-hébergeable, et proportionné à une application locale.
- Ne publier aucun port de plus sur l'hôte.

## Considered Options

1. **Garder la file en mémoire dans l'API.**
2. **Un worker séparé qui interroge la base**, sans broker.
3. **Dapr Workflow** pour l'import.
4. **Pub/sub Dapr, avec la redélivraison du broker comme filet de sécurité.**
5. **Pub/sub Dapr, avec un bail en base** et un balayeur qui republie ; redélivraison du broker
   désactivée.

## Decision Outcome

Option retenue : **5**, acceptée par le propriétaire du projet le 2027-01-01.

| Critère | 1. File en mémoire | 2. Interrogation de la base | 3. Dapr Workflow | 4. Redélivraison du broker | 5. Bail en base |
|---------|--------------------|-----------------------------|------------------|----------------------------|-----------------|
| Import hors du processus de l'API | Non | Oui | Oui | Oui | Oui |
| Plusieurs workers en concurrence | Non | Oui | Oui | Oui | Oui |
| Un livre n'est jamais laissé en attente | Au démarrage seulement | Oui | Oui | Non (mesuré) | Oui |
| Un livre n'est pas importé deux fois | Oui | Oui | Oui | Non (mesuré) | Oui |
| Utilisable sans Dapr | Oui | Oui | Non | Non | Oui (file en mémoire) |
| Composants ajoutés à Compose | Aucun | Un worker | Service de placement, magasin d'état, worker | Broker, sidecars, worker | Broker, sidecars, worker |
| Sort du périmètre de l'issue #28 | Non | Non | Oui | Non | Non |

### Ce qui est décidé

1. **Publication.** Après l'enregistrement du livre, à l'envoi comme à la relance, l'API publie
   `{"bookId":"<guid>"}` (l'identifiant seul) sur le sujet `book.import.requested` du composant
   `pubsub`. Un échec de publication ne fait pas échouer la requête : le livre reste `Queued` et le
   balayeur le republie. Le contrat HTTP et le document OpenAPI ne changent pas.
2. **Réception.** Le worker s'abonne par un flux (`SubscribeAsync`) que sa boucle de supervision
   rouvre quand le sidecar ou le broker revient. Il n'utilise ni `AddDaprMessaging` ni `[DaprTopic]` :
   ils imposent un délai de traitement de 30 secondes, et, générés dans l'assemblage commun, ils
   feraient aussi s'abonner l'API.
3. **Bail.** Le livre porte un propriétaire de bail et une échéance. Un importeur le réclame par une
   mise à jour conditionnelle, le renouvelle toutes les `LeaseSeconds / 3`, écrit chaque page dans une
   transaction qui touche d'abord la ligne du bail, et le rend à l'arrêt. Le message n'est qu'un
   indice : seul le bail décide qui importe, et un doublon est acquitté puis ignoré.
4. **Balayeur.** À l'envoi et à la relance, le livre reçoit une échéance de grâce
   (`RequeueAfterSeconds`) sans propriétaire. À chaque intervalle (`SweepIntervalSeconds`), les
   livres `Queued` ou `Processing` sans bail valide sont republiés ; une mise à jour conditionnelle
   désigne un seul balayeur par intervalle. Un worker arrêté ou tué reprend donc à la page suivante
   non enregistrée, et une publication perdue n'est qu'un retard.
5. **Redélivraison du broker désactivée** (`redeliverInterval` et `processingTimeout` à 0), avec
   `concurrency` et `queueDepth` à 1. La redélivraison par défaut a renvoyé un import de 100 secondes
   15 secondes après sa réussite, et le message d'un worker tué n'est jamais renvoyé : elle ne
   protège de rien ici. Le bail et le balayeur sont le filet de sécurité.
6. **Conditionnement.** La même image, démarrée avec la commande `--import-worker`. L'issue écrit
   « commande `worker` » ; l'orthographe suit celle des commandes existantes (`--admin-*`,
   `--replay`). Le worker ne migre pas la base (l'API en est propriétaire), n'ouvre aucune session,
   ne sert ni API ni client web, et n'embarque pas l'agent : il répond seulement `/health`, 200
   quand il est abonné et 503 sinon. L'[ADR 0005](0005-api-first.md) ne liste que `--admin-setup`,
   `--admin-reset` et `--replay` comme commandes hôte et refuse tout autre outil en revue : cet ADR
   y ajoute `--import-worker`, qui est un rôle de processus et non une capacité. L'import reste
   déclenché par les opérations de l'API (envoi et relance) ; le worker n'expose aucune opération et
   le contrat OpenAPI ne change pas.
7. **Broker.** Valkey 8.1, protégé par un mot de passe pris dans `.env`, persistant (fichier
   append-only) et non publié. L'issue #28 consigne ce choix comme une décision du propriétaire
   (« Valkey by default [...] owner decision of 2027-01-01 »). Le composant Dapr reste
   `pubsub.redis` : passer à Redis est un changement de ligne d'image. Redis a changé de licence
   avec la version 7.4 (RSALv2 et SSPLv1), puis ajouté l'AGPLv3 avec la version 8 ; Valkey est sous
   BSD-3-Clause.
8. **Sidecars.** Un par conteneur applicatif, service Compose ordinaire joint par son nom, avec les
   identifiants stables `merlain-api` et `merlain-import-worker`. Un second worker (profil Compose
   `workers`) a son propre sidecar du même identifiant : les deux workers se partagent les demandes.
   Aucun port n'est publié sur l'hôte.
9. **Sans Dapr.** `Import:Queue` vaut `InProcess` par défaut dans le code : `dotnet run` et les tests
   n'ont besoin de rien. Compose passe `Dapr` par défaut (`IMPORT_QUEUE`) ; avec
   `IMPORT_QUEUE=InProcess` et `docker compose up -d app`, l'import tourne dans l'API sans aucun
   service Dapr. C'est le profil local documenté d'AC-MVP-034, qui n'est donc pas amendé.
10. **Observabilité.** Le worker est le service `MerlAIn.Worker.Import`, avec un identifiant
    d'instance par réplica ([ADR 0009](0009-noms-stables-des-services-observabilite.md), étendu).

### Ce qui change dans les ADR acceptés

| L'ADR dit | Cet ADR décide |
|-----------|----------------|
| ADR 0003 : « Pas de pub/sub [...] sans consommateur asynchrone identifié » | Le pub/sub est permis pour l'import des livres, premier consommateur asynchrone identifié. Tout autre usage demande le sien. |
| ADR 0003 : critère de succès « Conteneurs Dapr dans le fichier Compose du premier jalon : Aucun », Confirmation « aucun composant Dapr », composants touchés « aucun changement Dapr au premier jalon ; sidecars ensuite » | Ne tiennent plus : le fichier Compose contient un broker, des sidecars et un worker. |
| ADR 0003 : déclencheur « le démarrage des fondations du parcours campagne » | Les sidecars arrivent avant la recette du premier jalon ([issue #26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26), déploiement sur le réseau local), à laquelle le critère « aucun conteneur Dapr » de l'ADR 0003 se mesurait. |
| ADR 0003 : « Un sidecar par service applicatif (`network_mode: "service:<app>"`) » | Un sidecar par conteneur applicatif, service Compose ordinaire joint par son nom : la seconde forme que l'issue #28 permet. Raison, mesurée sur Podman 6.2 : un sidecar qui partage l'espace réseau de son application reste isolé quand seul le conteneur de l'application redémarre (par exemple après un arrêt par manque de mémoire pendant l'OCR), et rien ne le relance puisqu'il n'a pas planté. De plus, avec `--scale`, deux sidecars se sont attachés au premier réplica et le second n'en avait aucun. |
| ADR 0003 : « invocation synchrone uniquement » et « aucun port Dapr publié sur l'hôte » | Le pub/sub est le seul bloc Dapr utilisé ; l'invocation synchrone ne l'est toujours pas (aucun appelant) ; aucun port n'est publié. La base, la recherche et le stockage objet gardent leurs protocoles natifs. |
| ADR 0005 : « Exceptions : `--admin-setup` et `--admin-reset` [...] `--replay` [...]. Tout autre outil hôte est refusé en revue. » | `--import-worker` s'ajoute aux exceptions listées : un rôle de processus, pas une capacité (voir le conditionnement ci-dessus). |

### Invariants

- Le message est un indice, jamais l'autorité : le bail en base décide, et la perte d'un message
  n'est qu'un retard, borné par le balayeur.
- La redélivraison du broker reste désactivée, sinon un import réussi peut être rejoué.
- Le gestionnaire de messages ne lève jamais d'exception (une exception défait l'abonnement) : il
  ne renvoie `Drop` que pour une charge mal formée, et acquitte tout le reste.
- Le bail n'est pas un jeton de clôture : un détenteur gelé au-delà de son bail peut encore écrire
  une page, ce que la transaction gardée et le renouvellement bornent à une écriture.
- `AddDaprMessaging` et `[DaprTopic]` ne sont pas utilisés ; le projet retire leur générateur de
  code de la compilation.

### Hors périmètre

- **Non applicable ici :** l'invocation synchrone Dapr et les contrats partagés de l'issue #4, faute
  d'appelant. L'issue #28 reste ouverte (« Part of #28 »).
- **Hors périmètre de l'issue :** acteurs et Dapr Workflow, autorisation par Dapr, mTLS sur un seul
  hôte, boîte d'envoi (outbox), haute disponibilité du broker, réindexation manuelle hors de l'API,
  annulation d'un import en cours, mise à l'échelle automatique, pub/sub pour autre chose que
  l'import des livres.

### Consequences

- Positif : l'OCR ne concurrence plus les requêtes HTTP, et un worker de plus tient en un profil
  Compose.
- Positif : un import interrompu reprend à la page suivante non enregistrée, y compris quand le
  worker est tué ; le livre n'est ni perdu ni importé deux fois.
- Positif : sans Dapr, rien ne change pour `dotnet run`, les tests et le mode en processus.
- Négatif : trois services de plus dans le Compose par défaut (broker, deux sidecars) et un
  conteneur worker ; `docker compose down -v` supprime aussi les données du broker.
- Négatif : un worker occupé garde jusqu'à deux demandes qu'un worker libre pourrait prendre
  (mesuré) ; le balayeur les republie après le délai de grâce. C'est un retard, pas une perte.
- Négatif : un `.env` existant doit recevoir `VALKEY_PASSWORD`, sinon Compose refuse de démarrer, y
  compris pour l'application seule.
- Négatif : les valeurs par défaut du bail (120 s), du délai de grâce (300 s) et du balayage (30 s)
  sont des choix que la recette n'a pas éprouvés (elle a tourné avec 15, 20 et 5 s pour voir un
  bail expirer en quelques secondes) ; chacune est un réglage.
- Négatif : une demande envoyée dans les secondes qui suivent l'arrêt d'un worker peut être lue par
  son sidecar qui s'éteint, et perdue avec lui (mesuré : 2 s après l'arrêt, perdue ; 30 s après,
  conservée par le broker). Le balayeur la reprend après le délai de grâce : un retard, pas une
  perte.
- Négatif : quand la publication du balayeur échoue elle aussi (broker ou sidecar arrêté),
  l'élection du livre est déjà consommée : la tentative suivante n'a lieu qu'après
  `RequeueAfterSeconds` (5 minutes par défaut), pas au balayage suivant. Mesuré avec 20 secondes.
- Négatif : le sidecar n'a pas de test de santé dans Compose (l'image n'a pas de shell, mesuré) ;
  l'état du worker se lit sur son `/health`, qui répond 503 tant qu'aucun abonnement n'est établi.
- Neutre : le tableau de bord montre le worker comme un service à part, et chaque réplica comme une
  ressource.

### Confirmation

- Tests d'import : `ImportLeaseTests` (deux importeurs en course, bail perdu ou renouvelé, balayeur,
  reprise), `ImportMessageHandlerTests`, `ImportSubscriberTests`, `ImportRegistrationTests`,
  `ImportWorkerTests` et `BookImportTests` (mode en processus).
- Test d'adaptateur `ImportDaprSidecarTests` contre un vrai sidecar et un vrai broker : ignoré tant
  que `MERLAIN_DAPR_TEST_GRPC_ENDPOINT` n'est pas défini, comme les tests de contrat S3.
- Test de télémétrie du worker : `The_import_worker_exports_under_its_own_name_with_an_instance_id_per_replica`.
- Revue du modèle rendu par `docker compose config` : aucun port sur le broker, les sidecars et les
  workers ; aucun `network_mode`.
- Test de contrat OpenAPI : le document est inchangé.
- Recette manuelle du 2026-12-31 sur une vraie pile Podman (daprd 1.19.3, Valkey 8.1.13,
  PostgreSQL 17, Tesseract), avec un bail de 15 s : import par le worker seul ; worker tué
  (relancé par la politique de redémarrage, import repris à la page suivante) ou arrêté
  proprement (bail libéré aussitôt) ; sidecar du worker, API, broker ou sidecar de l'API arrêtés
  tour à tour ; deux workers (livres répartis, un seul démarrage par livre, un worker tué remplacé
  par l'autre) ; mode en processus (`IMPORT_QUEUE=InProcess`) sans Valkey, sidecar ni worker. Aucun
  livre perdu ni importé deux fois. Mesuré : un worker tué repart en 1,7 s et reprend à la page
  suivante ; un arrêt propre rend le bail en 1,3 s ; un import de 105 s avec un bail de 15 s ne
  démarre qu'une fois ; six livres déposés ensemble se répartissent entre deux workers en 85 s,
  contre environ 150 s à la suite ; avec le broker ou le sidecar de l'API arrêté, l'envoi répond 201
  en 5,4 s et 3,1 s et le balayeur reprend le livre une fois le service revenu.
- Le bail, le battement et le balayeur ont tourné sur PostgreSQL sans erreur.
- Aspire Dashboard 17.0.1, lu par son API de télémétrie et dans son interface : le service
  `MerlAIn.Worker.Import` (une ressource par réplica), et une même trace pour `POST /api/v1/books/`
  et `import book`. L'import s'affiche à côté de l'envoi, pas dessous : son span parent, créé à la
  publication, n'est pas exporté.
- Non vérifié : la construction de l'image à partir du `Dockerfile` (la machine Podman n'atteignait
  ni npm ni NuGet : l'image a été assemblée à partir d'une publication faite sur l'hôte), Docker
  (la recette a tourné sur Podman), un vrai Redis (Valkey seulement), et les durées par défaut sur
  un gros livre.

## Pros and Cons of the Options

### 1. File en mémoire dans l'API

- Positif : rien à ajouter ; c'est l'état actuel.
- Négatif : l'OCR reste dans le processus HTTP et ne se répartit pas ; ne répond pas à l'issue #28.

### 2. Worker qui interroge la base

- Positif : un composant de moins (pas de broker ni de sidecar) ; le bail suffit à répartir.
- Négatif : une latence d'interrogation ou une charge permanente sur la base ; ne lance pas le
  travail Dapr que le propriétaire a demandé de commencer par l'import.

### 3. Dapr Workflow

- Positif : reprise et état d'exécution fournis.
- Négatif : repose sur le moteur d'acteurs de Dapr, donc sur un service de placement et un magasin
  d'état en plus (le sidecar signale déjà « Actor runtime disabled: placement service is not
  configured » quand il n'y en a pas) ; hors périmètre de l'issue #28, et l'ADR 0003 prévient que le
  retenir obligerait à réviser sa décision.

### 4. Pub/sub Dapr avec la redélivraison du broker

- Positif : aucun bail ni balayeur à écrire.
- Négatif : mesuré, elle rejoue un import réussi (100 s d'import, renvoyé 15 s après la réussite) et
  ne renvoie jamais le message d'un worker tué. Elle ne garantit ni l'unicité ni la reprise.

### 5. Pub/sub Dapr avec un bail en base (retenue)

- Positif : l'unicité et la reprise viennent de la base, que le projet possède déjà ; le broker ne
  porte qu'un indice.
- Négatif : un bail, un renouvellement et un balayeur à maintenir, et un broker de plus à exploiter.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Le code a été livré avant l'acceptation de cet ADR, alors que l'issue #28 la demande avant le code | Levé : le propriétaire a accepté l'ADR le 2027-01-01. Le retour arrière reste décrit plus bas et ne touche ni le contrat ni les données. |
| Un worker occupé garde deux demandes pendant qu'un autre est libre | `concurrency` et `queueDepth` à 1 ; le balayeur republie après le délai de grâce ; risque accepté. |
| Un détenteur gelé écrit une page après la perte de son bail | Écritures gardées dans une transaction et renouvellement ; borné à une écriture ; documenté. |
| Les durées par défaut du bail sont mal adaptées à un gros livre ou à une machine lente | Chacune est un réglage `Import__*` ; la recette les réduit pour prouver le mécanisme. |
| Le sidecar ou le broker est injoignable | Le worker répond 503 sur `/health` ; une publication échouée est reprise par le balayeur ; le flux se rouvre seul. |
| Le propriétaire veut finalement Redis, pas Valkey (l'issue #28 retient Valkey par défaut) | Un changement de ligne d'image ; le composant ne change pas. Seul Valkey a tourné (aucun vrai Redis). |
| Un `.env` existant n'a pas `VALKEY_PASSWORD` | Compose s'arrête avec un message qui nomme la variable ; `.env.example` la liste. |
| Les mises à jour conditionnelles sur des dates diffèrent entre SQLite et PostgreSQL | Tests sur SQLite et recette manuelle sur PostgreSQL, passée sans erreur. |

## Rollback / Exit Strategy

Le retour au mode en processus ne touche ni les données ni le contrat HTTP : mettre
`IMPORT_QUEUE=InProcess` dans `.env` et démarrer l'application seule (`docker compose up -d app`).
Pour retirer Dapr du fichier Compose, supprimer le broker, les sidecars et les workers ; les deux
colonnes de bail du livre restent sans effet. Déclencheur : un mécanisme de bail qui se révèle
instable à l'usage, ou une nouvelle décision du propriétaire.

## Affected Components

- API : l'interface de file d'import et ses deux adaptateurs (en processus et Dapr), le bail, le
  balayeur, l'enregistrement par rôle.
- Worker d'import : la commande `--import-worker`, son abonnement et son `/health`.
- Docker Compose : le broker Valkey, les sidecars `app-dapr` et `import-worker-dapr`, le worker, le
  second worker optionnel (profil `workers`), les composants Dapr de `infra/dapr/components`.
- Export OpenTelemetry : le service `MerlAIn.Worker.Import`.

## More Information

- [Abonnements en flux Dapr](https://docs.dapr.io/developing-applications/building-blocks/pubsub/subscription-methods/#streaming-subscriptions),
  [composant pub/sub Redis](https://docs.dapr.io/reference/components-reference/supported-pubsub/setup-redis-pubsub/)
  et [magasin de secrets par variables d'environnement](https://docs.dapr.io/reference/components-reference/supported-secret-stores/envvar-secret-store/).
- Versions relevées le 2026-12-31 : Dapr 1.19.3 (Apache-2.0), SDK `Dapr.Messaging` 1.19.1, Valkey
  8.1.13 (BSD-3-Clause).
- Les mesures citées (redélivraison, worker tué, sidecar arrêté, répartition entre deux sidecars,
  accaparement de demandes, sidecar isolé après le redémarrage de son application) ont été faites
  avec le vrai sidecar, Valkey et le SDK, sous Podman.
- À l'acceptation, l'ADR 0003 et l'ADR 0005 ont reçu un renvoi vers cet ADR ; le texte de leur
  décision n'est pas modifié.
- Le 2027-01-01, l'[ADR 0011](0011-service-de-recherche-invocation-dapr.md) (proposé) met en œuvre
  pour la première fois l'invocation de service synchrone, « non applicable ici » ci-dessus, avec le
  service de recherche. Le texte de la décision ci-dessus n'est pas modifié.
- Proposé le 2026-12-31 à partir de la demande du propriétaire du projet ; rédigé avec l'assistance
  d'une IA ; accepté le 2027-01-01 par le propriétaire du projet.
