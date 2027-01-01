---
id: "0011"
title: "Service de recherche séparé, appelé par invocation de service Dapr"
description: "Le moteur de recherche devient un service MerlAIn à part (même image, commande --search-service) que l'API et le worker d'import appellent par l'invocation de service Dapr, sans SDK ; le mode en processus reste le défaut du code."
status: accepted
proposed_date: "2027-01-01"
accepted_date: "2027-01-01"
deciders:
  - Propriétaire du projet
affected_components:
  - API (client de recherche, enregistrement par rôle)
  - Worker d'import (client de recherche)
  - Service de recherche (commande --search-service)
  - Docker Compose (services search et search-dapr, limite de corps des sidecars)
  - Contrats internes (contracts/internal)
  - Export OpenTelemetry (service MerlAIn.Api.Search)
effort: M
tags:
  - module-core
  - architecture
  - dapr
  - recherche
asr_triggers:
  - kind: evolvability
    evidence: "Issue #28 : « Calls between application services use synchronous Dapr service invocation through the internal client interface, without business code changes »."
    note: "Le moteur de recherche est la seule frontière qui existe déjà dans le code (ISectionSearch) : elle devient le premier service appelé par invocation Dapr."
  - kind: maintainability
    evidence: "AC-MVP-034 : le profil local documenté fonctionne « sans Dapr ou service agent heberge obligatoire »."
    note: "Le transport en processus reste le défaut du code et du profil local ; Compose prend Dapr par défaut, et un réglage suffit pour s'en passer."
success_criteria:
  - metric: "Résultats de la suite de contrat de la recherche, par le transport en processus et par le transport Dapr"
    target: "Identiques : mêmes cas, mêmes résultats"
    measurement_window: "À chaque build"
    source: "SectionSearchContractTests, jouée par InProcessSectionSearchContractTests et DaprSectionSearchContractTests"
  - metric: "Contrat public contracts/openapi/merlain-api-v1.json"
    target: "Inchangé, octet pour octet"
    measurement_window: "À chaque build"
    source: "ContractTests.The_published_contract_matches_the_committed_snapshot et git diff"
  - metric: "Contrat interne contracts/internal/merlain-search-v1.json"
    target: "Conforme au document généré par le code"
    measurement_window: "À chaque build"
    source: "ContractTests.The_internal_search_contract_matches_the_committed_snapshot"
  - metric: "Ports publiés sur l'hôte par le service de recherche et son sidecar"
    target: "Aucun"
    measurement_window: "À chaque modification du fichier Compose"
    source: "Modèle rendu par docker compose config (au plus un port publié par défaut : l'application)"
  - metric: "Démarrage sans Dapr"
    target: "Fonctionnel : IMPORT_QUEUE=InProcess et docker compose up -d app, sans autre réglage"
    measurement_window: "À chaque modification du fichier Compose, et à la recette manuelle"
    source: "Recette manuelle du 2027-01-01 (section Confirmation)"
related:
  - path: docs/planning/adrs/0003-communications-internes-dapr.md
    relation: influences
    note: "Première utilisation de l'invocation de service synchrone que l'ADR 0003 prévoit, avec un client par service, une adresse réglable et des tests de contrat identiques avant et après."
  - path: docs/planning/adrs/0010-worker-import-pub-sub-dapr.md
    relation: influences
    note: "Rend applicable l'élément « Non applicable ici » de l'ADR 0010 : l'invocation synchrone a maintenant un appelant."
  - path: docs/planning/adrs/0005-api-first.md
    relation: influences
    note: "Ajoute la commande hôte --search-service, un rôle de processus comme --import-worker : aucune opération publique de plus."
  - path: docs/planning/adrs/0009-noms-stables-des-services-observabilite.md
    relation: influences
    note: "MerlAIn.Api.Search devient le nom d'un processus, avec son identifiant d'application Dapr et son service Compose."
---

# Service de recherche séparé, appelé par invocation de service Dapr

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md). La recherche concerne les livres de
règles de [Grimoire](../../product/prd/merlain-grimoire-prd.md).

## Context

