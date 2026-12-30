---
id: "0004"
title: "Sauvegarde et restauration : à la charge de l'hôte"
description: "MerlAIn ne fournit pas d'outil de sauvegarde ; il documente ce qu'il faut copier et comment restaurer."
status: accepted
proposed_date: "2026-12-30"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - Documentation d'installation
  - Volumes persistants Docker Compose
  - Fichier de configuration et secrets
effort: S
tags:
  - architecture
  - sauvegarde
asr_triggers:
  - kind: availability
    evidence: "ADR 0001 : un seul nœud Garage n'offre aucune redondance ; des sauvegardes sont indispensables."
    note: "La perte du disque fait perdre les données sans copie ailleurs."
  - kind: maintainability
    evidence: "Choix du propriétaire du projet : sauvegarde à la charge de l'hôte, documentation seule."
    note: "Aucun outil de sauvegarde à développer ni à maintenir."
success_criteria:
  - metric: "Procédure de sauvegarde et de restauration dans la documentation d'installation"
    target: "Présente"
    measurement_window: "Avant l'import de données réelles"
    source: "Revue de la documentation"
  - metric: "Essai de restauration sur une installation vierge"
    target: "Un essai réussi"
    measurement_window: "Avant l'import de données réelles"
    source: "Compte rendu dans l'issue #26"
  - metric: "Outil ou service de sauvegarde ajouté par le projet"
    target: "Aucun"
    measurement_window: "Recette du premier jalon"
    source: "Revue du dépôt et du fichier Compose"
related:
  - path: docs/planning/adrs/0001-stockage-objet-s3.md
    relation: informational
    note: "Traite la sauvegarde et la restauration renvoyées à plus tard par l'ADR 0001."
---

# Sauvegarde et restauration : à la charge de l'hôte

## Context

MerlAIn s'installe avec Docker Compose sur une machine de l'opérateur. Les livres importés, la
base de données, l'index et les secrets y sont conservés. L'ADR 0001 retient un seul nœud Garage
sans redondance et renvoie la sauvegarde à une décision ultérieure.

> « Un seul nœud Garage n'offre aucune redondance ; la documentation le déconseille en
> production. Des sauvegardes sont indispensables. » ([ADR 0001](0001-stockage-objet-s3.md))
>
> « Acces fixe par l'ADR 0002 ; fixer destinations des extraits, volumes, retention et sauvegarde
> avant ouverture aux donnees reelles » ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md))
>
> « Sauvegarde distincte des paquets VTT, restauration contrôlée sans remplacement implicite,
> essai de reprise avant mise en service »
> ([PRD principal](../../product/prd/merlain-prd-v0.1.md), R10, recommandation à valider)

## Decision Drivers

- Projet personnel, auto-hébergé : le moins d'outillage possible à maintenir.
- Fonctionner quelle que soit la plateforme de l'opérateur (machine, VM ou conteneur).
- Pouvoir restaurer réellement : un essai avant d'importer des données réelles.

## Considered Options

1. **Copie à froid fournie par le projet** : un script arrête la stack et archive les volumes.
2. **Export à chaud fourni par le projet** : `pg_dump` pour la base et `rclone` pour les objets.
3. **À la charge de l'hôte** : le projet documente seulement quoi copier et comment restaurer.

## Decision Outcome

Option retenue : **3**, choisie par le propriétaire du projet. Les secrets font partie de ce qu'il
faut sauvegarder.

| Critère | 1. Script à froid | 2. Export à chaud | 3. Hôte |
|---------|-------------------|-------------------|---------|
| Code à maintenir | Un script | Scripts et outils | Aucun |
| Arrêt de la stack | Oui | Non | Oui, dans la procédure documentée |
| Restauration avec d'autres versions | Non garantie | Plus souple | Non garantie |
| Automatisation fournie | Oui | Oui | Non |

La documentation d'installation décrit :

- **Quoi copier** : tous les volumes persistants du fichier Compose (métadonnées **et** données de
  Garage, base de données, index), le fichier Compose utilisé et ses surcharges (pour connaître les
  versions d'images), ainsi que le fichier de configuration et les secrets générés ou saisis à
  l'installation (clés Garage, mot de passe de base, clés des fournisseurs de modèles).
- **Comment** : arrêter la stack (`docker compose stop`), copier ou prendre un instantané avec les
  outils de l'hôte, puis redémarrer.
- **Où** : sur un autre support. Un instantané sur le même disque n'est pas une sauvegarde.
- **Restauration** : sur une installation vierge, avec les mêmes versions d'images et la même
  architecture de processeur ; vérifier avant d'abandonner les anciennes données.
- **Protection** : la copie contient des secrets ; limiter son accès et la chiffrer si elle quitte
  la maison.

La fréquence et la durée de conservation sont au choix de l'opérateur.

```mermaid
flowchart LR
    S[Arrêter la stack] --> C[Copier volumes,<br/>configuration et secrets]
    C --> R[Redémarrer]
    C --> D[(Autre support)]
```

### Consequences

- Positif : aucun code, service ni planification à maintenir.
- Positif : réutilise les moyens que l'opérateur a déjà (instantanés, copie de fichiers).
- Négatif : rien ne se sauvegarde tout seul ; un opérateur qui ne fait rien perd tout avec le disque.
- Négatif : la stack est indisponible pendant la copie.
- Négatif : une copie des volumes ne permet pas de restaurer élément par élément.
- Négatif : si l'opérateur utilise un serveur S3 externe, sa sauvegarde n'est pas couverte par
  celle de l'hôte et reste à organiser.

### Confirmation

- Revue de la documentation d'installation : les cinq points ci-dessus sont présents.
- Essai de restauration décrit dans l'issue #26.

## Pros and Cons of the Options

### Copie à froid fournie par le projet

- Positif : une seule commande, moins d'oublis.
- Négatif : un script à tester et à adapter à chaque changement de volume ou de plateforme.

### Export à chaud fourni par le projet

- Positif : pas d'arrêt ; export logique de la base moins lié à la version.
- Négatif : plusieurs outils, et une cohérence à garantir entre base, objets et index.

### À la charge de l'hôte

- Positif : le plus simple pour le projet.
- Négatif : la qualité de la sauvegarde dépend entièrement de l'opérateur.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Aucune sauvegarde n'est faite | Le dire clairement dans la documentation d'installation. |
| Copie incohérente prise stack en marche | La procédure documentée arrête la stack (voir ci-dessous). |
| Sauvegarde inutilisable découverte trop tard | Essai de restauration avant l'import de données réelles. |
| Fuite des secrets par la copie | Accès limité et chiffrement hors de la maison. |

Un instantané pris stack en marche n'est pas couvert par la procédure. PostgreSQL ne l'admet que
s'il est
[cohérent sur tous ses fichiers, journal compris](https://www.postgresql.org/docs/current/backup-file.html),
et Garage signale que sa base LMDB
[peut se corrompre après un arrêt non propre](https://garagehq.deuxfleurs.fr/documentation/reference-manual/configuration/#db_engine).

## Rollback / Exit Strategy

Un script ou un export peut être ajouté plus tard sans migration de données. À réexaminer si le
parcours campagne demande une sauvegarde pilotée par l'application ou une restauration partielle.

## Affected Components

- Documentation d'installation : procédure de sauvegarde et de restauration.
- Docker Compose : volumes nommés et identifiables ; aucun service ajouté.

## More Information

- Références PostgreSQL et Garage consultées le 2026-12-30.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-30 par le propriétaire du projet.
