---
title: MerlAIn Core
description: Le module obligatoire. Connexion, application web, API HTTP, stockage, déploiement et diagnostics.
---

# MerlAIn Core

MerlAIn Core est le module par défaut et obligatoire : ce dont chaque installation a besoin avant
tout module fonctionnel. [MerlAIn Grimoire](../grimoire/index.md), le module des livres de règles,
s'appuie dessus.

## Ce qu'il fournit

| Capacité | Aujourd'hui |
| --- | --- |
| Compte et connexion | Un compte local, créé et réinitialisé depuis la ligne de commande ; mots de passe de 10 caractères ou plus ; sessions de 30 jours ; cinq tentatives de connexion par minute |
| Application web | Écran de démarrage, connexion et mise en page, en français |
| API HTTP | Fonctionnalités sous `/api/v1`, avec un contrat OpenAPI versionné et des erreurs `problem+json` |
| Stockage | PostgreSQL pour les données, stockage objet compatible S3 pour les fichiers (Garage par défaut) |
| Déploiement | Docker ou Podman Compose ; seule l'application est publiée, sur la boucle locale par défaut (plus le tableau de bord de diagnostic lorsqu'il est activé) |
| Travail en arrière-plan | L'import des livres s'exécute dans un conteneur worker de la même image, alimenté par le pub/sub de Dapr sur un broker Valkey, et le moteur de recherche est appelé depuis un service de recherche de la même image par l'invocation de service de Dapr ; un mode dans le processus n'a besoin ni de l'un ni de l'autre |
| Diagnostics | `/health`, capacités facultatives sur `/api/v1/status`, et OpenTelemetry vers un Aspire Dashboard facultatif |

## Ce qu'il ne fournit pas encore

- Plusieurs comptes, des rôles ou un fournisseur d'identité externe.
- HTTPS : placez votre propre reverse proxy devant.
- Sauvegarde et restauration : elles incombent à l'opérateur de l'hôte.
- L'activation ou la désactivation de modules. Core et Grimoire forment une frontière de produit ; le
  code est livré comme une seule application.

## Pour aller plus loin

- Exécutez-le avec [Prise en main](../getting-started.md).
- Configurez-le avec [Configuration](../configuration.md) et [Observabilité](../observability.md).
- Comprenez-le avec l'[architecture de Core](architecture.md).
- Lisez ses exigences et ses décisions dans les [archives de Core](records.md).
