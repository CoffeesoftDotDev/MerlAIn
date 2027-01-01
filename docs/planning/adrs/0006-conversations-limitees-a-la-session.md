---
id: "0006"
title: "Conversations limitées à la session de connexion"
description: "Les conversations des MJ restent en mémoire du serveur le temps de la session et ne sont jamais enregistrées."
status: superseded
superseded-by: "0012"
proposed_date: "2026-12-31"
accepted_date: "2026-12-31"
deciders:
  - Propriétaire du projet
affected_components:
  - API des conversations
  - Base PostgreSQL
  - Interface web
effort: S
tags:
  - module-grimoire
  - architecture
  - donnees
  - confidentialite
asr_triggers:
  - kind: security
    evidence: "Demande du propriétaire du projet : inutile de stocker les conversations des MJ."
    note: "Une donnée non enregistrée ne fuit pas avec la base ni avec ses sauvegardes."
  - kind: maintainability
    evidence: "Les tables des conversations et leur migration ont été retirées du schéma."
    note: "Ni rétention, ni purge en base, ni export à maintenir."
success_criteria:
  - metric: "Conversations lisibles après déconnexion, expiration ou depuis une autre session"
    target: "Aucune"
    measurement_window: "À chaque build"
    source: "Test Conversations_only_exist_within_their_sign_in_session"
  - metric: "Tables de conversation dans la base"
    target: "Aucune"
    measurement_window: "À chaque changement du schéma"
    source: "Revue des migrations"
related:
  - path: docs/planning/adrs/0002-protection-acces-comptes-locaux.md
    relation: influenced-by
    note: "La session de connexion définit la durée de vie des conversations."
  - path: docs/planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md
    relation: informational
    note: "Les conversations ne font pas partie des données à sauvegarder."
  - path: docs/planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md
    relation: influences
    note: "Remplace le présent ADR depuis son acceptation le 2027-01-01 : conversations conservées 30 jours, chiffrées par compte."
---

# Conversations limitées à la session de connexion

**Module :** [MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md).

> [!IMPORTANT]
> Remplacé le 2027-01-01 par l'[ADR 0012](0012-conversations-conservees-30-jours-chiffrees.md) :
> les conversations sont conservées 30 jours, chiffrées par utilisateur. Mis en œuvre le
> 2027-01-01 : seules les règles que l'ADR 0012 conserve (historique envoyé au modèle, journaux)
> restent valables.

## Context

La première version enregistrait les conversations et leurs messages dans PostgreSQL. Les réponses
contiennent des extraits des livres. Le propriétaire du projet a ensuite précisé :

> « inutile de stocker les conversations des MJ, elles ne doivent exister que dans le cadre de la
> session utilisateur »
> — Propriétaire du projet, 2026-12-31

L'interface garde pourtant besoin d'un fil de conversation, et l'agent des questions précédentes
pour comprendre une relance (« et pour les elfes ? »).

## Decision Drivers

- Ne garder que les données utiles au MJ.
- Un seul serveur, sur la machine de l'opérateur.
- Aucune durée de conservation ni purge à gérer.

## Considered Options

1. **Base PostgreSQL** : historique conservé d'une session à l'autre.
2. **Base PostgreSQL avec purge** à la déconnexion et à l'expiration.
3. **Mémoire du serveur**, une liste de conversations par session de connexion.
4. **Navigateur seul** : le client renvoie l'historique à chaque question.

## Decision Outcome

Option retenue : **3**, pour répondre à la demande du propriétaire du projet sans écrire la donnée
sur disque.

| Critère | 1. Base | 2. Base purgée | 3. Mémoire | 4. Navigateur |
|---------|---------|----------------|------------|---------------|
| Écrit sur disque | Oui | Oui, un temps | Non | Selon le navigateur |
| Survit à un redémarrage | Oui | Oui | Non | Oui, si la page reste ouverte |
| Purge à écrire | Non | Oui | Simple | Non |
| Même usage pour tous les clients (ADR 0005) | Oui | Oui | Oui | Non |

Règles :

- les conversations sont rattachées à la session de connexion ; une autre session du même compte ne
  les voit pas (réponse 404) ;
- elles disparaissent à la déconnexion et au redémarrage du serveur ; après expiration de la
  session, elles sont inaccessibles et retirées de la mémoire au prochain accès aux conversations ;
- le modèle ne reçoit de l'historique que les questions et les interprétations, pas les extraits ;
- les requêtes de recherche tirées des questions ne sont journalisées qu'au niveau `Debug`.

### Consequences

- Positif : rien à sauvegarder, à purger ni à migrer pour les conversations.
- Positif : la base ne contient que les comptes, les sessions et les livres.
- Négatif : un MJ ne retrouve pas une conversation après sa déconnexion.
- Négatif : un redémarrage du serveur efface les conversations en cours.
- Négatif : une seule instance de l'application ; en ajouter demanderait un état partagé.
- Neutre : le fournisseur du modèle distant reçoit toujours la question et des extraits ; sa propre
  conservation ne dépend pas de cette décision. Avec l'API Responses, le stockage des réponses est
  désactivé.
- Neutre : la migration qui retire les tables supprime les conversations déjà enregistrées.

### Confirmation

- Test `Conversations_only_exist_within_their_sign_in_session`.
- Revue des migrations : aucune table de conversation.

## Pros and Cons of the Options

### Base PostgreSQL

- Positif : historique durable.
- Négatif : contraire à la demande ; des questions et des extraits de livres restent sur disque.

### Base PostgreSQL avec purge

- Positif : survit à un redémarrage.
- Négatif : la donnée est tout de même écrite, et la purge est un code de plus.

### Mémoire du serveur

- Positif : le plus simple qui répond à la demande.
- Négatif : lié à un seul processus.

### Navigateur seul

- Positif : aucun état sur le serveur.
- Négatif : chaque client doit gérer l'historique, et le serveur doit valider ce qu'il reçoit.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Perte d'une conversation utile en partie | Les passages cités restent retrouvables par une nouvelle question. |
| Mémoire qui grossit au cours d'une longue session | Usage d'un seul MJ ; tout est libéré à la fin de la session. |

## Rollback / Exit Strategy

L'enregistrement peut être réintroduit derrière les mêmes opérations de l'API, avec de nouvelles
tables. Les conversations antérieures ne sont pas récupérables. À réexaminer si un MJ demande à
retrouver ses échanges, ou si le parcours campagne a besoin de comptes rendus conservés.

## Affected Components

- API : conversations en mémoire, rattachées à la session.
- PostgreSQL : tables des conversations et des messages retirées.
- Interface web : l'historique n'est affiché que pendant la session.

## More Information

- L'instrumentation des agents désactive la capture des messages, arguments et résultats des
  outils. Les descriptions d'erreur des spans d'agent sont retirées avant export ; les journaux
  applicatifs restent distincts et peuvent contenir des détails d'exception ou, au niveau `Debug`,
  des requêtes issues des conversations. La destination OTLP peut être configurée par
  l'opérateur : sa rétention et son accès sont sous sa responsabilité. Voir le
  [README, Agent diagnostics](../../../README.md#agent-diagnostics).
- Proposé à partir de la demande du propriétaire du projet.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-31 par le propriétaire du projet.
