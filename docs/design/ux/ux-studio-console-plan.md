<!-- markdownlint-disable-file -->
# RPI Plan: chat règles, puis Campaign Studio et Live GM Console

**Module :** le chat règles relève de
[MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md) ; le Campaign Studio et la Live GM
Console, de modules envisagés.

> [!IMPORTANT]
> **Proposition, pas une décision.** Plan copié le 2026-12-29 depuis l'espace de travail d'une
> session UX. Rien n'est implémenté. C3 à C6 ont reçu une réponse le 2026-12-29 (DevUI sur
> texte synthétique d'abord, réseau local, React et Vite, .NET) ; les autres choix de C1 à C14
> attendent celle de l'utilisateur. Au premier jalon, il n'y a ni relecture ni approbation de
> la structure avant activation, et pas de campagnes (addendum, E5 et E12) ; la relecture des
> fiches (C13) reste ouverte. Depuis sa rédaction : le blueprint et le PRD DevUI-first ont été ajoutés au
> dépôt (une partie de P01-T01) ; la maquette est passée à la version P20, dans laquelle le
> meneur a confirmé que la page remplace une fiche ouverte (ce que C14 demande, avec une
> recommandation différente). DevUI est retiré des exigences depuis le 2026-12-30 : ses
> mentions dans ce document, y compris ci-dessus, sont historiques. Docling n'est plus que le
> repli de bibliothèques .NET pour le PDF et l'OCR (2026-12-30). L'état à jour est dans le
> [document de reprise](../../handoff.md).

## Task Metadata

* Task ID: MERLAIN-UX-STUDIO-CONSOLE
* Task slug: ux-studio-console
* Plan date: 2026-12-29

## Executive Summary

* Bottom line: livrer d'abord le chat sur le livre de règles (prototype tablette, agent DevUI, ingestion et recherche, interface web), puis le cockpit (prototype cliquable, parcours PNJ de bout en bout).
* Why this matters: le meneur obtient un usage réel avant le cockpit, sans fermer la porte aux autres systèmes de jeu.
* Planning result: plan proposé, en attente des choix C1 à C14 et du « go » tapé par l'utilisateur.
* Confidence and uncertainty: l'état du dépôt est vérifié ; aucun usage observé, aucune pile assemblée ni testée.
* Élargissement du jalon 1 : des fiches à champs fixes (ex. gobelin) sont désormais extraites du livre et affichées avec leur page. Le PRD ne le prévoit pas. Le livre est « The One Ring (Hobbit) » ; édition, langue et rubriques des fiches restent à confirmer.

### What You May Not Know

