---
title: API HTTP
description: La référence de l'API, le contrat OpenAPI, la connexion, les erreurs et un exemple de recherche en ligne de commande.
---

# API HTTP

L'interface n'a aucun canal privé : une CLI, un script ou un serveur MCP utilisent les mêmes routes.

```{button-link} api-reference.html
:color: primary
:outline:

Ouvrir la référence de l'API : chaque appel par module, ses paramètres, ses réponses et ses schémas
```

- Contrat : [`merlain-api-v1.json`](../contracts/openapi/merlain-api-v1.json) (OpenAPI 3.1),
  publié avec ce site pour la référence ci-dessus, et servi à `/openapi/v1.json` aux clients
  connectés d'une instance en cours d'exécution.
- Les erreurs sont en `application/problem+json`.
- La connexion définit le cookie `merlain_session` ; elle est limitée à cinq tentatives par minute
  et exige HTTPS, ou `localhost` depuis la même machine lorsque `Auth__AllowHttpLocalhost` vaut
  `true` (valeur par défaut de Compose, tant que le port reste publié sur la boucle locale).

## Rechercher depuis la ligne de commande

```sh
curl -c cookies.txt -H 'Content-Type: application/json' \
  -d '{"username":"mj","password":"<password>"}' \
  http://localhost:5080/api/v1/auth/login
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"q":"Comment fonctionne l’Espoir ?","limit":3}' \
  http://localhost:5080/api/v1/search
```

`cookies.txt` contient une session valide : ne le partagez pas et supprimez-le après usage.

## Pour aller plus loin

Le [guide du client](api/ecrire-un-client.md) détaille les conversations, les relances et les règles
de versionnement.

```{toctree}
:hidden:

api/ecrire-un-client
```
