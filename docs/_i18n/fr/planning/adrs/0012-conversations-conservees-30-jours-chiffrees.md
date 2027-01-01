---
id: "0012"
title: "Conversations conservées 30 jours, chiffrées par utilisateur"
description: "Les conversations des MJ sont enregistrées et supprimées 30 jours après leur dernier échange ; leur contenu est chiffré pour chaque compte, à partir de son GUID et d'un trousseau de clés gardé hors de la base."
status: proposed
proposed_date: "2027-01-01"
deciders:
  - Propriétaire du projet
affected_components:
  - API des conversations
  - Base PostgreSQL
  - Docker Compose (volume des clés de l'application)
  - Interface web
effort: M
tags:
  - module-grimoire
  - architecture
  - donnees
  - confidentialite
asr_triggers:
  - kind: security
    evidence: "Demande du propriétaire du projet : conversations « stockées chiffrées sur la base de l'identifiant unique (GUID en base) de l'utilisateur »."
    note: "Les conversations montrent ce que le MJ prépare ; lues dans la base ou dans une copie de la base, elles doivent rester illisibles."
  - kind: maintainability
    evidence: "Demande du propriétaire du projet : conversations « conservées 30 jours »."
    note: "Des tables, une purge et un volume de clés à entretenir, là où l'ADR 0006 n'avait rien."
success_criteria:
  - metric: "Conversation relue après déconnexion, depuis une autre session du compte et après recréation du conteneur"
    target: "Identique"
    measurement_window: "À chaque build (déconnexion, autre session, redémarrage) ; à la recette pour la recréation du conteneur"
    source: "Tests de l'API et recette Compose"
  - metric: "Conversations dont le dernier échange date de plus de 30 jours"
    target: "Aucune renvoyée ; aucune en base une heure plus tard au plus"
    measurement_window: "À chaque build"
    source: "Tests avec une horloge réglable"
  - metric: "Titre, question ou réponse lisible en clair dans les tables des conversations"
    target: "Aucun"
    measurement_window: "À chaque build"
    source: "Test qui lit les lignes enregistrées"
  - metric: "Contenu d'un compte déchiffrable avec la protection d'un autre compte"
    target: "Aucun"
    measurement_window: "À chaque build"
    source: "Test de l'API"
related:
  - path: docs/planning/adrs/0006-conversations-limitees-a-la-session.md
    relation: informational
    note: "Le présent ADR la remplacera une fois accepté."
  - path: docs/planning/adrs/0002-protection-acces-comptes-locaux.md
    relation: influenced-by
    note: "Le compte, et non plus la session de connexion, porte les conversations."
  - path: docs/planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md
    relation: influences
    note: "Ajoute un volume, celui des clés, à ceux que l'hôte sauvegarde."
---

# Conversations conservées 30 jours, chiffrées par utilisateur

**Module :** [MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md). Le compte et son GUID
viennent de [MerlAIn Core](../../product/prd/merlain-core-prd.md).

> [!NOTE]
> Décision proposée, pas encore mise en œuvre : le code applique l'[ADR 0006](0006-conversations-limitees-a-la-session.md).

## Context

L'ADR 0006 garde les conversations en mémoire du serveur, le temps de la session de connexion, sans
jamais les enregistrer. Le propriétaire du projet revient sur ce choix :

> « J'aimerais aussi revenir en arrière sur la gestion des conversations : Elles doivent maintenant
> être conservées 30 jours, et stockées chiffrées sur la base de l'identifiant unique (GUID en base)
> de l'utilisateur. »
> — Propriétaire du projet, 2027-01-01

Chaque compte a déjà un GUID (`Account.Id`), enregistré en clair dans la base PostgreSQL. Ce GUID
n'est pas un secret. Une clé tirée de lui seul serait à portée de quiconque lit la base ou l'une de
ses copies, à côté des données qu'elle chiffre. Il faut donc un secret gardé hors de la base, et le
GUID pour séparer les comptes.

## Decision Drivers

- Retrouver ses conversations pendant 30 jours.
- Les rendre illisibles à qui n'a que la base ou une copie de la base.
- Une protection propre à chaque compte, fondée sur son GUID.
- Aucune cryptographie écrite à la main, et des exigences proportionnées à une application maison.

## Considered Options

1. **GUID seul** : chiffrement avec une clé tirée de `Account.Id`.
2. **Secret dans `.env`** : AES-GCM avec une clé dérivée (HKDF) de ce secret et du GUID.
3. **ASP.NET Core Data Protection** : un protecteur par compte, dont les « purposes » contiennent le
   GUID, et un trousseau de clés dans un volume à part.
4. **Chiffrement du disque par l'hôte**, sans chiffrement dans l'application.

## Decision Outcome

Option proposée : **3**. Elle répond à la demande sans code cryptographique propre au projet, et le
GUID entre dans la protection de chaque compte.

| Critère | 1. GUID seul | 2. Secret `.env` | 3. Data Protection | 4. Disque de l'hôte |
|---------|--------------|------------------|--------------------|---------------------|
| Illisible avec la base seule | Non | Oui | Oui | Non : une copie de la base est en clair |
| Propre à chaque compte, sur son GUID | Oui | Oui | Oui | Non |
| Cryptographie à écrire | Un peu | Un peu | Aucune | Aucune |
| À gérer par l'opérateur | Rien | Un secret à créer | Un volume à conserver | Selon l'hôte |

### Règles

- **Ce qui est enregistré.** Dans PostgreSQL, les conversations et leurs messages, rattachés au
  compte. Le titre (tiré de la première question), le texte des messages et la réponse complète,
  citations comprises, sont chiffrés. Restent en clair les identifiants, le rôle de chaque message
  et les dates, dont la liste et la purge ont besoin. Le texte extrait des livres reste en clair
  dans la même base : le chiffrement protège les conversations, pas les livres.
- **Chiffrement.** [Data Protection](https://learn.microsoft.com/aspnet/core/security/data-protection/introduction),
  avec les « purposes » `MerlAIn.Conversations` puis le GUID du compte : un texte protégé pour un
  compte ne se déchiffre pas avec le protecteur d'un autre. Le nom de l'application est fixé
  (`SetApplicationName`). Ce nom et ces « purposes » ne changent pas : les changer rendrait les
  données existantes illisibles.
- **Clés.** Le trousseau est enregistré dans un volume Compose nommé, jamais dans la base. Seul le
  conteneur de l'application monte ce volume, que son utilisateur `app` peut écrire. Sans volume,
  les clés disparaîtraient à la recréation du conteneur. Data Protection en crée une nouvelle tous
  les 90 jours par défaut et a besoin des anciennes pour déchiffrer : elles ne se suppriment pas.
  Les clés du volume ne sont pas elles-mêmes chiffrées
  ([documentation](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/default-settings)).
  Plusieurs instances de l'application devraient partager le même trousseau et le même nom. Les
  workers d'import et le service de recherche ne lisent pas les conversations et n'ont pas ce
  volume.
- **Durée.** Une conversation est conservée 30 jours après son dernier échange, ou après sa création
  si elle n'en a pas. Passé ce délai, elle n'est plus renvoyée et n'accepte plus de message (réponse
  404) ; une purge, au démarrage puis toutes les heures, la supprime avec ses messages. Une conversation reprise régulièrement dure donc plus
  de 30 jours.
- **Accès.** Les conversations appartiennent au compte : elles survivent à la déconnexion et au
  redémarrage, et se retrouvent sur chaque appareil où il se connecte. Un autre compte ne les voit
  pas (réponse 404). Une conversation devenue illisible (clés perdues) n'est plus listée ; l'ouvrir
  ou y écrire répond 404, sans erreur du serveur, et la purge la supprime à son terme.
- **Règles conservées de l'ADR 0006.** Le modèle ne reçoit de l'historique que les questions et les
  interprétations, pas les extraits. Avec l'API Responses, le stockage des réponses chez le
  fournisseur reste désactivé. Les requêtes de recherche tirées des questions ne sont journalisées
  qu'au niveau `Debug`, et la capture des messages dans les traces reste désactivée par défaut. Le
  chiffrement ne couvre ni les journaux ni les traces.
- **API.** Les mêmes opérations sous `/api/v1/threads`, avec le même contrat ; seules les
  descriptions qui parlent de la session changent.

### Consequences

- Positif : le MJ retrouve ses conversations pendant 30 jours, y compris après un redémarrage.
- Positif : la base, ou une copie de la base seule, ne révèle pas leur contenu.
- Négatif : aucune protection contre qui a accès à l'hôte, au volume des clés ou à l'application ;
  l'opérateur peut toujours lire les conversations.
- Négatif : un volume de plus à sauvegarder ([ADR 0004](0004-sauvegarde-a-la-charge-de-lhote.md)).
  Une base restaurée sans les clés rend les conversations illisibles ; une sauvegarde qui réunit la
  base et les clés n'est pas protégée ; les sauvegardes peuvent garder des conversations au-delà de
  30 jours.
- Négatif : Microsoft indique que Data Protection n'est pas d'abord prévue pour conserver
  indéfiniment des données confidentielles. La durée est ici bornée, sauf pour une conversation
  reprise régulièrement.
- Négatif : des tables, une migration et une purge à entretenir.
- Neutre : les conversations en mémoire au moment de la mise à jour sont perdues ; rien à migrer.

### Confirmation

À la livraison (FR-GRM-017 et ses critères AC-GRM-043 à AC-GRM-047 du
[PRD Grimoire](../../product/prd/merlain-grimoire-prd.md)) :

- tests de l'API : reprise après déconnexion, depuis une autre session et après redémarrage ;
  expiration et purge avec une horloge réglable ; aucune donnée en clair dans les lignes
  enregistrées ; échec du déchiffrement avec le GUID d'un autre compte ; clés perdues sans erreur
  500 ;
- recette Compose : la conversation reste lisible après la recréation du conteneur `app`.

## Pros and Cons of the Options

### GUID seul

- Positif : aucun secret à gérer.
- Négatif : le GUID est dans la base ; le chiffrement ne protège pas ce qu'il chiffre.

### Secret dans `.env`

- Positif : le même mécanisme que les autres secrets de l'installation.
- Négatif : du code de chiffrement à écrire et à faire évoluer (nonces, format, rotation).

### ASP.NET Core Data Protection

- Positif : chiffrement authentifié, dérivation par compte et renouvellement des clés fournis.
- Négatif : un volume à ne pas perdre.

### Chiffrement du disque par l'hôte

- Positif : aucun code.
- Négatif : la base reste en clair pour qui en obtient une copie, et rien ne sépare les comptes.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Perte du volume des clés | Seules les conversations deviennent illisibles, et elles expirent en 30 jours ; le volume est listé avec ceux à sauvegarder. |
| Questions et préparation du MJ conservées sur disque | Chiffrées, puis supprimées à leur terme. |

## Rollback / Exit Strategy

Revenir à l'ADR 0006 supprime les tables et le volume : les conversations enregistrées sont alors
perdues. Le contrat de l'API ne change pas.

## Affected Components

- API : conversations enregistrées, chiffrées et rattachées au compte ; purge périodique.
- PostgreSQL : tables des conversations et des messages.
- Docker Compose : volume des clés, monté dans le conteneur de l'application.
- Interface web : l'historique des 30 derniers jours reste disponible ; les mentions de la session
  changent.

## More Information

- À confirmer par le propriétaire : les 30 jours comptent-ils depuis le dernier échange (proposé)
  ou depuis la création ? La suppression d'une conversation à la demande n'est pas prévue ici.
- La conservation pendant 30 jours et le chiffrement fondé sur le GUID sont demandés par le
  propriétaire ; le reste est proposé.
- Rédigé avec l'assistance d'une IA ; en attente d'acceptation.
