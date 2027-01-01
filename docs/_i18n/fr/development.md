---
title: Développement
description: Chaîne d'outils, exécution et tests de MerlAIn, conventions, construction et publication de ce site.
---

# Développement

## Chaîne d'outils

- SDK .NET 10
- Node.js 24 et npm
- Docker ou Podman avec Compose, pour les services d'appui
- Facultatif : Tesseract avec les données `fra` et `eng` pour exécuter l'OCR sur l'hôte
- Facultatif : [uv](https://docs.astral.sh/uv/) ou Python 3.13 pour construire ce site

## Exécuter pendant que vous codez

Démarrez la pile de services, puis le serveur de développement Vite :

```sh
docker compose up --build -d
cd web
npm ci
npm run dev
```

Vite relaie `/api` et `/health` vers `http://127.0.0.1:5080` : l'interface se recharge à mesure que vous modifiez le code.
Pour modifier l'API, reconstruisez-la avec `docker compose up --build -d app import-worker search` :
l'application, le worker d'import et le service de recherche partagent une même image, donc
reconstruire seulement `app` laisse le worker et le service de recherche sur l'ancien code.

La pile fait passer l'import et la recherche par Dapr : outre l'application, PostgreSQL, Meilisearch
et Garage, elle démarre un broker Valkey, un worker d'import et un service de recherche, chacun des
deux derniers avec un sidecar Dapr. Pour travailler sans aucun d'eux, définissez
`IMPORT_QUEUE=InProcess` dans `.env` et démarrez uniquement l'application : quatre conteneurs, voir
[Exécuter sans Dapr](configuration.md#exécuter-sans-dapr).

Pour exécuter l'API directement sur l'hôte, donnez-lui des services PostgreSQL, Meilisearch et S3
accessibles (le fichier Compose n'en publie aucun : utilisez un fichier d'override ou vos propres
services), puis définissez `ConnectionStrings__MerlAIn`, `Search__Url`, `Search__ApiKey`,
`Storage__Endpoint`, `Storage__AccessKey` et `Storage__SecretKey`. Définissez
`ASPNETCORE_URLS=http://127.0.0.1:5080` pour correspondre au proxy Vite, et
`Auth__AllowHttpLocalhost=true` pour vous connecter en HTTP. Libérez le port 5080 avec
`docker compose stop app`, puis exécutez :

```sh
dotnet run --project src/MerlAIn.Api --no-launch-profile
```

`--no-launch-profile` est indispensable : le profil de lancement remplacerait votre URL par le
port 5253. Sur une base vide, créez d'abord le compte en ajoutant `-- --admin-setup --username mj`.

Sur l'hôte, l'API importe les livres et cherche dans son propre processus (`Import__Queue` et
`Search__Transport` valent `InProcess` par défaut) : elle n'a donc besoin ni de broker, ni de sidecar
Dapr, ni de worker, ni de service de recherche. Un worker sur l'hôte (`--import-worker`, avec
`Import__Queue=Dapr`) a besoin de son propre broker et de son propre sidecar, atteint via
`Dapr__GrpcEndpoint`. Un processus qui cherche par Dapr (`Search__Transport=Dapr`) a lui aussi
besoin d'un sidecar, atteint via `Dapr__HttpEndpoint`, et du service de recherche (`--search-service`,
qui reste en `InProcess` et reçoit les paramètres Meilisearch) derrière un autre sidecar. La pile
Compose fournit tout cela, voir [Worker d'import](configuration.md#worker-dimport) et
[Service de recherche](configuration.md#service-de-recherche).

Pour travailler uniquement sur l'interface, `npm run dev:demo` sert de fausses données sans aucun
backend.

## Tests et vérifications

```sh
dotnet build src/MerlAIn.Api/MerlAIn.Api.csproj --configuration Release
dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release
cd web
npm ci
npm test
npm run lint
npm run build
```

Les tests de l'API utilisent une base SQLite temporaire et des faux en mémoire : ils ne nécessitent
aucun service. Le test d'OCR est ignoré sans Tesseract, et les tests de contrat S3 et le test du
sidecar Dapr ne s'exécutent que si leurs variables d'environnement sont définies. GitHub Actions
exécute ces vérifications à chaque push et pull request.

Le port de recherche a une seule suite de contrat, `SectionSearchContractTests`, qui s'exécute deux
fois sur le même port sous-jacent : dans le processus, puis par le client Dapr, un sidecar simulé et
les routes du service de recherche. Elle n'a besoin d'aucun sidecar, et c'est elle qui garde les
deux transports sur les mêmes résultats
([ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md)). Le contrat du service de
recherche a un test d'instantané comme le contrat public.

Le test du sidecar Dapr (`ImportDaprSidecarTests`) publie une demande d'import via un vrai sidecar
et un vrai broker, et vérifie que l'abonnement la reçoit une seule fois, avec son corps et sa trace.
Il s'exécute lorsque `MERLAIN_DAPR_TEST_GRPC_ENDPOINT` est l'adresse gRPC d'un sidecar qui charge un
composant pub/sub nommé `pubsub` (`MERLAIN_DAPR_TEST_PUBSUB` en nomme un autre). Les composants de la
pile Compose le font, avec un broker joignable sous le nom `valkey` et son mot de passe dans
l'environnement du sidecar. Depuis la racine du dépôt, avec un mot de passe jetable :

```sh
docker network create dapr-test
docker run -d --name dapr-test-valkey --network dapr-test --network-alias valkey \
  valkey/valkey:8.1.13-alpine valkey-server --requirepass change-me
docker run -d --name dapr-test-sidecar --network dapr-test -p 127.0.0.1:15050:50001 \
  -e VALKEY_PASSWORD=change-me -v "$PWD/infra/dapr/components:/components:ro" \
  daprio/daprd:1.19.3 ./daprd --app-id merlain-adapter-test --dapr-grpc-port 50001 \
  --dapr-http-port 3500 --resources-path /components
MERLAIN_DAPR_TEST_GRPC_ENDPOINT=http://127.0.0.1:15050 dotnet test \
  tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release \
  --filter FullyQualifiedName~ImportDaprSidecarTests
docker rm -f dapr-test-sidecar dapr-test-valkey && docker network rm dapr-test
```

Dans PowerShell, définissez `$env:MERLAIN_DAPR_TEST_GRPC_ENDPOINT = 'http://127.0.0.1:15050'` avant
`dotnet test` et écrivez chaque commande multiligne sur une seule ligne. Un sidecar est le seul
moyen de voir comment le contexte de trace parvient à l'abonnement : le test sans sidecar placé à
côté ne couvre que la lecture de ce contexte.

## Conventions

- Une fonctionnalité est une opération sous `/api/v1` ; une commande sur l'hôte nécessite une
  exception dans [ADR 0005](planning/adrs/0005-api-first.md), comme le worker d'import et le service
  de recherche, des rôles du processus de l'application plutôt que des fonctionnalités
  ([ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md),
  [ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md)). Un changement
  incompatible passe dans `/api/v2`.
- Indiquez si un changement relève de MerlAIn Core ou d'un module comme MerlAIn Grimoire, et mettez
  à jour les pages et les archives de ce module. Aujourd'hui, il s'agit d'une frontière de produit :
  le code ne contient aucun système de modules.
- Le contrat d'API est versionné dans `contracts/openapi/merlain-api-v1.json`, et le contrat entre
  l'application et le service de recherche dans `contracts/internal/merlain-search-v1.json`. Un test
  échoue quand le code s'écarte de l'un ou de l'autre. Après un changement voulu, régénérez-les (une
  seule commande écrit les deux) et relisez le diff :

  ```sh
  MERLAIN_UPDATE_OPENAPI=1 dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj
  ```

  Dans PowerShell, définissez d'abord `$env:MERLAIN_UPDATE_OPENAPI = '1'`.

  Le site de documentation publie le contrat public et l'affiche comme référence d'API, accessible
  depuis [API HTTP](api.md). Donnez à chaque nouvelle route une balise de ressource issue de
  `ApiTags` (regroupées par module dans `OpenApiMetadata.cs`), un nom et un résumé. Le contrat
  interne ne concerne que les services : le site le copie sans l'afficher. Les règles du dossier, et
  les étapes pour ajouter un service, sont dans [`contracts/README.md`](../contracts/README.md).

- `web/tests/contract.test.ts` vérifie que l'interface n'appelle que des routes du contrat.
- Les changements de schéma nécessitent une migration EF Core (`dotnet tool restore`, puis
  `dotnet ef migrations add <Name> --project src/MerlAIn.Api`).
- Consignez les choix d'architecture durables dans un ADR étiqueté `module-core` ou
  `module-grimoire`, avec une ligne **Module** sous son titre, et ajoutez-le aux archives de
  [Core](core/records.md) ou de [Grimoire](grimoire/records.md).
- Ne committez jamais de secrets, de contenu de livres de règles ni de données personnelles.
- Rédigez la documentation en anglais et en français, schémas compris : voir
  [Langues](#langues).

## Mesurer la récupération

La commande replay exécute une liste de questions sur les livres importés et compare des ratios
sémantiques. Avec les mêmes paramètres qu'une exécution sur l'hôte :

```sh
dotnet run --project src/MerlAIn.Api --no-launch-profile -- --replay /path/to/questions.json --ratios 0.5,0.8
```

Donnez un chemin absolu : `dotnet run` s'exécute depuis le dossier du projet. Le fichier est un
tableau JSON ; un `expectedPages` vide signifie qu'aucun passage pertinent ne doit être trouvé, et
`bookId` est facultatif :

```json
[
  { "question": "Comment fonctionne l'initiative ?", "expectedPages": [12, 13] }
]
```

La commande cherche comme le fait l'API. L'exécution sur l'hôte ci-dessus cherche dans le processus
(`Search__Transport` vaut `InProcess` par défaut) : elle a besoin des paramètres Meilisearch d'une
exécution sur l'hôte et d'aucun sidecar. Dans la pile Compose, la valeur par défaut est `Dapr` : la
commande passe alors par le sidecar de son conteneur jusqu'au service de recherche, donc la pile
doit tourner.

```sh
docker compose run --rm -v /path/to/questions.json:/questions.json:ro app --replay /questions.json
```

Avec `IMPORT_QUEUE=InProcess` ou `SEARCH_TRANSPORT=InProcess` dans `.env`, la commande appelle
Meilisearch elle-même et n'a besoin que des services dont dépend l'application.

## Construire cette documentation

Le site utilise Sphinx, Furo et MyST Markdown. Il est toujours publié en anglais, à la racine du
site, et en français, sous `/fr/`. Les sources anglaises sont dans `docs/` ; l'arborescence
française, `docs/_i18n/fr/`, a les mêmes chemins et les mêmes noms de fichiers.

```sh
uv run --with-requirements docs/requirements.txt sphinx-build -W --keep-going -b html docs docs/_build/html
uv run --with-requirements docs/requirements.txt sphinx-build -W --keep-going -c docs -D language=fr -D html_theme_options.source_directory=docs/_i18n/fr/ -b html docs/_i18n/fr docs/_build/html/fr
```

Sans uv :

```sh
pip install -r docs/requirements.txt
sphinx-build -W --keep-going -b html docs docs/_build/html
sphinx-build -W --keep-going -c docs -D language=fr -D html_theme_options.source_directory=docs/_i18n/fr/ -b html docs/_i18n/fr docs/_build/html/fr
```

`-W` transforme les avertissements en erreurs, comme dans le workflow de publication. Les liens qui
sortent de `docs/` sont réécrits vers GitHub à la construction : écrivez-les comme de simples liens
relatifs ; une page française utilise les mêmes liens que son équivalent anglais.

Les images de marque se trouvent dans `docs/assets/logo/` ; les fichiers que le site et
l'application servent réellement en sont des copies, dans `docs/_static/` et `web/public/`.

### Langues

- Chaque modification d'un guide ou d'une page de module est faite dans les deux langues, dans la
  même modification : `docs/<path>.md` et `docs/_i18n/fr/<path>.md`. La page française conserve le
  même chemin, les mêmes entrées de toctree et la même structure de titres. Elle traduit la prose,
  les titres, les légendes, les textes alternatifs et les commentaires des exemples, et conserve le
  code, les commandes, les noms d'options, les chemins et les libellés de l'interface (en français).
- Les schémas suivent la même règle : chaque `docs/assets/*-workflow.svg` a une version française du
  même nom dans `docs/_i18n/fr/assets/`, et les libellés Mermaid sont traduits.
- Les archives du projet (ADR, PRD, notes de conception, décisions, historique et passation) ne sont
  pas traduites : chacune est copiée telle quelle dans `docs/_i18n/fr/`, et toute modification d'une
  archive est faite dans les deux copies.
- Les liens de bascule de langue reposent sur des chemins identiques. Le workflow de publication
  échoue lorsqu'une page n'existe que dans une langue, ou lorsqu'une archive diffère entre les deux
  arborescences.

## Workflows de la documentation

| Workflow | Se déclenche sur | Action |
|---|---|---|
| [`pages.yml`](../.github/workflows/pages.yml) | Modifications de `docs/`, de `contracts/` ou du workflow lui-même | Construit les deux langues avec `-W` ; depuis `main`, publie sur [GitHub Pages](https://coffeesoftdotdev.github.io/MerlAIn/) |
| [`docs-review.md`](../.github/workflows/docs-review.md) | Pull requests qui modifient la documentation | Un [workflow agentique](https://github.github.com/gh-aw/) la relit et commente une fois |

La publication nécessite **Settings → Pages → Source: GitHub Actions**, à définir une fois par
dépôt.

La relecture suit le skill `dev-docs-site`, que le workflow récupère depuis le dépôt
`CoffeesoftDotDev/Plugin-Marketplace`. Ce dépôt doit être public : aucun jeton n'est utilisé pour le
lire. La relecture ne s'exécute pas pour les pull requests issues de forks.

La relecture s'authentifie auprès de Copilot avec la permission `copilot-requests`, qui nécessite la
facturation Copilot de l'organisation. Sans elle, retirez cette permission de `docs-review.md` et
définissez le secret `COPILOT_GITHUB_TOKEN`. Après avoir modifié `docs-review.md`, recompilez-le
avec `gh aw compile docs-review` et committez le `.lock.yml` généré.
