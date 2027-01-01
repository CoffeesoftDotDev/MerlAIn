<!-- markdownlint-disable-file -->
# UX Artifact: Cockpit et chat règles

**Module :** le chat règles relève de
[MerlAIn Grimoire](../../product/prd/merlain-grimoire-prd.md) ; le cockpit, de modules envisagés.

> [!NOTE]
> Copié le 2026-12-29 depuis une session UX : structure proposée, rien n'est implémenté. La
> maquette a changé depuis (version P20) ; voir les
> [notes de la maquette](../grimoire-tablet-mock.md) et le
> [document de reprise](../../handoff.md). Depuis le 2026-12-29, le premier jalon ne demande
> ni relecture ni approbation de la structure avant d'activer un livre, et n'a pas de
> campagnes ([addendum, E5 et E12](../../product/prd/merlain-rulebook-mvp-requirements-addendum.md#4-écarts-et-points-à-trancher)).

## Artifact Context

* Project: grimoire
* Subject: Cockpit et chat règles
* Mode: sketch-structure
* Status: partial (le livre, les rubriques des fiches, les choix du plan et les usages observés manquent)
* Sources:
  * S1 : demande de l'utilisateur et précision sur l'ordre (chat règles d'abord, cockpit ensuite), relayées par la coordination.
  * S2 : [Besoins de consultation du livre](rulebook-consultation-needs.md).
  * S3 : blueprint « RPG GM Assistant Product & UX » (intention produit).
  * S4 : PRD livre de règles v0.2.1 (branche `feat/scaffolding`, brouillon non approuvé).
  * S5 : maquette `grimoire-maquette.html` (code lu, non exécutée).
  * S7 : retour du meneur sur la maquette, recueilli dans la session maquette et relayé par la coordination le 2026-12-29 ; code de la version de 12:41 lu en partie, non exécuté.

## Observed

* La maquette a un écran de choix de mode, puis deux panneaux : chat, graphe ou Raconter à gauche, page ou fiche à droite, avec fil de navigation. (S5)
* Elle n'a ni recherche plein texte ni parcours de génération, revue et approbation d'un PNJ. (S5)
* Les entités liées automatiquement (seuil 80 %) sont visibles en Assistance in-game ; seules les entités « à confirmer » y sont masquées. (S5)
* La fiche et la page partagent le panneau de droite : ouvrir une fiche remplace la page. Ses fiches sont des notes inventées, pas des données tirées d'un livre. (S5)
* Version de 12:41 : une réponse citant une page l'ouvre à droite sans geste ; la fiche de créature s'affiche dans le chat, à gauche. Une page ouverte ainsi remplace ce qui était à droite et réinitialise le fil. La réponse « le livre ne le dit pas » n'ouvre rien. Toujours pas de recherche plein texte. (S7)

## Reported

* Chat règles d'abord, cockpit ensuite. Tablette d'abord. Recherche comme dans un PDF, questions avec page source à côté, clarification de « Combat ? ». (S1, S2)

* Contexte : « A chaque fois que j'ai un doute sur un point précis de règle ». (S6)
* Questions réelles citées, mot pour mot (S6) :
  * « J'ai besoin de retrouver les caractéristiques d'un gobelin »
  * « combien de points je peux mettre dans telle caractéristique et quelles sont les conditions »
  * « a quel moment je peux donner un niveau aux joueurs »
  * « comment est calculé le décompte des dégats »
  * « a-t-on un maximum d'actions dans une journée? »
* Un seul champ ; le Grimoire devine la forme de la réponse, sans boutons « Chercher » et « Demander ». (S6)
* Pour « gobelin » : « la carte de la créature gobelin, et la page associée à l'entité ». (S6)
* La carte est une fiche à champs fixes tirée du livre, avec la page à côté ; il veut voir toutes les informations. (S6)
* « J'aimerais que la page du livre s'ouvre à droite si le chat propose une page du livre comme référence » (S7)
* Le Grimoire ne demande une précision que lorsqu'il hésite vraiment. (S6)

## Assumed

* La recherche occurrence par occurrence (demande antérieure, non retirée) peut servir de filet de secours : lien depuis la réponse et repli si le modèle est indisponible. Hypothèse de la coordination, pas une décision de l'utilisateur. Validation : choix C12 du plan.
* Les quatre questions autres que « gobelin » appellent une réponse de règle citée. Validation : essai du prototype.
* Vérifier une valeur exige de la comparer à la page d'origine du livre, pas à un texte issu de la même extraction. Validation : essai d'extraction sur le vrai livre.
* Le Grimoire montre ce qu'il a compris et laisse un recours s'il a mal deviné. Validation : essai du prototype.
* La coque définitive (barre latérale) n'est utile qu'à partir du cockpit ; le jalon 1 peut n'avoir que trois destinations. Validation : essai sur tablette.
* Des cibles tactiles larges et une saisie minimale aident à la table. Validation : essai en séance.

## Unresolved

* C1 liaison automatique contre validation ; C2 support de référence ; C8 place du prototype cockpit. Décideur : l'utilisateur.
* Livre : « The One Ring (Hobbit) » (rapporté), usage déclaré autorisé par l'utilisateur, sans avis juridique. Édition, langue et rubriques des fiches : à confirmer. Aucun nom de champ n'est inventé ici.
* Quels types d'entités ont une fiche (C11) ; place de la recherche par occurrences (C12) ; moment de la relecture des fiches (C13).
* Notes de campagne dans les réponses du jalon 1 : exclues par hypothèse (lecture seule, livre uniquement).
* Page source pour les réponses de règle : texte reconstruit ou image de la page ? Dépend du livre.
* Une page proposée remplace-t-elle une fiche d'entité ouverte à droite (C14) ? Plusieurs références dans une réponse : laquelle s'ouvre ?
* Portrait ou écran étroit : fiche et page empilées ou en onglets ? L'ouverture automatique ne doit pas faire perdre la réponse de vue.

## Surface Scope

| Surface | Intended user outcome | Entry context | Source boundary |
|---|---|---|---|
| J1 Livres | Importer, relire la structure et les fiches, activer un livre | Premier lancement | Pas de gestion de droits |
| J1 Règles | Lever un doute : réponse de règle ou fiche, puis vérifier | En préparation ou en partie | Livre seul, pas de campagne |
| J1 Source | Lire le passage ou la fiche à sa page | Affichée à côté de la réponse ou de la fiche | Pas d'annotation |
| J2 Tableau de campagne | Reprendre la préparation | Choix de campagne | Pas de Story Arc Board |
| J2 Atelier PNJ (fiche + revue) | Proposer, comparer, approuver, lier | Fiche ou commande rapide | PNJ seulement |
| J2 Préparation de séance | Scènes, PNJ épinglés | Tableau | Pas d'impression |
| J2 Console en direct | Retrouver un PNJ, noter un événement | Séance ouverte | Pas de suivi de combat |

## Plan du site et navigation

| Niveau | Destinations | Règle | Basis |
|---|---|---|---|
| J1, coque minimale | Règles (défaut), Livres, Réglages | Le livre et l'édition actifs sont toujours visibles | S4 AC-MVP-015, 028 |
| J2, coque globale | Sélecteur de campagne, recherche/commandes, mode, activité récente | Le mode (Studio ou Console) est toujours affiché | S3 |
| J2, Studio | Vue d'ensemble, Personnages, Lieux, Séances, Règles | Les autres sections du blueprint apparaissent quand elles existent, jamais en coquille vide | S3, Assumed |
| J2, Console | Scène et fil, Contexte, Assistance | Les panneaux mécaniques dépendent des capacités du système de règles | S3 |

## Surface Composition

| Surface | Region | Order | Content purpose | Control or content element | Visible label or affordance | Applies in state | Basis and source |
|---|---|---|---|---|---|---|---|
| Règles | banner | 1 | Savoir quel livre répond | Sélecteur de livre | Titre et édition | All | S4 |
| Règles | main, gauche | 2 | Poser son doute | Un seul champ, une seule action | Champ étiqueté, envoi | All | Reported, S6 |
| Règles | main, gauche | 3 | Réponse de règle | Citation, interprétation, manque, lien | « Voir p. N » | Réponse | S4, S5 |
| Règles | main, gauche | 3 | Fiche de l'entité, complète | Nom et toutes les rubriques du livre, sans résumé | Nom de l'entité | Fiche | Reported, S6 |
| Règles | main, gauche | 4 | Ne pas masquer un manque | Valeur absente ou texte non classé | « Non trouvé », « Autre texte » | Fiche | Assumed |
| Règles | main, gauche | 5 | Savoir si la valeur est sûre | État de vérification, correction | « Non vérifié », « Vérifié », « Corrigé » | Fiche | Assumed |
| Règles | main, gauche | 6 | Filet de secours | Liste d'occurrences, précédent / suivant | « Toutes les occurrences » | Réponse, Fiche, Modèle indisponible | S2 Need 1 ; placement Assumed |
| Source | complementary | 7 | Vérifier | Page d'origine à côté, surlignage, page précédente / suivante | Numéro de page | Réponse, Fiche | Reported, S2, S6 |
| Atelier PNJ | main | 1 | Identité et canon | Champs, visibilité, statut | « Proposé », « Établi », « Secret MJ » | All | S3 |
| Atelier PNJ | complementary | 2 | Revoir la proposition | Différences, preuves, incertitudes | Approuver / Réviser / Rejeter / Brouillon | Proposition | S3 |
| Console | banner | 1 | Se situer | Campagne, séance, scène, note rapide | Note | All | S3 |
| Console | main | 2 | Retrouver et noter | Fil de séance, PNJ épinglés, commande | Rechercher | All | S3 |

## Interaction States

| Surface | State | Entry condition | Available controls | Information conveyed | Exit condition | Basis and source |
|---|---|---|---|---|---|---|
| Règles | Vide | Aucun livre actif | Aller à Livres | Pourquoi rien n'est cherchable | Livre activé | S4 AC-MVP-021 |
| Règles | En cours | Demande envoyée | Annuler | Étape en cours | Réponse, erreur, annulation | S4 AC-MVP-029 |
| Règles | Clarification | Hésitation réelle entre plusieurs sens | Choix, saisie libre | Aspects possibles | Choix fait | Reported, S2, S6 |
| Règles | Réponse | La demande porte sur une règle | Voir la page, toutes les occurrences | Passage et interprétation | Nouvelle demande | Assumed, S4 |
| Règles | Fiche | La demande désigne une entité du livre | Toucher une valeur, corriger | Toutes les rubriques et leur état | Nouvelle demande | Reported, S6 |
| Règles | Preuve insuffisante | Rien de probant | Chercher le mot, reformuler | Ce qui manque | Nouvelle demande | S4 AC-MVP-014 |
| Règles | Modèle indisponible | Service injoignable | Recherche plein texte, fiche par son nom | Les réponses sont indisponibles | Service revenu | S4 AC-MVP-033, Assumed pour la recherche et la fiche |
| Atelier PNJ | Génération | Demande | Annuler | Ce n'est qu'une proposition | Proposition ou erreur | S3 |
| Atelier PNJ | Proposition | Réponse reçue | Approuver, réviser, rejeter, enregistrer | Rien n'est canon | Décision du MJ | S3 |
| Console | Hors ligne ou agent lent | Pas de réponse | Fiches et notes | Données locales disponibles | Retour du service | S3, Assumed |

## State Transitions

| Surface | From state | User action or event | To state | Surface change or feedback | Unresolved behavior | Basis and source |
|---|---|---|---|---|---|---|
| Règles | Saisie | Envoyer la demande | Réponse, Fiche ou Clarification | Forme choisie par le Grimoire ; page à côté pour Réponse et Fiche | Recours si la forme est mal devinée | Reported, S6 |
| Règles | Réponse ou Fiche | La réponse cite une page | Page ouverte à droite | Ouverture sans geste, passage surligné, focus clavier inchangé | Fiche d'entité déjà ouverte à droite (C14) | Reported, S7 ; focus Assumed |
| Règles | Saisie | Le livre ne répond pas | Preuve insuffisante | Aucune page ne s'ouvre | Sort de la page déjà ouverte | Observed, S7 |
| Règles | Réponse | Toucher « Voir p. N » | Page à cette référence | Rouvre ou change la page, réponse conservée | Portrait : panneaux empilés ou onglets | S5 |
| Règles | Fiche | Toucher une valeur | Page à cette valeur | Emplacement d'origine surligné, fiche conservée | Surlignage possible ou non selon le livre | Assumed |
| Règles | Fiche | Corriger une valeur | Fiche corrigée | Valeur marquée « Corrigé », valeur extraite consultable | Effet d'une nouvelle extraction : ne pas écraser | Assumed, S4 AC-MVP-032 par analogie |
| Atelier PNJ | Proposition | Approuver | Établi | Nouvelle révision, provenance notée | Liaisons proposées (C1) | S3 |
| Atelier PNJ | Établi | Lier à un lieu | Établi et lié | Relation visible des deux côtés | None | S3 |
| Console | Scène | Rechercher un PNJ | Fiche | Seuls les faits approuvés, secrets repérés | Écran partagé avec les joueurs | S3 |
| Console | Scène | Enregistrer un événement | Événement noté | Observation au fil, canon inchangé | None | S3 |

## Existing Design Intent References

| Surface | Existing record or intent identifier | Relationship to this structure |
|---|---|---|
| All | None | Aucun |

## Human Review

> [!CAUTION]
> **Disclaimer:** This agent is an assistive coaching tool only. It does not conduct user research, observe stakeholders, or speak for the people whose problems you are designing for, and it does not replace primary research, direct stakeholder contact, design review, or product and strategy decision authority. Personas, problem statements, journey maps, empathy maps, concept tests, and other Design Thinking artifacts produced with this tool are scaffolding for your own research and synthesis — not substitutes for real stakeholder voice or observed behavior. Validate all AI-generated assumptions, personas, themes, and insights against actual stakeholders before treating any Design Thinking artifact as a basis for product, design, or strategy commitments. Outputs from this tool do not constitute validated research findings or design approval.

- [ ] Reviewed and validated by a qualified human reviewer
