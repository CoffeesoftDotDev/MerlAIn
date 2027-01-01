---
id: "0004"
title: "Sauvegarde et restauration : à la charge de l'hôte"
description: "MerlAIn ne fournit ni outil ni procédure de sauvegarde ; l'hôte s'en charge, par exemple au niveau du stockage NFS."
status: accepted
proposed_date: "2026-12-30"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - Documentation d'installation
  - Volumes persistants Docker Compose
effort: S
tags:
  - module-core
  - architecture
  - sauvegarde
asr_triggers:
  - kind: availability
    evidence: "ADR 0001 : un seul nœud Garage n'offre aucune redondance ; des sauvegardes sont indispensables."
    note: "La perte du disque fait perdre les données sans copie ailleurs."
  - kind: maintainability
    evidence: "Choix du propriétaire du projet : il gère lui-même la sauvegarde ; volumes probablement en NFS."
    note: "Ni outil ni procédure de sauvegarde à maintenir."
success_criteria:
  - metric: "Volumes persistants listés dans la documentation d'installation, avec leur contenu"
    target: "Tous"
    measurement_window: "Avant l'import de données réelles"
    source: "Revue de la documentation et du fichier Compose"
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

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md) (couvre aussi les données de Grimoire).

## Context

MerlAIn s'installe avec Docker Compose sur une machine de l'opérateur. Les livres importés, la
base de données et l'index sont conservés dans des volumes persistants, probablement en NFS chez le
propriétaire du projet. L'ADR 0001 retient un seul nœud Garage sans redondance et renvoie la
sauvegarde à une décision ultérieure.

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

- Projet personnel, auto-hébergé : le moins d'outillage et de procédures possible à maintenir.
- L'opérateur protège déjà son stockage avec ses propres moyens.
- Fonctionner quelle que soit la plateforme de l'opérateur (machine, VM ou conteneur).

## Considered Options

1. **Copie à froid fournie par le projet** : un script arrête la stack et archive les volumes.
2. **Export à chaud fourni par le projet** : `pg_dump` pour la base et `rclone` pour les objets.
3. **Hôte, avec procédure documentée** : le projet écrit quoi copier et comment restaurer, et
   essaie une restauration.
4. **Hôte, sans procédure** : le projet indique seulement où sont les données.

## Decision Outcome

Option retenue : **4**, choisie par le propriétaire du projet. Le projet ne fournit ni outil, ni
procédure de sauvegarde, ni essai de restauration. L'option 3, d'abord acceptée le 2026-12-30, a
été remplacée le même jour.

