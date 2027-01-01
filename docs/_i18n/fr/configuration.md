---
title: Configuration
description: Variables Compose, modèle distant, paramètres applicatifs, stockage, reverse proxy et données.
---

# Configuration

Compose lit `.env`. Pour appliquer une modification, recréez les conteneurs :
`docker compose up -d`. Les paramètres relèvent de [MerlAIn Core](core/index.md) ou de
[MerlAIn Grimoire](grimoire/index.md).

## Variables Compose

| Variable | Module | Valeur par défaut | Rôle |
| --- | --- | --- | --- |
| `POSTGRES_USER`, `POSTGRES_DB` | Core | `merlain` | Utilisateur et nom de la base de données |
| `POSTGRES_PASSWORD` | Core | obligatoire | Mot de passe de la base de données |
| `MEILI_MASTER_KEY` | Grimoire | obligatoire | Clé Meilisearch, 16 caractères ou plus |
| `VALKEY_PASSWORD` | Core | obligatoire | Mot de passe du broker Valkey qui transporte les demandes d'import ; le broker et les sidecars Dapr le lisent. Un `.env` écrit avant l'arrivée du worker d'import doit l'ajouter |
| `IMPORT_QUEUE` | Core | `Dapr` | `InProcess` fait importer les livres par l'application elle-même, et chercher dans son propre processus aussi sauf si `SEARCH_TRANSPORT` dit autrement : ni broker, ni sidecar, ni worker, ni service de recherche ([Exécuter sans Dapr](#exécuter-sans-dapr)) |
| `SEARCH_TRANSPORT` | Grimoire | suit `IMPORT_QUEUE` (`Dapr`) | `Dapr` envoie les recherches et les écritures d'index au service de recherche, `InProcess` fait appeler Meilisearch par chaque processus ([Service de recherche](#service-de-recherche)) |
| `MERLAIN_BIND` | Core | `127.0.0.1` | Interface de l'hôte sur laquelle le port de l'application est publié |
| `MERLAIN_PORT` | Core | `5080` | Port publié de l'application |
| `MERLAIN_TRUSTED_PROXIES` | Core | vide | Adresses IP ou plages CIDR des proxys dont les en-têtes `X-Forwarded-*` sont approuvés |
| `MERLAIN_S3_ACCESS_KEY`, `MERLAIN_S3_SECRET_KEY` | Core | obligatoire | Clés du stockage d'objets |
| `MERLAIN_S3_ENDPOINT`, `_REGION`, `_BUCKET`, `_FORCE_PATH_STYLE` | Core | Garage intégré | Emplacement et style d'adressage du stockage d'objets |
| `GARAGE_RPC_SECRET`, `GARAGE_ADMIN_TOKEN`, `GARAGE_DEFAULT_ACCESS_KEY`, `GARAGE_DEFAULT_SECRET_KEY` | Core | obligatoire | Secrets et clé par défaut du nœud Garage intégré |
| `GARAGE_DEFAULT_BUCKET` | Core | `merlain` | Bucket créé par le nœud Garage intégré |
| `NPM_REGISTRY`, `NUGET_SOURCE` | Core | flux publics | Miroirs de paquets utilisés pendant la construction de l'image |
| `ASPIRE_DASHBOARD_PORT` | Core | `18888` | Port publié du tableau de bord |
| `COMPOSE_PROFILES` | Core | vide | `dashboard` démarre l'Aspire Dashboard et `workers` le second worker d'import avec la stack (séparés par des virgules) |
| `OTEL_*` | Core | Aspire | Export de la télémétrie, voir [Observabilité](observability.md) |

## Modèle distant

Utilisé par MerlAIn Grimoire.

