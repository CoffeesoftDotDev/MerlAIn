---
title: Dépannage
description: Symptômes, causes et solutions pour le démarrage, la connexion, l'import, la recherche et les réponses.
---

# Dépannage

Commencez par l'état des services et les journaux de l'application, du worker d'import et du
service de recherche :

```sh
docker compose ps
docker compose logs app --tail 100
docker compose logs import-worker --tail 100
docker compose logs search --tail 100
```

## MerlAIn Core

### L'application ne démarre pas

- Compose affiche `Set ... in .env` : une variable obligatoire est manquante. Un `.env` écrit avant
  l'arrivée du worker d'import n'a pas `VALKEY_PASSWORD` : ajoutez-la, comme dans `.env.example`.
- Garage ne démarre pas : `GARAGE_RPC_SECRET` doit comporter exactement 64 caractères
  hexadécimaux.
- La construction n'atteint pas npm ni NuGet : définissez `NPM_REGISTRY` ou `NUGET_SOURCE` sur votre
  miroir.

### La connexion échoue

- La connexion en HTTP simple ne fonctionne que sur `localhost`, depuis la machine qui exécute
  MerlAIn. Avec Compose, elle exige aussi la valeur loopback par défaut de `MERLAIN_BIND`. Depuis un
  autre appareil, utilisez un reverse proxy HTTPS
  ([configuration](configuration.md#reverse-proxy-et-https)).
- Après cinq tentatives en une minute, vous obtenez un `429` : attendez une minute.
- Mot de passe oublié : `docker compose exec app dotnet MerlAIn.Api.dll --admin-reset`.

### Le tableau de bord est absent ou vide

Le tableau de bord est facultatif : démarrez-le avec `docker compose --profile dashboard up -d`.
S'il est vide, vérifiez `OTEL_EXPORTER_OTLP_ENDPOINT` et les journaux du tableau de bord. La
télémétrie envoyée avant que le tableau de bord soit prêt peut être perdue.

## MerlAIn Grimoire

### Un livre reste « En attente » ou « Import en cours »

L'import s'exécute dans le worker d'import : regardez donc d'abord de ce côté :

```sh
docker compose ps import-worker import-worker-dapr valkey
docker compose logs import-worker --tail 100
docker compose logs import-worker-dapr valkey --tail 50
```

- Le worker, son sidecar ou le broker est arrêté ou redémarre : exécutez
  `docker compose up -d`. Les demandes attendent dans le broker, et le worker importe les livres dès
  son retour. Un livre dont le worker est mort en cours d'import est remis en file d'attente à
  l'expiration de son bail (deux minutes par défaut) et reprend à la première page non enregistrée.
- Le worker est `unhealthy` : son `/health` répond 503 tant qu'il n'est pas abonné au broker. Ses
  journaux et ceux du sidecar en donnent la cause : un `VALKEY_PASSWORD` absent ou erroné, un
  sidecar arrêté, ou le broker.
- Rien d'anormal et le livre attend toujours : lorsqu'une demande est perdue (le volume du broker a
  été supprimé, une publication a échoué, un worker s'est arrêté au moment où la demande arrivait),
  le balayeur remet le livre en file d'attente une fois `Import__RequeueAfterSeconds` écoulé (cinq
  minutes par défaut).
- Le sidecar d'un worker qui a été tué journalise des erreurs `stream closed` ou `context canceled`
  pour la demande qu'il traitait. Il n'y a rien à corriger : la demande n'est pas redistribuée, et
  le balayeur remet le livre en file d'attente à l'expiration de son bail.
- Pour importer sans broker, sans sidecar et sans worker, voir
  [exécuter sans Dapr](configuration.md#exécuter-sans-dapr).

### Un import échoue ou est partiel

Ouvrez **Journal des imports** à côté de **+** dans la bibliothèque. Il liste les pages lues par
OCR, les pages en échec avec la raison, et les nouvelles tentatives. Sélectionnez ensuite
**Réessayer les pages en échec**. Lorsque la couche de texte du PDF est défectueuse, utilisez
**Forcer l'OCR sur toutes les pages** sous **Détails** du livre.

Sur l'hôte (hors de Compose), l'OCR nécessite Tesseract avec les données `fra` et `eng`, présent
dans le `PATH` ou indiqué avec `Import__TesseractPath`.

### Toutes les pages semblent passer par l'OCR

Le journal d'import indique quelles pages sont passées par l'OCR. Une page n'est lue par OCR que
lorsqu'elle contient une image et peu ou pas de texte sélectionnable, ou lorsque l'OCR forcé a été
choisi ; le compteur de pages traitées compte toutes les pages, pas seulement celles lues par OCR.

### La recherche répond « La recherche ne répond pas. »

La recherche, une réponse qui en a besoin et la réindexation échouent avec un 503 quand le service de
recherche, son sidecar ou Meilisearch ne répond pas. Regardez les trois :

```sh
docker compose ps search search-dapr meilisearch
docker compose logs search --tail 100
docker compose logs search-dapr --tail 50
```

- Le service, son sidecar ou Meilisearch est arrêté ou redémarre : exécutez
  `docker compose up -d`. Service arrêté, un appel échoue en 2,5 s environ ; après un démarrage, le
  premier appel qui a fonctionné est venu 4,7 à 6,4 s plus tard (deux mesures faites sous Podman) :
  réessayez donc après quelques secondes.
- La recherche fonctionnait, puis a échoué pendant environ une minute après que vous avez redémarré
  `search-dapr` seul : les autres sidecars gardent son ancienne adresse pendant 60 s, et sous Podman
  un conteneur redémarré en reçoit une nouvelle, donc environ la moitié des appels échouent
  jusque-là. Redémarrez `app-dapr` et `import-worker-dapr` (et `import-worker-2-dapr`) juste après,
  ou attendez une minute. Cela a été mesuré sous Podman uniquement ; Docker garde peut-être
  l'adresse.
- L'appel ne fonctionne jamais, et le journal de l'appelant dit `failed with HTTP 500 (ERR_DIRECT_INVOKE)`
  suivi du message de Dapr, qui nomme la cause. Si c'est un nom qui ne se résout pas, l'hôte filtre
  peut-être le multicast, dont la résolution de noms par défaut de Dapr (mDNS) a besoin. Le résolveur
  alpha `nameformat` de Dapr est la solution de repli (un format comme `{appid}-dapr:50002`) ; il n'a
  été essayé que lors d'un test préliminaire et n'est pas câblé dans Compose
  ([adressage local](architecture/first-campaign/dapr-interactions.md#4-local-service-addressing)).
- « La recherche ne répond pas à temps. » : un appel a dépassé son budget, 30 s pour une recherche et
  1200 s pour l'indexation ([paramètres de la recherche](configuration.md#paramètres-de-la-recherche)).
  Regardez les journaux du service et de Meilisearch.
- « La recherche a refusé la requête (413). » : les passages d'un livre dépassent 64 Mio, et deux
  limites s'appliquent : le `--max-body-size` des sidecars Dapr dans `compose.yaml` (`app-dapr`,
  `import-worker-dapr`, `import-worker-2-dapr` et `search-dapr`), et les 64 Mio propres au service de
  recherche (`SearchServiceEndpoints.MaxBodyBytes`), que seul un changement dans le code relève.
  En relever une seule n'admet pas un livre plus grand. Ne revenez pas non plus à la valeur par
  défaut de Dapr, 4 Mio : un corps de 5 Mo a été refusé lors d'un test.
- Les mêmes messages viennent du moteur quand il est arrêté ou refuse un appel, dans le processus ou
  derrière le service. Une ligne de journal de l'appelant qui commence par `Search service call`
  désigne Dapr (`could not reach the sidecar`, `did not answer within … seconds`, ou
  `failed with HTTP … (ERR_DIRECT_INVOKE)`) ; sinon, lisez les journaux de `search` et de
  `meilisearch`.
- Pour chercher sans le service, sans les sidecars et sans le broker, voir
  [exécuter sans Dapr](configuration.md#exécuter-sans-dapr).

Un livre importé alors que le service était arrêté se termine `Ready` avec une erreur d'index dans
son journal d'import : l'import n'attend pas la recherche. Une fois la recherche de retour,
réindexez-le avec `POST /api/v1/books/{id}/reindex` ([API HTTP](api.md)). L'adressage, les budgets
et les pannes mesurées sont décrits dans
[Interactions Dapr](architecture/first-campaign/dapr-interactions.md).

### La recherche ne trouve rien de pertinent

- La recherche sémantique a besoin de son modèle d'embedding ; tant qu'il n'est pas téléchargé, seule
  la recherche par mots-clés fonctionne.
- Les questions sont recherchées dans la langue du livre : l'agent les traduit, la recherche directe
  ne le fait pas.
- Un livre importé avant l'enregistrement des titres n'a pas de hiérarchie de titres, et la
  réindexation ne fait que redécouper le texte enregistré. Le même fichier ne peut pas être importé
  à nouveau (il est rejeté comme doublon) et les livres ne peuvent pas encore être supprimés.
  L'OCR forcé relit chaque page, mais remplace la couche de texte du PDF par le texte de l'OCR.

### Une page manque dans la recherche, ou un ancien texte est toujours cité

Des imports réalisés avec une version antérieure pouvaient laisser ces lacunes après un arrêt ou une
nouvelle tentative avec OCR forcé, et un import réalisé alors que le service de recherche était
arrêté les laisse aussi. Réindexez le livre avec `POST /api/v1/books/{id}/reindex`
([API HTTP](api.md)). Cela reconstruit l'index à partir du texte enregistré des pages ; les passages
précédents restent consultables par recherche jusqu'à ce que les nouveaux soient écrits.

### La réponse n'affiche que des passages

C'est le comportement de repli sans modèle, après une erreur ou un dépassement de délai du modèle ou
d'un outil, ou lorsque le modèle n'a pas cherché ou n'a cité aucun passage. L'avis au-dessus des
passages indique lequel de ces cas s'applique. En cas d'erreur du modèle, vérifiez
`MODEL_ENDPOINT`, `MODEL_NAME` et les identifiants, puis les journaux de l'application.

## Toujours bloqué

Ouvrez un [ticket](https://github.com/CoffeesoftDotDev/MerlAIn/issues) avec les étapes, ce que vous
attendiez, votre système d'exploitation, la version de Docker ou de Podman et les lignes de journal
pertinentes. Retirez d'abord les secrets, le contenu des livres et les données personnelles.
