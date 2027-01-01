---
prd_id: merlain-grimoire
title: "MerlAIn Grimoire : PRD du module livres de règles"
description: Exigences et critères d'acceptation du module MerlAIn Grimoire, évalués sur le code.
module: grimoire
status: draft
version: 0.2.0
owners: ["@Justrebl"]
reviewers: ["@Justrebl"]
created_date: 2026-12-31
last_updated: 2027-01-01
delivery_priorities: [P1, P2]
product_goal_ids: [GOAL-GRM-001, GOAL-GRM-002, GOAL-GRM-003]
product_goal_smart_status: deferred
fr_to_ac_coverage_threshold_pct: 100.0
fr_to_goal_coverage_threshold_pct: 100.0
diagram_format: mermaid
lineage:
  supersedes: [merlain-rulebook-mvp]
  superseded_by: []
source_brd_id: null
requirement_id_prefixes:
  fr: FR-GRM
  ac: AC-GRM
  nfr: NFR-GRM
  con: CON-GRM
  goal: GOAL-GRM
---

# MerlAIn Grimoire : PRD du module livres de règles

**Module : MerlAIn Grimoire** (s'appuie sur [MerlAIn Core](merlain-core-prd.md)) · **Statut :**
brouillon, non approuvé · **Version :** 0.2.0 · **État du code évalué :** 2026-12-31, commit
`9482874` et les corrections de la [PR #40](https://github.com/CoffeesoftDotDev/MerlAIn/pull/40) ;
AC-GRM-038 complété et conversations sur 30 jours demandées (FR-GRM-017) le 2027-01-01

> [!NOTE]
> Ce PRD remplace, pour le module Grimoire, le
> [PRD livre de règles 0.3.0](merlain-rulebook-mvp-prd.md) et son
> [addendum 0.5.7](merlain-rulebook-mvp-requirements-addendum.md), conservés comme historique.
> Les exigences de plateforme (accès, API, stockage, déploiement, diagnostics) sont dans le
> [PRD Core](merlain-core-prd.md).

## 1. Résumé

MerlAIn Grimoire permet au MJ d'importer ses propres livres de règles en PDF et d'interroger ces
livres depuis son PC ou sa tablette. Chaque réponse est appuyée sur une citation du livre et ouvre
la page source ; faute de preuve, le Grimoire le dit. Sans modèle de langage, il affiche les
passages trouvés.

La priorité **P1 (comprendre son livre)** est en grande partie réalisée et couverte par des tests
avec des services simulés. Restent à vérifier en réel : la qualité des réponses sur les questions
du MJ, la recherche entre français et anglais, un livre scanné et la tablette. Ne sont pas
commencés : le retrait d'un livre ([#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41),
planifié au premier jalon), le choix des livres interrogés, la fiche de créature et la
conservation des conversations pendant 30 jours, chiffrées par utilisateur (aujourd'hui, elles
disparaissent avec la session). Sont reportées la priorité **P2 (préparer personnages, créatures et lieux)** et les fiches des autres
entités des livres (personnages, lieux…).

Horizon : premier jalon (mono-utilisateur), sans date engagée.

## 2. Contexte produit

Le Grimoire est le premier module de MerlAIn. La
[décision « chat d'abord »](../../decisions/rulebook-chat-first.md) place le chat sur le livre de
règles avant le cockpit de campagne. Ce qui est construit à ce jour, hors socle, relève de ce
module.

```mermaid
flowchart LR
    accTitle: Parcours principal du Grimoire
    accDescr: Le MJ importe un PDF, le Grimoire en extrait le texte et l'indexe, puis le MJ pose une question et reçoit une réponse citée avec la page.
    A[Importer un PDF] --> B[Extraire le texte<br/>OCR si nécessaire]
    B --> C[Découper et indexer]
    C --> D[Poser une question]
    D --> E{Preuve suffisante ?}
    E -->|oui| F[Citation, interprétation<br/>et page ouverte]
    E -->|non| G[Aucune réponse fiable]
```

## 3. Utilisateurs

| Rôle | Besoins | Résultat attendu |
| --- | --- | --- |
| MJ (premier utilisateur) | Trouver une règle pendant la préparation ou en jeu, et vérifier la source | Une réponse courte, citée, avec la page |
| Opérateur | Choisir le modèle de réponse, ou aucun | Le Grimoire fonctionne avec ou sans modèle |

Les joueurs ne sont pas des utilisateurs de ce jalon.

## 4. Décisions de cadrage

- **DD-GRM-001** (2026-12-31, demande du propriétaire) : le produit construit à ce jour est le
  module Grimoire ; MerlAIn reste modulaire et évolutif.
- **DD-GRM-002** (2026-12-29) : le chat sur le livre précède le cockpit
  ([décision](../../decisions/rulebook-chat-first.md)).
- **DD-GRM-003** (2026-12-29) : aucune relecture ni approbation du Markdown avant indexation au
  premier jalon.
- **DD-GRM-004** (2026-12-30, remplacée par DD-GRM-007) : les conversations ne sont pas conservées
  ([ADR 0006](../../planning/adrs/0006-conversations-limitees-a-la-session.md)).
- **DD-GRM-005** : la génération (P2) vient après P1 ; sa place par rapport au cockpit reste
  ouverte.
- **DD-GRM-006** (2026-12-31, propriétaire) : au-delà des créatures, les personnages, les lieux et
  les autres entités comptent aussi. Le périmètre du premier jalon ne change pas : seule la fiche de
  créature ([Handoff](../../handoff.md), E12).
- **DD-GRM-007** (2027-01-01, propriétaire) : les conversations « doivent maintenant être conservées
  30 jours, et stockées chiffrées sur la base de l'identifiant unique (GUID en base) de
  l'utilisateur » ([ADR 0012](../../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md),
  proposé). Non mise en œuvre : le code applique encore DD-GRM-004. Le propriétaire demande les
  30 jours et le chiffrement fondé sur le GUID ; le départ des 30 jours au dernier échange, le
  trousseau de clés et le comportement si les clés sont perdues sont proposés, à confirmer.

## 5. Objectifs

| ID | Objectif | Indicateur | Priorité |
| --- | --- | --- | --- |
| GOAL-GRM-001 | Obtenir de ses livres des réponses vérifiables | Sur les questions de recette, chaque règle affirmée est soutenue par sa citation, ou l'absence de preuve est dite | Must (P1) |
| GOAL-GRM-002 | Importer ses propres livres, même scannés, sans fournisseur de modèles | Chaque page est lisible et cherchable, ou signalée en échec | Must (P1) |
| GOAL-GRM-003 | Préparer personnages, PNJ, monstres et lieux à partir du livre | Un brouillon de chaque type, corrigeable, avec sources et image | Should (P2, reporté) |

L'évaluation SMART est **différée** : aucune échéance n'est engagée.

## 6. Exigences fonctionnelles

**États :** Réalisé (présent dans le code ; la colonne Preuve des critères dit comment c'est
vérifié, et une recette en conditions réelles peut rester, portée par son propre critère) ;
Partiel (incomplet, ou comportement central non vérifié) ; Non commencé ; Reporté (hors du jalon).

| ID | Exigence | Acteur et déclencheur | Résultat attendu | Objectifs | État |
| --- | --- | --- | --- | --- | --- |
| FR-GRM-001 | Importer un livre identifié | MJ, quand il ajoute un PDF | Original conservé, métadonnées à confirmer, fichiers invalides refusés | GOAL-GRM-002 | Réalisé |
| FR-GRM-002 | Extraire le texte, avec OCR et reprise | Grimoire, après l'envoi | Pages lisibles, échecs partiels signalés et relançables | GOAL-GRM-002 | Partiel |
| FR-GRM-003 | Suivre l'import et ses erreurs | MJ, pendant et après l'import | État, progression et journal par livre | GOAL-GRM-002 | Réalisé |
| FR-GRM-004 | Découper par titres et indexer | Grimoire, après l'extraction | Passages citables avec titre de section et page, chemin des titres 1 à 3 indexé | GOAL-GRM-001 | Réalisé |
| FR-GRM-005 | Rechercher en plein texte, sémantique et hybride | MJ ou agent, à chaque question | Passages pertinents, en français et en anglais | GOAL-GRM-001 | Partiel |
| FR-GRM-006 | Répondre avec des preuves | MJ, quand il pose une question | Citation exacte, interprétation, pages, ou absence de réponse fiable | GOAL-GRM-001 | Réalisé |
| FR-GRM-007 | Piloter la recherche par un agent borné | Agent, à chaque question | Jusqu'à quatre intentions, limites respectées, repli sûr | GOAL-GRM-001 | Réalisé |
| FR-GRM-008 | Consulter sans modèle de langage | MJ, sans modèle ou en cas de panne | Passages et PDF restent consultables | GOAL-GRM-001 | Réalisé |
| FR-GRM-009 | Ouvrir la page citée | MJ, quand il lit une réponse | Page du PDF à côté de la conversation, passage surligné | GOAL-GRM-001 | Réalisé |
| FR-GRM-010 | Limiter les conversations à la session (remplacée par FR-GRM-017 à sa livraison) | Grimoire, à la fin de la session | Aucune conversation conservée | GOAL-GRM-001 | Réalisé |
| FR-GRM-011 | Choisir son fournisseur de modèle | Opérateur, à la configuration | Modèle compatible, ou fonctionnement sans modèle | GOAL-GRM-001 | Réalisé |
| FR-GRM-012 | Choisir les livres interrogés | MJ, avant une question | Recherche limitée aux livres choisis | GOAL-GRM-001 | Non commencé |
| FR-GRM-013 | Retirer ou remplacer un livre | MJ, quand un livre n'est plus voulu | Le livre n'est plus cherché ni cité comme actuel | GOAL-GRM-002 | Non commencé (retrait : [#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41)) |
| FR-GRM-014 | Afficher la fiche d'une créature du livre | MJ, quand il nomme une créature | Toutes les informations de la créature et sa page ([#24](https://github.com/CoffeesoftDotDev/MerlAIn/issues/24)) | GOAL-GRM-001 | Non commencé |
| FR-GRM-015 | Préparer personnages, PNJ, monstres et lieux | MJ, pour préparer sa partie | Brouillon sourcé et corrigeable, avec image | GOAL-GRM-003 | Reporté |
| FR-GRM-016 | Afficher la fiche d'un personnage, d'un lieu ou d'une autre entité du livre | MJ, quand il la nomme | Ce que le livre en dit, avec sa page | GOAL-GRM-001 | Reporté |
| FR-GRM-017 | Conserver les conversations 30 jours, chiffrées par utilisateur | MJ, quand il reprend une conversation | Les conversations de son compte, supprimées 30 jours après leur dernier échange | GOAL-GRM-001 | Non commencé |

## 7. Critères d'acceptation

**Preuve :** *test* (test automatisé, avec doublures pour le modèle, la recherche ou l'OCR),
*code* (sans test dédié), *recette* (à vérifier en conditions réelles).

| ID | Couvre | Critère | État | Preuve |
| --- | --- | --- | --- | --- |
| AC-GRM-001 | FR-GRM-001 | Quand le MJ envoie un PDF, alors l'original est conservé, le titre et la langue (français ou anglais) sont proposés, et le MJ saisit le jeu et l'édition puis confirme | Réalisé | test |
| AC-GRM-002 | FR-GRM-001 | Si le fichier n'est pas un PDF lisible, est protégé, endommagé ou trop volumineux (500 Mo par défaut), alors il est refusé avec la cause et rien n'est stocké | Réalisé | test |
| AC-GRM-003 | FR-GRM-001 | Quand le même fichier est envoyé deux fois, alors le doublon est signalé et aucun second livre n'est créé | Réalisé | test |
| AC-GRM-004 | FR-GRM-002 | Quand une page ressemble à un scan (une image et peu ou pas de texte), alors elle est lue par OCR en local ; les autres ne le sont pas, sauf OCR forcé | Réalisé | test |
| AC-GRM-005 | FR-GRM-002 | Si des pages échouent, alors le livre est signalé partiel et les pages réussies restent cherchables ; si toutes échouent, il est en échec | Réalisé | test, code |
| AC-GRM-006 | FR-GRM-002 | Quand le MJ relance, alors seules les pages en échec sont retraitées, ou toutes avec OCR forcé ; seuls les passages du texte retenu restent cherchables, et une page relue sans résultat garde son texte précédent | Réalisé | test |
| AC-GRM-007 | FR-GRM-002 | Quand l'application redémarre pendant un import, alors celui-ci reprend aux pages non traitées et toute page enregistrée est cherchable à la fin de l'import | Réalisé | test |
| AC-GRM-008 | FR-GRM-002 | Sur un document scanné réel, le texte reconnu permet de retrouver les règles attendues | Partiel | recette |
| AC-GRM-040 | FR-GRM-002 | Le texte présent dans une image d'une page qui a aussi du texte est retrouvable | Partiel : par OCR forcé seulement | code |
| AC-GRM-009 | FR-GRM-003 | Pendant l'import, la bibliothèque affiche l'état et la progression en texte | Réalisé | test |
| AC-GRM-010 | FR-GRM-003 | Le journal des imports montre, par livre, les pages lues par OCR, les échecs avec leur cause et les nouveaux essais | Réalisé | test |
| AC-GRM-011 | FR-GRM-004 | Les passages suivent les titres des niveaux 1 à 3 et conservent leur chemin de titres d'une page à l'autre | Réalisé | test |
| AC-GRM-012 | FR-GRM-004 | Les niveaux viennent des signets du PDF, sinon de la taille du texte, ou de la hauteur des lignes pour les pages scannées | Réalisé | test |
| AC-GRM-013 | FR-GRM-004 | Un livre importé est cherchable sans relecture préalable | Réalisé | test |
| AC-GRM-014 | FR-GRM-004 | Quand le MJ demande une réindexation (proposée après une erreur d'indexation), alors l'index du livre est reconstruit ; un échec est signalé | Réalisé | code ; test web du message d'échec |
| AC-GRM-039 | FR-GRM-004 | Si une réindexation échoue, alors les passages indexés auparavant restent cherchables | Réalisé | test |
| AC-GRM-015 | FR-GRM-005 | Une recherche renvoie des passages au-dessus d'un seuil de pertinence, avec livre, titre de section, extrait et page | Réalisé | test |
| AC-GRM-016 | FR-GRM-005 | Si la recherche sémantique est indisponible, alors la recherche par mots continue | Réalisé | test |
| AC-GRM-017 | FR-GRM-005 | Si le moteur de recherche est indisponible, alors l'API de recherche répond par une erreur (503), et le chat accompagne « pas de réponse fiable » de l'explication de la panne | Réalisé | test, code |
| AC-GRM-018 | FR-GRM-005 | Une question en français trouve les passages attendus d'un livre en anglais, et inversement | Partiel | recette ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)) |
| AC-GRM-019 | FR-GRM-006 | Quand une réponse s'appuie sur un livre, alors la citation est un extrait mot pour mot d'un passage retrouvé (celle proposée par le modèle n'est reprise que si elle y figure), et toutes les pages utilisées sont indiquées, la page citée d'abord, les autres par pertinence | Réalisé | test |
| AC-GRM-020 | FR-GRM-006 | Si aucun passage n'est retrouvé ou si l'interprétation n'est pas soutenue, alors le Grimoire indique qu'il n'a pas de réponse fiable ; si la limite de recherches est atteinte, les passages trouvés sont montrés sans interprétation | Réalisé | test, code |
| AC-GRM-021 | FR-GRM-006 | Quand la réponse a une forme (nombre et conditions, cas, étapes, oui ou non), alors elle s'affiche d'abord, puis la citation et l'interprétation | Réalisé | test |
| AC-GRM-022 | FR-GRM-006 | Une relance tient compte des échanges précédents de la conversation | Réalisé | test |
| AC-GRM-023 | FR-GRM-006 | Sur les questions de recette du livre réel (question exacte, paraphrase, deux sections, réponse absente, éditions contradictoires, consigne injectée), le MJ juge chaque règle affirmée soutenue par sa citation | Partiel | recette ([#24](https://github.com/CoffeesoftDotDev/MerlAIn/issues/24)) |
| AC-GRM-032 | FR-GRM-006 | Une question vide ou de plus de 2000 caractères est refusée avec la raison | Réalisé | test, code |
| AC-GRM-024 | FR-GRM-007 | Quand une question a plusieurs intentions, alors jusqu'à quatre recherches sont lancées, fusionnées et listées dans la réponse | Réalisé | test |
| AC-GRM-025 | FR-GRM-007 | Si la limite de recherches ou de temps (120 s par défaut) est atteinte, ou si l'outil échoue ou est mal appelé, alors le Grimoire le signale et conserve l'interprétation déjà obtenue ou montre les passages | Réalisé | test |
| AC-GRM-026 | FR-GRM-007 | Une réponse produite sans aucune recherche n'est pas présentée comme fiable | Réalisé | test |
| AC-GRM-027 | FR-GRM-007 | L'agent ne dispose que d'une recherche en lecture seule : un texte de livre ne peut ni modifier de données ni élargir ses droits | Réalisé | code |
| AC-GRM-028 | FR-GRM-008 | Sans modèle configuré, ou si le fournisseur est injoignable, alors les passages trouvés s'affichent avec l'explication et le PDF reste consultable | Réalisé | test |
| AC-GRM-029 | FR-GRM-009 | Quand le MJ ouvre une citation, alors la page s'affiche à côté (ou en dialogue sur petit écran) avec les lignes citées surlignées, et la fermeture rend le focus à la citation | Réalisé | test |
| AC-GRM-041 | FR-GRM-009 | Quand une réponse cite une page, alors la page de la citation s'ouvre sans action du MJ (à côté, ou en dialogue sur petit écran) | Réalisé | test |
| AC-GRM-030 | FR-GRM-009 | Sur une tablette réelle, la page citée se lit sans manipulation supplémentaire, en portrait aussi | Partiel | recette ([#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25)) |
| AC-GRM-031 | FR-GRM-010 | Après déconnexion, expiration de la session ou redémarrage, les conversations n'existent plus (remplacé par AC-GRM-043 à la livraison de FR-GRM-017) | Réalisé | test |
| AC-GRM-033 | FR-GRM-011 | L'opérateur configure un modèle compatible OpenAI (Responses ou Chat Completions), par clé ou identité d'application Microsoft Entra ; sans configuration complète, le Grimoire fonctionne sans modèle | Réalisé | code ; test du repli sans modèle |
| AC-GRM-034 | FR-GRM-011 | La recherche sémantique utilise par défaut un modèle d'embedding local | Réalisé | code |
| AC-GRM-035 | FR-GRM-012 | Quand le MJ choisit des livres, alors les réponses suivantes ne s'appuient que sur eux et le choix reste visible | Non commencé | — |
| AC-GRM-036 | FR-GRM-013 | Quand un livre est retiré ou remplacé, alors il n'est plus cherché et les anciennes citations sont marquées indisponibles | Non commencé | — |
| AC-GRM-037 | FR-GRM-014 | Quand le MJ nomme une créature du livre, alors sa fiche affiche toutes ses informations et sa page, qui tiennent lieu de citation ; une valeur introuvable est signalée « non trouvée » (proposé, [#24](https://github.com/CoffeesoftDotDev/MerlAIn/issues/24)) | Non commencé | — |
| AC-GRM-038 | FR-GRM-015 | Quand le MJ demande un personnage, un PNJ, un monstre ou un lieu, alors un brouillon corrigeable distingue règles sourcées et inventions, avec une image ; ce parcours fonctionne aussi avec le parseur, l'index et la récupération locaux, sans Dapr ni service d'agent hébergé obligatoire (profil d'AC-MC-027) | Reporté | — |
| AC-GRM-042 | FR-GRM-016 | Quand le MJ nomme un personnage, un lieu ou une autre entité du livre, alors sa fiche affiche ce que le livre en dit et sa page ; une information introuvable est signalée « non trouvée » | Reporté | — |
| AC-GRM-043 | FR-GRM-017 | Quand le MJ se reconnecte, ouvre une autre session de son compte ou que le conteneur de l'application est recréé, alors il retrouve ses conversations et leur contenu à l'identique | Non commencé | — |
| AC-GRM-044 | FR-GRM-017 | Une conversation reste listée et ouvrable 29 jours après son dernier échange (ou sa création, sans échange) ; passé 30 jours, elle n'est plus listée, l'ouvrir ou y écrire répond 404, et elle est supprimée de la base dans l'heure | Non commencé | — |
| AC-GRM-045 | FR-GRM-017 | Les tables des conversations ne contiennent en clair ni titre, ni question, ni réponse, ni citation | Non commencé | — |
| AC-GRM-046 | FR-GRM-017 | Un autre compte ne voit ni n'ouvre la conversation (404), et la protection liée à son GUID ne la déchiffre pas | Non commencé | — |
| AC-GRM-047 | FR-GRM-017 | Si les clés de chiffrement sont perdues, alors les conversations illisibles ne sont plus listées, les ouvrir ou y écrire répond 404, sans erreur 500 | Non commencé | — |

## 8. Exigences non fonctionnelles

Les exigences communes à tous les modules sont dans le
[PRD Core](merlain-core-prd.md#8-exigences-non-fonctionnelles) ; cette table n'ajoute que ce qui
est propre au Grimoire.

| ID | Catégorie NIST SP 800-160 | Exigence | État |
| --- | --- | --- | --- |
| NFR-GRM-001 | Performance | Un tour de modèle est limité à 120 s par défaut | Réalisé |
| NFR-GRM-002 | Fiabilité | Une page lue avec succès reste lisible et cherchable malgré un échec d'import, un nouvel essai ou un redémarrage | Réalisé |
| NFR-GRM-003 | Sécurité | L'agent n'a qu'un outil en lecture seule ; la taille des fichiers et la durée de l'OCR d'une page sont bornées (accès protégé : AC-MC-008) | Réalisé |
| NFR-GRM-004 | Vie privée | Conversations gardées dans la base de l'application (hors sauvegardes de l'hôte) au plus 30 jours après leur dernier échange, chiffrées par compte (FR-GRM-017 ; jusqu'à sa livraison, jamais enregistrées) ; un modèle configuré reçoit les questions et les passages retrouvés, jamais le PDF complet (en complément de NFR-MC-004) | Partiel |
| NFR-GRM-005 | Passage à l'échelle | Importer un livre jusqu'à 500 Mo ; la capacité en nombre de livres n'est ni mesurée ni garantie | Partiel |
| NFR-GRM-006 | Maintenabilité | Chaque fonction du Grimoire offerte au MJ est une opération de l'API (FR-MC-004) | Réalisé |
| NFR-GRM-007 | Observabilité | Tracer l'agent, le modèle et la recherche (nombres, mode), jamais le texte des questions par défaut (en complément de NFR-MC-007) | Réalisé |
| NFR-GRM-008 | Utilisabilité et accessibilité | États annoncés, dont « pas de réponse fiable » ; chat et page citée utilisables au clavier (en complément de NFR-MC-008) | Partiel (recette [#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25)) |
| NFR-GRM-009 | Interopérabilité | Modèle compatible OpenAI ; outil de recherche exposé à l'agent par MCP, en interne | Réalisé |
| NFR-GRM-010 | Portabilité | OCR français et anglais inclus dans l'image de l'application | Réalisé |

## 9. Contraintes

| ID | Contrainte | Source | Frontière | Non négociable parce que | Catégorie |
| --- | --- | --- | --- | --- | --- |
| CON-GRM-001 | Livres en français et en anglais | Propriétaire ([handoff](../../handoff.md)) | Périmètre | Langues des livres de la table | Organisationnelle |
| CON-GRM-002 | Chacun importe son propre exemplaire du livre (pour le dépôt, voir CON-MC-005) | [Handoff](../../handoff.md) | Conformité | Droits des auteurs (pas un avis juridique) | Réglementaire |
| CON-GRM-004 | Agent Microsoft Agent Framework appelant la recherche par MCP | Propriétaire (PRD MVP, CON-MVP-002) | Technologie | Demande explicite | Technique |

## 10. Traçabilité

Couverture FR → AC : 17 sur 17 (100 %). Couverture FR → objectif : 17 sur 17 (100 %).

| FR | AC | Objectifs | Sources précédentes |
| --- | --- | --- | --- |
| FR-GRM-001 | AC-GRM-001 à 003 | GOAL-GRM-002 | FR-MVP-001 |
| FR-GRM-002 | AC-GRM-004 à 008, 040 | GOAL-GRM-002 | FR-MVP-002 ; LOC-09 à LOC-11, LOC-15 |
| FR-GRM-003 | AC-GRM-009, 010 | GOAL-GRM-002 | LOC-10 ; FR-MVP-010 |
| FR-GRM-004 | AC-GRM-011 à 014, 039 | GOAL-GRM-001 | FR-MVP-003, FR-MVP-004 (AC-MVP-011) ; LOC-19 ; [ADR 0008](../../planning/adrs/0008-import-pdf-et-decoupage-par-titres.md) |
| FR-GRM-005 | AC-GRM-015 à 018 | GOAL-GRM-001 | LOC-12 à LOC-14 |
| FR-GRM-006 | AC-GRM-019 à 023, 032 | GOAL-GRM-001 | FR-MVP-005 ; LOC-16, LOC-17 ; NFR-MVP-003 |
| FR-GRM-007 | AC-GRM-024 à 027 | GOAL-GRM-001 | FR-MVP-006 ; [ADR 0007](../../planning/adrs/0007-retrieval-agentique-multi-intention.md) |
| FR-GRM-008 | AC-GRM-028 | GOAL-GRM-001 | LOC-04 ; AC-MVP-033 |
| FR-GRM-009 | AC-GRM-029, 030, 041 | GOAL-GRM-001 | LOC-16 ; FR-MVP-010 ; [#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25) |
| FR-GRM-010 | AC-GRM-031 | GOAL-GRM-001 | FR-MVP-011 (amendée) ; ADR 0006 |
| FR-GRM-011 | AC-GRM-033, 034 | GOAL-GRM-001 | CON-MVP-006 (amendée) ; FR-MVP-012 |
| FR-GRM-012 | AC-GRM-035 | GOAL-GRM-001 | AC-MVP-015 |
| FR-GRM-013 | AC-GRM-036 | GOAL-GRM-002 | AC-MVP-012 |
| FR-GRM-014 | AC-GRM-037 | GOAL-GRM-001 | Addendum, E12 ([#24](https://github.com/CoffeesoftDotDev/MerlAIn/issues/24)) |
| FR-GRM-015 | AC-GRM-038 | GOAL-GRM-003 | FR-MVP-007 à FR-MVP-009 ; AC-MVP-034 |
| FR-GRM-016 | AC-GRM-042 | GOAL-GRM-001 | [Handoff](../../handoff.md), C11 |
| FR-GRM-017 | AC-GRM-043 à 047 | GOAL-GRM-001 | FR-MVP-011 ; [ADR 0012](../../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md) |

## 11. Évolutions depuis le PRD livre de règles

| Avant | Maintenant |
| --- | --- |
| Index et recherche sur la seule installation locale | Des services auto-hébergés du réseau local peuvent être utilisés |
| Une page OCR en échec bloque l'activation | Pages réussies cherchables, livre signalé partiel |
| Relecture et approbation du Markdown | Aucune au premier jalon |
| Sections H2 et H3 | Titres des niveaux 1 à 3 |
| Docling pour la conversion | PdfPig, PDFtoImage et Tesseract ; Docling en repli |
| Point de terminaison Microsoft Foundry imposé | Modèle configurable ; Foundry est un profil parmi d'autres |
| Conversations enregistrées et reprises | Limitées à la session ; demandé le 2027-01-01 : reprises pendant 30 jours, chiffrées (FR-GRM-017) |
| DevUI puis application | Interface web ; DevUI abandonné |
| Aucun découpage arbitraire (AC-MVP-009, CON-MVP-005) | Un paragraphe de plus de 900 caractères est coupé à une phrase ou à un espace |
| Dire ce qui manque faute de preuve (AC-MVP-014) | « Pas de réponse fiable », avec une notice générale |
| Diagnostic des capacités du modèle (AC-MVP-035) | Seul l'état « configuré » est indiqué |
| Détail des brouillons P2 (AC-MVP-019 à 027) | Résumé dans AC-GRM-038 ; le PRD MVP reste la référence pour concevoir P2 |
| Recette d'intégrité documentaire (NFR-MVP-004) | Couverte en partie par les tests de découpage ; tableaux et sections longues à vérifier |
| Interface française et accessible (NFR-MVP-008) | Interface en français ; accessibilité à recetter ([#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25)) |
| Mesurer conversion et indexation (NFR-MVP-010) | Non mesurées (§14) |
| Recherche limitée aux livres d'une campagne (LAT-05) | Reportée avec les campagnes |

## 12. Périmètre et suite

**Premier jalon :** FR-GRM-001 à 011, réalisées pour l'essentiel (écart connu : AC-GRM-040), les
recettes restantes ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22),
[#24](https://github.com/CoffeesoftDotDev/MerlAIn/issues/24),
[#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25),
[#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)), FR-GRM-014, le retrait d'un livre
(FR-GRM-013, [#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41)) et la conservation des
conversations (FR-GRM-017, à la place de FR-GRM-010 ; placement proposé, sans ticket).

**Non commencé, hors des tickets du jalon 1, à planifier :** FR-GRM-012 et le remplacement d'un
livre en place (FR-GRM-013).

**Reporté :** FR-GRM-015 et 016 ; recherche d'images ; correction manuelle durable du texte OCR ;
bibliothèque commune à plusieurs utilisateurs.

L'aperçu de campagne fictif de l'interface, désactivé par défaut, illustre un futur module ; ce
n'est pas une fonctionnalité du Grimoire.

## 13. Mesures de succès

| Objectif | Mesure | Référence | Cible | Fenêtre et source |
| --- | --- | --- | --- | --- |
| GOAL-GRM-001 | Part des questions de recette dont les règles sont soutenues par leur citation, ou déclarées sans preuve | Non mesurée | 100 % | 5 à 10 questions du MJ, avec pages attendues et les cas d'AC-GRM-023 ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)) |
| GOAL-GRM-002 | Pages du livre réel lisibles ou signalées en échec | Non mesurée | 100 % | Import du livre et d'un scan de test |
| GOAL-GRM-003 | Brouillons P2 complets | Sans objet | À définir | Après P1 |

## 14. Risques, hypothèses et questions ouvertes

| Type | Énoncé | Probabilité / impact | Réponse |
| --- | --- | --- | --- |
| Risque | Une question en français manque des passages d'un livre en anglais | Moyenne / élevé | Mesurer puis régler la pondération hybride ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)) |
| Risque | Un livre scanné réel dépasse ce que Tesseract reconnaît | Moyenne / moyen | Essai sur scan ; Docling en repli |
| Risque | Les tableaux, sans traitement dédié, donnent des passages confus | Moyenne / moyen | Vérifier sur le livre réel |
| Hypothèse | Le premier livre a du texte sélectionnable (confirmé) | — | Prévoir un document scanné de test |
| Question ouverte | Édition, langue et champs de la fiche de créature | — | Au propriétaire, avant FR-GRM-014 |
| Question ouverte | Champs et jalon des fiches de personnage, de lieu et d'autres entités | — | Au propriétaire, avant FR-GRM-016 |
| Question ouverte | Moteur de recherche définitif et ADR associé | — | Après la comparaison de [#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22) |
| Question ouverte | Les 30 jours d'une conversation courent-ils depuis son dernier échange (proposé) ou sa création ? Faut-il pouvoir la supprimer avant ? | — | Au propriétaire, avant FR-GRM-017 |
| Risque | Clés de chiffrement perdues : les conversations deviennent illisibles | Faible / moyen | Volume des clés listé parmi les données à sauvegarder ([ADR 0012](../../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)) |
| Question ouverte | Temps d'un tour (médiane, 95e centile), durée de conversion et d'indexation, capacité en livres | — | Mesurer pendant la recette du jalon (NFR-GRM-001, 005) |

## 15. Glossaire

- **Grimoire :** module livres de règles et, dans l'interface, l'agent qui répond.
- **Passage :** extrait d'un livre, limité par ses titres, cité avec sa page.
- **Recette :** vérification manuelle en conditions réelles.

## 16. Validation

- [ ] Propriétaire produit : approuve le périmètre et les états annoncés.
- [ ] Référent technique : confirme la faisabilité des exigences non commencées.
- [ ] Recette : AC-GRM-008, 018, 023 et 030 exécutés en conditions réelles.

Aucune approbation n'est acquise à la date de ce brouillon.

## Avertissement

> [!CAUTION]
> **Disclaimer:** This agent is an assistive tool only. It does not provide product management approval, technical feasibility validation, or business sign-off and does not replace product managers, engineering leads, business stakeholders, or other qualified human reviewers. The output consists of suggested requirements, acceptance criteria, and product specifications to support a user's own product planning and decision-making. All Product Requirements Documents, functional requirements, non-functional requirements, and constraint definitions generated by this tool must be independently reviewed and validated by appropriate product and engineering reviewers before adoption. Outputs from this tool do not constitute product approval, requirements sign-off, or engineering commitment.

Rédigé avec l'assistance d'une IA à partir du code, des tests, des tickets et des décisions du
dépôt. Structure adaptée du gabarit PRD de Microsoft HVE-Core (CC BY 4.0).
