---
prd_id: merlain-core-module
title: "MerlAIn Core : PRD du socle obligatoire"
description: Exigences et critères d'acceptation du module obligatoire MerlAIn Core, évalués sur le code.
module: core
status: draft
version: 0.1.2
owners: ["@Justrebl"]
reviewers: ["@Justrebl"]
created_date: 2026-12-31
last_updated: 2027-01-01
product_goal_ids: [GOAL-MC-001, GOAL-MC-002, GOAL-MC-003]
product_goal_smart_status: deferred
fr_to_ac_coverage_threshold_pct: 100.0
fr_to_goal_coverage_threshold_pct: 100.0
diagram_format: mermaid
lineage:
  supersedes: [merlain-rulebook-mvp]
  superseded_by: []
source_brd_id: null
requirement_id_prefixes:
  fr: FR-MC
  ac: AC-MC
  nfr: NFR-MC
  con: CON-MC
  goal: GOAL-MC
---

# MerlAIn Core : PRD du socle obligatoire

**Module : MerlAIn Core** (obligatoire) · **Statut :** brouillon, non approuvé · **Version :** 0.1.2
· **État du code évalué :** 2026-12-31, commit `9482874` et les corrections de la
[PR #40](https://github.com/CoffeesoftDotDev/MerlAIn/pull/40) ; AC-MC-027 le 2027-01-01

> [!NOTE]
> Ce PRD reprend, pour le socle, les exigences de plateforme du
> [PRD livre de règles](merlain-rulebook-mvp-prd.md) et de son
> [addendum](merlain-rulebook-mvp-requirements-addendum.md). Les exigences du module Grimoire sont
> dans le [PRD Grimoire](merlain-grimoire-prd.md). Le
> [PRD principal v0.1](merlain-prd-v0.1.md) reste la référence de vision à long terme.

## 1. Résumé

MerlAIn est une expérience de jeu de rôle auto-hébergée, évolutive et modulaire. **MerlAIn Core**
est son module obligatoire : il donne aux autres modules un accès protégé, une interface web, une
API documentée, le stockage, le déploiement et les diagnostics. **MerlAIn Grimoire** (bibliothèque
de livres de règles et réponses citées) est le premier module fonctionnel, et le seul à ce jour.

L'essentiel du socle est réalisé et couvert par des tests automatisés. Principaux écarts : l'usage
depuis une tablette sur le réseau local n'a pas été recetté ; aucune sauvegarde n'est fournie
(choix assumé) ; les modules ne peuvent pas encore être activés ou désactivés. L'application est
livrée d'un seul tenant : la frontière Core / Grimoire est une structure produit et documentaire,
pas encore une frontière technique.

Horizon : premier jalon (mono-utilisateur), sans date engagée.

## 2. Contexte produit

| Module | Rôle | État |
| --- | --- | --- |
| **MerlAIn Core** | Socle obligatoire : accès, interface, API, stockage, déploiement, diagnostics | Réalisé pour l'essentiel |
| **MerlAIn Grimoire** | Importer ses livres, chercher et obtenir des réponses citées | Premier jalon en cours de recette |
| Campagnes, chroniques, fiches, journal | Préparation et jeu à plusieurs ([PRD v0.1](merlain-prd-v0.1.md)) | Non commencé ; rattachement à un module à décider |
| Mémoire de séance | [PRD mémoire](merlain-session-memory-prd.md) | Non commencé |

```mermaid
flowchart TB
    accTitle: Modules MerlAIn
    accDescr: Le module Grimoire et les modules envisagés s'appuient sur le socle Core obligatoire.
    G[MerlAIn Grimoire<br/>livres et réponses citées] --> C
    F[Modules envisagés<br/>campagnes, mémoire de séance] -.-> C
    C[MerlAIn Core<br/>accès, interface, API, stockage, diagnostics]
```

## 3. Utilisateurs

| Rôle | Besoins | Résultat attendu |
| --- | --- | --- |
| MJ (utilisateur unique aujourd'hui) | Se connecter depuis un PC ou une tablette, sans surcharge de sécurité | Accès rapide à ses modules |
| Opérateur (souvent la même personne) | Installer, configurer, mettre à jour, diagnostiquer | Installation reproductible, sans service cloud obligatoire |
| Contributeur | Comprendre le socle, ajouter un module ou un client | Contrat d'API stable et documentation par module |

## 4. Décisions de cadrage

- **DD-MC-001** (2026-12-31, demande du propriétaire) : MerlAIn est modulaire. Le développement
  réalisé à ce jour relève du module Grimoire ; le socle commun forme MerlAIn Core, module
  obligatoire.
- **DD-MC-002** (2026-12-31, validée par le propriétaire) : appartient au Core ce dont toute
  installation a besoin, quels que soient ses modules ; appartient au Grimoire tout ce qui manipule
  des livres.
- **DD-MC-003** : les noms de services d'observabilité actuels sont conservés
  ([ADR 0009](../../planning/adrs/0009-noms-stables-des-services-observabilite.md), accepté).
- **DD-MC-004** (décision du propriétaire) : ni jeton anti-CSRF ni réseaux Compose séparés ; la
  protection repose sur le témoin `SameSite=Lax` et l'absence de modification par `GET`
  ([ADR 0002](../../planning/adrs/0002-protection-acces-comptes-locaux.md)).

## 5. Objectifs

| ID | Objectif | Indicateur | Priorité |
| --- | --- | --- | --- |
| GOAL-MC-001 | Installer MerlAIn chez soi sans service cloud obligatoire | Une installation neuve suivant la documentation atteint l'écran de connexion | Must |
| GOAL-MC-002 | Accéder à ses données, protégées, depuis ses appareils du réseau local | 100 % des opérations sans session refusées (hors connexion, état de session et santé) ; recette tablette réussie | Must |
| GOAL-MC-003 | Ajouter des modules et des clients sans casser l'existant | Aucune capacité offerte aux clients hors de l'API publiée (exceptions d'ADR 0005 mises à part) ; écart de contrat détecté par la CI | Should |

L'évaluation SMART est **différée** : aucune échéance n'est engagée.

## 6. Exigences fonctionnelles

**États :** Réalisé (présent dans le code ; la colonne Preuve des critères dit comment c'est
vérifié, et une recette en conditions réelles peut rester, portée par son propre critère) ;
Partiel (incomplet, ou comportement central non vérifié) ; Non commencé.

| ID | Exigence | Acteur et déclencheur | Résultat attendu | Objectifs | État |
| --- | --- | --- | --- | --- | --- |
| FR-MC-001 | Gérer le compte local | Opérateur, à l'installation ou en cas d'oubli | Un compte créé ou son mot de passe remplacé | GOAL-MC-002 | Réalisé |
| FR-MC-002 | Ouvrir et fermer une session protégée | MJ, à la connexion et à la déconnexion | Accès réservé aux sessions valides | GOAL-MC-002 | Réalisé |
| FR-MC-003 | Offrir l'interface web commune | MJ, à chaque visite | Démarrage, connexion, navigation au clavier sur PC et tablette | GOAL-MC-002 | Partiel |
| FR-MC-004 | Offrir les capacités destinées au MJ et aux clients par une API versionnée et documentée | Contributeur ou client, à chaque appel | Contrat publié, erreurs normalisées ; seules commandes hôte : celles d'ADR 0005 | GOAL-MC-003 | Réalisé |
| FR-MC-005 | Conserver les données et les fichiers | Application, à chaque enregistrement | Données disponibles après redémarrage, stockage S3 remplaçable | GOAL-MC-001 | Partiel |
| FR-MC-006 | Diagnostiquer l'installation | Opérateur, quand un comportement est suspect | Santé, capacités configurées, traces, métriques et journaux | GOAL-MC-001, GOAL-MC-003 | Réalisé |
| FR-MC-007 | Déployer avec Docker ou Podman Compose | Opérateur, à l'installation et à la mise à jour | Application accessible sur le réseau local derrière le proxy HTTPS de l'opérateur | GOAL-MC-001, GOAL-MC-002 | Partiel |
| FR-MC-008 | Composer les modules d'une installation | Opérateur, à la configuration | Modules activés, désactivés ou signalés indisponibles | GOAL-MC-003 | Non commencé |

## 7. Critères d'acceptation

**Preuve :** *test* (test automatisé, avec doublures pour les services externes), *config*
(vérifiable dans la configuration livrée), *code* (sans test dédié), *recette* (à vérifier en
conditions réelles).

| ID | Couvre | Critère | État | Preuve |
| --- | --- | --- | --- | --- |
| AC-MC-001 | FR-MC-001 | Étant donné une installation sans compte, quand l'opérateur en crée un avec un mot de passe d'au moins 10 caractères, alors il est créé ; un mot de passe plus court ou un second compte est refusé | Réalisé | test |
| AC-MC-002 | FR-MC-001 | Quand le mot de passe est réinitialisé, alors les sessions ouvertes sont fermées | Réalisé | test |
| AC-MC-003 | FR-MC-001 | Tant qu'aucun compte n'existe, l'application indique qu'une configuration initiale est requise | Réalisé | test |
| AC-MC-004 | FR-MC-002 | Quand les identifiants sont valides, alors une session s'ouvre avec un témoin inaccessible aux scripts, réservé aux connexions chiffrées et au même site ; sinon l'accès est refusé | Réalisé | test |
| AC-MC-005 | FR-MC-002 | Après déconnexion ou expiration (30 jours par défaut), la session est refusée | Réalisé | test |
| AC-MC-006 | FR-MC-002 | Une sixième tentative de connexion en une minute depuis la même adresse est temporairement refusée | Réalisé | test |
| AC-MC-007 | FR-MC-002 | Sur une connexion non chiffrée, la connexion est refusée, sauf pour une requête vers `localhost` venant de la machine elle-même (sous Compose : port publié en local), sans en-tête de proxy, quand l'option est activée (elle l'est dans le Compose livré) ; l'information HTTPS d'un proxy n'est acceptée que d'un proxy déclaré | Réalisé | test |
| AC-MC-008 | FR-MC-002 | Sans session, toute opération de l'API est refusée, sauf la connexion, l'état de session et la sonde de santé | Réalisé | test |
| AC-MC-009 | FR-MC-003 | Quand le MJ ouvre l'application, alors un écran de démarrage puis, sans session, l'écran de connexion s'affichent ; l'animation est réduite si le système le demande | Réalisé | code |
| AC-MC-010 | FR-MC-003 | Au clavier, un lien d'évitement atteint le contenu principal ; un dialogue se ferme avec Échap et rend le focus à son déclencheur | Réalisé | test |
| AC-MC-011 | FR-MC-003 | Sur tablette et de 320 à 1180 px de large, l'interface reste utilisable sans perte de contenu | Partiel | recette ([#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25)) |
| AC-MC-012 | FR-MC-004 | Le contrat publié correspond au contrat versionné (un écart fait échouer les tests) ; les opérations fonctionnelles sont sous `/api/v1`, seuls `/health` et le contrat `/openapi/v1.json` étant hors préfixe | Réalisé | test, code |
| AC-MC-013 | FR-MC-004 | Le contrat n'est consultable qu'avec une session | Réalisé | test |
| AC-MC-014 | FR-MC-004 | Les erreurs de l'API (400, 401, 404, 409, 413, 422, 429, 503) renvoient un document `application/problem+json` avec leur statut | Réalisé | test (400, 401, 404), code |
| AC-MC-015 | FR-MC-005 | Après redémarrage sur stockage sain, le compte, les données des modules et les fichiers restent disponibles | Partiel | config, recette |
| AC-MC-016 | FR-MC-005 | Quand une version plus récente démarre sur une base existante, alors le schéma est mis à jour sans action manuelle | Réalisé | code |
| AC-MC-017 | FR-MC-005 | Quand un service S3 existant est configuré, alors les fichiers y sont écrits et relus | Partiel | code ; test sur service réel non exécuté en CI |
| AC-MC-018 | FR-MC-006 | La sonde de santé répond quand l'application est en service | Réalisé | test |
| AC-MC-019 | FR-MC-006 | Quand une cible de collecte est configurée, alors les traces (API, agent, recherche), les journaux de l'API et les métriques de l'agent sont exportés sous les noms de services stables | Réalisé | test (un test d'export instable en CI) |
| AC-MC-020 | FR-MC-006 | Par défaut, aucun contenu d'utilisateur (pour le Grimoire : questions, réponses, arguments et résultats d'outil) n'est exporté ; la capture est un choix explicite | Réalisé | test |
| AC-MC-021 | FR-MC-006 | `/api/v1/status` indique si un modèle de réponse est configuré, son nom, et si l'OCR est disponible (les capacités du Grimoire aujourd'hui) | Réalisé | code |
| AC-MC-022 | FR-MC-007 | Avec la configuration livrée, seule l'application est publiée, sur l'hôte local par défaut ; base, recherche et stockage ne le sont pas, et le tableau de diagnostic ne l'est que si son profil Compose est activé | Réalisé | config |
| AC-MC-023 | FR-MC-007 | Depuis une tablette du réseau local, derrière le HTTPS du proxy de l'opérateur, le MJ se connecte et utilise l'application | Partiel | recette ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)) |
| AC-MC-026 | FR-MC-007 | Quand l'opérateur suit la documentation sur une machine neuve avec Docker ou Podman, puis reconstruit après une mise à jour, alors l'application démarre et les données sont conservées | Partiel | recette ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)) |
| AC-MC-027 | FR-MC-007 | Quand l'opérateur lance le profil sans Dapr (`IMPORT_QUEUE=InProcess`, `docker compose up -d app`), alors le parcours P1 du Grimoire (importer un livre, puis l'interroger avec des réponses citées) fonctionne avec le parseur, l'index et la récupération locaux, sans Dapr ni service d'agent hébergé obligatoire ; le parcours P2, reporté, porte la même exigence à sa livraison (AC-GRM-038) | Réalisé | test (réponses, avec doublures), config ; recette du 2027-01-01 sur Podman : import, recherche et réindexation, pas les réponses citées ([ADR 0011](../../planning/adrs/0011-service-de-recherche-invocation-dapr.md)) |
| AC-MC-024 | FR-MC-008 | Quand un module optionnel est désactivé, alors ses fonctions ne sont plus proposées et ses données sont conservées ; Core ne peut pas être désactivé | Non commencé | — |
| AC-MC-025 | FR-MC-008 | Quand une dépendance d'un module manque, alors le module est signalé indisponible avec un motif, sans succès fictif | Non commencé | — |