* Aucune application sur `main` ni sur `feat/scaffolding`. Le PRD DevUI-first (12/11) n'existe que sur `feat/scaffolding`.
* Trois séquencements se contredisent : PRD DevUI-first (ni campagne, ni comptes, ni Dapr) ; plan RAG fusionné sur `main` puis retiré du suivi (#3, #4, #5 et Dapr avant le RAG, pas de prototype séparé) ; guide de préparation sur `main` (parcours campagne manuel d'abord).
* Aucune pile d'interface n'est choisie. Next.js est une proposition du blueprint ; le guide de préparation renvoie ce choix à l'issue #4 ; l'ancien squelette retiré était React/Vite et ASP.NET.
* Le PRD v0.2.1 limitait l'accès à la machine locale (NFR-MVP-001) ; il est amendé en v0.3.0 selon l'[ADR 0002](../../planning/adrs/0002-protection-acces-comptes-locaux.md) : la tablette passe par une exposition réseau protégée.
* Livre nommé par l'utilisateur : « The One Ring (Hobbit) ». L'ancien plan RAG consigne la 2e édition, troisième tirage, avec indexation et recherche autorisées ; l'édition et la langue restent à confirmer. Cette autorisation consignée ne parlait ni de fiches extraites ni d'images de pages ; l'utilisateur les a autorisées depuis (voir Confirmed User Direction).

### Écarts entre le dépôt et le blueprint

| Sujet | Dépôt aujourd'hui | Blueprint | Traité par |
|---|---|---|---|
| Application | Aucune | Studio et Console | P05 à P07 |
| Architecture | Proposition BFF, identité, campagnes, Dapr, OpenAPI 3.1, PostgreSQL (`discovery.md`, contrats en brouillon) ; PRD livre : agent, MCP, sans Dapr | Service agent remplaçable, base relationnelle | C3, P07 |
| Multi-systèmes | Jeu et édition portés par les documents | Adaptateur, pack de décor, campagne séparés | P07 |
| Canon | Publication de scènes versionnée (politiques) | Statut de connaissance, provenance, propositions | C1, P07 |
| Séance | Journal et mémoire reportés par le PRD | Événements et réconciliation | P07 |
| Génération | PRD P2 : PJ, PNJ, monstre, statistiques et image | PNJ structuré, secrets, liens | C9 |
| Fiches du livre | PRD P1 : sections H2/H3 et tableaux, pas de fiches à champs ; les statistiques structurées du PRD relèvent de la génération (P2) | Fiches et références de règles | P04-T02 (élargissement du jalon 1) |
| UX | Aucun système visuel ; maquette sans plein texte ni revue d'agent | Jetons, 8 écrans, clavier, thème clair | P02, P06 |

## Phase Checklist

Deux parties changent et aucune connexion existante n'est modifiée (il n'y a pas d'application) ; la carte est remplacée par cette phrase.

<!-- rpi:phase id=P01 -->
### [ ] P01: Arbitrages et documents

Goals:
* Choix C1 à C4 consignés et blueprint versionné.

Dependencies:
* None

Changes in the map: documents seulement.

<!-- rpi:task id=P01-T01 -->
#### [ ] P01-T01: Ajouter le blueprint et consigner les décisions

Goals:
* `docs/product/RPG_GM_Assistant_Product_UX_Blueprint.md` existe et les décisions prises sont écrites avec leur auteur.

Requirements:
* FR-001. Copie fidèle de la pièce jointe.

Details:
* La coordination a tranché : cette session ajoute le blueprint à l'implémentation ; la session documentation (`justrebl-grimoire-docs-hve-pr`) ne l'ajoute pas. Ne pas toucher sa branche.
* Indiquer quel séquencement fait foi (C3) et rapatrier sur la base choisie le PRD DevUI-first.

References:
* [docs/history/implementation-readiness.md](../../../docs/history/implementation-readiness.md) (archivé) : ordre de travail à réconcilier.

Dependencies:
* None

<!-- rpi:phase id=P02 -->
### [ ] P02: Prototype cliquable du chat règles (tablette)

Goals:
* Valider les écrans Règles, Source et Livres avant de choisir une pile d'interface.

Dependencies:
* P01 (C2)

Changes in the map: un prototype HTML statique.

<!-- rpi:task id=P02-T01 -->
#### [ ] P02-T01: Étendre la maquette existante

Goals:
* Un seul champ donnant réponse de règle, fiche avec sa page à côté ou clarification (seulement en cas d'hésitation) ; occurrences, preuve insuffisante, chargement et panne, au tactile et au clavier.

Requirements:
* FR-002, FR-005, FR-011, FR-012, NFR-001.

Details:
* Réutiliser `grimoire-maquette.html` dans sa version livrée (HTML sans dépendance), texte fictif signalé, aucun extrait du livre. Sa version de 12:41 ouvre déjà la page citée et montre la fiche à gauche : repartir de là et appliquer C14.
* Rubriques de fiche fictives et annoncées comme telles ; les cinq questions citées servent de scénarios.

References:
* [Structure du cockpit et du chat](cockpit-and-rules-chat-structure.md): écrans et états.

Dependencies:
* P01-T01

<!-- rpi:task id=P02-T02 -->
#### [ ] P02-T02: Essayer sur une vraie tablette

Goals:
* Le meneur joue ses cinq questions citées (et d'autres s'il en a), avec page et temps actuels sur le livre papier, puis temps sur prototype.

Requirements:
* NFR-002.

Details:
* Le contenu étant fictif, mesurer le geste et la lisibilité, pas la justesse des réponses.

References:
* [Besoins de consultation du livre](rulebook-consultation-needs.md): manques de preuve.

Dependencies:
* P02-T01

<!-- rpi:phase id=P03 -->
### [ ] P03: Agent local avec DevUI

Goals:
* Premier jalon technique du PRD, sur corpus synthétique.

Dependencies:
* P01 (C3, C6). Indépendant de P02.

Changes in the map: service agent, serveur MCP de lecture, PostgreSQL local.

<!-- rpi:task id=P03-T01 -->
#### [ ] P03-T01: Agent, MCP, mémoire de conversation

Goals:
* Dialogue multi-tour avec référence de section ou absence de preuve explicite ; reprise après redémarrage.

Requirements:
* FR-003, NFR-003 ; PRD section 8 « premier jalon » (merlain-rulebook-mvp, `feat/scaffolding`).

Details:
* Agent Framework, API Responses, MCP, PostgreSQL Compose. Recherche : Meilisearch candidat, à vérifier. DevUI est un outil de développement, pas l'interface finale, publié sur loopback seulement.
* Le livre et l'édition actifs sont appliqués par le service de recherche, pas par la consigne du modèle.
* La sortie de l'agent est typée dès ce jalon (réponse, fiche, clarification) ; le corpus fictif contient au moins un bloc de créature.
* Fournisseur de modèle configurable ; Foundry premier profil, jamais codé en dur.

References:
* [README.md](../../../README.md): dépôt sans application.

Dependencies:
* P01-T01

<!-- rpi:phase id=P04 -->
### [ ] P04: Livre réel et recherche

Goals:
* Réponses et recherche sur le livre autorisé, gardé hors dépôt.

Dependencies:
* P03 ; corpus confirmé (C7).

Changes in the map: ingestion PDF, index par sections, extraction et stockage des fiches.

<!-- rpi:task id=P04-T01 -->
#### [ ] P04-T01: PDF vers sections citables et plein texte

Goals:
* Sections H2/H3 relues, citations avec page, toutes les occurrences d'un mot retrouvables.

Requirements:
* FR-002, FR-004, NFR-007 ; FR-MVP-001 à 005.

Details:
* Docling à évaluer sur le vrai livre. Le plein texte occurrence par occurrence n'est pas une exigence du PRD : l'y ajouter.

References:
* [docs/history/implementation-readiness.md](../../../docs/history/implementation-readiness.md) (archivé) : preuves de droits et de sources.

Dependencies:
* P03-T01

<!-- rpi:task id=P04-T02 -->
#### [ ] P04-T02: Extraire des fiches vérifiables (élargissement du jalon 1)

Goals:
* Une demande sur une entité du livre affiche toutes ses rubriques avec la page d'origine ; une valeur fausse peut être repérée et corrigée.

Requirements:
* FR-010, FR-011, FR-012, NFR-004, NFR-006, NFR-007. Absent du PRD : l'y ajouter.

Details:
* Commencer par un essai sur quelques pages de créatures du vrai livre pour relever les rubriques et mesurer les erreurs (colonnes, tableaux) ; décider ensuite de la méthode.
* Les rubriques sont des données propres au système de règles, pas des colonnes du noyau ; P07-T01 reprend ce schéma.
* Chaque valeur garde sa page et, si possible, son emplacement. Une valeur introuvable s'affiche « non trouvé » ; le texte de l'entité hors rubriques reste visible.
* La page à côté est celle du livre d'origine (image de la page PDF) : un texte issu de la même extraction répéterait l'erreur.
* Une correction du meneur survit à une nouvelle extraction.
* Contenu du livre (NFR-007) : PDF, texte, fiches, images de page et index vivent dans le stockage local ignoré par git (`.data/`), jamais dans le dépôt, les tests, les journaux, les maquettes ou les comptes rendus. L'envoi d'extraits à un modèle distant est accepté par l'utilisateur pour son livre ; il reste visible et configurable par chaque opérateur.

References:
* [Structure du cockpit et du chat](cockpit-and-rules-chat-structure.md): fiche, états et correction.

Dependencies:
* P04-T01 ; C11, C13.

<!-- rpi:phase id=P05 -->
### [ ] P05: Interface web du chat règles

Goals:
* Le meneur consulte son livre sur tablette, en préparation et en partie.

Dependencies:
* P02, P04, C4, C5.

Changes in the map: application web.

<!-- rpi:task id=P05-T01 -->
#### [ ] P05-T01: Écrans Règles, Source, Livres

Goals:
* Les états de la structure UX fonctionnent sur les vraies données ; accès réseau protégé si tablette séparée.

Requirements:
* FR-002, FR-005, FR-011, FR-012, NFR-001, NFR-003.

Details:
* Une API HTTP entre l'interface et les services couvre import et états, relecture et approbation de la structure (AC-MVP-004, 006), recherche, fiches et corrections, page source et conversation. DevUI n'est pas cette API.
* Page des fiches : image d'origine (P04-T02). Pour les réponses de règle, image ou texte reconstruit à décider sur le vrai livre.
* Choisir la pile à ce moment (C5) et ajuster la portée des instructions Next.js (fait le 2026-12-29 : React et Vite, fichier retiré). Mesurer les temps de réponse, sans promesse préalable.

References:
* [.github/instructions/a11y.instructions.md](../../../.github/instructions/a11y.instructions.md): exigences d'accessibilité.

Dependencies:
* P02-T02, P04-T01, P04-T02

<!-- rpi:phase id=P06 -->
### [ ] P06: Prototype cliquable du cockpit

Goals:
* Tableau de campagne, fiche PNJ, revue d'agent, préparation de séance et console, avec deux campagnes fictives de systèmes différents.

Dependencies:
* P01 (C1, C2) ; par défaut après P05 (C8).

Changes in the map: prototype statique, avec jetons visuels (ardoise, or/cuivre, thème clair possible).

<!-- rpi:task id=P06-T01 -->
#### [ ] P06-T01: Parcours PNJ cliquable

Goals:
* Créer, proposer, revoir, approuver, lier, retrouver en séance, noter un événement, sans backend.

Requirements:
* FR-006, FR-008, NFR-001.

Details:
* Données marquées fictives ; une campagne sans initiative ni sorts pour vérifier que ces panneaux disparaissent.

References:
* [Structure du cockpit et du chat](cockpit-and-rules-chat-structure.md): navigation et écrans.

Dependencies:
* P01-T01

<!-- rpi:phase id=P07 -->
### [ ] P07: Parcours PNJ réel de bout en bout

Goals:
* La tranche verticale du blueprint fonctionne et survit au redémarrage.

Dependencies:
* P05, P06 ; contrats relus (issues #3, #4).

Changes in the map: modèle campagne, propositions d'agent, fil de séance.

<!-- rpi:task id=P07-T01 -->
#### [ ] P07-T01: Contrats : entités, adaptateur de règles, proposition

Goals:
* Contrats versionnés et indépendants du système et du framework d'agent.

Requirements:
* FR-007, FR-008, NFR-004. Contrat :

```text
Campaign { id, rulesetId@version, settingPackId? }
Ruleset  { id, version, capabilities, characterSchema }   // données déclaratives
Entity   { id, campaignId, type, revision, visibility, knowledgeStatus, provenance, rulesetData }
Relation { id, campaignId, fromId, toId, type, status, provenance }
Session  { id, campaignId, number, startedAt }
Event    { id, campaignId, sessionId, occurredAt, text, relatedEntityIds }   // observation, jamais canon
Proposal { proposalId, agentId, campaignId, artifactType, operation, targetArtifactId?,
           title, summary, content, relatedEntityIds, evidenceRefs, uncertainties,
           status, createdAt, provenance }
```

Details:
* Partir de la proposition et des contrats en brouillon de [docs/architecture/first-campaign/discovery.md](../../../docs/architecture/first-campaign/discovery.md) et dire explicitement ce qui est repris, adapté ou écarté (Dapr compris).
* Identité : les politiques acceptées exigent des comptes et des rôles par campagne. Le plan propose un profil local à un seul meneur pour P07, avec un propriétaire sur chaque campagne, et les comptes avant tout joueur (choix C10).
* Aucune notion D&D dans le noyau. Seul l'adaptateur du système utilisé est écrit ; un second adaptateur factice sert aux tests.

References:
* [docs/decisions/first-campaign-policies.md](../../../docs/decisions/first-campaign-policies.md): visibilité et publication.

Dependencies:
* P06-T01

<!-- rpi:task id=P07-T02 -->
#### [ ] P07-T02: Créer, approuver, lier, retrouver, noter

Goals:
* Une campagne créée, un PNJ proposé par l'agent, approuvé, lié à un lieu, retrouvé en console, un événement enregistré sans modifier le canon.

Requirements:
* FR-006, FR-009, NFR-005.

Details:
* Tests : isolation entre campagnes, secrets filtrés avant le contexte d'agent, refus d'écriture canon sans approbation, continuité après redémarrage.

References:
* [docs/decisions/first-campaign-policies.md](../../../docs/decisions/first-campaign-policies.md): rôles et accès.

Dependencies:
* P07-T01

## User Decisions and Requirements

### Confirmed User Direction

* Chat sur le livre de règles d'abord, cockpit ensuite (D3 du cadrage, tranché).
* Studio et Console soignés, plusieurs systèmes de jeu, prototype cliquable et un parcours PNJ assisté.
* Pas de réécriture ni d'implémentation avant présentation du plan et « go » tapé.
* Solution open source utilisable par tous : auto-hébergeable, fournisseurs neutres.
* Une seule session UX ; le cadrage est repris ici.
* Écran du jalon 1, décisions relayées par la coordination (discussion Design Thinking, 2026-12-29) :
  * un seul champ, le Grimoire devine la forme de la réponse ;
  * « gobelin » donne « la carte de la créature gobelin, et la page associée à l'entité » ;
  * carte à champs fixes tirée du livre, page à côté, toutes les informations visibles ;
  * précision demandée seulement quand il hésite vraiment.
* Autorisation déclarée par l'utilisateur pour son exemplaire de The One Ring, extraction de fiches et affichage des pages compris, relayée le 2026-12-29 : « Oui oui tu peux le faire, il s'agira de toutes façons d'une solution homebrew ». Ce n'est pas un avis juridique.
* Garde-fou ajouté par la coordination, le dépôt étant public : aucun contenu du livre (PDF, texte, fiches extraites, images de page, index) n'est committé ni distribué ; chacun importe son propre exemplaire ; tests et maquette sur contenu inventé.
* Envoi d'extraits du livre à un modèle distant accepté par l'utilisateur, relayé le 2026-12-29 : « Oui, un modèle distant me convient ». Le garde-fou dépôt public reste inchangé.
* Page du livre ouverte automatiquement à droite quand le chat la cite (retour d'essai relayé, 2026-12-29) : « J'aimerais que la page du livre s'ouvre à droite si le chat propose une page du livre comme référence ». Rien ne s'ouvre quand le livre ne répond pas.
* La recherche occurrence par occurrence reste demandée ; son rôle de filet de secours est une hypothèse (C12).

### Planning Decisions and Feedback

| Group | Decision or feedback item | Status | Owner | Rationale or input needed | Evidence | Planning impact |
|---|---|---|---|---|---|---|
| C1 | Canon et liaison automatique (D1) | input requested | user | A toujours valider ; B lien « proposé » au-delà du seuil, hors canon, validé en lot (recommandé) ; C accepté automatiquement | cadrage, blueprint, maquette | P06, P07 |
| C2 | Support de référence (D2) | input requested | user | A tablette partout ; B tablette pour règles et console, Studio pensé bureau mais utilisable sur tablette (recommandé) ; C bureau d'abord | cadrage, blueprint | P02, P06 |
| C3 | Qu'est-ce qui conditionne le chat | input requested | user | Revient sur une direction consignée comme confirmée par l'utilisateur dans le plan RAG (#3 à #5 avant le RAG, pas de prototype local séparé). A suivre le PRD DevUI-first et la demande actuelle de prototype (recommandé) ; B maintenir #3 à #5 d'abord | PRD, plan RAG (D2), guide | P02, P03 |
| C4 | Accès depuis la tablette | input requested | user | A réseau local avec code d'accès et chiffrement (recommandé) ; B loopback seul : une tablette séparée ne peut alors pas consulter le livre | NFR-MVP-001 | P05 |
| C5 | Pile d'interface | deferred to P05 | user | A Next.js ; B React/Vite (recommandé : backend séparé, rendu serveur inutile) | blueprint, guide | P05 |
| C6 | Langage de l'agent | input requested | user | A Python (recommandé : DevUI documenté en direct, Docling natif) ; B .NET (ancien squelette et instructions C# ; DevUI en préversion) | doc DevUI, PRD | P03, P04 |
| C7 | Corpus : « The One Ring (Hobbit) » | input requested | user | Titre donné, usage déclaré autorisé. Confirmer l'édition (l'ancien plan note 2e, troisième tirage), la langue et l'existence d'un PDF avec texte | utilisateur (relayé), plan RAG | P04 |
| C8 | Place du prototype cockpit (P06) | proposed | user | A après P05, ordre demandé (défaut) ; B en parallèle de P03 à P04 pour fixer la navigation plus tôt, au prix d'attention partagée | demande | P06 |
| C9 | Priorité P2 du PRD (PJ, PNJ, monstres, statistiques, image) | input requested | user | A reportée : P07 ne livre que le PNJ, sans image (recommandé) ; B P2 complète entre P05 et P06 | PRD FR-MVP-007 à 009 | P07 |
| C10 | Identité pour le premier parcours PNJ | proposed | user | A un seul meneur local, comptes avant tout joueur (recommandé) ; B comptes et rôles dès P07 | politiques acceptées | P07 |
| C11 | Quelles entités ont une fiche au jalon 1 | input requested | user | A créatures seules (recommandé : seul exemple cité) ; B aussi objets, sorts ou autres rubriques du livre | décisions relayées | P04-T02 |
| C12 | Place de la recherche par occurrences avec un champ unique | proposed | user | A lien « toutes les occurrences » et repli si le modèle est indisponible (recommandé, hypothèse) ; B hors du jalon 1, ce qui retirerait une demande antérieure | cadrage, coordination | P02, P05 |
| C13 | Relecture des fiches | input requested | user | A fiches utilisables tout de suite, marquées « non vérifié », corrigées au fil (recommandé) ; B toutes validées avant d'activer le livre | PRD FR-MVP-002 | P04-T02 |
| C14 | Page proposée alors qu'une fiche d'entité est ouverte à droite | input requested | user | A la page remplace la fiche, qui reste accessible par le fil de navigation (comportement simple) ; B la fiche reste et la page attend un geste ; C fiche à côté de la réponse à gauche, la droite réservée à la page (recommandé) | retour d'essai, maquette | P02, P05 |

## Planning Readiness and Next Step

| Field | Record |
|---|---|
| Planning execution and readiness | Complete comme proposition ; Not ready pour Implement tant que C1 à C4, C6, C9 et le « go » manquent ; C11 et C13 avant P04-T02 |
| Decision participation | user-owned ; choix posés dans le message de plan |
| Blockers | Choix utilisateur ; livre réel pour P04 |
| Latest critique | voir Critique Disposition |
| Relevant research | non lancée ; inconnues traitées dans P03 et P04 |
| Plan | ce document (copie versionnée) |
| Changes-record role | aucun : rien n'est implémenté |
| Continuation owner | user |
| Required gates or confirmations | « go » tapé par l'utilisateur |
| Next action | Attendre les choix et le « go » |

## Goals

* Un chat règles utilisable à la table, puis un cockpit où rien n'entre au canon à l'insu du meneur.

## Scope and Non-Goals

### In Scope

* P01 à P07.

### Non-Goals

* Graphe de monde, tableau d'arcs, Raconter réel, vue joueurs, génération d'images, VTT, audio, second adaptateur réel.

## Functional Requirements

* FR-001: blueprint et décisions versionnés.
* FR-002: chercher dans tout le livre et parcourir chaque occurrence.
* FR-003: dialoguer avec le livre par l'agent, avec preuve ou absence de preuve.
* FR-004: citer livre, édition, section et page.
* FR-005: un seul champ ; la forme de la réponse est devinée ; la page citée s'ouvre automatiquement à droite ; précision demandée seulement en cas d'hésitation réelle.
* FR-006: proposer un PNJ, le revoir, l'approuver ou le rejeter.
* FR-007: campagne liée à un système de règles choisi.
* FR-008: l'interface ne montre que les capacités du système.
* FR-009: lier à un lieu, retrouver en séance, noter un événement.
* FR-010: extraire du livre des fiches à champs fixes.
* FR-011: afficher la fiche complète avec la page associée.
* FR-012: vérifier une valeur sur la page d'origine et la corriger.

## Non-Functional Requirements

* NFR-001: clavier, tactile, lisibilité.
  * Objective threshold or evaluation condition: WCAG 2.2 AA vérifié écran par écran.
* NFR-002: rapidité à la table.
  * Objective threshold or evaluation condition: temps mesurés ; l'objectif « moins de 20 s » de la maquette reste à confirmer.
* NFR-003: accès privé.
  * Objective threshold or evaluation condition: aucun accès non autorisé depuis une autre machine.
* NFR-004: noyau indépendant du système de règles.
  * Objective threshold or evaluation condition: tests avec deux jeux de capacités.
* NFR-005: aucune écriture canon sans décision du meneur selon C1.
  * Objective threshold or evaluation condition: tests de refus.
* NFR-007: aucun contenu du livre dans le dépôt public ni distribué ; chacun importe son exemplaire.
  * Objective threshold or evaluation condition: contrôle des fichiers avant chaque commit ; tests et maquettes sur contenu inventé.
* NFR-006: aucune valeur de fiche inventée ou sans origine.
  * Objective threshold or evaluation condition: chaque valeur renvoie à une page ou est marquée « non trouvé » ; comparaison humaine sur un échantillon de fiches.

## Risks and Open Questions

| Priority | Type | Risk, question, or planning item | Affected work | Impact | Smallest action or evidence needed | Owner |
|---|---|---|---|---|---|---|
| H | open question | Livre numérique utilisable et mise en page | P04 | pas de plein texte | essai d'extraction sur quelques pages | user |
| H | risk | Réseau ou modèle distant indisponible à la table | P05 | chat muet | recherche plein texte sans modèle ; décrire le lieu de jeu | user |
| M | open question | Cinq questions citées, mais ni pages ni temps actuels | P02 | pas de référence | chronométrer sur le livre papier | user |
| H | risk | Valeur de fiche mal extraite et annoncée à la table | P04-T02 | règle fausse | essai sur pages réelles, page d'origine à côté, état « non vérifié » | planner |
| H | open question | Édition, langue et rubriques des fiches de The One Ring non confirmées | P04-T02 | schéma impossible à figer | confirmer C7 et montrer quelques pages de créatures, sans les verser au dépôt | user |
| M | risk | Usage licite : autorisation et envoi distant déclarés par l'utilisateur pour son exemplaire, sans avis juridique ; ils ne valent pas pour d'autres utilisateurs | P04, P05 | diffusion illicite d'un contenu protégé | appliquer NFR-007 ; rendre l'envoi distant visible | user |
| M | risk | Forme de réponse mal devinée | P03, P05 | réponse à côté | jeu de questions d'essai, recours visible | planner |
| M | open question | Notes de campagne dans les réponses du jalon 1 | P05 | rouvre C1 | supposé non | user |
| L | risk | Maquette préparée par la session documentation : version à réutiliser | P02 | divergence | partir de sa version livrée, sinon de la maquette lue | planner |
| M | risk | Aucune licence dans le dépôt | plan-wide | pas encore « open source » | choisir avant diffusion | user |
| L | risk | PRD en brouillon non approuvé | P03 | exigences mouvantes | relecture | user |

## Dependencies

* Accès à un déploiement de modèle : requis pour P03.
* Livre autorisé hors dépôt : requis pour P04.

## Sources

* [docs/history/implementation-readiness.md](../../../docs/history/implementation-readiness.md) (archivé) : état du dépôt, pile non choisie.
* [docs/decisions/first-campaign-policies.md](../../../docs/decisions/first-campaign-policies.md): accès et publication.
* PRD merlain-rulebook-mvp v0.2.1 (`feat/scaffolding`), statut non approuvé ; plan RAG (historique, commit avant d8790c0).
* Blueprint joint ; maquette `grimoire-maquette.html` ; cadrage repris.
* Recherche de sources métier : PRD merlain-rulebook-mvp, merlain-prd-v0.1, addendum mémoire (reporté) ; aucun ADR.

## Critique Disposition

* Critique setting and provenance: auto, standard
* Critique status: Complete
* Latest critique and verdict: critique à contexte neuf, Revise ; constats PC-001 à PC-008 résumés ci-dessous ; corrections appliquées, non recritiquées (dossier de critique non versionné)
* Earlier critiques: none
* Limitations: l'ajout des fiches extraites (P04-T02, FR-010 à 012) est postérieur à la critique et n'a pas été critiqué ; une seconde critique est possible à la demande.

| Critique run and finding | Disposition | Action owner | Exact resolving evidence | Decision route | Plan response or residual risk |
|---|---|---|---|---|---|
| PC-001 P2 absente | resolved | planner | C9, table des écarts | user decision | report ou maintien au choix |
| PC-002 architecture existante ignorée | resolved | planner | table des écarts, P07-T01 | direct correction | contrats partent de `discovery.md` |
| PC-003 identité absente | resolved | planner | C10, P07-T01 | user decision | profil à un meneur proposé |
| PC-004 API absente | resolved | planner | P05-T01 | direct correction | API décrite |
| PC-005 décision passée masquée | resolved | planner | C3 | user decision | contradiction explicite |
| PC-006 C4 B incomplet | resolved | planner | C4 | direct correction | conséquence écrite |
| PC-007 contrat incomplet | resolved | planner | P07-T01 | direct correction | formes ajoutées |
| PC-008 analyse d'écarts mince | resolved | planner | table des écarts | direct correction | table ajoutée |

## Follow-Up Items

* Phases 4 et 5 du blueprint (second adaptateur, graphe, cartes, vue joueurs) : après P07.

## Handoff

* Authoritative implementation handoff: Planning Readiness and Next Step
