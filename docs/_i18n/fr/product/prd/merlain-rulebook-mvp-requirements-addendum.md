---
title: "MerlAIn - Addendum d'exigences : premier jalon mono-utilisateur"
description: Exigences exprimées le 2026-12-29, en complément du PRD livre de règles. Historique, remplacé par les PRD Grimoire et Core.
module: grimoire
status: superseded
superseded_by: [merlain-grimoire, merlain-core-module]
version: 0.5.7
parent_prd: merlain-rulebook-mvp
created_date: 2026-12-29
review_status: pending
approval_status: not-approved
---

# Addendum : exigences du premier jalon (historique)

> [!IMPORTANT]
> **Historique (2026-12-31).** Ces exigences sont reprises dans le
> [PRD Grimoire](merlain-grimoire-prd.md) et, pour le socle, dans le
> [PRD Core](merlain-core-prd.md). Le document est conservé tel quel pour la traçabilité.

<!-- -->

> [!NOTE]
> Brouillon non approuvé. Il consigne les exigences exprimées par le propriétaire du produit
> le 2026-12-29, en complément du [PRD livre de règles](merlain-rulebook-mvp-prd.md) (alors v0.2.1)
> et du [document de reprise](../../handoff.md). Il ne les réécrit pas et ne fixe aucun choix
> technique au-delà de ceux exprimés par le propriétaire. Les écarts avec ces documents sont
> listés en section 4 ; sur les points signalés en tête du PRD, les décisions de cet addendum
> prévalent pour le premier jalon.

## 1. Périmètre

Le premier jalon est **mono-utilisateur**. Il comprend l'exécution locale et une **version
déployée** sur un serveur du réseau local, testable depuis une tablette. **Docker Compose**
sert dès le développement, puis à qui veut simplifier son déploiement. La cible d'essai du
propriétaire (un conteneur LXC de son serveur personnel) relève de sa propre configuration et
n'ajoute aucune exigence au projet. L'accès de plusieurs utilisateurs (joueurs) vient après.

La section 2 concerne ce jalon. La section 3 décrit la cible suivante : elle n'est pas à
construire maintenant, mais la conception ne doit pas l'empêcher. Le jalon se construit dans cet
ordre : l'agent sur un texte synthétique, puis le vrai livre, puis l'interface web
(E8). DevUI n'est plus demandé depuis le 2026-12-30 ; Microsoft Agent Framework reste. Les
campagnes et leurs entités n'en font pas partie (E12). Le rapprochement avec les priorités
P1/P2 du PRD reste à faire.

## 2. Exigences du premier jalon

### Déploiement et dépendances

