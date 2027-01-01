---
title: Prise en main
description: Lancez MerlAIn avec Docker ou Podman, créez votre compte et importez un premier livre.
---

# Prise en main

Cette page vous permet de lancer une instance locale avec Docker ou Podman. Vous n'avez pas besoin
de .NET ni de Node.js pour cela. La stack et votre compte relèvent de
[MerlAIn Core](core/index.md) ; l'import d'un livre et les questions relèvent de
[MerlAIn Grimoire](grimoire/index.md).

## Prérequis

- Git
- Docker avec Compose, ou Podman avec `podman compose`
- Un accès réseau pour la première construction (images de conteneurs et paquets)
- Facultatif : un modèle de conversation compatible OpenAI, comme un déploiement Azure OpenAI

## Lancer la stack

1. Clonez le dépôt et créez votre fichier de paramètres :

   ```sh
   git clone https://github.com/CoffeesoftDotDev/MerlAIn.git
   cd MerlAIn
   cp .env.example .env
   ```

2. Remplacez chaque valeur fictive de `.env` par sa propre valeur aléatoire. `openssl rand -hex 32`
   convient pour les mots de passe et les clés ; `GARAGE_RPC_SECRET` doit comporter 64 caractères
   hexadécimaux. `GARAGE_DEFAULT_ACCESS_KEY` et `GARAGE_DEFAULT_SECRET_KEY` doivent correspondre à
   `MERLAIN_S3_ACCESS_KEY` et `MERLAIN_S3_SECRET_KEY`.

3. Construisez et démarrez :

   ```sh
   docker compose up --build -d
   ```

   Outre les services de données, cette commande démarre l'application, un worker d'import qui
   importe vos livres, un broker Valkey qui lui transmet les demandes, un service de recherche qui
   parle à Meilisearch pour les deux, et un sidecar [Dapr](https://dapr.io) pour chacun des trois
   ([worker d'import](configuration.md#worker-dimport),
   [service de recherche](configuration.md#service-de-recherche)).

4. Créez l'unique compte local. La commande lit le mot de passe sans l'afficher :

   ```sh
   docker compose exec app dotnet MerlAIn.Api.dll --admin-setup --username mj
   ```

   Pour changer le mot de passe plus tard, utilisez `--admin-reset` ; cela ferme aussi toutes les
   sessions.

5. Ouvrez <http://localhost:5080> et connectez-vous.

Avec Podman, remplacez `docker compose` par `podman compose`. Derrière un miroir de paquets,
définissez `NPM_REGISTRY` ou `NUGET_SOURCE` avant de construire.

Un `.env` écrit pour une version antérieure a besoin d'une ligne de plus, `VALKEY_PASSWORD`, le mot
de passe du broker (voir `.env.example`) : sans elle, Compose refuse toutes les commandes. Pour
se passer du broker, des sidecars, du worker et du service de recherche, et importer dans
l'application comme avant, ajoutez `IMPORT_QUEUE=InProcess` à `.env` et démarrez l'application
seule avec `docker compose up -d app`.

## Importer un premier livre

L'interface est en français.

1. Dans la bibliothèque (**Bibliothèque**), sélectionnez **+**, choisissez un PDF (500 Mo au
   maximum), puis sélectionnez **Importer**.
2. Vérifiez le titre, le jeu, l'édition et la langue proposés, puis sélectionnez **Confirmer les
   informations**.
3. Attendez la fin de l'import. Le livre affiche **En attente** tant que le worker d'import ne l'a
   pas pris en charge, puis **Import en cours**. Le bouton **Journal des imports** à côté de **+**
   affiche le journal de chaque livre : pages lues par OCR, pages en échec et nouvelles tentatives.
4. Posez une question dans la conversation. Sélectionnez une citation pour ouvrir la page à côté de
   la réponse.

La première recherche sémantique peut attendre que Meilisearch télécharge son modèle d'embedding
multilingue ; la recherche par mots-clés fonctionne en attendant.

N'importez que des livres que vous avez le droit d'utiliser. La licence de MerlAIn ne couvre pas le
contenu des jeux.

## Ajouter un modèle (facultatif)

Sans modèle, vous obtenez tout de même les passages retrouvés. Pour obtenir une réponse
interprétée, définissez `MODEL_ENDPOINT`, `MODEL_NAME` et les identifiants dans `.env`, puis
exécutez `docker compose up -d`. Voir [Configuration](configuration.md#modèle-distant).

## Arrêter ou réinitialiser

```sh
docker compose down     # arrête les conteneurs, conserve vos données
docker compose down -v  # supprime définitivement les comptes, les livres, l'index et les imports en file d'attente
```

Il n'existe pas de sauvegarde intégrée : voir
[données persistantes](configuration.md#données-persistantes).

## Étapes suivantes

- Essayez les [workflows](workflows.md).
- [Configurez](configuration.md) le modèle, le stockage et le reverse proxy.
- Résolvez un problème avec le [dépannage](troubleshooting.md).
- Comprenez l'architecture de [Core](core/architecture.md) et du
  [Grimoire](grimoire/architecture.md) avant de la modifier.
- [Contribuez](contributing.md) avec un correctif ou une idée.
