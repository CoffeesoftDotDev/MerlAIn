<!-- markdownlint-disable-file -->
# UX Artifact: Consulter le livre de règles

**Module :** [MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md).

> [!NOTE]
> Copié le 2026-12-29 depuis une session UX. La section « Observed » décrit une version
> antérieure de la maquette : le chrono a depuis été retiré, et la page citée s'ouvre
> seule. Version à jour : [notes de la maquette](../grimoire-tablet-mock.md) et
> [document de reprise](../../handoff.md). Depuis le 2026-12-29, les notes de campagne ne
> font pas partie de ce jalon
> ([addendum, E12](../../product/prd/merlain-rulebook-mvp-requirements-addendum.md#4-écarts-et-points-à-trancher)).

## Artifact Context

* Project: grimoire
* Subject: Consulter le livre de règles (premier jalon)
* Mode: frame-needs
* Status: partial (aucun usage observé ; livre réel et questions réelles manquants)
* Sources:
  * S1 : propos du meneur, relayés par la session de coordination (non recueillis directement dans cette session).
  * S2 : maquette cliquable `grimoire-maquette.html`, code source lu le 2026-12-29, non exécutée.
  * S3 : blueprint « RPG GM Assistant », pièce jointe. C'est une intention produit, pas une preuve d'usage.

## Observed

État de la maquette seulement. Rien ici n'est un comportement d'utilisateur.

* Deux modes : Préparation (Raconter, graphe) et Assistance in-game (chat, graphe), avec une page ou une fiche à côté. Le chat n'existe qu'en in-game. (S2)
* Une réponse montre le passage cité, une « Interprétation » distincte et un lien vers la page, où le passage est surligné. Des notes de campagne peuvent s'ajouter sous la réponse. (S2)
* « Combat ? » déclenche une précision à trois choix. Une question non reconnue répond qu'aucun élément probant n'a été trouvé. (S2)
* **Pas de recherche plein texte, ni de passage d'occurrence en occurrence, ni de feuilletage.** Seule la page citée s'affiche. (S2)
* Le contenu est inventé, la page est en HTML (pas un PDF) et les questions sont reconnues par des motifs écrits d'avance. (S2)
* Un mode test chronomètre quatre questions avec l'objectif « moins de 20 s ». Quitter l'in-game abandonne les chronos en cours. (S2)
* En portrait ou sur écran étroit, les deux panneaux s'empilent. (S2)

## Reported

Meneur (S1) :

* Il est le premier utilisateur ; les joueurs viendront plus tard.
* Jusqu'ici, tout est manuel, avec un livre papier.
* Il veut parcourir les règles comme un PDF : plein texte, occurrence par occurrence.
* Il veut poser des questions (recherche hybride), avec la page source à côté.
* Exemples : la séquence de combat ; peut-on discuter autant qu'on veut avec un marchand ; qui tranche un conflit joueur/PNJ ; « Combat ? », avec réponse ou clarification en plusieurs tours.
* Tablette d'abord.
* Premier jalon : le chat sur le livre de règles.
* Attentes hors de ce jalon : fiches cliquables depuis le texte, graphe typé, fil de navigation, arbre conditionnel, deux modes, Raconter (liaison automatique au-dessus d'un seuil, sinon question ; reconnaissance d'une description ; branche non décrite signalée sans invention).

## Assumed

| Hypothèse | Pourquoi elle est plausible | Ce qui la validerait |
|---|---|---|
| En partie, la recherche se fait sous pression, joueurs en attente | Usage à la table | Observer une séance |
| La préparation tolère une recherche plus longue que la partie | Pas de joueurs en attente | Chronométrer les deux situations |
| La consultation des règles est utile aussi en préparation | La demande n'est liée à aucun mode | Décision du meneur |
| La saisie au clavier virtuel est coûteuse à la table | Tablette d'abord | Essai sur une vraie tablette |
| Le réseau n'est pas garanti à la table | Lieu de jeu inconnu | Décrire le lieu de jeu |

## Unresolved

Décisions (écarts entre le meneur et le blueprint) :

| Id | Écart | Pourquoi ça compte | Qui tranche |
|---|---|---|---|
| D1 | Liaison automatique au-dessus d'un seuil (S1, S2) contre validation avant toute entrée au canon (S3) | Règle de confiance de Raconter. Sans effet sur ce jalon s'il reste en lecture seule | Meneur |
| D2 | Tablette d'abord (S1) contre Studio desktop d'abord et console en jeu adaptée à la tablette (S3) | Support de référence des écrans et des essais | Meneur |
| D3 | Chat sur le livre (S1) contre cockpit complet : campagnes, factions, rencontres, agents, D&D 5e et Terre du Milieu (S3) | Périmètre et navigation à concevoir | Meneur |

Manques de preuve et questions :

| Question | Pourquoi ça compte | Comment la résoudre |
|---|---|---|
| Quel livre, quelle édition, quelle langue ? Existe-t-il un texte numérique utilisable et acquis légalement ? | Sans texte numérique, pas de plein texte | Meneur, puis recherche de faisabilité (`rpi`, phase research) |
| Aucune question réelle avec sa page et son temps de recherche actuel | Aucun point de comparaison | Relever 5 à 10 questions sur le livre papier |
| Aucun essai sur vraie tablette ni en partie | Toute la maquette reste non éprouvée | Essai pendant une préparation, puis une séance |
| « Moins de 20 s » est-il l'objectif du meneur ? | Critère de réussite du jalon | Meneur |
| Chercher un mot et poser une question : un seul geste ou deux ? | Structure de l'écran principal | `sketch-structure`, puis essai |
| Les notes de campagne figurent-elles dans les réponses de ce jalon ? | Frontière entre règle et campagne ; rouvre D1 si oui | Meneur |
| Chrono quand on quitte l'in-game : l'abandon est-il voulu ? | Ne concerne que le protocole de test | Meneur, avant le premier essai chronométré |

## Current Context

Un meneur de jeu prépare et mène ses parties avec un livre de règles papier (rapporté). Le premier jalon vise le moment où une question de règle se pose et où il lui faut le passage (rapporté). La pression de la table est supposée.

## User Needs

### Need 1 : retrouver tout ce que le livre dit d'un sujet

* Context: il a un mot ou un thème en tête, pas la page.
* Need: passer en revue chaque endroit du livre qui en parle, sans en manquer.
* Outcome: se faire lui-même une idée complète de la règle (supposé).
* Basis: Reported
* Source: S1, « parcourir les règles comme un PDF »

### Need 2 : obtenir une réponse avec ses propres mots

* Context: une situation de jeu soulève une question (combat, marchand, conflit).
* Need: savoir ce que dit le livre sans connaître le chapitre ni son vocabulaire.
* Outcome: décider et relancer la partie (supposé).
* Basis: Reported
* Source: S1, questions d'exemple

### Need 3 : vérifier dans le livre

* Context: une réponse vient d'arriver, avant de l'annoncer.
* Need: lire le texte d'origine à l'endroit exact, sans perdre la réponse de vue.
* Outcome: pouvoir s'y fier et citer la règle (supposé).
* Basis: Reported
* Source: S1, « la page source à côté »

### Need 4 : préciser une demande trop courte

* Context: il ne saisit qu'un mot, par exemple « Combat ? ».
* Need: être conduit vers le bon aspect, en un ou plusieurs échanges, sans réponse au hasard.
* Outcome: atteindre le bon passage sans reformuler à l'aveugle (supposé).
* Basis: Reported
* Source: S1

### Need 5 : savoir quand le livre ne répond pas

* Context: la question sort de ce que le livre décrit.
* Need: distinguer ce qui est écrit, ce qui est interprété et ce qui manque.
* Outcome: arbitrer soi-même sans prendre une invention pour une règle.
* Basis: Assumed (le meneur l'exige pour Raconter ; son extension aux règles est une inférence)
* Source: S1 ; S3, critère d'acceptation 7 ; S2 montre une version simulée

## Current Approach and Workarounds

Livre papier et recherche manuelle (rapporté). Marque-pages, mémoire, arbitrage improvisé, temps de recherche : Unknown.

## Boundaries

* In scope: chercher, questionner et vérifier dans le livre de règles, pour le meneur seul, sur tablette.
* Out of scope: fiches, graphe, Raconter, arbre conditionnel, vue joueurs, gestion de campagne, factions, rencontres, agents, mécaniques propres à un système. Ces sujets sont conservés pour la suite, pas abandonnés.

## Human Review

> [!CAUTION]
> **Disclaimer:** This agent is an assistive coaching tool only. It does not conduct user research, observe stakeholders, or speak for the people whose problems you are designing for, and it does not replace primary research, direct stakeholder contact, design review, or product and strategy decision authority. Personas, problem statements, journey maps, empathy maps, concept tests, and other Design Thinking artifacts produced with this tool are scaffolding for your own research and synthesis — not substitutes for real stakeholder voice or observed behavior. Validate all AI-generated assumptions, personas, themes, and insights against actual stakeholders before treating any Design Thinking artifact as a basis for product, design, or strategy commitments. Outputs from this tool do not constitute validated research findings or design approval.

- [ ] Reviewed and validated by a qualified human reviewer
