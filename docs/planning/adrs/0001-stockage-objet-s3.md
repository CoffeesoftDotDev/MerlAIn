---
id: "0001"
title: "Stockage objet compatible S3"
description: "API S3 configurable ; Garage fourni par défaut dans Docker Compose."
status: accepted
proposed_date: "2026-12-29"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - Backend (accès aux fichiers)
  - Traitement d'import et d'OCR
  - Docker Compose
  - Sauvegarde et restauration
effort: M
tags:
  - module-core
  - stockage
  - s3
asr_triggers:
  - kind: evolvability
    evidence: "LOC-08 : accepte un service S3 existant, sans dépendance exclusive à un produit."
    note: "Le serveur S3 doit pouvoir être remplacé par configuration."
  - kind: maintainability
    evidence: "LOC-05 : limiter les dépendances au nécessaire."
    note: "Le composant fourni doit rester simple à exploiter."
  - kind: security
    evidence: "NFR-MVP-002 : aucun serveur admin ouvert publiquement par défaut, secrets hors navigateur et journaux."
    note: "Le stockage n'est pas exposé au navigateur."
success_criteria:
  - metric: "Recette du contrat S3 (écriture simple et multipart, lecture complète et partielle, métadonnées, suppression, liste)"
    target: "100 % des cas réussis contre Garage et contre un second serveur compatible S3"
    measurement_window: "Avant la clôture du premier jalon"
    source: "Tests d'intégration du projet"
  - metric: "Changement de serveur S3"
    target: "Par configuration seule, sans modification de code"
    measurement_window: "Recette du premier jalon"
    source: "Tests d'intégration du projet"
  - metric: "Ports du serveur S3 publiés sur l'hôte par le fichier Compose fourni"
    target: "Aucun"
    measurement_window: "À chaque changement du fichier Compose"
    source: "Revue du fichier Compose"
related:
  - path: docs/planning/adrs/0002-protection-acces-comptes-locaux.md
    relation: influences
    note: "Les fichiers ne sont servis qu'après authentification par le backend."
  - path: docs/planning/adrs/0003-communications-internes-dapr.md
    relation: informational
    note: "Le stockage objet reste appelé en S3, hors Dapr."
---

# Stockage objet compatible S3

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md) (utilisé par Grimoire pour les PDF).

## Context

MerlAIn conserve des PDF de règles, des images extraites ou générées et, plus tard, des fichiers
audio. Le propriétaire du produit a fixé ces exigences
([addendum du premier jalon](../../product/prd/merlain-rulebook-mvp-requirements-addendum.md)) :

> « Stockage objet compatible S3 et auto-hébergé pour les PDF originaux et les images extraites
> ou générées. Il doit aussi pouvoir recevoir des fichiers audio (musiques d'ambiance, effets
> sonores), la fonction audio restant reportée par le PRD. » (LOC-07)
>
> « Le déploiement standard fournit une option S3 locale et accepte un service S3 existant, sans
> dépendance exclusive à un produit. » (LOC-08)
>
> « Limiter les dépendances au nécessaire et préférer l'open source quand il couvre davantage de
> fonctions requises. » (LOC-05)

