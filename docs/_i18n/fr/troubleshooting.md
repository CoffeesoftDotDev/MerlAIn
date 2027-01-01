---
title: Dépannage
description: Symptômes, causes et solutions pour le démarrage, la connexion, l'import, la recherche et les réponses.
---

# Dépannage

Commencez par l'état des services et les journaux de l'application et du worker d'import :

```sh
docker compose ps
docker compose logs app --tail 100
docker compose logs import-worker --tail 100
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
nouvelle tentative avec OCR forcé. Réindexez le livre avec `POST /api/v1/books/{id}/reindex`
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