Jusqu'ici, chaque processus qui cherche ou indexe appelle lui-même le moteur de recherche
(Meilisearch) : l'API (la recherche, l'outil de l'agent, la réindexation d'un livre), le worker
d'import (l'indexation page par page, puis le remplacement des passages du livre à la fin) et la
commande `--replay`. Tous passent par une seule interface, `ISectionSearch` (`IndexAsync`,
`ReplaceBookAsync`, `SearchAsync`), dont les échecs sont déjà une `SearchUnavailableException`. C'est
la seule frontière entre composants qui existe dans le code : l'agent de chat tourne dans le processus
de l'API avec ses conversations en mémoire ([ADR 0006](0006-conversations-limitees-a-la-session.md)),
et le worker d'import est alimenté par pub/sub, jamais appelé
([ADR 0010](0010-worker-import-pub-sub-dapr.md)).

Le 2027-01-01, le propriétaire du projet a déplacé Dapr dans le premier jalon :

> « Dapr n'est plus différé, donc avance sur le reste de #28 et toutes les autres issues associées à
> Dapr => Ca fait désormais partie du Jalon 1 »

Ce qu'il reste de l'[issue #28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28) après le worker
d'import (ADR 0010, [pull request 44](https://github.com/CoffeesoftDotDev/MerlAIn/pull/44)) tient en
deux critères :

> « Calls between application services use synchronous Dapr service invocation through the internal
> client interface, without business code changes; contract tests give the same results before and
> after the switch. »
>
> « The contracts agreed in #4 are available to the services from one place. »

L'ADR 0010 avait écarté l'un et l'autre, faute d'appelant :

> « Non applicable ici : l'invocation synchrone Dapr et les contrats partagés de l'issue #4, faute
> d'appelant. »

Enfin, le PRD du livre de règles, aujourd'hui remplacé, énonce une contrainte que cet ADR ne
modifie pas :

> « Quand un profil local documente est lance, les deux parcours fonctionnent avec parseur, index
> et recuperation locaux sans Dapr ou service agent heberge obligatoire. »
> ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md), AC-MVP-034)

Ce PRD est `superseded` : à la rédaction de cet ADR, ni le
[PRD Grimoire](../../product/prd/merlain-grimoire-prd.md) ni le
[PRD Core](../../product/prd/merlain-core-prd.md) ne reprenaient ce critère. Cet ADR en garde le
comportement par son propre critère de succès « Démarrage sans Dapr », et le PRD Core le porte
depuis l'acceptation (AC-MC-027).

Le propriétaire a demandé directement l'implémentation : le code a été livré avec cet ADR, encore
`proposed`, et le propriétaire l'a accepté le 2027-01-01. Un retour en arrière se fait par un réglage
(voir Rollback).

## Decision Drivers

