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

4. Créez l'unique compte local. La commande lit le mot de passe sans l'afficher :

   ```sh
   docker compose exec app dotnet MerlAIn.Api.dll --admin-setup --username mj
   ```

   Pour changer le mot de passe plus tard, utilisez `--admin-reset` ; cela ferme aussi toutes les
   sessions.

5. Ouvrez <http://localhost:5080> et connectez-vous.

Avec Podman, remplacez `docker compose` par `podman compose`. Derrière un miroir de paquets,
définissez `NPM_REGISTRY` ou `NUGET_SOURCE` avant de construire.

## Importer un premier livre

L'interface est en français.

1. Dans la bibliothèque (**Bibliothèque**), sélectionnez **+**, choisissez un PDF (500 Mo au
   maximum), puis sélectionnez **Importer**.
2. Vérifiez le titre, le jeu, l'édition et la langue proposés, puis sélectionnez **Confirmer les
   informations**.
3. Attendez la fin de l'import. Le bouton **Journal des imports** à côté de **+** affiche le journal
   de chaque livre : pages lues par OCR, pages en échec et nouvelles tentatives.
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
docker compose down -v  # supprime définitivement les comptes, les livres et l'index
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
