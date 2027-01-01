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
| `MERLAIN_BIND` | Core | `127.0.0.1` | Interface de l'hôte sur laquelle le port de l'application est publié |
| `MERLAIN_PORT` | Core | `5080` | Port publié de l'application |
| `MERLAIN_TRUSTED_PROXIES` | Core | vide | Adresses IP ou plages CIDR des proxys dont les en-têtes `X-Forwarded-*` sont approuvés |
| `MERLAIN_S3_ACCESS_KEY`, `MERLAIN_S3_SECRET_KEY` | Core | obligatoire | Clés du stockage d'objets |
| `MERLAIN_S3_ENDPOINT`, `_REGION`, `_BUCKET`, `_FORCE_PATH_STYLE` | Core | Garage intégré | Emplacement et style d'adressage du stockage d'objets |
| `GARAGE_RPC_SECRET`, `GARAGE_ADMIN_TOKEN`, `GARAGE_DEFAULT_ACCESS_KEY`, `GARAGE_DEFAULT_SECRET_KEY` | Core | obligatoire | Secrets et clé par défaut du nœud Garage intégré |
| `GARAGE_DEFAULT_BUCKET` | Core | `merlain` | Bucket créé par le nœud Garage intégré |
| `NPM_REGISTRY`, `NUGET_SOURCE` | Core | flux publics | Miroirs de paquets utilisés pendant la construction de l'image |
| `ASPIRE_DASHBOARD_PORT` | Core | `18888` | Port publié du tableau de bord |
| `COMPOSE_PROFILES` | Core | vide | `dashboard` démarre l'Aspire Dashboard avec la stack |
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

## Paramètres applicatifs

L'API lit aussi la configuration ASP.NET standard, en utilisant `__` pour l'imbrication. Ces
paramètres ne sont pas transmis par `compose.yaml` : ajoutez-les au service `app` (par exemple avec
un `compose.override.yaml`) ou définissez-les lorsque vous exécutez l'API sur l'hôte.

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
PostgreSQL, Meilisearch et Garage ne sont pas publiés. Pour accéder à MerlAIn depuis une tablette,
placez un reverse proxy HTTPS devant l'application :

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
| `postgres_data` | Core et Grimoire | Comptes, sessions, livres, texte des pages et journaux d'import |
| `meilisearch_data` | Grimoire | Index de recherche |
| `garage_metadata` | Core | Métadonnées de Garage et index des objets |
| `garage_data` | Core | Fichiers stockés : aujourd'hui, les PDF d'origine du Grimoire |
| `garage_snapshots` | Core | Instantanés des métadonnées de Garage |

`docker compose down` conserve ces volumes ; `docker compose down -v` les supprime. Aucune procédure
de sauvegarde ou de restauration n'est fournie : les sauvegardes incombent à l'opérateur de l'hôte
([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)).
