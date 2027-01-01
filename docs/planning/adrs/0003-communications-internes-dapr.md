---
id: "0003"
title: "Communications internes : Dapr après le premier jalon"
description: "Dapr est la cible des appels entre services ; le premier jalon utilise HTTP direct."
status: accepted
proposed_date: "2026-12-29"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - Services applicatifs MerlAIn (appels internes)
  - Docker Compose
  - Fondations Compose et Dapr du parcours campagne
effort: M
tags:
  - module-core
  - architecture
  - dapr
asr_triggers:
  - kind: evolvability
    evidence: "PRD principal : la cible comporte des microservices polyglottes utilisant Dapr."
    note: "Les appels internes doivent pouvoir passer par Dapr sans réécriture métier."
  - kind: maintainability
    evidence: "AC-MVP-034 : le premier jalon fonctionne sans Dapr obligatoire."
    note: "Garder le premier jalon léger à exploiter."
success_criteria:
  - metric: "Conteneurs Dapr dans le fichier Compose du premier jalon"
    target: "Aucun"
    measurement_window: "Recette du premier jalon"
    source: "Revue du fichier Compose"
  - metric: "Appels entre services applicatifs passant par une interface interne"
    target: "100 %"
    measurement_window: "À chaque pull request qui ajoute un appel entre services"
    source: "Revue de code"
  - metric: "Passage d'un appel à l'invocation de service Dapr"
    target: "Sans modification du code métier"
    measurement_window: "Lors de l'introduction de Dapr"
    source: "Tests de contrat"
related:
  - path: docs/planning/adrs/0001-stockage-objet-s3.md
    relation: informational
    note: "Le stockage objet reste appelé en S3, hors Dapr."
  - path: docs/planning/adrs/0002-protection-acces-comptes-locaux.md
    relation: informational
    note: "Dapr ne gère ni l'authentification des utilisateurs ni le HTTPS de la tablette."
  - path: docs/planning/adrs/0010-worker-import-pub-sub-dapr.md
    relation: influenced-by
    note: "Amendé le 2027-01-01 : pub/sub pour l'import des livres, sidecars avant la recette du premier jalon, un sidecar par conteneur sous forme de service Compose."
  - path: docs/planning/adrs/0011-service-de-recherche-invocation-dapr.md
    relation: influenced-by
    note: "Accepté le 2027-01-01 : première invocation de service synchrone (le service de recherche), avec un client par service, une adresse réglable et des tests de contrat identiques avant et après."
---

# Communications internes : Dapr après le premier jalon

**Module :** [MerlAIn Core](../../product/prd/merlain-core-prd.md).

## Context

Le propriétaire du projet veut utiliser Dapr pour les communications internes à la solution. Le
PRD principal le prévoit, mais le PRD du premier jalon (chat sur le livre de règles) ne l'exige pas.

