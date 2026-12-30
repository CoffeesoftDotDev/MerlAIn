---
id: "0002"
title: "Protection de l'accès au premier jalon"
description: "Compte local avec session serveur ; HTTPS assuré par le reverse proxy de l'opérateur."
status: accepted
proposed_date: "2026-12-29"
accepted_date: "2026-12-30"
deciders:
  - Propriétaire du projet
affected_components:
  - Application web (point d'entrée)
  - Identité et sessions
  - Docker Compose
  - Commandes d'administration
  - PRD livre de règles (CON-MVP-004, NFR-MVP-001)
effort: M
tags:
  - authentification
  - securite
asr_triggers:
  - kind: security
    evidence: "Point E1 de l'addendum : l'accès réseau est désormais requis."
    note: "L'application n'est plus limitée à la machine hôte."
  - kind: evolvability
    evidence: "LAT-01 : cinq ou six utilisateurs simultanés après le premier jalon."
    note: "Le modèle d'identité doit accueillir d'autres comptes et OIDC."
success_criteria:
  - metric: "Requêtes sans session sur les ressources protégées"
    target: "100 % refusées"
    measurement_window: "À chaque pull request"
    source: "Tests d'intégration du projet"
  - metric: "Connexion puis consultation d'une page source depuis la tablette en HTTPS"
    target: "Réussie sans avertissement de certificat"
    measurement_window: "Recette du premier jalon"
    source: "Essai manuel"
  - metric: "Ports publiés par le fichier Compose fourni"
    target: "Un seul point d'entrée, lié à 127.0.0.1 par défaut"
    measurement_window: "À chaque changement du fichier Compose"
    source: "Revue du fichier Compose"
related:
  - path: docs/planning/adrs/0001-stockage-objet-s3.md
    relation: influenced-by
    note: "Les fichiers stockés ne sont servis qu'après authentification."
  - path: docs/planning/adrs/0003-communications-internes-dapr.md
    relation: informational
    note: "Dapr ne gère ni l'authentification des utilisateurs ni le HTTPS de la tablette."
---

# Protection de l'accès au premier jalon

## Context

Le premier jalon est utilisé depuis une tablette, donc par le réseau, alors que le PRD décrivait un
profil sans authentification limité à la machine hôte.

> « Le premier jalon doit être utilisable depuis une tablette, alors que le profil initial du PRD
> est local, limité à la machine hôte, sans authentification ni déploiement distant. L'accès réseau
> est désormais requis (point C4 de la reprise). »
> ([addendum](../../product/prd/merlain-rulebook-mvp-requirements-addendum.md), E1)
>
> « Profil initial mono-utilisateur sans authentification applicative, strictement limite a une
> machine locale de confiance ; aucun acces externe UI/API/MCP/medias par defaut. Pas d'isolation
> entre utilisateurs locaux »
> ([PRD livre de règles](../../product/prd/merlain-rulebook-mvp-prd.md), NFR-MVP-001)
>
> « The first slice supports local username/email and password or configured OIDC login
> (FR-CORE-002); it remains usable manually without optional AI (FR-CORE-029). »
> ([politiques acceptées](../../decisions/first-campaign-policies.md))
>
> « use a deliberate, one-time setup action; first login, matching email, or OIDC claim never grants
> administrator rights. » ([politiques acceptées](../../decisions/first-campaign-policies.md))

La [découverte d'architecture](../../architecture/first-campaign/discovery.md), relue mais non gelée,
propose déjà un cookie de session `HttpOnly`, `Secure` et `SameSite`, sans jeton dans le stockage du
navigateur.

## Decision Drivers

- Protéger les livres et les données dès qu'un accès réseau existe.
- Aucun service d'identité externe obligatoire (LOC-03, LOC-06).
- Préparer le multi-utilisateur et OIDC sans les construire maintenant.
- Peu de composants à exploiter (LOC-05).

## Considered Options

Méthode d'authentification :

1. **Compte local** (identifiant et mot de passe).
2. **Code d'accès partagé**, comme le suggère le plan UX.
3. **Authentification déléguée** au reverse proxy ou à un fournisseur OIDC externe uniquement.

Transport :

1. **HTTPS par le reverse proxy de l'opérateur**.
2. **Caddy fourni** dans Docker Compose.
3. **HTTP simple** sur le réseau local.

## Decision Outcome

Options retenues par le propriétaire du projet : **compte local** et **HTTPS par le reverse proxy
de l'opérateur**.

| Authentification | Compte local | Code partagé | Déléguée seule |
|------------------|--------------|--------------|----------------|
| Conforme aux politiques acceptées | Oui | Non | Partiellement |
| Sans service externe | Oui | Oui | Non |
| Évolue vers plusieurs comptes | Oui | Non | Oui |
| Code de sécurité à maintenir | Important | Faible | Faible |

| Transport | Proxy de l'opérateur | Caddy fourni | HTTP simple |
|-----------|----------------------|--------------|-------------|
| Chiffrement sur le réseau | Jusqu'au proxy, à configurer | Oui, à faire approuver par la tablette | Non |
| Composants ajoutés par le projet | Aucun | Un | Aucun |
| Fonctionne dès `docker compose up` depuis la tablette | Non | Presque | Oui, sans protection |

### Règles de la solution

- Premier jalon : **un seul compte**, sans inscription libre, invitations ni OIDC.
- Premier administrateur créé par une action de configuration unique ; récupération par la
  commande `--admin-reset` des politiques acceptées, sans SMTP.
- Mots de passe hachés avec le `PasswordHasher` intégré à ASP.NET Core (PBKDF2-HMAC-SHA512), réglé
  à 220 000 itérations selon les
  [recommandations OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html).
- Session opaque conservée côté serveur ; cookie `HttpOnly`, `Secure`, `SameSite=Lax` ; contrôle de
  l'origine pour les requêtes qui modifient, sans jeton CSRF ; aucune modification par `GET` ;
  révocation immédiate ; limitation des tentatives de connexion.
- Identité modélisée par couple (fournisseur, sujet) pour ajouter OIDC sans migration destructrice.
- Au plus un port publié, lié à `127.0.0.1` par défaut et configurable si le proxy est sur une
  autre machine. Origine publique et proxys de confiance déclarés explicitement ; les en-têtes
  `X-Forwarded-*` d'une autre source sont ignorés.
- HTTPS s'arrête au reverse proxy. S'il est sur une autre machine, le tronçon jusqu'à l'application
  est chiffré (TLS ou tunnel) ou, à défaut, sur un réseau de confiance accepté par l'opérateur, avec
  le port filtré pour le seul proxy. Le détail selon l'emplacement du proxy ira dans le guide
  d'installation.
- Connexion refusée sans HTTPS, sauf en développement sur `localhost`.

```mermaid
sequenceDiagram
    participant T as Tablette
    participant P as Reverse proxy
    participant A as Application
    T->>P: HTTPS, identifiant et mot de passe
    P->>A: Requête relayée en HTTP
    A->>A: Vérifie le mot de passe, crée la session
    A-->>T: Cookie de session HttpOnly et Secure
    T->>P: Requêtes avec cookie
    P->>A: Requête relayée
    A-->>T: Contenu autorisé
```

### Consequences

- Positif : l'accès réseau est protégé sans service d'identité externe.
- Positif : le multi-utilisateur et OIDC pourront s'ajouter sur le même modèle.
- Négatif : **pas de HTTPS prêt à l'emploi**. L'opérateur doit fournir un proxy et un certificat
  que la tablette accepte.
- Négatif : le proxy et l'application doivent être configurés de façon cohérente.
- Négatif : le projet maintient du code sensible (comptes, sessions, contrôle d'origine).
- Négatif : PBKDF2 résiste moins qu'Argon2id aux attaques par GPU ; en échange, aucune bibliothèque
  tierce.
- Négatif : sans jeton CSRF, la protection repose sur `SameSite=Lax` et le contrôle d'origine.
- Négatif : le PRD livre de règles doit être amendé (CON-MVP-004, NFR-MVP-001).

### Confirmation

- Tests d'intégration : accès refusé sans session, révocation, refus d'une requête d'une autre
  origine, limitation des tentatives, refus de la connexion en HTTP hors `localhost`.
- Pas de revue de sécurité dédiée : la revue des pull requests suffit.

## Pros and Cons of the Options

### Compte local

- Positif : conforme aux politiques déjà acceptées, autonome.
- Négatif : code de sécurité à écrire et à tenir à jour.

### Code d'accès partagé

- Positif : très rapide à mettre en place.
- Négatif : pas d'identité, révocation grossière, à remplacer au passage multi-utilisateur.

### Authentification déléguée seule

- Positif : aucune gestion de mot de passe dans MerlAIn.
- Négatif : impose un proxy d'authentification ou un fournisseur d'identité à chaque opérateur.

### HTTPS par le proxy de l'opérateur

- Positif : s'intègre aux installations existantes, aucun certificat géré par le projet.
- Négatif : travail de configuration pour l'opérateur.

### Caddy fourni

- Positif : HTTPS dès le démarrage, y compris pour un opérateur sans proxy.
- Négatif : un composant de plus, et l'autorité de certification locale reste à installer sur la tablette.

La session d'architecture avait recommandé cette option ; le propriétaire a préféré utiliser son
propre proxy.

### HTTP simple

- Positif : aucune configuration.
- Négatif : mot de passe et cookie lisibles sur le réseau ; les cookies `Secure` ne fonctionnent pas.

## Risks and Mitigations

| Risque | Atténuation |
|--------|-------------|
| Application exposée sans HTTPS | Écoute sur `127.0.0.1` par défaut, connexion refusée en HTTP, guide d'installation du proxy. |
| Usurpation des en-têtes du proxy | Liste explicite des proxys de confiance. |
| Mot de passe et cookie lisibles entre un proxy distant et l'application | TLS ou tunnel sur ce tronçon ; à défaut, réseau de confiance et port filtré pour le seul proxy. |
| Mot de passe deviné | Limitation des tentatives et mot de passe de longueur minimale. |
| Défaut dans le code d'authentification | Composants intégrés d'ASP.NET Core, tests et revue des pull requests. |

## Rollback / Exit Strategy

OIDC ou une authentification déléguée peuvent être ajoutés à côté du compte local, puis le
remplacer, grâce au modèle (fournisseur, sujet). Caddy peut être ajouté comme profil Compose
optionnel sans changer l'application.

## Affected Components

- Application web : point d'entrée unique, contrôle d'origine.
- Identité et sessions : compte, mots de passe, sessions.
- Docker Compose : port publié et configuration de l'origine publique.
- Commandes d'administration : configuration initiale et `--admin-reset`.
- PRD livre de règles : CON-MVP-004 et NFR-MVP-001 à amender.

## More Information

- Les communications entre services internes relèvent de l'ADR 0003 ; elles ne chiffrent pas le
  trajet entre la tablette et l'application.
- Le découpage en services (identité séparée ou non) n'est pas décidé ici.
- Rédigé avec l'assistance d'une IA ; accepté le 2026-12-30 par le propriétaire du projet.
