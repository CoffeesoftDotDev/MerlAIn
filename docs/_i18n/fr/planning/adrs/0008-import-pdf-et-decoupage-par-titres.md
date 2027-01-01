---
id: "0008"
title: "Import PDF : texte, OCR de repli et découpage aux titres H1 à H3"
description: "PdfPig lit le texte, Tesseract lit les pages scannées, et chaque passage indexé suit un titre jusqu'au niveau 3 en gardant h1, h2 et h3."
status: accepted
proposed_date: "2026-12-31"
accepted_date: "2026-12-31"
deciders:
  - Propriétaire du projet
affected_components:
  - Import des livres
  - Index de recherche
  - Image de l'application
effort: M
tags:
  - module-grimoire
  - architecture
  - import
  - ocr
asr_triggers:
  - kind: maintainability
    evidence: "Backend en .NET ; projet personnel auto-hébergé."
    note: "Éviter un second environnement d'exécution tant que les essais ne l'imposent pas."
  - kind: performance
    evidence: "La qualité des passages retrouvés dépend de la façon dont le livre est découpé."
    note: "Un passage doit correspondre à une règle et rester citable avec sa page."
success_criteria:
  - metric: "Passages portant les trois niveaux de titres, y compris d'une page à l'autre"
    target: "Oui"
    measurement_window: "À chaque build"
    source: "Test Chunks_carry_the_three_heading_levels_across_pages"
  - metric: "OCR lancé sur les seules pages scannées, sauf demande contraire"
    target: "Oui"
    measurement_window: "À chaque build"
    source: "Test Only_scanned_pages_go_through_ocr_unless_forced"
---

# Import PDF : texte, OCR de repli et découpage aux titres H1 à H3

**Module :** [MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md).

## Context

Le premier livre est un PDF à texte sélectionnable, et l'OCR fait partie du premier jalon. Les
livres de règles sont mis en page en colonnes, avec encadrés et tableaux. Le propriétaire du projet
a demandé :

> « Peux-tu t'assurer que les blocs stockés dans Meilisearch soient bien découpés au niveau Markdown
> header 3 tout en conservant les niveaux h1 h2 et h3 pour chacune des rows »

puis :

> « La taille de la police reste intéressante en cas d'OCR si nous n'avons pas de structure markdown
> à plusieurs niveaux »

## Decision Drivers

- Tout en .NET, installable avec Docker Compose, sans service d'OCR distant.
- Des passages courts, rattachés à une page et à leurs titres.
- Un livre sans signets ou scanné doit garder une hiérarchie de titres.

## Considered Options

1. **Bibliothèques .NET et Tesseract en ligne de commande.**
2. **Paquet TesseractOCR** au lieu de l'outil en ligne de commande.
3. **Docling**, convertisseur de documents en Markdown, en Python.
4. **Service de lecture de documents hébergé.**

## Decision Outcome

Option retenue : **1**. Les bibliothèques ont été choisies le 2026-12-30 ; l'appel de l'outil
Tesseract a remplacé le paquet à la réalisation. Docling reste le repli si les essais sur le vrai
livre ou sur le document scanné de test échouent.

| Critère | 1. .NET et CLI | 2. Paquet | 3. Docling | 4. Service hébergé |
|---------|----------------|-----------|------------|--------------------|
| Environnement en plus | Outil dans l'image | Bibliothèques natives | Python | Compte externe |
| Livre envoyé à un tiers | Non | Non | Non | Oui |
| Analyse de mise en page | Heuristiques du projet | Heuristiques du projet | Fournie | Fournie |

Chaîne d'import :

- PdfPig lit le texte en suivant l'ordre des colonnes ;
- une page n'est envoyée à l'OCR que si elle paraît scannée, ou si le MJ le demande ; PDFtoImage la
  rend en image et `tesseract` (`fra` et `eng`) la lit, avec une limite de temps par page ;
- chaque page est conservée en Markdown dans PostgreSQL.

Titres et passages :

- les signets du PDF donnent les niveaux 1 à 3, en ignorant encadrés et tableaux signalés comme
  tels ;
- la taille de police, ou la hauteur des lignes pour l'OCR, fournit les niveaux que les signets ne
  donnent pas ;
- un passage commence à chaque titre jusqu'au niveau 3, reste sur sa page et ne dépasse pas environ
  900 caractères ;
- la hiérarchie des titres se poursuit d'une page à l'autre, et chaque passage indexé porte `h1`,
  `h2`, `h3`, le titre le plus précis, la page et le livre.

### Consequences

- Positif : un seul langage, et le livre ne quitte pas la machine pendant l'import.
- Positif : l'index peut être reconstruit à partir des pages conservées, sans relire le PDF.
- Négatif : ordre de lecture, détection des titres et des pages scannées reposent sur des
  heuristiques à ajuster.
- Négatif : les seuils de taille de police peuvent prendre un texte mis en valeur pour un titre.
- Négatif : un changement d'extraction demande de réimporter les livres.
- Neutre : les extraits retrouvés sont ensuite envoyés au modèle distant s'il est configuré.

### Confirmation

- Tests `Columns_are_read_one_after_the_other_and_large_text_becomes_a_heading`,
  `Bookmarks_give_the_heading_levels_whatever_the_font_size`,
  `Scanned_pages_get_their_headings_from_the_line_heights`,
  `Chunks_carry_the_three_heading_levels_across_pages`,
  `Only_scanned_pages_go_through_ocr_unless_forced` et
  `Import_logs_report_ocr_pages_and_failures`.
- Constat du 2026-12-31 sur les trois livres à texte sélectionnable de la machine de
  développement : seules des pages illustrées passent par l'OCR (23 sur 248, 10 sur 128 et 1 sur
  10). Le journal d'import de chaque livre indique ces pages.
- Aucun livre entièrement scanné n'a été essayé, et la qualité du texte reconnu n'a pas été
  évaluée.

## Pros and Cons of the Options

### Bibliothèques .NET et Tesseract en ligne de commande

- Positif : dépendances simples, outil isolé dans un processus que l'on peut interrompre.
- Négatif : la mise en page est à analyser dans le projet.

### Paquet TesseractOCR

- Positif : appel direct depuis .NET.
- Négatif : bibliothèques natives à faire correspondre à l'image.

### Docling

- Positif : analyse de mise en page et tableaux.
- Négatif : un environnement Python et des modèles de plus.

### Service de lecture hébergé

- Positif : meilleure extraction probable des mises en page complexes.
- Négatif : envoie le livre entier à un tiers et ajoute un compte et un coût.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Titres ou colonnes mal reconnus sur un autre livre | Page d'origine consultable à côté de la réponse ; repli Docling. |
| Page en échec | Les autres pages restent cherchables et le livre est signalé partiel. |
| PDF hostile ou très lourd | Seul le compte local importe ; limite de temps par page pour l'OCR. |

## Rollback / Exit Strategy

L'extraction produit du Markdown : un autre extracteur peut la remplacer sans changer le découpage
ni l'index. Les PDF d'origine sont conservés dans le stockage objet pour un nouvel import. À
réexaminer si les essais sur le vrai livre ou sur un livre scanné donnent des passages inutilisables.

## Affected Components

- Import : extraction, OCR, détection des titres et découpage.
- Index : champs `h1`, `h2`, `h3` et titre sur chaque passage.
- Image de l'application : outil Tesseract et ses langues.

## More Information

- Ne tranche ni le moteur de recherche ni le suivi des imports en cas de montée en charge.
- Proposé à partir des choix du propriétaire du projet.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-31 par le propriétaire du projet.