| Id | Exigence |
| --- | --- |
| LOC-01 | Exécution dans un environnement Docker local, sur processeur x64 (Intel ou AMD), sans lier le déploiement à une plateforme d'hébergement particulière. |
| LOC-02 | Des services auto-hébergés sur une autre machine du réseau local peuvent être des dépendances obligatoires. |
| LOC-03 | Seule dépendance cloud autorisée : les fournisseurs de modèles LLM et d'embeddings. Le propriétaire du produit n'impose pas de limite aux données de livres qui leur sont transmises ; le défaut du PRD (pas de PDF complet envoyé à l'agent, NFR-MVP-006) n'a pas été rediscuté. |
| LOC-04 | Sans fournisseur de modèles, la consultation des PDF de règles, la recherche plein texte et les fonctions sans IA générative restent utilisables ; la consultation des campagnes et des entités le sera aussi quand elle existera (E12). La recherche sémantique relève de LOC-12. |
| LOC-05 | Limiter les dépendances au nécessaire et préférer l'open source quand il couvre davantage de fonctions requises. |
| LOC-06 | La solution reste utilisable par d'autres : auto-hébergeable et neutre vis-à-vis des fournisseurs, comme le retient déjà la [reprise](../../handoff.md). |
| LOC-18 | L'application s'exécute en plusieurs conteneurs décrits avec Docker Compose, utilisé dès le développement puis proposé à qui veut simplifier son déploiement. Le jalon comprend une instance déployée sur un serveur du réseau local, utilisable depuis une tablette. |

### Stockage

| Id | Exigence |
| --- | --- |
| LOC-07 | Stockage objet compatible S3 et auto-hébergé pour les PDF originaux et les images extraites ou générées. Il doit aussi pouvoir recevoir des fichiers audio (musiques d'ambiance, effets sonores), la fonction audio restant reportée par le PRD. |
| LOC-08 | Le déploiement standard fournit une option S3 locale et accepte un service S3 existant, sans dépendance exclusive à un produit. |

### Import et OCR

| Id | Exigence |
| --- | --- |
| LOC-09 | OCR automatique quand il est nécessaire, avec possibilité de le forcer. L'import et l'OCR d'un PDF scanné fonctionnent en local, sans fournisseur de modèles. |
| LOC-10 | Traitement en arrière-plan avec suivi de progression. Après un redémarrage, il reprend automatiquement au plus près des pages déjà traitées. |
| LOC-11 | En cas d'échec partiel, les pages réussies sont disponibles, y compris à la recherche ; le livre est signalé comme partiel et les erreurs sont signalées. |
| LOC-19 | Au premier jalon, un livre importé devient interrogeable sans relecture ni approbation du Markdown (E5). |
| LOC-12 | Si le fournisseur d'embeddings est indisponible, la recherche plein texte suffit ; la recherche sémantique (et plus tard la recherche visuelle) peut être indisponible. La reprise de l'indexation sémantique est déclenchée manuellement. |

### Recherche et citations

| Id | Exigence |
| --- | --- |
| LOC-13 | Recherche plein texte, sémantique et hybride sur le texte. La recherche sur les images vient après le premier jalon (LOC-15). |
| LOC-14 | Recherche entre le français et l'anglais, dans les deux sens. |
| LOC-15 | Retrouver le texte contenu dans des images ou des PDF scannés. **Après le premier jalon** : retrouver une image par sa description visuelle, chercher des images similaires, et indexer pour cela les illustrations extraites une à une et les pages entières. |
| LOC-16 | Toute réponse appuyée sur un livre indique sa page source dans le PDF. Si plusieurs pages sont utilisées, toutes sont indiquées ; celle du passage le plus pertinent s'ouvre d'abord et les autres restent accessibles. |
| LOC-17 | Si aucun passage n'est suffisamment pertinent, l'application indique qu'aucune réponse fiable n'a été trouvée. |

## 3. Cible après le premier jalon

| Id | Exigence |
| --- | --- |
| LAT-01 | Cinq ou six utilisateurs simultanés au maximum dans un premier temps. |
| LAT-02 | Les livres sont des ressources communes, lisibles en entier par tous les utilisateurs connectés. Les ressources propres à une campagne (assets) restent liées à celle-ci. |
| LAT-03 | Les administrateurs de l'installation et les MJ peuvent importer un livre sans l'associer à une campagne. |
| LAT-04 | Un livre peut être associé à plusieurs campagnes. Les MJ de la campagne et les administrateurs peuvent l'associer ou le retirer ; un administrateur non membre n'obtient aucun autre accès à la campagne. |
| LAT-05 | Dans une campagne, la recherche est limitée aux livres qui lui sont associés. |
| LAT-06 | Un administrateur n'a pas d'accès automatique aux notes privées, aux scènes ou aux autres contenus d'une campagne. |
| LAT-07 | Les MJ sont des joueurs. Celui qui crée une campagne en devient MJ et d'autres peuvent être promus : une campagne active a un ou plusieurs MJ. Si le dernier part, elle est archivée, selon les [politiques de campagne acceptées](../../decisions/first-campaign-policies.md). |
| LAT-08 | Le texte OCR peut être corrigé à la main, et la correction survit à une réindexation. |

## 4. Écarts et points à trancher

| Id | Écart constaté | Source comparée | À trancher |
| --- | --- | --- | --- |
| E1 | Le premier jalon doit être utilisable depuis une tablette, alors que le profil initial du PRD v0.2.1 était local, limité à la machine hôte, sans authentification ni déploiement distant. L'accès réseau est désormais requis (point C4 de la reprise). | PRD CON-MVP-004 et NFR-MVP-001 ; reprise (C4) | L'[ADR 0002](../../planning/adrs/0002-protection-acces-comptes-locaux.md) (accepté le 2026-12-30) retient un compte local et le HTTPS par le reverse proxy de l'opérateur. PRD amendé en v0.3.0 le 2026-12-30 ; les services internes restent non publics (NFR-MVP-002). |
| E2 | Des services du réseau local peuvent être obligatoires, alors que le PRD décrit une installation locale stricte. | PRD CON-MVP-003 (et NFR-MVP-001 v0.2.1) | Reste à préciser quels services peuvent être distants. Protection tranchée par l'[ADR 0003](../../planning/adrs/0003-communications-internes-dapr.md) (accepté le 2026-12-30) : clair accepté sur un seul hôte Docker Compose, TLS ou tunnel au-delà. Le PRD reste à amender. |
| E3 | Après un échec OCR partiel, les pages réussies doivent être disponibles ; le PRD bloque l'activation de la révision. | PRD AC-MVP-005 | Tranché le 2026-12-29 : les pages réussies sont cherchables et le livre est signalé comme partiel (LOC-11). Le PRD est à amender. |
| E4 | La bibliothèque est commune ; le PRD crée des documents privés. | PRD FR-MVP-001 | À reformuler pour le multi-utilisateur. |
| E5 | Le PRD prévoit la relecture, la correction et l'approbation du Markdown avant activation ; la correction manuelle durable du texte OCR n'est demandée que plus tard. | PRD FR-MVP-002, FR-MVP-003 et AC-MVP-006 | Tranché le 2026-12-29 : pas au premier jalon (LOC-19). Le PRD est à amender. |
| E6 | La recherche d'images, la recherche français-anglais, le stockage S3, la reprise d'un import après redémarrage et la recherche plein texte sans fournisseur ne sont pas exigés par le PRD. | PRD section 6 | Les intégrer au PRD ou les garder dans cet addendum ? |
| E7 | Le PRD recommande des embeddings locaux ; un fournisseur cloud est autorisé. | PRD section 3 | Tranché le 2026-12-29 : embeddings locaux par défaut. Le modèle reste à choisir. |
| E8 | Le premier jalon technique du PRD utilise DevUI, publié sur loopback seulement, et un corpus Markdown synthétique ; la section 2 inclut l'import PDF, l'OCR et l'usage depuis une tablette, qui demande donc une interface web. | PRD sections 1 et 8 ; [décision « chat d'abord »](../../decisions/rulebook-chat-first.md) | Tranché le 2026-12-29 : OCR inclus, recherche d'images reportée ; agent sur texte synthétique, puis vrai livre, puis interface web. Le 2026-12-30, DevUI est retiré des exigences : l'agent se teste en console, sans vue de développement. |
| E9 | Le premier livre a du texte sélectionnable : il ne permet pas à lui seul de tester l'OCR. | Reprise | Prévoir un document scanné de test. |
| E10 | Une bibliothèque commune rend un exemplaire importé lisible par les autres utilisateurs, alors que la reprise prévoit que chacun importe le sien. | Reprise ; PRD NFR-MVP-006 | Droits à vérifier avant le multi-utilisateur (ceci n'est pas un avis juridique). |
| E11 | Le PRD retient l'API Responses d'un endpoint Microsoft Foundry ; la solution doit rester neutre vis-à-vis des fournisseurs. | PRD CON-MVP-006 ; reprise (Foundry proposé comme premier profil configurable) | Tranché le 2026-12-29 : le LLM distant est configurable ; Foundry n'est qu'un profil possible. |
| E12 | LOC-04 cite la consultation des campagnes et des entités, alors que le premier jalon est le chat sur le livre de règles et que le cockpit vient après. | [décision « chat d'abord »](../../decisions/rulebook-chat-first.md) | Tranché le 2026-12-29 : ni campagnes ni entités au premier jalon ; LOC-04 les couvre quand elles existeront. La fiche de créature tirée du livre (« gobelin »), décidée pour ce jalon, n'est pas concernée. |

La gestion des doublons (AC-MVP-003) et la conservation de la révision précédente
(AC-MVP-011) n'ont pas été rediscutées ; le PRD reste la référence sur ces points.

## 5. Décisions d'architecture

Les ADR 0001 à 0005 sont **acceptés** depuis le 2026-12-30, les ADR 0006 à 0008 depuis le
2026-12-31.

| Sujet | Intitulé | ADR | État | Nécessaire avant |
| --- | --- | --- | --- | --- |
| 1 | Stockage et recherche documentaire pour le RAG | — | PostgreSQL + Meilisearch (candidat prioritaire du prototype) à comparer à PostgreSQL + pgvector | Le code définitif |
| 2 | Modèles et embeddings | — | Choisi : embeddings locaux par défaut, LLM distant configurable ; les modèles restent à choisir | Le prototype |
| 3 | Imports résilients et OCR | [0008](../../planning/adrs/0008-import-pdf-et-decoupage-par-titres.md) (extraction, OCR, découpage) | Extraction, OCR et découpage acceptés. Besoins cadrés, OCR inclus au premier jalon. Choisi le 2026-12-30 : bibliothèques .NET (PdfPig pour le texte, PDFtoImage pour rendre les pages scannées, TesseractOCR pour l'OCR), Docling en repli si les essais sur le vrai livre ou sur le document scanné de test échouent. À la réalisation (2026-12-31), l'OCR appelle l'outil en ligne de commande Tesseract installé dans l'image de l'application, à la place du paquet TesseractOCR. Le suivi des tâches dans PostgreSQL reste une piste ; sans Dapr au premier jalon (ADR 0003) | Le code d'import |
| 4 | Stockage S3 | [0001](../../planning/adrs/0001-stockage-objet-s3.md) | Accepté : API S3 configurable, Garage fourni par défaut | Le premier Docker Compose qui embarque le stockage objet |
| 5 | Authentification | [0002](../../planning/adrs/0002-protection-acces-comptes-locaux.md) | Accepté : compte local, HTTPS par le reverse proxy de l'opérateur | Tout accès réseau, dont la tablette au premier jalon |
| 6 | Langage, interface, agent et MCP | [0007](../../planning/adrs/0007-retrieval-agentique-multi-intention.md) (retrieval par l'agent) | Choisi le 2026-12-29 : .NET pour l'agent et le backend, React et Vite pour l'interface ; le PRD demande Agent Framework et MCP. Découpage de la question en intentions : accepté | Le code applicatif |
| 7 | Déploiement, secrets et sauvegarde | [0004](../../planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md) (sauvegarde) | Sauvegarde acceptée : à la charge de l'hôte, sans outil ni procédure ; méthodologie à traiter plus tard, hors jalon 1 ([#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)). Déploiement : Docker Compose demandé (LOC-18) ; gestion des secrets sans ADR | L'import de données réelles et le déploiement du premier jalon |
| 8 | Communications internes | [0003](../../planning/adrs/0003-communications-internes-dapr.md) | Accepté : Dapr comme cible, introduit après le premier jalon | Les fondations du parcours campagne |
| 9 | API et clients (web, CLI, MCP) | [0005](../../planning/adrs/0005-api-first.md) | Accepté : toute capacité est une opération de l'API HTTP, décrite par un contrat OpenAPI | Une CLI ou un MCP ciblé |
| 10 | Conservation des conversations | [0006](../../planning/adrs/0006-conversations-limitees-a-la-session.md) | Remplacé le 2027-01-01 par [0012](../../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md) (accepté) : 30 jours, chiffrées par utilisateur. Pas encore mis en œuvre : en mémoire, le temps de la session de connexion | — |

Redis (cache et publication/abonnement) reste une piste : sans lui, les imports et leur suivi
continueraient en mode dégradé, sans cache ni notifications en temps réel. GraphRAG n'a pas
été évalué.

Comparaison prévue pour le sujet 1 : les mêmes requêtes sur les deux options, avec les passages et
pages attendus du livre de test, puis une revue manuelle. Elle couvre le plein texte et la
recherche par intention dans le chat ; la recherche par image est reportée. La pondération
hybride sera fixée par ces essais. En cas d'écart, la qualité de recherche et les fonctions
priment, même au prix d'un service de plus. Le livre de test reste hors du dépôt. L'essai initial se fait sans
campagne ; le filtrage par campagne vient ensuite. Une interface permettant de parcourir
facilement le contenu serait appréciée. **Aucun essai n'a été exécuté.**

## 6. Constat sur le stockage S3 (2026-12-29)

- Le dépôt communautaire [`minio/minio`](https://github.com/minio/minio) est archivé ; sa
  dernière version publiée est `RELEASE.2025-10-15T17-29-55Z`.
- MinIO AIStor reste auto-hébergeable, avec un fichier de licence. Sa
  [licence Free](https://www.min.io/legal/aistor-free-agreement) (datée du 2026-11-14, versions
  11.x et suivantes) limite l'usage au développement et au test non commercial, sur un seul
  nœud de 10 Tio au plus, et interdit la production, la redistribution et la connexion à un
  logiciel tiers.
- L'[ADR 0001](../../planning/adrs/0001-stockage-objet-s3.md) (accepté) ne fournit aucun des
  deux : **Garage** est l'option S3 par défaut. Un service existant reste branchable par l'API
  S3, sous réserve de sa version et de la licence de l'opérateur. Ceci n'est pas un avis
  juridique.

Préparé avec l'assistance d'une IA à partir des déclarations du propriétaire du produit ; à
relire avant approbation.