## 8. Exigences non fonctionnelles

Ces exigences s'appliquent à tous les modules ; chaque PRD de module n'ajoute que ses spécificités.

| ID | Catégorie NIST SP 800-160 | Exigence | État |
| --- | --- | --- | --- |
| NFR-MC-001 | Performance | Avant tout engagement de délai, mesurer sur l'hôte cible la médiane et le 95e centile de la connexion, de l'ouverture d'une page et d'une recherche | Non commencé |
| NFR-MC-002 | Fiabilité | Aucune donnée confirmée (compte, livres, fichiers) perdue lors d'un redémarrage contrôlé sur stockage sain | Partiel (non vérifié) |
| NFR-MC-003 | Sécurité | Proportionnée à un usage familial : session côté serveur, HTTPS hors hôte local, mots de passe d'au moins 10 caractères et hachés, 5 tentatives par minute, services internes non publiés | Réalisé |
| NFR-MC-004 | Vie privée | Par défaut, aucun contenu (livre, question, réponse) n'est envoyé à un tiers ; tout envoi externe résulte d'une configuration explicite de l'opérateur (modèle, stockage, collecteur) | Réalisé |
| NFR-MC-005 | Passage à l'échelle | Servir le compte unique du premier jalon ; la cible de 5 à 6 personnes (LAT-01) est reportée | Réalisé |
| NFR-MC-006 | Maintenabilité | Chaque PR construit et teste l'API et le web ; la documentation se construit en mode strict | Réalisé (CI de `main` en échec sur un test instable au 2026-12-31) |
| NFR-MC-007 | Observabilité | Chaque service logique exporte sous un nom stable ; les contenus restent facultatifs | Réalisé |
| NFR-MC-008 | Utilisabilité et accessibilité | Connexion, bibliothèque, chat et lecture d'une page utilisables au clavier, avec WCAG 2.2 AA pour objectif, sans certification revendiquée | Partiel (tests clavier ; ni contrôle automatisé ni recette) |
| NFR-MC-009 | Interopérabilité | Protocoles ouverts : HTTP avec OpenAPI, S3, OTLP | Réalisé |
| NFR-MC-010 | Portabilité | Conteneurs Linux x64 avec Docker ou Podman Compose | Partiel (à vérifier sur l'hôte cible, #26) |

## 9. Contraintes

| ID | Contrainte | Source | Frontière | Non négociable parce que | Catégorie |
| --- | --- | --- | --- | --- | --- |
| CON-MC-001 | Open source (MIT), auto-hébergeable, neutre vis-à-vis des fournisseurs | Propriétaire ; addendum LOC-06 | Technologie, intégration | Toute personne doit pouvoir l'utiliser | Organisationnelle |
| CON-MC-002 | Exigences proportionnées à une application maison exécutée en local | Propriétaire | Sécurité, exploitation | Projet personnel, pas une production d'entreprise | Organisationnelle |
| CON-MC-003 | Seule dépendance cloud autorisée : les fournisseurs de modèles et d'embeddings ; le stockage S3 reste auto-hébergé | Addendum LOC-03, LOC-07 | Intégration | Le jeu doit rester possible sans cloud | Technique |
| CON-MC-004 | Conteneurs décrits avec Compose, sur un hôte x64 (Docker Compose demandé ; Podman Compose aussi documenté) | Addendum LOC-01, LOC-18 | Exploitation | Demande du propriétaire | Opérationnelle |
| CON-MC-005 | Dépôt public : aucun contenu de livre, secret ou donnée personnelle | [Handoff](../../handoff.md) | Conformité | Droits des auteurs et sécurité | Réglementaire |

## 10. Traçabilité

Couverture FR → AC : 8 sur 8 (100 %). Couverture FR → objectif : 8 sur 8 (100 %).

| FR | AC | Objectifs | Sources précédentes |
| --- | --- | --- | --- |
| FR-MC-001 | AC-MC-001 à 003 | GOAL-MC-002 | ADR 0002 ; NFR-MVP-001 |
| FR-MC-002 | AC-MC-004 à 008 | GOAL-MC-002 | NFR-MVP-001 ; FR-CORE-002 (sans OIDC) |
| FR-MC-003 | AC-MC-009 à 011 | GOAL-MC-002 | FR-MVP-010 (partie commune) ; NFR-MVP-008 |
| FR-MC-004 | AC-MC-012 à 014 | GOAL-MC-003 | [ADR 0005](../../planning/adrs/0005-api-first.md) |
| FR-MC-005 | AC-MC-015 à 017 | GOAL-MC-001 | LOC-07, LOC-08 ; [ADR 0001](../../planning/adrs/0001-stockage-objet-s3.md) |
| FR-MC-006 | AC-MC-018 à 021 | GOAL-MC-001, GOAL-MC-003 | NFR-MVP-007 ; ADR 0009 |
| FR-MC-007 | AC-MC-022, 023, 026, 027 | GOAL-MC-001, GOAL-MC-002 | LOC-01, LOC-18 ; NFR-MVP-002 ; AC-MVP-034 ; [#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26) |
| FR-MC-008 | AC-MC-024, 025 | GOAL-MC-003 | FR-MVP-012 ; FR-CORE-001 |

## 11. Périmètre et suite

**Premier jalon :** FR-MC-001 à 007, avec les recettes tablette et réseau local restantes, et les
communications par Dapr de [#28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28) (décision du
propriétaire du 2027-01-01) : l'import des livres par pub/sub
([ADR 0010](../../planning/adrs/0010-worker-import-pub-sub-dapr.md)) et la recherche par invocation de
service ([ADR 0011](../../planning/adrs/0011-service-de-recherche-invocation-dapr.md)).

**Reporté :**

- Composition des modules (FR-MC-008), à décider avant le deuxième module.
- Usage par 5 à 6 personnes (LAT-01).
- Plusieurs comptes, rôles, OIDC ([#6](https://github.com/CoffeesoftDotDev/MerlAIn/issues/6)).
- Méthode de sauvegarde ([#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)) : aujourd'hui
  à la charge de l'hôte ([ADR 0004](../../planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)).
- Accès des clients autres que le navigateur (CLI, MCP ciblé), à décider par un ADR.

## 12. Mesures de succès

| Objectif | Mesure | Référence | Cible | Fenêtre et source |
| --- | --- | --- | --- | --- |
| GOAL-MC-001 | Installation neuve réussie avec la seule documentation | Non mesurée | Réussie | Recette du jalon |
| GOAL-MC-002 | Opérations refusées sans session ; recette tablette | Tests : 100 % ; tablette : non faite | 100 % ; réussie | CI ; recette [#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26) |
| GOAL-MC-003 | Écarts entre l'API et son contrat | 0 | 0 | CI à chaque PR |

## 13. Risques et hypothèses

| Type | Énoncé | Probabilité / impact | Réponse |
| --- | --- | --- | --- |
| Risque | La modularité annoncée n'est pas matérialisée dans le code ; les responsabilités se mélangent | Moyenne / moyen | Décider de la frontière technique avant un deuxième module |
| Risque | Le test d'export de télémétrie, instable, masque des régressions en CI | Moyenne / moyen | Corriger la concurrence à l'arrêt de l'export |
| Risque | Aucune sauvegarde fournie : perte de données possible | Faible / élevé | Documenter les volumes ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)), puis [#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29) |
| Hypothèse | Un seul utilisateur au premier jalon (confirmé par le propriétaire) | — | Revoir avant d'accueillir des joueurs |
| Hypothèse | L'opérateur fournit le HTTPS (ADR 0002) | — | Documenter le certificat côté tablette |
| Question ouverte | Un collecteur de diagnostic hébergé ailleurs est-il compatible avec LOC-03 ? | — | Au propriétaire |

## 14. Glossaire

- **Module :** ensemble de capacités produit cohérent ; aujourd'hui une notion fonctionnelle.
- **Socle (Core) :** module obligatoire dont dépendent les autres.
- **Opérateur :** personne qui installe et configure l'instance.
- **Recette :** vérification manuelle en conditions réelles.

## 15. Validation

- [ ] Propriétaire produit : approuve la frontière Core / Grimoire et les exigences.
- [ ] Référent technique : confirme la faisabilité et les états annoncés.
- [ ] Recette : AC-MC-011, 015, 017, 023 et 026 exécutés en conditions réelles.

Aucune approbation n'est acquise à la date de ce brouillon.

## Avertissement

> [!CAUTION]
> **Disclaimer:** This agent is an assistive tool only. It does not provide product management approval, technical feasibility validation, or business sign-off and does not replace product managers, engineering leads, business stakeholders, or other qualified human reviewers. The output consists of suggested requirements, acceptance criteria, and product specifications to support a user's own product planning and decision-making. All Product Requirements Documents, functional requirements, non-functional requirements, and constraint definitions generated by this tool must be independently reviewed and validated by appropriate product and engineering reviewers before adoption. Outputs from this tool do not constitute product approval, requirements sign-off, or engineering commitment.

Rédigé avec l'assistance d'une IA à partir du code, des tests, des tickets et des décisions du
dépôt. Structure adaptée du gabarit PRD de Microsoft HVE-Core (CC BY 4.0).
