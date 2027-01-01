---
title: Observabilité
description: Ce que MerlAIn exporte avec OpenTelemetry, les noms de ses services, la capture du contenu des messages et les autres backends.
---

# Observabilité

L'observabilité fait partie de [MerlAIn Core](core/index.md) ; les services de recherche, de
conversation et d'import ci-dessous viennent de [MerlAIn Grimoire](grimoire/index.md).

Compose inclut un Aspire Dashboard autonome, désactivé par défaut. Démarrez-le avec la stack, puis
récupérez son URL de connexion dans les journaux :

```sh
docker compose --profile dashboard up -d
docker compose logs aspire-dashboard
```

Il est alors disponible sur <http://localhost:18888> (changez le port avec
`ASPIRE_DASHBOARD_PORT`). Pour le garder actif pour chaque commande `docker compose`, définissez
`COMPOSE_PROFILES=dashboard` dans `.env` ; sinon, ajoutez `--profile dashboard` à
`docker compose down` pour le supprimer lui aussi. Un tableau de bord déjà lancé par une version
antérieure continue de fonctionner ; supprimez-le avec
`docker compose --profile dashboard rm -sf aspire-dashboard`.

Le tableau de bord n'écoute que sur l'interface loopback de l'hôte, et seuls les conteneurs
atteignent son récepteur OTLP. S'il n'est pas lancé, l'application continue de fonctionner.

## Ce qui est exporté

L'API envoie des traces, des métriques et des journaux applicatifs OpenTelemetry, y compris ceux du
Grimoire, de ses appels au modèle et de l'outil `search_rules`. Le worker d'import envoie ses
propres traces et journaux, sous `MerlAIn.Worker.Import`, et le service de recherche les siens, sous
`MerlAIn.Api.Search`.

Chaque appel d'outil est journalisé sous `MerlAIn.Api.Agent.ToolCalls` avec l'identifiant de
l'appel, le cycle, le nombre de requêtes, le résultat (`ok`, `no_evidence` ou `failed`) et la durée.
Les journaux courants des appels HTTP sortants et des commandes de base de données sont filtrés pour
ne pas noyer les appels d'outil.

Pour voir la télémétrie de l'agent, configurez un modèle et posez une question. Sans modèle, aucune
exécution d'agent n'est créée.

## Services

Le tableau de bord présente l'application comme plusieurs services, chacun avec un nom fixe. Les noms
suivent `MerlAIn.Api.<Capability>` pour ce que fait l'API HTTP, `MerlAIn.Agent.<Capability>` pour
ce que fait un agent et `MerlAIn.Worker.<Capability>` pour ce que fait un worker en arrière-plan
([ADR 0009](planning/adrs/0009-noms-stables-des-services-observabilite.md)) :

```text
MerlAIn.Api                    requêtes HTTP reçues par l'API
├── MerlAIn.Api.Search         les appels au moteur de recherche (recherche, indexation, remplacement d'un livre) ; avec Dapr, le service de recherche
└── MerlAIn.Api.Campaign       prévu : campagnes
MerlAIn.Agent.*                les agents (une famille de noms, pas un service en soi)
├── MerlAIn.Agent.Chat         l'agent du Grimoire : tours de conversation, appels au modèle, appels d'outils
└── MerlAIn.Agent.Designer     prévu : l'agent de conception
MerlAIn.Worker.*               les workers en arrière-plan (une famille de noms, pas un service en soi)
└── MerlAIn.Worker.Import      les imports de livres reçus du broker, un identifiant d'instance par réplica
```

| Service | Statut | Signaux |
| --- | --- | --- |
| `MerlAIn.Api` | Émis | Traces, issues de l'instrumentation ASP.NET Core, et tous les journaux applicatifs |
| `MerlAIn.Api.Search` | Émis | Traces : `search sections`, `index sections`, `replace book sections` ; uniquement les compteurs et le mode de recherche, jamais la requête. Avec le transport Dapr (la valeur par défaut de Compose), c'est le service de recherche, un processus à part : ses requêtes reçues (comme `POST /internal/search/v1/queries`), ses appels au moteur et ses journaux. L'API et le worker n'exportent alors aucun span de recherche |
| `MerlAIn.Agent.Chat` | Émis | Traces et métriques |
| `MerlAIn.Worker.Import` | Émis | Traces : un span `import book` par import et les appels d'indexation qu'il effectue ; tous les journaux du worker |
| `MerlAIn.Api.Campaign`, `MerlAIn.Agent.Designer` | Prévu | Noms réservés, pas encore émis ; ils apparaissent dès que quelque chose les utilise |

