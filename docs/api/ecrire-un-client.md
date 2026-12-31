# Écrire un client de MerlAIn

Toute capacité de MerlAIn est une opération de l'API HTTP
([ADR 0005](../planning/adrs/0005-api-first.md)). L'interface web n'est qu'un client parmi
d'autres : une CLI ou un serveur MCP ciblé passent par les mêmes routes.

**Modules :** la connexion et le contrat relèvent de
[MerlAIn Core](../product/prd/merlain-core-prd.md) ; les livres, la recherche et les
conversations, de [MerlAIn Grimoire](../product/prd/merlain-grimoire-prd.md).

## Le contrat

- Fichier versionné : [`contracts/openapi/merlain-api-v1.json`](../../contracts/openapi/merlain-api-v1.json)
  (OpenAPI 3.1). Un test échoue si le code s'en écarte.
- Une instance sert le même document sur `/openapi/v1.json`, avec une session ouverte.
- Chaque appel, ses paramètres et ses réponses sont lisibles dans la référence de l'API de la
  documentation publique, ouverte depuis la page [HTTP API](../api.md).
- Les erreurs sont en `application/problem+json`.

## S'authentifier

Aujourd'hui, seul le cookie de session existe :

1. `POST /api/v1/auth/login` avec `{"username": "...", "password": "..."}` répond `204` et pose le
   cookie `merlain_session`.
2. Renvoyez ce cookie à chaque requête.
3. `POST /api/v1/auth/logout` ferme la session.

La connexion exige HTTPS, ou `localhost` depuis la machine même quand `Auth__AllowHttpLocalhost`
vaut `true` (c'est le cas avec Compose, tant que le port est publié en local). Elle est limitée à
5 essais par minute.

```sh
curl -c cookies.txt -H 'Content-Type: application/json' \
  -d '{"username":"mj","password":"<mot de passe>"}' \
  http://localhost:5080/api/v1/auth/login
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"q":"Comment fonctionne l'\''Espoir ?","limit":3}' \
  http://localhost:5080/api/v1/search
```

`cookies.txt` contient une session valide : ne le partagez pas et supprimez-le après usage.

## Livres et journal d'import

`GET /api/v1/books` donne l'état de chaque livre ; `processedPages` compte les pages traitées, pas
les pages passées par l'OCR. `POST /api/v1/books/{id}/retry` avec `{"forceOcr": false}` relance les
seules pages en échec, `true` relit toutes les pages avec l'OCR.

`GET /api/v1/books/{id}/logs` renvoie les événements d'import, du plus ancien au plus récent : `at`
(UTC), `level` (`Info`, `Warning` ou `Error`), `pageNumber` (`null` quand l'entrée concerne le
livre) et `message`, en français et destiné à l'affichage : ne l'analysez pas. Sont journalisés le
démarrage ou la reprise, les pages lues par OCR, les pages en échec avec leur raison, les problèmes
d'indexation, les nouveaux essais, la réindexation et le bilan. La liste est vide pour un livre
importé avant l'ajout du journal.

## Conversations

Elles ne sont pas enregistrées : elles restent dans la mémoire du serveur, liées à la session qui
les a créées. Une autre session, même du même compte, ne les voit pas. Elles disparaissent à la
déconnexion, à l'expiration de la session ou au redémarrage du serveur : `GET`/`POST` sur un fil
disparu répond `404`, un client doit alors relire la liste ou créer un fil.

## Recherche guidée par l'agent

Dans une conversation (`POST /api/v1/threads/{id}/messages`), l'agent découpe la question en
intentions et lance jusqu'à 4 requêtes par appel. La réponse liste les requêtes tentées dans
`searches` ; le champ est absent ou `null` quand l'agent n'a pas cherché (par exemple sans modèle
configuré). `POST /api/v1/search` exécute, lui, une seule requête, sans découpage.

## Règles

- **Version** : les ajouts compatibles restent sous `/api/v1` ; une rupture crée `/api/v2` avec une
  note de migration.
- **Pas d'accès direct aux données** : un client ne lit ni PostgreSQL, ni Meilisearch, ni le
  stockage S3. S'il manque une opération, ajoutez-la à l'API.
- **Avant la première CLI ou le premier serveur MCP** : un ADR à venir doit fixer l'accès des
  clients non navigateur (jetons d'accès personnels envisagés).

## Commandes hôte, hors API

`--admin-setup` et `--admin-reset` amorcent et récupèrent le compte. `--replay` est un outil
d'opérateur pour comparer des réglages de recherche, pas une interface pour les clients.