La méthodologie de sauvegarde elle-même reste un sujet à part entière, à traiter bien plus tard,
hors jalon 1 ([issue #29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)).

| Critère | 1. Script à froid | 2. Export à chaud | 3. Procédure | 4. Hôte seul |
|---------|-------------------|-------------------|--------------|--------------|
| Code à maintenir | Un script | Scripts et outils | Aucun | Aucun |
| Documentation à maintenir | Oui | Oui | Procédure complète | Liste des volumes |
| Automatisation fournie | Oui | Oui | Non | Non |
| Restauration essayée par le projet | À prévoir | À prévoir | Oui | Non |

Le projet se limite à :

- lister dans la documentation d'installation les volumes persistants, leur contenu et les limites
  du NFS ci-dessous, et y dire qu'aucune sauvegarde n'est fournie ;
- séparer les volumes (métadonnées Garage, instantanés de ces métadonnées, données Garage, base,
  index) pour que chacun puisse être placé où il faut.

La configuration et les secrets ne sont pas dans ces volumes : ils sont aussi à la charge de
l'opérateur.

### Volumes NFS : points à connaître

| Contenu | Sur NFS | À savoir |
|---------|---------|----------|
| Base PostgreSQL | [Pris en charge](https://www.postgresql.org/docs/current/creating-cluster.html#CREATING-CLUSTER-NFS) | Montage `hard` ; export `sync` fortement recommandé côté serveur. |
| Données Garage | Possible | Un support lent est admis ; la documentation de Garage ne dit rien du NFS. |
| Métadonnées Garage (LMDB) | [Déconseillé](http://www.lmdb.tech/doc/) | Disque local, avec instantanés vers un volume NFS. |
| Index Meilisearch, s'il est retenu | [Déconseillé](http://www.lmdb.tech/doc/) | Utilise LMDB et [ralentit sur NFS](https://www.meilisearch.com/docs/resources/internals/storage) ; à peser dans le futur ADR de recherche. |

Pour que les métadonnées Garage entrent dans la sauvegarde du NFS, l'opérateur peut activer
[`metadata_auto_snapshot_interval` et `metadata_snapshots_dir`](https://garagehq.deuxfleurs.fr/documentation/reference-manual/configuration/#metadata_snapshots_dir),
qui écrivent des instantanés réguliers sur un autre volume. Sans copie des métadonnées, les blocs
de données restaurés sont inexploitables.

Pour la base, un instantané atomique de tout son volume
[convient](https://www.postgresql.org/docs/current/backup-file.html) ; une copie fichier par
fichier stack en marche, non.

### Consequences

- Positif : aucun code, service, planification ni procédure à maintenir.
- Positif : s'appuie sur les moyens de l'opérateur (instantanés et sauvegarde du NFS).
- Négatif : le projet ne vérifie pas qu'une restauration fonctionne.
- Négatif : tout autre opérateur de ce projet public doit concevoir sa sauvegarde seul.
- Négatif : une partie des données reste sur disque local et demande les instantanés ci-dessus.
- Négatif : un serveur S3 externe reste à sauvegarder à part.

### Confirmation

- Revue de la documentation d'installation : volumes listés, limites du NFS indiquées, absence de
  sauvegarde fournie signalée.
- Revue du fichier Compose : volumes séparés, aucun service de sauvegarde.

## Pros and Cons of the Options

### Copie à froid fournie par le projet

- Positif : une seule commande, moins d'oublis.
- Négatif : un script à tester et à adapter à chaque changement de volume ou de plateforme.

### Export à chaud fourni par le projet

- Positif : pas d'arrêt ; export logique de la base moins lié à la version.
- Négatif : plusieurs outils, et une cohérence à garantir entre base, objets et index.

### Hôte, avec procédure documentée

- Positif : guide un opérateur qui découvre le projet.
- Négatif : une procédure et un essai de restauration à tenir à jour.

### Hôte, sans procédure

- Positif : le plus simple pour le projet.
- Négatif : la sauvegarde et la restauration dépendent entièrement de l'opérateur.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Aucune sauvegarde n'est faite | Le dire clairement dans la documentation d'installation. |
| Restauration jamais essayée | Aucune côté projet ; l'essai est à la main de l'opérateur. |
| Corruption d'une base placée sur NFS | Les points ci-dessus : montage `hard`, export `sync` côté serveur, LMDB sur disque local. |

## Rollback / Exit Strategy

Une procédure ou un outil peut être ajouté plus tard sans migration de données. À réexaminer quand
la méthodologie sera traitée ([issue #29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)),
ou plus tôt si le parcours campagne demande une sauvegarde pilotée par l'application ou une
restauration partielle.

## Affected Components

- Documentation d'installation : liste des volumes persistants et limites du NFS.
- Docker Compose : volumes nommés, séparés par contenu ; aucun service ajouté.

## More Information

- Remplace l'atténuation « restauration testée » prévue par l'ADR 0001.
- Références PostgreSQL, Garage, LMDB et Meilisearch consultées le 2026-12-30.
- Rédigé avec l'assistance d'une IA ; accepté puis révisé le 2026-12-30 à la demande du
  propriétaire du projet.
- Le 2027-01-01, l'[ADR 0012](0012-conversations-conservees-30-jours-chiffrees.md) (accepté) ajoute
  un volume de plus, `app_keys`, celui des clés de chiffrement des conversations. Sans lui, la base
  restaurée ne rend pas les conversations. Le texte de la décision ci-dessus n'est pas modifié.