- Donner à l'invocation de service Dapr un premier appelant réel, avec les mêmes résultats avant et
  après le passage par Dapr (issue #28).
- Ne rien changer au contrat public : l'[ADR 0005](0005-api-first.md) ne veut aucune opération
  publique de plus, et le document OpenAPI reste identique octet pour octet.
- Rester utilisable sans Dapr : `dotnet run`, les tests et le profil local documenté (AC-MVP-034).
- Rester open source, auto-hébergeable et proportionné à une application locale : pas de port de plus
  sur l'hôte, pas d'authentification entre services, pas de haute disponibilité.
- Ne décider que ce qui a un appelant : rien pour les services de campagne (issues #6 à #9) ni pour
  l'extraction de l'agent.

## Considered Options

1. **Garder le moteur appelé directement par chaque processus** (l'état actuel).
2. **Extraire l'agent de chat** en service `MerlAIn.Agent.Chat`.
3. **Appels de l'API vers le worker d'import**, ou l'inverse.
4. **Un invocateur générique sans appelant**, prêt pour plus tard.
5. **Le service de recherche derrière `ISectionSearch`**, appelé par HTTP à travers le sidecar de
   l'appelant, sans SDK.
6. **Le même service, appelé avec le SDK `Dapr.Client`.**

## Decision Outcome

Option retenue : **5**, acceptée par le propriétaire du projet le 2027-01-01.

| Critère | 1. Appel direct | 2. Agent extrait | 3. API et worker | 4. Invocateur sans appelant | 5. Service de recherche (retenue) | 6. Avec le SDK |
|---------|-----------------|------------------|------------------|-----------------------------|-----------------------------------|----------------|
| Frontière qui existe déjà dans le code | Oui | Non (conversation en mémoire, réponses en flux) | Non | Non | Oui (`ISectionSearch`) | Oui |
| Un appelant réel de l'invocation de service | Non | Oui | Non : le worker est alimenté par pub/sub | Non | Oui (API et worker) | Oui |
| Mêmes résultats avant et après, vérifiables | Sans objet | À écrire | À écrire | Rien à comparer | Oui : une suite de contrat jouée par les deux transports | Oui |
| Utilisable sans Dapr | Oui | Non évalué | Non évalué | Oui | Oui (défaut du code) | Oui |
| Conteneurs de plus dans le Compose par défaut | Aucun | Un service et son sidecar, et une refonte | Aucun | Aucun | Deux (`search`, `search-dapr`) | Deux |
| Paquet de plus | Aucun | Non évalué | Aucun | Aucun | Aucun | `Dapr.Client` |

### Ce qui est décidé

1. **Frontière.** Le moteur de recherche devient un service à part : la même image que l'API, démarrée
   avec la commande `--search-service` (un rôle de processus, comme `--import-worker`), identifiant
   d'application Dapr `merlain-search`, service Compose `search`, ressource de télémétrie
   `MerlAIn.Api.Search`. Avec le transport Dapr, c'est le seul conteneur qui parle à Meilisearch ;
   il ne reçoit ni secret de base de données, ni de stockage objet, ni de broker, et ne publie aucun
   port. La base, le stockage objet et le moteur gardent leurs protocoles natifs.
2. **Appel.** L'API et le worker appellent
   `POST <sidecar>/v1.0/invoke/merlain-search/method/internal/search/v1/...` sur le sidecar de leur
   propre conteneur, avec un `HttpClient` ordinaire. Le dépôt dépend déjà du SDK Dapr pour le pub/sub
   (`Dapr.Messaging`, utilisé par `DaprImportQueue`) : le choix de HTTP simple ne repose donc pas sur
   la cohérence avec la file d'import, mais sur trois appels seulement, aucun paquet de plus
   (`Dapr.Client` n'est pas référencé) et le fait que l'API HTTP de Dapr est le contrat de Dapr.
   Le client injecte lui-même le contexte de trace (`traceparent`) et un test le vérifie.
3. **Contrat interne.** Trois opérations et une sonde : `POST /internal/search/v1/queries`,
   `POST /internal/search/v1/sections` (écrit des passages, par identifiant),
   `PUT /internal/search/v1/books/{bookId}/sections` (fait des passages donnés les seuls du livre) et
   `GET /health`. Les messages sont les types du port lui-même. Chaque opération est idempotente,
   puisque Dapr peut rejouer un échec de transport. Un moteur qui ne peut pas servir répond 503
   `application/problem+json` dont le `detail` est le message. Le contrat est généré par le code,
   publié dans `contracts/internal/merlain-search-v1.json` et gardé par un test d'instantané ; le
   contrat public n'est pas touché. `contracts/README.md` dit la disposition du dossier et les règles.
4. **Transport.** `Search:Transport` vaut `InProcess` par défaut dans le code : `dotnet run` et les
   tests n'ont besoin de rien. Le service lui-même refuse de démarrer avec le transport `Dapr` : il
   est le moteur, il s'appellerait lui-même. Compose prend `${SEARCH_TRANSPORT:-${IMPORT_QUEUE:-Dapr}}` :
   Dapr par défaut, et avec `IMPORT_QUEUE=InProcess` et `docker compose up -d app`, l'import et la
   recherche tournent dans l'API sans aucun service Dapr, ce qui garde le profil local documenté
   d'AC-MVP-034. `SEARCH_TRANSPORT` sépare les deux réglages pour qui le veut. Faire suivre
   `IMPORT_QUEUE` à la recherche était un choix de l'agent, que le propriétaire a confirmé en
   acceptant l'ADR.
5. **Délais et limites.** Une requête dispose de 30 s (`Search__QueryTimeoutSeconds`) et une écriture
   de 1200 s (`Search__IndexTimeoutSeconds`) : les attentes du moteur lui-même s'additionnent jusqu'à
   18 minutes dans le pire cas. Les quatre sidecars du chemin (`app-dapr`, `import-worker-dapr`,
   `import-worker-2-dapr`, `search-dapr`) prennent `--max-body-size 64Mi`, car Dapr refuse par défaut
   les corps de plus de 4 Mi et le remplacement des passages d'un livre en pèse davantage ; les routes
   du service acceptent jusqu'à 64 MiB.
6. **Erreurs.** Un service injoignable (connexion refusée, ou HTTP 500 portant `ERR_DIRECT_INVOKE`)
   devient la `SearchUnavailableException` « La recherche ne répond pas. » ; un budget dépassé,
   « La recherche ne répond pas à temps. » ; un 503 du service garde son `detail`, donc le même texte
   qu'en processus ; une réponse illisible, « La recherche a renvoyé une réponse illisible. » ; tout
   autre statut, « La recherche a refusé la requête (<statut>). ». Rien ne change pour les appelants.
7. **Télémétrie.** Le service possède la ressource `MerlAIn.Api.Search` ; avec le transport Dapr, l'API
   et le worker n'exportent aucun span de recherche, parce que deux processus ne doivent pas partager
   un identifiant de ressource ([ADR 0009](0009-noms-stables-des-services-observabilite.md)). Le
   `traceparent` traverse les sidecars sans changement, donc les spans du service sont enfants de la
   requête de l'API ou dans la trace de l'import du worker.
8. **Résolution des noms.** La résolution par défaut de Dapr (mDNS) suffit entre les sidecars d'un même
   réseau Compose, sans configuration. Si le multicast est filtré, le résolveur `nameformat` (alpha)
   est le repli mesuré, avec un format comme `{appid}-dapr:50002` ; il n'est pas câblé dans Compose,
   parce que personne n'en a besoin aujourd'hui.
9. **Pas d'authentification** entre services, ni mTLS, et aucun port publié : le réseau Compose est
   privé, et l'application reste locale. À revoir si elle est exposée.
10. **Sans appelant, pas de décision.** Cet ADR ne décide rien pour les services de campagne, l'agent
    extrait, la haute disponibilité ni les réessais côté client.

### Ce qui change dans les ADR

| L'ADR dit | Cet ADR décide |
|-----------|----------------|
| ADR 0010 : « Non applicable ici : l'invocation synchrone Dapr et les contrats partagés de l'issue #4, faute d'appelant. » | L'invocation synchrone est utilisée pour la recherche, et les contrats internes ont un dossier (`contracts/internal/`). Les contrats de l'issue #4 restent ceux de l'issue #4 : ils rejoindront le dossier quand le propriétaire les aura acceptés. |
| ADR 0003 : « invocation synchrone uniquement », « aucun port Dapr publié sur l'hôte » | Première invocation synchrone, avec un client par service, une adresse réglable et des tests de contrat identiques avant et après ; toujours aucun port publié. |
| ADR 0003 : critère de succès « Conteneurs Dapr dans le fichier Compose du premier jalon : Aucun » | Ce critère ne tient plus : le Compose par défaut lance aussi `search` et `search-dapr`. L'ADR 0010 l'avait déjà déclaré caduc pour le pub/sub (« Ne tiennent plus » : broker, sidecars et worker d'import). Le texte de l'ADR 0003, accepté, n'est pas modifié : le mettre à jour est une décision du propriétaire. |
| ADR 0005 : « Exceptions : `--admin-setup` et `--admin-reset` [...] `--replay` [...]. Tout autre outil hôte est refusé en revue. » (et `--import-worker`, ajouté par l'ADR 0010) | `--search-service` s'ajoute aux exceptions listées : un rôle de processus, pas une capacité. Le service n'expose aucune opération publique et le contrat OpenAPI ne change pas. |
| ADR 0009 : `MerlAIn.Api.Search`, « Appels au moteur de recherche » | Avec le transport Dapr, `MerlAIn.Api.Search` est le processus du service de recherche. L'ADR 0009, encore `proposed` quand il a été modifié en place, a été accepté avec celui-ci. |

Les ADR 0003, 0005 et 0010, acceptés, ne reçoivent qu'une entrée `related` et un renvoi daté vers cet
ADR : le texte de leur décision n'est pas modifié.

### Lecture du critère sur les contrats

Le critère « les contrats convenus dans l'issue #4 sont disponibles depuis un seul endroit » n'est
rempli que pour une partie : l'endroit (`contracts/`), la règle (`contracts/README.md`), un registre et
le premier contrat (`merlain-search-v1.json`). Les contrats de l'issue #4 ne sont pas encore convenus :
ce sont des brouillons, inscrits au registre comme « brouillon, non convenu », à leur emplacement
actuel dans `docs/architecture/first-campaign/`. Ils rejoindront le dossier quand le propriétaire les
aura acceptés.

### Invariants

- Le service est idempotent sur chaque opération, et ne dépend d'aucun état de l'appelant.
- Le contrat public (`contracts/openapi/merlain-api-v1.json`) ne change pas ; le contrat interne n'est
  jamais publié par l'API.
- Un échec de la recherche ne fait jamais tomber un appelant : il devient une
  `SearchUnavailableException`, comme en processus.
- Ni l'application ni le worker n'attendent le service au démarrage (`depends_on` absent) : une
  recherche trop précoce répond « indisponible », elle ne plante rien.
- Avec le transport Dapr, seul le service parle au moteur ; le client n'entoure pas l'appel distant
  d'un span.

### Hors périmètre

- **Non décidé ici :** les services de campagne (issues #6 à #9, qui restent différées), l'extraction
  de l'agent, l'authentification ou le mTLS entre services, la haute disponibilité, un contrôle de
  santé de sidecar, le câblage du repli `nameformat`.
- **Suivi possible :** une fenêtre d'échec rapide dans le client, ou un réessai sur un échec de
  transport (voir Consequences).

### Consequences

- Positif : la recherche est un vrai service avec un contrat interne publié et gardé par un test
  d'instantané, et la suite de contrat donne les mêmes résultats par les deux transports. Le contrat
  public est inchangé octet pour octet.
- Positif : avec le transport Dapr, seul le service parle au moteur, et il n'a ni secret de base de
  données, ni de stockage objet, ni de broker. Mesuré : les journaux de `app` et de `import-worker` ne
  contiennent aucune ligne qui mentionne le moteur, celui de `search` en contient 588.
- Positif : sans Dapr, rien ne change. Le défaut du code est le transport en processus, donc
  `dotnet run` et les tests ne démarrent aucun conteneur ; la forme Compose,
  `IMPORT_QUEUE=InProcess` avec `docker compose up -d app`, en démarre quatre (l'application,
  PostgreSQL, Garage et Meilisearch), sans Valkey, sidecar, service ni worker.
- Négatif : deux conteneurs de plus dans le Compose par défaut (`search` et `search-dapr`), et un
  rôle de processus de plus à connaître.
- Négatif : après le redémarrage ou le plantage du seul sidecar de recherche, environ une requête sur
  deux échoue vite pendant 60 s, puis plus aucune (mesuré : 9 échecs sur 18 requêtes dans chaque
  fenêtre de 10 s). Cause relevée dans le journal du sidecar : sous Podman, l'adresse du conteneur
  change à chaque démarrage alors que le port interne de Dapr reste le même, et les sidecars
  appelants gardent l'ancienne adresse 60 s à côté de la nouvelle, si bien que leurs appels alternent
  entre une adresse morte et une adresse vivante ; fixer le port interne n'aurait donc rien changé
  (non essayé). Redémarrer `app-dapr` et `import-worker-dapr` juste après le sidecar de recherche
  l'évite (0 échec sur 75 s mesurées) ; le redémarrage du seul conteneur `search` ne le provoque pas.
  Non vérifié sur Docker, dont la gestion des adresses peut redonner la même adresse à un conteneur
  redémarré : le phénomène n'y aurait alors pas lieu.
- Négatif : un import pendant une panne de la recherche se termine `Ready` avec une erreur d'index, et
  `POST /api/v1/books/{id}/reindex` le répare. Mesuré : 10,3 s pour un livre de trois pages avec le
  service arrêté (environ 2,3 s par appel qui échoue), moins de 0,1 s avec le sidecar arrêté ; un
  sidecar gelé coûte 12 à 16 s par recherche, et un import avec un sidecar gelé n'a pas été mesuré.
  Une fenêtre d'échec rapide dans le client, ou un réessai sur un échec de transport, réduirait ces
  durées et l'épisode de 60 s : ce sont des suites possibles, pas des décisions.
- Négatif : une recherche traverse deux sidecars. Mesuré : 155 ms pour la première recherche après un
  démarrage, 17 à 27 ms en mots-clés, 150 à 310 ms en sémantique ou hybride ; le coût n'a pas été
  comparé systématiquement au mode en processus.
- Négatif : le remplacement des passages d'un livre est un gros corps. Mesuré : 40 sections
  (42 587 215 octets) passent en 25,2 s ; un corps de 74 527 645 octets est refusé par le sidecar (HTTP
  413 en 0,2 s) sans rien indexer.
- Neutre : le tableau de bord montre `MerlAIn.Api.Search` comme un processus à part.

### Confirmation

- Suite de contrat `SectionSearchContractTests`, jouée par `InProcessSectionSearchContractTests` et
  `DaprSectionSearchContractTests` : les mêmes cas par les deux transports (passages trouvés avec
  leur texte, leur score et leur mode ; mode, limite et ratio sémantique transmis tels quels ; avis et
  mode réellement utilisé ; remplacement d'un livre, y compris par aucun passage ; lot de plusieurs
  mégaoctets ; tous les champs d'un passage ; même message d'échec ; appel annulé). S'y ajoutent les
  tests du client (`DaprSectionSearchTests` : adresse d'invocation, corps, erreurs, budgets séparés,
  contexte de trace), du service (`SearchServiceTests`), de l'enregistrement par rôle
  (`SearchRegistrationTests`) et de la télémétrie (`TelemetryTests`).
- Tests d'instantané `ContractTests.The_internal_search_contract_matches_the_committed_snapshot` et
  `ContractTests.The_published_contract_matches_the_committed_snapshot` : le contrat interne est celui
  du code, et le contrat public est inchangé (même empreinte SHA-256 avant et après ce travail).
- Sept casses volontaires du code testé, une à la fois (budgets permutés, filtre du service retiré,
  ratio sémantique oublié par le client, instrumentation ASP.NET Core retirée de la télémétrie du
  service, refus du transport Dapr pour le service retiré, en-tête de trace renommé, limite de corps
  ramenée de 64 à 32 MiB) : chacune est attrapée par les tests écrits pour elle, puis annulée.
- Revue du modèle rendu par `podman compose config` (fournisseur Docker Compose v5.8.1), avec des
  valeurs factices pour les variables obligatoires, par un script de 35 vérifications : aucun port
  publié sur `search` ni sur les sidecars, aucun `network_mode`, la limite de corps sur les quatre
  sidecars, aucun `depends_on` de l'application ou des workers vers le service, et les six
  combinaisons de `IMPORT_QUEUE` et de `SEARCH_TRANSPORT`.
- Recette du 2027-01-01 sur une vraie pile Podman 6.2.0 (fournisseur de `podman compose` : Docker
  Compose v5.8.1 ; daprd 1.19.3), dans un projet isolé :
  - démarrage sain en 45 s ; `app`, `import-worker` et `search` utilisent la même image ;
  - import par le worker (trois pages, 27 s dont le téléchargement du modèle d'embedding) ; recherches
    de quatre questions dans quatre modes (mots-clés, sémantique, hybride, hybride à 0,8) : les 16
    réponses (mode, avis, pages, scores, ordre) sont identiques par Dapr et avec seulement `app`
    recréé en `InProcess`, et les passages après réindexation sont identiques ; un import fait en
    processus donne les mêmes passages ;
  - service arrêté : HTTP 503 « La recherche ne répond pas. » en 2,3 à 2,6 s, reprise 4,7 s après le
    démarrage ; sidecar arrêté proprement : échec en 10 ms environ ; sidecar tué : 0,05 à 0,11 s ;
    sidecar gelé : 11,7 s et 16,0 s, jamais le budget de 30 s ; moteur arrêté : le même problème
    (`type`, `title`, `detail`) par Dapr (2,86 s) et en processus (2,82 s) ;
  - redémarrage du seul sidecar de recherche : 9 échecs sur 18 requêtes dans chaque fenêtre de 10 s
    pendant 60 s, puis aucun ; 0 échec sur 75 s quand les sidecars appelants sont redémarrés ensuite ;
  - imports pendant une panne (service arrêté, puis sidecar arrêté) : `Ready` avec l'erreur d'index,
    puis `POST /api/v1/books/{id}/reindex` : 200 et trois passages ;
  - pile neuve sans Dapr (`IMPORT_QUEUE=InProcess`, `podman compose up -d app`) : quatre conteneurs,
    un seul port publié, import, recherche et réindexation corrects, les mêmes 16 réponses, aucune
    ligne de journal qui mentionne Dapr ;
  - corps : 40 sections (42 587 215 octets) acceptées, puis retirées par un remplacement vide ; un
    corps de 74 527 645 octets refusé (HTTP 413) ;
  - traces, lues dans l'API de télémétrie du tableau de bord : pour chaque recherche, le span du service
    a le même identifiant de trace que la requête de l'API et pour parent direct son span ; les quatre
    spans d'indexation du service sont dans la trace du span `import book` du worker ; l'API et le
    worker n'exportent aucun span de recherche ;
  - le second worker (profil `workers`), seul, importe un livre par son propre sidecar.
- Mesures de l'essai préalable, non rejouées sur la pile : le refus d'un corps de 5 Mo par la limite
  par défaut de 4 Mi (HTTP 500 `ERR_DIRECT_INVOKE`, « stream too large »), le passage d'un corps de
  20 Mo avec `64Mi` en 0,7 s, des appels de 330 s et de 1100 s qui traversent deux sidecars sans
  coupure, et le repli `nameformat` (HTTP 200 avec le format `{appid}-dapr:50002`). Deux constats de
  cet essai ne se sont pas reproduits sur la pile : un sidecar appelé arrêté qui mettait 45 s à
  échouer (10 ms arrêté proprement, 0,05 à 0,11 s tué, 11,7 s et 16,0 s gelé) et 4 à 6 s d'échecs
  après le redémarrage d'un sidecar (60 s, une requête sur deux, sur la pile).
- Non vérifié : Docker (tout a tourné sur Podman), le budget de 1200 s lui-même (1100 s a été mesuré à
  l'essai), un import avec un sidecar gelé, un hôte où le multicast est filtré, et deux workers en
  concurrence sur une même demande avec la recherche par Dapr (le second worker a tourné seul).

## Pros and Cons of the Options

### 1. Appel direct

- Positif : rien à ajouter ; c'est l'état actuel.
- Négatif : aucun appel entre services, donc rien de ce que demande l'issue #28 ; le moteur reste
  joignable depuis l'API et le worker.

### 2. Extraire l'agent de chat

- Positif : le plus proche de l'arborescence voulue par le propriétaire (`MerlAIn.Agent.Chat`).
- Négatif : réponses en flux et conversations gardées en mémoire dans le processus de l'API : une
  refonte importante pour un premier appel entre services.

### 3. Appels de l'API vers le worker d'import

- Positif : utiliserait l'invocation entre les deux rôles qui existent.
- Négatif : personne n'appelle le worker ; il est alimenté par pub/sub.

### 4. Invocateur générique sans appelant

- Positif : petit.
- Négatif : rien contre quoi tester ; ne montre pas les mêmes résultats avant et après le passage par
  Dapr, qui est le critère de l'issue.

### 5. Service de recherche, sans SDK (retenue)

- Positif : frontière existante, contrat d'erreur existant, nom déjà dans l'ADR 0009 ; le client tient
  en une classe et n'ajoute pas de paquet.
- Négatif : deux conteneurs de plus, un rôle de plus, et un corps de remplacement volumineux.

### 6. Service de recherche, avec `Dapr.Client`

- Positif : un client typé.
- Négatif : une dépendance lourde pour trois appels, et un client lié aux types de Dapr ; le SDK n'est
  pas nécessaire pour l'invocation.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Le service, son sidecar ou le moteur est arrêté, planté ou gelé | L'appelant reçoit « La recherche ne répond pas. » (ou « … à temps. » au bout du budget) ; aucun démarrage ne l'attend ; mesuré sur la pile. |
| Après le redémarrage du seul sidecar de recherche, la moitié des appels échouent 60 s | Documenté (dépannage, commentaire de `compose.yaml`) : redémarrer `app-dapr` et `import-worker-dapr` juste après. Suite possible : un réessai sur un échec de transport. Non vérifié sur Docker. |
| Un corps plus gros que la limite d'un sidecar fait échouer la fin d'un import | `--max-body-size 64Mi` sur les quatre sidecars et 64 MiB sur les routes du service ; refus mesuré (413) au-delà. |
| Un import pendant une panne reste sans recherche | Le livre est `Ready` avec une erreur d'index ; `POST /api/v1/books/{id}/reindex` le répare ; mesuré. |
| Le multicast est filtré sur un hôte : les sidecars ne se trouvent pas | Repli `nameformat` documenté et mesuré à l'essai préalable ; non câblé. |
| Le défaut de Compose passe à Dapr | Il suit `IMPORT_QUEUE` : `IMPORT_QUEUE=InProcess` seul suffit pour rester sans Dapr ; le propriétaire a confirmé ce choix en acceptant l'ADR. |
| Aucune authentification entre services | Réseau Compose privé, aucun port publié, application locale ; à revoir si elle est exposée. |
| L'ADR 0009, dont celui-ci dépend pour les noms, était encore `proposed` | Levé : le propriétaire a accepté les deux ADR le 2027-01-01. |
| Docker se comporte autrement que Podman (adresses des conteneurs, résolution des noms) | Dit dans cet ADR ; rien n'a tourné sur Docker. Le modèle du fichier Compose a été rendu et vérifié par Docker Compose v5.8.1, le fournisseur de `podman compose`. |

## Rollback / Exit Strategy

Le retour à la recherche en processus ne touche ni les données ni le contrat public : mettre
`SEARCH_TRANSPORT=InProcess` dans `.env` (ou `IMPORT_QUEUE=InProcess`, qui l'entraîne tant que
`SEARCH_TRANSPORT` n'est pas réglé), puis `docker compose up -d` recrée `app` et les workers dont le
réglage a changé. Le service et son sidecar restent démarrés sans appelant ; pour les retirer,
supprimer `search` et `search-dapr` du fichier Compose (le contrat interne et le code du service
peuvent rester sans effet). Déclencheur : un service qui se révèle instable à l'usage, ou une nouvelle
décision du propriétaire.

## Affected Components

- API et worker d'import : le client `DaprSectionSearch`, ses réglages (`Search__Transport`,
  `Search__ServiceAppId`, `Search__QueryTimeoutSeconds`, `Search__IndexTimeoutSeconds`,
  `Dapr__HttpEndpoint`) et l'enregistrement par rôle.
- Service de recherche : la commande `--search-service`, ses routes, son `/health` et sa ressource
  `MerlAIn.Api.Search`.
- Docker Compose : les services `search` et `search-dapr`, la limite de corps des quatre sidecars et
  `SEARCH_TRANSPORT`.
- Contrats : `contracts/internal/merlain-search-v1.json` et `contracts/README.md`.
- Export OpenTelemetry : le service `MerlAIn.Api.Search` a son propre processus.

## More Information

- [Invocation de service Dapr](https://docs.dapr.io/developing-applications/building-blocks/service-invocation/service-invocation-overview/)
  et [résolution de noms mDNS et `nameformat`](https://docs.dapr.io/reference/components-reference/supported-name-resolution/).
- Versions relevées le 2027-01-01 : Dapr 1.19.3 (Apache-2.0), Podman 6.2.0 avec Docker Compose v5.8.1
  comme fournisseur de `podman compose`. Les chiffres cités ont été mesurés par l'auteur ce jour-là,
  sur Podman ; ceux qui portent la mention « essai préalable » viennent d'un essai jetable qui n'a pas
  été rejoué sur la pile.
- Les ADR 0003, 0005 et 0010 (acceptés) renvoient à cet ADR sans que le texte de leur décision soit
  modifié ; l'ADR 0009 a été modifié en place avant son acceptation.
- Proposé le 2027-01-01 à partir de la demande du propriétaire du projet ; rédigé avec l'assistance
  d'une IA ; accepté le 2027-01-01 par le propriétaire du projet.
