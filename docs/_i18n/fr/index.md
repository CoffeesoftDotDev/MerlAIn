---
title: MerlAIn
description: Assistant modulaire et auto-hébergeable pour les jeux de rôle sur table, à commencer par vos livres de règles.
---

# MerlAIn

```{image} ../../_static/banner.jpg
:alt: Bannière de MerlAIn, un vieux magicien qui lit un livre de règles lumineux. Demandez, cherchez, citez, jouez.
:width: 100%
```

MerlAIn est un assistant modulaire et auto-hébergeable pour les jeux de rôle sur table. Il
s'exécute sur votre machine avec Docker ou Podman et s'enrichit module après module. Aujourd'hui,
il répond aux questions de règles à partir de vos propres livres de règles, avec la page citée
ouverte à côté de la conversation ; le modèle de conversation est facultatif et configurable.

Ces pages s'adressent aux personnes qui font tourner MerlAIn, l'étendent ou souhaitent y contribuer.

## Modules

::::{grid} 1 1 2 2
:gutter: 3

:::{grid-item-card} 🧱 MerlAIn Core (obligatoire)
:link: core/index
:link-type: doc

Connexion, application web, API HTTP, stockage, déploiement et diagnostics.
:::

:::{grid-item-card} 📖 MerlAIn Grimoire
:link: grimoire/index
:link-type: doc

Importez vos livres de règles, posez vos questions et obtenez des réponses citées depuis la page.
:::
::::

## Où commencer

::::{grid} 1 2 3 3
:gutter: 3

:::{grid-item-card} 🚀 Prise en main
:link: getting-started
:link-type: doc

Lancez la stack, créez votre compte et importez un premier livre.
:::

:::{grid-item-card} 🔄 Workflows
:link: workflows
:link-type: doc

Importez un livre de règles, posez une question, recherchez dans vos livres.
:::

:::{grid-item-card} ⚙️ Configuration
:link: configuration
:link-type: doc

Variables d'environnement, modèle distant, stockage et reverse proxy.
:::

:::{grid-item-card} 🔭 Observabilité
:link: observability
:link-type: doc

Traces, métriques et journaux, et ce qu'ils contiennent.
:::

:::{grid-item-card} 🛠️ Développement
:link: development
:link-type: doc

Installation locale, tests, contrat d'API et cette documentation.
:::

:::{grid-item-card} 🔌 API HTTP
:link: api
:link-type: doc

Écrivez un CLI, un script ou un autre client.
:::

:::{grid-item-card} 🤝 Contribuer
:link: contributing
:link-type: doc

Choisissez un ticket et ouvrez une pull request.
:::
::::

## Ce que fait MerlAIn

::::{grid} 1 2 3 3
:gutter: 3

:::{grid-item-card} Importez vos livres de règles
Téléversez un PDF ; les pages sont lues depuis la couche de texte ou par OCR local.
:::

:::{grid-item-card} Des réponses tirées de la page
Obtenez une réponse avec un extrait du livre et la page dont il provient.
:::

:::{grid-item-card} Recherchez sans modèle
La recherche par mots-clés, sémantique ou hybride renvoie seule des passages cités.
:::

:::{grid-item-card} Hébergez-le vous-même
Démarrez la stack avec Docker ou Podman ; seule l'application est publiée, sur loopback.
:::

:::{grid-item-card} Connectez d'autres clients
Chaque fonctionnalité est une opération de l'API HTTP, décrite par un contrat OpenAPI.
:::

:::{grid-item-card} Suivez ce qui se passe
Exportez les traces, métriques et journaux vers un tableau de bord facultatif.
:::
::::

## Vérifiez la page derrière chaque réponse

Les réponses peuvent être fausses. Chacune cite son passage : sélectionnez la citation pour ouvrir
la page du PDF à côté de la conversation, et fiez-vous à la page plutôt qu'à l'interprétation.

```{toctree}
:hidden:
:caption: Guides

getting-started
workflows
configuration
observability
troubleshooting
```

```{toctree}
:hidden:
:caption: MerlAIn Core

Présentation de Core <core/index>
core/architecture
core/records
```

```{toctree}
:hidden:
:caption: MerlAIn Grimoire

Présentation du Grimoire <grimoire/index>
grimoire/architecture
grimoire/records
```

```{toctree}
:hidden:
:caption: Développeurs

development
api
contributing
```

```{toctree}
:hidden:
:caption: Projet

records
```
