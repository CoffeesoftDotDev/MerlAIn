---
title: Observabilité
description: Ce que MerlAIn exporte avec OpenTelemetry, les noms de ses services, la capture du contenu des messages et les autres backends.
---

# Observabilité

L'observabilité fait partie de [MerlAIn Core](core/index.md) ; les services de recherche et de
conversation ci-dessous viennent de [MerlAIn Grimoire](grimoire/index.md).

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
Grimoire, de ses appels au modèle et de l'outil `search_rules`.

Chaque appel d'outil est journalisé sous `MerlAIn.Api.Agent.ToolCalls` avec l'identifiant de
l'appel, le cycle, le nombre de requêtes, le résultat (`ok`, `no_evidence` ou `failed`) et la durée.
Les journaux courants des appels HTTP sortants et des commandes de base de données sont filtrés pour
ne pas noyer les appels d'outil.

Pour voir la télémétrie de l'agent, configurez un modèle et posez une question. Sans modèle, aucune
exécution d'agent n'est créée.

## Services

Le tableau de bord présente l'application comme plusieurs services, chacun avec un nom fixe. Les noms
suivent `MerlAIn.Api.<Capability>` pour ce que fait l'API HTTP et `MerlAIn.Agent.<Capability>` pour
ce que fait un agent
([ADR 0009](planning/adrs/0009-noms-stables-des-services-observabilite.md)) :

```text
MerlAIn.Api                    requêtes HTTP reçues par l'API
├── MerlAIn.Api.Search         appels au moteur de recherche (recherche, indexation, remplacement d'un livre)
└── MerlAIn.Api.Campaign       prévu : campagnes
MerlAIn.Agent.*                les agents (une famille de noms, pas un service en soi)
├── MerlAIn.Agent.Chat         l'agent du Grimoire : tours de conversation, appels au modèle, appels d'outils
└── MerlAIn.Agent.Designer     prévu : l'agent de conception
```

| Service | Statut | Signaux |
| --- | --- | --- |
| `MerlAIn.Api` | Émis | Traces, issues de l'instrumentation ASP.NET Core, et tous les journaux applicatifs |
| `MerlAIn.Api.Search` | Émis | Traces : `search sections`, `index sections`, `replace book sections` ; uniquement les compteurs et le mode de recherche, jamais la requête |
| `MerlAIn.Agent.Chat` | Émis | Traces et métriques |
| `MerlAIn.Api.Campaign`, `MerlAIn.Agent.Designer` | Prévu | Noms réservés, pas encore émis ; ils apparaissent dès que quelque chose les utilise |

L'arborescence est un schéma de nommage, pas une hiérarchie d'appels. Les services s'exécutent dans
un seul processus et partagent l'identifiant de trace d'une requête : une même trace du tableau de
bord en couvre donc plusieurs. Les journaux applicatifs, y compris les journaux d'appels d'outil de
l'agent, appartiennent tous à `MerlAIn.Api` : les loggers de l'hôte n'ont qu'une seule ressource.
Chaque entrée de journal porte les identifiants de trace et de span de la requête ou du tour qui
l'a écrite.

Chaque service est sa propre ressource OpenTelemetry, et son `service.instance.id` est égal à son
nom. Sinon, le SDK générerait un identifiant d'instance aléatoire à chaque démarrage, et le tableau
de bord listerait chaque redémarrage comme une autre ressource (`MerlAIn.Api-1a2b3c4d`). Un tableau
de bord qui a déjà reçu de la télémétrie sous ces identifiants aléatoires continue de les lister
jusqu'à son redémarrage :

```sh
docker compose restart aspire-dashboard
```

Une seule instance de chaque service s'exécute à la fois. Si l'application est un jour mise à
l'échelle sur plusieurs réplicas, donnez à chacun un identifiant d'instance distinct.

Pour ajouter un service, déclarez son nom dans `src/MerlAIn.Api/Telemetry/TelemetryServices.cs`,
créez son `ActivitySource` (et son `Meter` s'il mesure quelque chose) avec ce nom, puis listez-le
dans `TelemetryExport`. Le service API fait exception : ses spans viennent de l'instrumentation
ASP.NET Core, pas d'une source qui lui est propre.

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

Définissez `OTEL_EXPORTER_OTLP_ENDPOINT` sur l'adresse du backend **telle que le conteneur de
l'application la voit**, et éventuellement `OTEL_EXPORTER_OTLP_PROTOCOL` et
`OTEL_EXPORTER_OTLP_HEADERS`. Le tableau de bord garde ses données en mémoire et les perd au
redémarrage. Hors de Compose, la télémétrie n'est exportée que si `OTEL_EXPORTER_OTLP_ENDPOINT` est
définie.