> « La cible comporte des microservices polyglottes utilisant Dapr ; les services applicatifs
> MerlAIn ne sont pas déployés à distance. »
> ([PRD principal](../../product/prd/merlain-prd-v0.1.md))
>
> « MCP remplace Dapr comme besoin immediat d'integration d'outils ; Dapr n'est pas un prerequis
> de ce MVP. » ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md))
>
> « Quand un profil local documente est lance, les deux parcours fonctionnent avec parseur, index
> et recuperation locaux sans Dapr ou service agent heberge obligatoire. »
> ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md), AC-MVP-034)
>
> « Run Dapr sidecars for the service-to-service request path; do not make Dapr itself a user
> authorization authority. »
> ([découverte d'architecture](../../architecture/first-campaign/discovery.md), relue mais non gelée)

Le chat sur le livre de règles est le
[premier jalon](../../decisions/rulebook-chat-first.md). Les fondations Dapr relèvent du
parcours campagne, qui vient ensuite. L'[issue #5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5),
qui les prévoyait à l'origine, couvre désormais le squelette du premier jalon, sans Dapr ; ces
fondations sont suivies dans l'[issue #28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28).

## Decision Drivers

- Garder la cible polyglotte Dapr du PRD principal.
- Livrer un premier jalon léger, testable depuis la tablette (LOC-05, AC-MVP-034).
- Ne pas devoir réécrire le code métier au moment d'introduire Dapr.
- Peu de composants à exploiter pour un opérateur auto-hébergé.

## Considered Options

1. **Dapr comme cible, introduit après le premier jalon** ; HTTP direct d'ici là.
2. **Dapr obligatoire dès le premier jalon**.
3. **Profil Compose Dapr optionnel** dès le premier jalon.
4. **Pas de Dapr** : HTTP direct durablement.

## Decision Outcome

Option retenue : **1**, choisie par le propriétaire du projet.

| Critère | 1. Plus tard | 2. Dès le jalon 1 | 3. Profil optionnel | 4. Jamais |
|---------|--------------|-------------------|---------------------|-----------|
| Respecte AC-MVP-034 sans amendement | Oui | Non | Oui | Oui |
| Conserve la cible du PRD principal | Oui | Oui | Oui | Non |
| Conteneurs ajoutés au jalon 1 | Aucun | Sidecars | Selon le profil | Aucun |
| Chemins d'appel à tester au jalon 1 | Un | Un | Deux | Un |
| Migration ultérieure | Oui | Non | Partielle | Aucune |

### Premier jalon

- Aucun composant Dapr dans le fichier Compose.
- Les appels entre services applicatifs passent par une interface interne (un client par service,
  adresse configurable), avec délais d'attente et échecs explicites. Le code métier ne connaît ni
  URL interne ni détail de transport.

### À l'introduction de Dapr

- Déclencheur : le démarrage des fondations du parcours campagne.
- Un sidecar par service applicatif (`network_mode: "service:<app>"`) et des identifiants de
  service stables ; invocation synchrone uniquement.
- Pas de pub/sub, d'acteurs ni d'événements sans consommateur asynchrone identifié.
- Dapr ne décide d'aucune autorisation ; aucun port Dapr publié sur l'hôte.
- La base de données, la recherche et le stockage objet (ADR 0001) sont appelés avec leurs
  protocoles natifs.

```mermaid
flowchart LR
    subgraph J1[Premier jalon]
        A1[Service A] -->|HTTP direct| B1[Service B]
    end
    subgraph CIBLE[Après le premier jalon]
        A2[Service A] --> SA[Sidecar Dapr]
        SA --> SB[Sidecar Dapr]
        SB --> B2[Service B]
    end
```

### Chiffrement des échanges entre services

Règle acceptée par le propriétaire du projet, avec ou sans Dapr :

- **Sur un seul hôte Docker Compose**, les échanges entre conteneurs peuvent rester en clair (HTTP,
  gRPC, protocoles natifs) sur le réseau privé Compose. Aucun port interne n'est publié sur l'hôte
  et le mTLS de Dapr n'est pas requis.
- **Dès qu'une liaison entre services sort de cet hôte**, elle passe par TLS ou un tunnel.
- Le tronçon entre le reverse proxy et l'application suit
  l'[ADR 0002](0002-protection-acces-comptes-locaux.md).

Avec Dapr réparti sur plusieurs machines sans tunnel, le TLS exigé passe par le
[mTLS avec le service Sentry](https://docs.dapr.io/operations/security/mtls/). Hors de cette règle,
à décider à l'introduction : en auto-hébergé, le validateur par défaut de Sentry accepte tout
appelant ; un validateur de jetons `jwks` serait à ajouter.

### Consequences

- Positif : le premier jalon reste léger et le PRD livre de règles n'est pas modifié sur ce point.
- Positif : la cible polyglotte est écrite, avec un déclencheur.
- Positif : sur un seul hôte, aucun certificat interne à gérer.
- Négatif : une bascule reste à faire (sidecars, identifiants, configuration, tests).
- Négatif : d'ici là, délais, reprises et identité entre services sont à la charge de l'application.
- Négatif : une interface interne mal tenue laisserait le code se coupler à HTTP.
- Négatif : à l'introduction, plus de conteneurs, de versions à épingler et de notions à apprendre.
- Négatif : le **mTLS n'est pas actif par défaut** en mode auto-hébergé ; il
  [demande le service Sentry et des certificats](https://docs.dapr.io/operations/security/mtls/).
- Négatif : en clair, la protection repose sur l'hôte et sur l'intégrité de tous les conteneurs
  du réseau.

### Confirmation

- Revue du fichier Compose du premier jalon : aucun composant Dapr.
- Revue de code : aucun appel entre services hors de l'interface interne.
- À l'introduction : tests de contrat identiques avant et après la bascule.

## Pros and Cons of the Options

### Dapr comme cible, introduit plus tard

- Positif : compatible avec le jalon 1 tel qu'il est décrit.
- Négatif : bascule différée.

### Dapr obligatoire dès le premier jalon

- Positif : un seul modèle d'appel dès le départ.
- Négatif : conteneurs et apprentissage pour très peu d'appels ; AC-MVP-034 à amender.

### Profil Compose optionnel

- Positif : permet d'essayer Dapr sans le rendre obligatoire.
- Négatif : deux chemins d'appel à maintenir et à tester.

### Pas de Dapr

- Positif : le moins de composants.
- Négatif : abandonne la cible du PRD principal et le souhait du propriétaire.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| La bascule n'a jamais lieu ou coûte trop cher | Déclencheur lié aux fondations du parcours campagne ; interface interne dès le jalon 1. |
| Un besoin d'import résilient pousse vers Dapr Workflow dès le jalon 1 | L'ADR des imports ne le suppose pas ; le retenir oblige à réviser cette décision. |
| Un conteneur compromis intercepte le trafic en clair du réseau partagé | Risque accepté pour un usage local sur un seul hôte ; aucun durcissement supplémentaire. |

## Rollback / Exit Strategy

Avant la bascule, il suffit de ne pas introduire Dapr. Après, l'interface interne permet de revenir
à HTTP direct en remplaçant l'adaptateur et en retirant les sidecars du fichier Compose.

## Affected Components

- Services applicatifs : interface interne pour les appels entre services.
- Docker Compose : aucun changement Dapr au premier jalon ; sidecars ensuite.
- Fondations du parcours campagne : introduction de Dapr.

## More Information

- [Dapr auto-hébergé avec Docker](https://docs.dapr.io/operations/hosting/self-hosted/self-hosted-with-docker/).
- [Dapr Workflow](https://docs.dapr.io/developing-applications/building-blocks/workflow/workflow-overview/),
  à évaluer après le premier jalon.
- Dapr est sous licence Apache-2.0 ; version v1.19.3 relevée le 2026-12-29.
- Amendé le 2027-01-01 par l'[ADR 0010](0010-worker-import-pub-sub-dapr.md) (import des livres dans
  un worker séparé, par pub/sub Dapr) : le pub/sub est permis pour ce consommateur asynchrone, les
  sidecars arrivent avant la recette du premier jalon, et chaque conteneur applicatif a son sidecar,
  service Compose joint par son nom. Le texte de la décision ci-dessus n'est pas modifié ; sur ces
  points, l'ADR 0010 fait foi.
- Mis en œuvre pour la première fois le 2027-01-01 par l'[ADR 0011](0011-service-de-recherche-invocation-dapr.md)
  (service de recherche séparé, appelé par invocation de service Dapr ; accepté le 2027-01-01) : un client par
  service, une adresse réglable, des tests de contrat identiques avant et après, et toujours aucun
  port Dapr publié. Le texte de la décision ci-dessus n'est pas modifié.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-30 par le propriétaire du projet.
