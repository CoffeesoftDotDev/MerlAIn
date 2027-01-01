---
title: MerlAIn Grimoire
description: Le module des livres de règles. Importez vos PDF, interrogez-les et obtenez des réponses citées à partir de la page.
---

# MerlAIn Grimoire

MerlAIn Grimoire est le module des livres de règles, construit sur [MerlAIn Core](../core/index.md).
Vous importez vos propres livres de règles en PDF, posez une question de règles et obtenez une
réponse citée à partir du livre, avec la page citée ouverte à côté de la conversation. C'est pour
l'instant le seul module fonctionnel.

## Ce qu'il fait

::::{grid} 1 1 2 2
:gutter: 3

:::{grid-item-card} Des réponses issues de vos livres
Une réponse affiche le passage sur lequel elle s'appuie, son livre et sa page. Les citations
proviennent du texte récupéré, jamais du modèle.
:::

:::{grid-item-card} Fonctionne sans modèle
Sans modèle configuré, ou lorsqu'il échoue, le Grimoire affiche quand même les passages
correspondants et le PDF.
:::

:::{grid-item-card} OCR local
Les pages scannées sont lues sur votre machine avec Tesseract (français et anglais).
:::

:::{grid-item-card} Les conversations ne sont pas enregistrées
Elles restent dans la mémoire du serveur et disparaissent à la déconnexion, à l'expiration de la
session ou au redémarrage. Un modèle distant configuré reçoit tout de même vos questions et les
passages récupérés.
:::
::::

## Utilisation

1. Dans la bibliothèque, importez un PDF (500 Mo au maximum), puis confirmez son titre, son jeu, son
   édition et sa langue.
2. Suivez l'import dans **Journal des imports**.
3. Posez votre question dans le chat, puis sélectionnez une citation pour ouvrir la page.

[Prise en main](../getting-started.md#importer-un-premier-livre) vous guide pas à pas dans ces
étapes, et [Workflows](../workflows.md) décrit chaque flux et ses résultats.

## Limites actuelles

- Une question interroge tous les livres importés ; vous ne pouvez pas choisir lesquels.
- Les livres ne peuvent pas encore être supprimés ni remplacés ; la suppression est prévue dans
  [#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41).
- Livres en français et en anglais uniquement.
- Pas encore vérifié sur une vraie tablette, sur le réseau local ni avec un livre de règles scanné ;
  voir le jalon [Jalon 1](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1).

Les réponses peuvent être fausses : vérifiez la page citée.

## Pour aller plus loin

- Configurez le modèle, l'OCR et la recherche dans [Configuration](../configuration.md).
- Écrivez un client avec l'[API HTTP](../api.md).
- Comprenez-le avec l'[architecture du Grimoire](architecture.md).
- Lisez ses exigences, ses décisions et ses notes de conception dans les
  [archives du Grimoire](records.md).
