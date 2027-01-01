---
title: Workflows
description: Choisissez et comprenez les trois façons de travailler avec vos livres – importer, poser une question et rechercher – et ce que chacune renvoie.
---

# Workflows

MerlAIn propose trois workflows, tous inclus dans [MerlAIn Grimoire](grimoire/index.md) et tous
disponibles dans l'[API HTTP](api.md). Choisissez celui qui correspond à votre objectif.

| Votre objectif | Action | Workflow |
| --- | --- | --- |
| Ajouter un livre de règles, ou corriger un livre mal importé | Téléversez un PDF, puis réessayez, forcez l'OCR ou réindexez | [Importer un livre de règles](#importer-un-livre-de-règles) |
| Obtenir une réponse avec la page dont elle provient | Posez une question dans une conversation | [Poser une question de règles](#poser-une-question-de-règles) |
| Obtenir les passages correspondants, sans modèle | Envoyez une recherche | [Rechercher dans vos livres](#rechercher-dans-vos-livres) |

:::{important}
Chaque workflow nécessite une session connectée. N'importez que des livres que vous avez le droit
d'utiliser : la licence de MerlAIn ne couvre pas le contenu des jeux. Les réponses peuvent être
fausses : vérifiez la page citée.
:::

## Importer un livre de règles

Téléversez un PDF, confirmez ses informations et suivez l'import. La lecture des pages, OCR compris,
s'exécute en arrière-plan : le téléversement répond donc immédiatement.

:::{figure} assets/import-workflow.svg
:alt: Workflow d'import. Vous téléversez un PDF. L'API rejette les fichiers illisibles, protégés, vides, trop volumineux ou déjà importés. Sinon, l'import s'exécute en arrière-plan pendant que vous confirmez les informations du livre. Il se termine par Prêt, Import partiel ou Échec de l'import, et un livre en import partiel ou en échec peut être relancé, relu par OCR forcé ou réindexé.
:width: 100%

Du téléversement à un livre prêt pour la recherche.
:::

### Options le long du parcours

| Étape | Ce qui se passe | Options associées |
| --- | --- | --- |
| Téléversement | Le PDF est vérifié, son empreinte est calculée et il est stocké ; le livre est mis en file d'attente. Le titre et la langue sont déduits | `POST /api/v1/books` avec le champ de formulaire `file` ; `forceOcr=true` facultatif |
| Rejet | Rien n'est stocké. Un PDF illisible, un PDF sans page ou protégé par un mot de passe donne `422` ; un fichier au-dessus de la limite `413` ; un fichier déjà importé `409`, avec le livre existant | `Import__MaxFileMegabytes` (500 par défaut) |
| Import | Chaque page est lue depuis sa couche de texte, ou par OCR lorsqu'elle contient une image et peu ou pas de texte. Chaque page est enregistrée, puis ses passages sont indexés | `Import__OcrLanguages`, `Import__OcrDpi`, `Import__PageTimeoutSeconds` |
| Informations | Vous confirmez le titre, le jeu, l'édition et la langue (`fr` ou `en`) | `POST /api/v1/books/{id}/metadata` |
| Résultat | Le livre est `Ready` (toutes les pages lues), `Partial` (certaines pages ont échoué) ou `Failed` (aucune page, aucun texte, ou l'import a planté et doit être relancé) | `GET /api/v1/books/{id}` et `GET /api/v1/books/{id}/logs` |
| Correction | Réessayez les pages en échec, forcez l'OCR sur toutes les pages, ou reconstruisez l'index à partir du texte enregistré | `POST /api/v1/books/{id}/retry`, `POST /api/v1/books/{id}/reindex` |

Dans l'interface (en français), utilisez **+** dans la bibliothèque (**Bibliothèque**), puis
**Importer** et **Confirmer les informations**. Le bouton **Journal des imports** affiche le journal
de chaque livre. Utilisez **Réessayer les pages en échec**, ou **Forcer l'OCR sur toutes les pages**
sous **Détails** du livre. Lorsque l'indexation a échoué, le livre affiche l'erreur et
**Réessayer l'indexation**. Voir [Prise en main](getting-started.md#importer-un-premier-livre) pour
le pas-à-pas complet.

```sh
# Téléversez en forçant l'OCR sur chaque page (après connexion, voir la page API HTTP)
curl -b cookies.txt -F file=@rulebook.pdf -F forceOcr=true http://localhost:5080/api/v1/books

# Suivez l'import, puis réessayez les pages en échec
curl -b cookies.txt http://localhost:5080/api/v1/books/<id>/logs
curl -b cookies.txt -H 'Content-Type: application/json' -d '{"forceOcr":false}' \
  http://localhost:5080/api/v1/books/<id>/retry
```

À savoir :

- Une nouvelle tentative ou une réindexation est refusée avec `409` tant que le livre est en cours
  d'import. Une réindexation répond `503` lorsque le moteur de recherche n'a pas pu être mis à jour,
  et un téléversement répond `503` lorsque le stockage d'objets est indisponible.
- L'OCR forcé remplace le texte d'une page par le texte de l'OCR. Une page conserve son texte
  précédent tant qu'elle n'a pas été relue, et le conserve si la nouvelle lecture ne donne rien.
- Le même fichier ne peut pas être importé deux fois, et les livres ne peuvent pas encore être
  supprimés.

## Poser une question de règles

Posez votre question dans une conversation et obtenez une réponse qui cite le livre, avec sa page.
Les conversations sont conservées 30 jours après leur dernier échange, chiffrées par compte : vous
les retrouvez après une déconnexion ou sur un autre appareil.

:::{figure} assets/ask-workflow.svg
:alt: Workflow de question. Vous envoyez une question. Sans modèle de conversation, MerlAIn recherche directement dans les livres. Avec un modèle, l'agent recherche dans les livres et choisit des passages. Le résultat est une réponse, des passages seuls accompagnés d'un avis, ou aucune réponse fiable.
:width: 100%

De la question à l'un des trois résultats possibles.
:::

### Options le long du parcours

| Étape | Ce qui se passe | Options associées |
| --- | --- | --- |
| Conversation | Une conversation est créée et conservée 30 jours après son dernier échange | `POST /api/v1/threads`, puis `GET /api/v1/threads` et `GET /api/v1/threads/{id}` |
| Question | La question doit comporter de 1 à 2000 caractères | `POST /api/v1/threads/{id}/messages` avec `{"text": "..."}` |
| Sans modèle | Jusqu'à 8 passages issus d'une recherche hybride directe, avec un avis | Le modèle n'est considéré comme configuré qu'avec un point de terminaison, un nom et une clé d'API ou un enregistrement d'application (`MODEL_*`) |
| Tour d'agent | Le modèle appelle l'outil de recherche (1 à 4 requêtes par cycle, 4 cycles au maximum), choisit des passages et en tire une citation | Variables `MODEL_*`, `Model__TurnTimeoutSeconds` (120 par défaut) |
| Résultat | `answered`, `passages` ou `no_reliable_answer` dans le `status` de la réponse | Un avis indique pourquoi lorsque des passages sont affichés seuls |

```sh
# Créez une conversation, puis posez la question (utilisez l'identifiant que renvoie le premier appel)
curl -b cookies.txt -X POST http://localhost:5080/api/v1/threads
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"text":"How does initiative work?"}' \
  http://localhost:5080/api/v1/threads/<id>/messages
```

À savoir :

- **Répondu** : la forme (lorsque la réponse en a une), l'extrait cité, l'interprétation et les
  citations. L'extrait doit correspondre à un passage retrouvé : ce n'est jamais un texte libre du
  modèle.
- **Passages seuls** : il n'y a pas de modèle, le modèle a échoué ou a dépassé le délai alors que des
  passages avaient déjà été trouvés, ou il n'a choisi aucun passage. L'avis au-dessus des passages
  indique lequel de ces cas s'applique.
- **Aucune réponse fiable** : rien de pertinent n'a été trouvé, le modèle n'a pas pu étayer une
  réponse, ou le moteur de recherche est indisponible.
- Un modèle configuré reçoit votre question, les passages retrouvés, vos trois derniers échanges et
  les langues des livres.

## Rechercher dans vos livres

Recherchez dans tous les livres importés et obtenez des passages cités, sans modèle. Un CLI ou un
script peut l'utiliser pour vérifier ce que MerlAIn trouve pour une question.

:::{figure} assets/search-workflow.svg
:alt: Workflow de recherche. Vous envoyez une requête avec un mode et une limite. L'API renvoie des passages classés avec leur livre, leur page et leur titre.
:width: 100%

De la requête aux passages classés.
:::

### Options le long du parcours

| Étape | Ce qui se passe | Options associées |
| --- | --- | --- |
| Requête | Vous envoyez le texte à rechercher | `POST /api/v1/search` avec `q` |
| Options | Recherche par mots-clés, sémantique ou hybride ; nombre de passages à renvoyer ; poids du classement sémantique | `mode` (hybride par défaut), `limit` (de 1 à 20, 6 par défaut), `semanticRatio` (de 0 à 1, hybride uniquement) |
| Résultat | Passages classés avec leur livre, leur page et leur titre. Les passages classés sous le seuil sont ignorés | `Search__MinScore` (0.3 par défaut), `Search__SemanticRatio` (0.5 par défaut) |

```sh
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"q":"How does initiative work?","mode":"keyword","limit":3}' \
  http://localhost:5080/api/v1/search
```

À savoir :

- La requête est recherchée telle quelle, dans la langue où vous l'avez écrite. L'agent du
  [workflow de question](#poser-une-question-de-règles) la traduit dans la langue du livre ; une
  recherche directe ne le fait pas.
- La recherche sémantique a besoin du modèle d'embedding, que Meilisearch télécharge à la première
  utilisation. D'ici là, une recherche sémantique ou hybride se rabat sur les mots-clés : la réponse
  indique `keyword` dans `mode` et un champ `notice` en donne la raison.
- Si le moteur de recherche est indisponible, l'API répond `503`.

## Sécurité et configuration communes

- Rien ne quitte votre machine, sauf les questions et les passages envoyés à un modèle que vous avez
  configuré. Voir [Configuration](configuration.md#modèle-distant).
- Les erreurs sont au format `application/problem+json`. La page [API HTTP](api.md) liste chaque
  route et renvoie vers la référence de l'API, qui montre chaque requête et chaque réponse.
- Les paramètres de l'OCR, de la recherche et du modèle se trouvent dans
  [Configuration](configuration.md#paramètres-applicatifs).
- Les symptômes et leurs solutions se trouvent dans [Dépannage](troubleshooting.md).