| Variable | Valeur |
| --- | --- |
| `MODEL_ENDPOINT` | URL de base compatible OpenAI. Azure OpenAI : `https://<resource>.openai.azure.com/openai/v1/` |
| `MODEL_NAME` | Nom du modèle ; pour Azure OpenAI, le nom du déploiement |
| `MODEL_API` | `responses` (par défaut) ou `chat` (chat completions) |
| `MODEL_API_KEY` | Clé d'API, ou laissez-la vide et utilisez un enregistrement d'application |
| `MODEL_TENANT_ID`, `MODEL_CLIENT_ID`, `MODEL_CLIENT_SECRET` | Enregistrement d'application ayant accès à la ressource du modèle |
| `MODEL_SCOPE` | Portée du jeton, `https://ai.azure.com/.default` par défaut |

Le modèle reçoit vos questions et les extraits de livres retrouvés. Un tour d'agent est limité par
`Model__TurnTimeoutSeconds` (120 par défaut) ; au-delà, les passages sont affichés sans
interprétation.

(import-worker)=

## Worker d'import

Utilisé par MerlAIn Grimoire. L'application stocke un PDF téléversé et publie l'identifiant du
livre ; le service `import-worker`, l'image de l'application démarrée avec `--import-worker`,
importe le livre. La demande transite par un composant pub/sub [Dapr](https://dapr.io) adossé au
broker `valkey`, et chacun des deux services a son propre sidecar Dapr (`app-dapr`,
`import-worker-dapr`). Rien de tout cela n'est publié sur l'hôte. Un livre est importé par un seul
worker à la fois : il détient un bail dans la base de données, renouvelé tant que le worker est
vivant, et un balayeur remet en file d'attente les livres dont la demande a été perdue ou dont le
worker est mort. Le worker ne sert que `/health`, n'exécute aucune migration et ne demande aucune
connexion. La conception est décrite dans l'[ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md).

L'application et les workers utilisent une seule image : après une modification du code,
reconstruisez-les ensemble avec `docker compose up --build -d app import-worker` (et
`import-worker-2` si vous l'utilisez). Le [service de recherche](#service-de-recherche) utilise aussi
cette image : ajoutez `search` à la commande.

### Plusieurs workers

`docker compose --profile workers up -d` (ou `COMPOSE_PROFILES=workers`) ajoute un second worker,
`import-worker-2`, avec son propre sidecar. Les deux sidecars utilisent le même identifiant
d'application Dapr : le broker répartit donc les demandes entre les deux workers, et le bail ne
laisse qu'un seul d'entre eux importer un livre donné. Pour un troisième worker, copiez les services
`import-worker-2` et `import-worker-2-dapr` dans `compose.yaml` sous de nouveaux noms, et donnez à la
copie son propre `Import__WorkerInstance`, son propre sidecar dans `Dapr__GrpcEndpoint` et
`depends_on`. N'utilisez pas `--scale` : chaque worker a besoin d'un sidecar et d'un nom d'instance
qui lui sont propres.

### Exécuter sans Dapr

Définissez `IMPORT_QUEUE=InProcess` dans `.env`, puis démarrez uniquement l'application :

```sh
docker compose up -d app
```

L'application importe alors elle-même les livres, un par un, et reprend ceux qui sont inachevés à
son démarrage, comme avant l'arrivée du worker. La recherche suit : `SEARCH_TRANSPORT` prend la
valeur de `IMPORT_QUEUE`, si bien que l'application appelle Meilisearch elle-même. Aucun broker,
sidecar, worker ni service de recherche ne démarre, mais `VALKEY_PASSWORD` doit rester définie, car
Compose lit tout le fichier. Arrêtez-les s'ils tournaient déjà, ainsi que la paire du second worker
(`import-worker-2 import-worker-2-dapr`) si vous l'avez démarré :

```sh
docker compose stop import-worker import-worker-dapr app-dapr valkey search search-dapr
```

Une exécution de l'API sur l'hôte importe et cherche dans son propre processus, sauf si
`Import__Queue` et `Search__Transport` valent `Dapr`. Pour revenir en arrière, supprimez la ligne et
exécutez `docker compose up -d`.

### Paramètres

Aucun de ces paramètres n'est transmis par `compose.yaml`, sauf `Import__Queue`,
`Import__WorkerInstance` et `Dapr__GrpcEndpoint`. Un *importeur* est tout ce qui exécute les
imports : un worker, ou l'application lorsqu'elle importe dans son propre processus. Pour les autres
paramètres, voir [Paramètres applicatifs](#paramètres-applicatifs).

| Paramètre | S'applique à | Valeur par défaut | Rôle |
| --- | --- | --- | --- |
| `Import__Queue` | application, workers | `InProcess` (Compose : `Dapr`) | Où transitent les demandes d'import : `InProcess` ou `Dapr`. Un worker exige `Dapr` |
| `Import__LeaseSeconds` | importeurs | `120` | Durée pendant laquelle un importeur garde un livre sans renouveler son bail ; il le renouvelle trois fois par période. 3 ou plus |
| `Import__RequeueAfterSeconds` | application, importeurs | `300` | Durée d'attente d'un livre que personne ne détient avant que le balayeur le remette en file d'attente ; c'est aussi le bail donné à un livre au téléversement et à la nouvelle tentative |
| `Import__SweepIntervalSeconds` | importeurs | `30` | Délai entre deux balayages pour les livres dont la demande a été perdue |
| `Import__WorkerInstance` | workers | vide | Distingue les réplicas : propriétaire du bail et identifiant d'instance de télémétrie (`MerlAIn.Worker.Import-<value>`). Distinct pour chaque worker, 64 caractères au plus ; `2` pour `import-worker-2` |
| `Dapr__GrpcEndpoint` | application, workers | `http://localhost:50001` | Adresse gRPC du sidecar du conteneur, une URL `http://` ou `https://`. Compose la définit sur le sidecar de chaque service |
| `Dapr__PubSubName` | application, workers | `pubsub` | Nom du composant pub/sub, défini dans `infra/dapr/components/pubsub.yaml` |
| `Dapr__ImportTopic` | application, workers | `book.import.requested` | Topic des demandes d'import, le même des deux côtés |
| `Dapr__PublishTimeoutSeconds` | application, workers | `5` | Délai accordé pour confier une demande au broker. Un échec de publication ne fait jamais échouer un téléversement |
| `Dapr__ResubscribeDelaySeconds` | workers | `3` | Attente avant de se réabonner lorsque l'abonnement est perdu ; le `/health` du worker répond 503 tant qu'un abonnement n'a pas tenu aussi longtemps |

(search-service)=

## Service de recherche

Utilisé par MerlAIn Grimoire. Le moteur de recherche, Meilisearch, est atteint par un service à
part : `search`, l'image de l'application démarrée avec `--search-service`, avec son sidecar Dapr
`search-dapr` (identifiant d'application Dapr `merlain-search`). L'application et les workers
d'import l'appellent par le sidecar de leur propre conteneur. C'est le seul conteneur qui parle à
Meilisearch, il ne détient aucun secret de base de données, de stockage ou de broker, et rien de lui
n'est publié sur l'hôte. Rien ne l'attend au démarrage : une recherche trop précoce reçoit la
réponse « La recherche ne répond pas. », elle ne fait pas tomber l'application. La décision et ses
mesures sont dans l'[ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md), les
adresses et les défaillances dans
[Interactions Dapr et adressage local des services](architecture/first-campaign/dapr-interactions.md)
(en anglais). Après une modification du code, reconstruisez-le avec l'application :
`docker compose up --build -d app search`.

`SEARCH_TRANSPORT=InProcess` dans `.env` fait appeler Meilisearch par l'application et les workers
eux-mêmes, alors que l'import passe toujours par Dapr : les conteneurs `search` et `search-dapr`
démarrent alors pour rien, arrêtez-les donc (`docker compose stop search search-dapr`). Dans l'autre
sens, `IMPORT_QUEUE=InProcess` avec `SEARCH_TRANSPORT=Dapr` cherche par `app-dapr`, que
`docker compose up -d app` ne démarre pas : démarrez alors toute la stack.

### Paramètres de la recherche

Compose transmet `Search__Url` et `Search__ApiKey` (issus de `MEILI_MASTER_KEY`),
`Search__Transport` et `Dapr__HttpEndpoint` ; ajoutez les autres au service concerné, comme les
[paramètres applicatifs](#paramètres-applicatifs).

| Paramètre | S'applique à | Valeur par défaut | Rôle |
| --- | --- | --- | --- |
| `Search__Transport` | application, workers | `InProcess` (Compose : `Dapr`, suit `IMPORT_QUEUE`) | Comment un processus atteint la recherche : `InProcess` appelle Meilisearch lui-même, `Dapr` invoque le service de recherche par le sidecar. Le service de recherche reste lui-même en `InProcess` : il refuse de démarrer avec `Dapr` |
| `Search__ServiceAppId` | application, workers | `merlain-search` | Identifiant d'application Dapr du service de recherche : lettres, chiffres et tirets |
| `Search__QueryTimeoutSeconds` | application | `30` | Délai accordé à une recherche par le service ; au-delà, la recherche répond « La recherche ne répond pas à temps. » |
| `Search__IndexTimeoutSeconds` | application, workers | `1200` | Délai accordé à une écriture d'index par le service ; les attentes du moteur lui-même s'additionnent jusqu'à 18 minutes |
| `Dapr__HttpEndpoint` | application, workers | `http://localhost:3500` | Adresse HTTP du sidecar du conteneur lui-même, une URL `http://` ou `https://`, utilisée pour invoquer le service de recherche. Compose la définit sur le sidecar de chaque service |

Un appel de recherche porte les passages d'un livre entier lorsqu'il l'indexe ou le remplace, si
bien que deux limites de taille s'appliquent. Chaque sidecar du chemin (`app-dapr`,
`import-worker-dapr`, `import-worker-2-dapr` et `search-dapr`) tourne avec `--max-body-size 64Mi`
dans `compose.yaml`, car Dapr refuse par défaut les corps de plus de 4 Mi (un corps de 5 Mo a été
refusé lors d'un test). Le service de recherche accepte lui-même jusqu'à 64 MiB par appel
(`SearchServiceEndpoints.MaxBodyBytes`), que seul un changement dans le code relève. Un corps de
plus de 64 MiB se termine par « La recherche a refusé la requête (413). », et relever une seule
limite n'admet pas un livre plus gros.

## Paramètres applicatifs

L'API et le worker d'import lisent aussi la configuration ASP.NET standard, en utilisant `__` pour
l'imbrication. Ces paramètres ne sont pas transmis par `compose.yaml` : ajoutez-les au service
concerné (par exemple avec un `compose.override.yaml`) ou définissez-les lorsque vous exécutez l'API
sur l'hôte. `Import__MaxFileMegabytes` est lu par l'application ; les paramètres d'OCR
(`Import__TesseractPath`, `Import__OcrLanguages`, `Import__OcrDpi`, `Import__PageTimeoutSeconds`)
par ce qui importe les livres, donc par les workers d'import. Les paramètres de bail, de balayage et
`Dapr__*` sont décrits dans [Worker d'import](#paramètres). Avec le transport Dapr, le service de
recherche lit les paramètres du moteur (`Search__Index`, `Search__Embedder` et
`Search__SemanticRatio`) et l'application lit `Search__MinScore` : définissez chacun sur ce service ;
les paramètres de transport sont dans [Paramètres de la recherche](#paramètres-de-la-recherche).

| Paramètre | Module | Valeur par défaut | Rôle |
| --- | --- | --- | --- |
| `Auth__SessionDays` | Core | `30` | Durée de vie de la session |
| `Import__MaxFileMegabytes` | Grimoire | `500` | Plus grand PDF accepté |
| `Import__TesseractPath` | Grimoire | `tesseract` | Exécutable Tesseract |
| `Import__OcrLanguages` | Grimoire | `fra+eng` | Codes de langue Tesseract joints par `+` |
| `Import__OcrDpi` | Grimoire | `300` | Résolution de rendu avant l'OCR |
| `Import__PageTimeoutSeconds` | Grimoire | `300` | Délai maximal pour une page d'OCR |
| `Search__Index` | Grimoire | `sections` | Nom de l'index Meilisearch |
| `Search__Embedder` | Grimoire | `sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2` | Modèle Hugging Face utilisé pour la recherche sémantique |
| `Search__SemanticRatio` | Grimoire | `0.5` | Poids du classement sémantique dans la recherche hybride |
| `Search__MinScore` | Grimoire | `0.3` | Les passages classés sous ce score sont ignorés |
| `Model__TurnTimeoutSeconds` | Grimoire | `120` | Délai maximal pour un tour d'agent |

MerlAIn prend en charge les livres en français et en anglais. Une autre langue nécessite des
modifications du code (l'API n'accepte que `fr` et `en`), ses données Tesseract dans l'image et
éventuellement un autre modèle d'embedding.

## Autre stockage compatible S3

Définissez `MERLAIN_S3_ENDPOINT`, `MERLAIN_S3_REGION`, `MERLAIN_S3_BUCKET`, `MERLAIN_S3_ACCESS_KEY`
et `MERLAIN_S3_SECRET_KEY`. Garage démarre toujours avec la stack par défaut, mais n'est plus
utilisé.

## Reverse proxy et HTTPS

L'application n'est publiée que sur `127.0.0.1`, tout comme l'Aspire Dashboard facultatif ;
PostgreSQL, Meilisearch, Garage, le broker Valkey, les sidecars Dapr, le service de recherche et les
workers d'import ne sont pas publiés. Pour accéder à MerlAIn depuis une tablette, placez un reverse
proxy HTTPS devant l'application :

- Même hôte : conservez la liaison loopback et définissez `MERLAIN_TRUSTED_PROXIES` sur l'adresse du
  proxy telle que l'application la voit. Avec le réseau bridge de Docker, il s'agit généralement de
  la passerelle du réseau Compose plutôt que de `127.0.0.1`.
- Autre hôte : définissez `MERLAIN_BIND` sur une interface que seul le proxy peut atteindre,
  filtrez le port pour n'autoriser que l'adresse du proxy, et protégez ce tronçon avec TLS, un
  tunnel ou un réseau de confiance.

N'exposez pas l'application en HTTP simple, et ne publiez pas les services internes. La connexion en
HTTP simple est refusée dès que `MERLAIN_BIND` n'est pas une adresse loopback. Si vous exécutez
l'image sans Compose, définissez `Auth__PublishedAddress` sur l'adresse de l'hôte sur laquelle le
port est publié, ou utilisez HTTPS.

(persistent-data)=

## Données persistantes

| Volume | Module | Contenu |
| --- | --- | --- |
| `postgres_data` | Core et Grimoire | Comptes, sessions, livres, texte des pages, journaux d'import et conversations (chiffrées, conservées 30 jours) |
| `app_keys` | Grimoire | Clés qui déchiffrent les conversations ; seule l'application monte ce volume |
| `meilisearch_data` | Grimoire | Index de recherche |
| `garage_metadata` | Core | Métadonnées de Garage et index des objets |
| `garage_data` | Core | Fichiers stockés : aujourd'hui, les PDF d'origine du Grimoire |
| `garage_snapshots` | Core | Instantanés des métadonnées de Garage |
| `valkey_data` | Core | Demandes d'import en attente dans le broker ; si elles sont perdues, le balayeur remet en file d'attente les livres inachevés |

`docker compose down` conserve ces volumes ; `docker compose down -v` les supprime. Aucune procédure
de sauvegarde ou de restauration n'est fournie : les sauvegardes incombent à l'opérateur de l'hôte
([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)). Sauvegardez `app_keys` avec
la base : sans les clés, les conversations restaurées sont illisibles.

L'application chiffre chaque conversation avec ASP.NET Core Data Protection, par compte
([ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)). Hors Compose,
définissez `DataProtection__KeysDirectory` pour garder les clés dans le dossier de votre choix ;
sinon, l'emplacement par défaut d'ASP.NET Core est utilisé.