L'arborescence est un schéma de nommage, pas une hiérarchie d'appels, et le processus auquel un nom
appartient dépend de l'endroit où tourne la recherche. Dans le processus (hors de Compose, ou quand
la recherche tourne dans le processus avec Compose, voir
[Service de recherche](configuration.md#service-de-recherche)), l'API, ses appels de recherche et
son agent s'exécutent dans un seul processus et partagent l'identifiant de trace d'une requête : une
même trace du tableau de bord en couvre donc plusieurs. Avec Dapr, `MerlAIn.Api.Search` est le
service de recherche, un autre processus : le contexte de trace traverse les sidecars, donc une même
trace montre toujours la requête de l'API et, en dessous, les requêtes et les appels au moteur du
service, mais l'API et le worker n'exportent aucun span de recherche qui leur soit propre (deux
processus ne partagent pas une ressource). Les journaux applicatifs, y compris les journaux d'appels
d'outil de l'agent, appartiennent tous à `MerlAIn.Api` : les loggers de l'hôte n'ont qu'une seule
ressource. Le worker est un autre processus : ses journaux appartiennent à `MerlAIn.Worker.Import`,
tout comme ses appels d'indexation quand la recherche est dans le processus, et non à
`MerlAIn.Api.Search`. Les journaux du service de recherche appartiennent à `MerlAIn.Api.Search`.
Chaque entrée de journal porte les identifiants de trace et de span de la requête ou du tour qui
l'a écrite.

Un import poursuit la trace de l'envoi qui l'a demandé : le span `import book` du worker et ses
spans d'indexation portent l'identifiant de trace du `POST /api/v1/books/` de l'API, donc une seule
trace montre les deux. Avec Dapr, les spans d'indexation sont ceux du service de recherche, dans la
même trace. Le tableau de bord affiche l'import à côté de l'envoi plutôt que dessous, car le parent
du span d'import n'est pas exporté.

Le nom d'un service dans le tableau de bord n'est ni son identifiant d'application Dapr ni son
service Compose. Pour passer de l'un aux autres :

| Service | Identifiant d'application Dapr | Service Compose (et son sidecar) |
| --- | --- | --- |
| `MerlAIn.Api` | `merlain-api` | `app` (`app-dapr`) |
| `MerlAIn.Api.Search` | `merlain-search` | `search` (`search-dapr`), avec le transport Dapr |
| `MerlAIn.Worker.Import` | `merlain-import-worker` | `import-worker` (`import-worker-dapr`), et avec le profil `workers` `import-worker-2` (`import-worker-2-dapr`) |
| `MerlAIn.Agent.Chat` | aucun | aucun : l'agent s'exécute dans le processus de l'API |

Par exemple, lisez les journaux du service de recherche avec `docker compose logs search`. La
conception est décrite dans l'[ADR 0009](planning/adrs/0009-noms-stables-des-services-observabilite.md)
et l'[ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md).

Chaque service est sa propre ressource OpenTelemetry, et son `service.instance.id` est égal à son
nom. Sinon, le SDK générerait un identifiant d'instance aléatoire à chaque démarrage, et le tableau
de bord listerait chaque redémarrage comme une autre ressource (`MerlAIn.Api-1a2b3c4d`). Un tableau
de bord qui a déjà reçu de la télémétrie sous ces identifiants aléatoires continue de les lister
jusqu'à son redémarrage :

```sh
docker compose restart aspire-dashboard
```

L'API s'exécute en une seule instance. Le worker d'import peut s'exécuter en plusieurs réplicas :
chacun définit `Import__WorkerInstance` (`2` pour `import-worker-2`), valeur ajoutée au nom, de sorte
que les réplicas ont les identifiants d'instance `MerlAIn.Worker.Import` et
`MerlAIn.Worker.Import-2`, et qu'un réplica redémarré conserve le sien. Dès qu'un nom a deux
instances, le tableau de bord liste chacune sous la forme `<name>-<instance id>`, par exemple
`MerlAIn.Worker.Import-MerlAIn.Worker.Import-2`. Donnez à chaque réplica sa propre valeur : deux
réplicas qui la laissent vide sont affichés comme un seul. Voir
[Worker d'import](configuration.md#plusieurs-workers).

Pour ajouter un service, déclarez son nom dans `src/MerlAIn.Api/Telemetry/TelemetryServices.cs`,
créez son `ActivitySource` (et son `Meter` s'il mesure quelque chose) avec ce nom, puis listez-le
dans `TelemetryExport`. Le service API fait exception : ses spans viennent de l'instrumentation
ASP.NET Core, pas d'une source qui lui est propre. Un service qui est un processus à part reçoit
aussi un identifiant d'application Dapr et un service Compose, et une ligne dans le tableau
ci-dessus.

## Contenu des messages

Par défaut, les messages, ainsi que les arguments et résultats des outils, ne sont **pas** capturés.
Les journaux exportés de l'agent, des réponses, de MCP et des chemins d'erreur non gérée ne
conservent que le type de l'exception ; les autres journaux, comme les erreurs d'import, conservent
l'exception complète. Pour un diagnostic local, définissez ceci dans `.env` et recréez
l'application :

```ini
OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true
```

Les questions, les réponses, les requêtes de recherche, les passages de livres et les détails
d'erreur sont alors envoyés au backend OTLP. Le tableau de bord local ne les garde qu'en mémoire ;
un autre backend peut les stocker. Les arguments et résultats des outils ne sont jamais écrits dans
les journaux de la console, mais ceux-ci conservent dans tous les cas les détails des exceptions du
fournisseur et des outils : vérifiez qui peut les lire.

## Autre backend

Définissez `OTEL_EXPORTER_OTLP_ENDPOINT` sur l'adresse du backend **telle que les conteneurs de
l'application, du worker et du service de recherche la voient**, et éventuellement
`OTEL_EXPORTER_OTLP_PROTOCOL` et `OTEL_EXPORTER_OTLP_HEADERS`. Le tableau de bord garde ses données
en mémoire et les perd au redémarrage. Hors de Compose, la télémétrie n'est exportée que si
`OTEL_EXPORTER_OTLP_ENDPOINT` est définie.