MinIO ne peut plus être le choix implicite : le dépôt communautaire
[`minio/minio`](https://github.com/minio/minio) est archivé, et la
[licence AIStor Free](https://www.min.io/legal/aistor-free-agreement) (datée du 2026-11-14) limite
l'usage au développement et au test non commercial, sans redistribution ni connexion à un
logiciel tiers.

## Decision Drivers

- Projet public, auto-hébergeable et redistribuable avec Docker Compose (LOC-06, LOC-18).
- Aucun verrou sur un produit de stockage (LOC-08).
- Peu de composants à exploiter sur une petite installation (LOC-05).
- Stockage non exposé, secrets hors du navigateur (NFR-MVP-002).

## Considered Options

1. **Garage** fourni dans Compose, avec API S3 configurable.
2. **VersityGW** (passerelle S3 sur un système de fichiers) fourni dans Compose.
3. **SeaweedFS** fourni dans Compose.
4. **RustFS** fourni dans Compose.
5. **MinIO AIStor** fourni dans Compose.
6. **Aucun serveur S3 fourni** : l'opérateur apporte le sien.

## Decision Outcome

Option retenue : **1, Garage**, choisie par le propriétaire du projet. L'application ne dépend que
de l'API S3 : l'opérateur peut pointer vers un autre serveur par configuration.

| Critère | Garage | VersityGW | SeaweedFS | RustFS | AIStor | Aucun fourni |
|---------|--------|-----------|-----------|--------|--------|--------------|
| Licence compatible avec une redistribution publique | Oui (AGPL-3.0) | Oui (Apache-2.0) | Oui (Apache-2.0) | Oui (Apache-2.0) | Non (licence Free) | Sans objet |
| Composants à exploiter | Un service | Un service | Plusieurs rôles | Un service | Un service et un fichier de licence | Aucun dans Compose |
| Maturité observée | Projet établi, v2.6.0 | Établi, v1.12.0 | Établi | Récent (1.0.0 le 2026-09-16), avis de sécurité récents | Établi | Selon l'opérateur |
| Démarrage local sans service externe (LOC-08) | Oui | Oui | Oui | Oui | Non pour un usage réel | Non |

### Contrat S3 utilisé par l'application

- Protocole S3 avec signature SigV4 ; point d'accès, région, bucket, clés et style d'URL (chemin ou
  hôte virtuel) configurables.
- Point d'accès en `http` ou `https`. Un serveur S3 situé hors de l'hôte Compose suit la règle de
  chiffrement de l'[ADR 0003](0003-communications-internes-dapr.md) : TLS ou tunnel.
- Opérations limitées à : `PutObject`, envoi multipart, `GetObject` (y compris lecture partielle),
  `HeadObject`, `HeadBucket`, `DeleteObject` et `ListObjectsV2`.
- Aucune dépendance au versionnement, aux ACL ou politiques de bucket, au cycle de vie, aux
  notifications, ni à des URL présignées données au navigateur.
- Clés d'objet opaques, sans titre de livre ni nom de fichier de l'utilisateur.
- **Le backend sert les fichiers après contrôle d'accès**. Le serveur S3 n'est pas publié.
- Accès S3 direct par le SDK, hors Dapr (voir ADR 0003).

```mermaid
flowchart LR
    T[Tablette] -->|HTTPS| P[Reverse proxy de l'opérateur]
    P --> A[Application MerlAIn]
    A -->|API S3| S[(Garage par défaut<br/>ou autre serveur S3)]
    I[Import et OCR] -->|API S3| S
```

### Consequences

- Positif : une installation neuve dispose d'un stockage sans prérequis externe.
- Positif : un serveur S3 existant peut le remplacer sans changer le code.
- Négatif : un seul nœud Garage n'offre aucune redondance ; la documentation le déconseille en
  production. Des sauvegardes sont indispensables.
- Négatif : Garage a son propre format sur disque ; les fichiers ne sont pas lisibles directement.
- Négatif : la première installation doit créer des secrets (`rpc_secret`, `admin_token`, clés d'accès).
- Négatif : la licence AGPL-3.0 peut gêner certains opérateurs. Ceci n'est pas un avis juridique.
- Négatif : le versionnement de bucket n'est pas disponible ; l'application gère elle-même les révisions.

### Confirmation

- Tests d'intégration du contrat S3 ci-dessus contre Garage et un second serveur.
- Revue du fichier Compose : image épinglée (`dxflrs/garage:v2.6.0` au moment de la rédaction),
  volumes persistants, ni le port S3 ni le port d'administration (3903) publiés.

## Pros and Cons of the Options

### Garage

- Positif : serveur léger, conçu pour l'auto-hébergement, compatible SigV4 et URL par chemin.
- Positif : depuis la v2.3.0, `--single-node --default-bucket` simplifie le premier démarrage.
- Négatif : [compatibilité S3 partielle](https://garagehq.deuxfleurs.fr/documentation/reference-manual/s3-compatibility/)
  (pas de versionnement ; les points non implémentés renvoient une erreur 501).
- Négatif : AGPL-3.0 et format de stockage propre.

### VersityGW

- Positif : objets stockés comme fichiers ordinaires, donc sauvegarde et lecture directes ; Apache-2.0.
- Négatif : passerelle dépendante du système de fichiers sous-jacent pour la durabilité.

La session d'architecture l'avait recommandé pour la simplicité de sauvegarde ; le propriétaire a
préféré Garage.

### SeaweedFS

- Positif : Apache-2.0, extensible à de gros volumes.
- Négatif : plusieurs rôles à comprendre et à configurer pour un besoin modeste.

### RustFS

- Positif : Apache-2.0, proche de l'usage de MinIO.
- Négatif : version stable très récente et plusieurs avis de sécurité entre octobre et décembre 2026.

### MinIO AIStor

- Positif : continuité avec MinIO.
- Négatif : la licence Free interdit la production, la redistribution et la connexion à un logiciel
  tiers. Un opérateur disposant d'une licence adaptée peut le brancher comme serveur S3 externe.

### Aucun serveur fourni

- Positif : aucun composant supplémentaire.
- Négatif : ne respecte pas LOC-08 et complique la première installation.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Perte du disque d'un nœud unique | Sauvegarde à la charge de l'hôte ([ADR 0004](0004-sauvegarde-a-la-charge-de-lhote.md)). |
| Appel S3 non pris en charge par le serveur choisi | Contrat limité et testé contre deux serveurs. |
| Fuite des clés S3 | Secrets générés à l'installation, hors dépôt et hors navigateur. |
| Changement incompatible lors d'une mise à jour | Image épinglée ; lecture des notes de version avant montée de version. |

## Rollback / Exit Strategy

Changer le point d'accès et les clés dans la configuration, puis copier les objets avec un outil S3
standard (par exemple `rclone`), vérifier le nombre et l'intégrité des objets, et basculer. La base
de données ne référence que des clés d'objet : aucune migration de schéma n'est prévue.

## Affected Components

- Backend : adaptateur S3 et service des fichiers après contrôle d'accès.
- Traitement d'import et d'OCR : lecture et écriture des objets.
- Docker Compose : service Garage, volumes, initialisation des secrets.
- Sauvegarde et restauration : à la charge de l'hôte ([ADR 0004](0004-sauvegarde-a-la-charge-de-lhote.md)).

## More Information

- [Démarrage rapide Garage](https://garagehq.deuxfleurs.fr/documentation/quick-start/) : « Note that
  this kind of deployment should not be used in production, as it provides no redundancy for your
  data! » (déploiement à un nœud).
- Informations de version et de licence relevées le 2026-12-29 ; à revérifier avant l'implémentation.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-30 par le propriétaire du projet.
