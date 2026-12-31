# The Grimoire tablet mock: design notes

**Module:** [MerlAIn Grimoire](../product/prd/merlain-grimoire-prd.md). The mock's campaign
notes, graph and « Raconter » screens belong to future modules.

**Status:** Prototype notes, written 2026-12-29 and updated the same day for version P20. The mock is a design-validation page, not application code. All of its content is invented (the one borrowed name is the placeholder "Gimli", taken from the GM's own example; "The One Ring (Hobbit)" is named only as the target game), its rulebook page is simulated in HTML, and no model or service is called. Nothing here has been tried on a real tablet or at a table.

**Mock version described:** [`grimoire-maquette.html`](../../prototypes/grimoire-mock/grimoire-maquette.html), version P20, SHA-256 `8BB9F16422326CDF5FD2BCFFE230C9C0F75306C368520C6CBC1E12ACA1382244` for the file as produced on Windows (CRLF line endings). Git stores it with LF endings, so a checkout with LF endings hashes to `E654A75B4B7369038E629E2A87C3D6DF163B78DFB12496B44477623C0F3F8FAE`; both hashes describe the same content. If the file changes, update this page and the screenshots.

The direction behind the mock, rulebook chat first, is recorded in [Resume the rulebook chat as the first milestone](../decisions/rulebook-chat-first.md). Open points and next steps are in the [handoff](../handoff.md).

## How to read the status labels

| Label | Meaning |
| --- | --- |
| **Said** | The GM stated it, directly or in feedback on an earlier version of the mock. |
| **Assumed** | A choice made while building the mock from what the GM described. The GM has not confirmed it by use. |
| **Open** | Not decided, or contradicted by another source. |
| **Wished** | The GM wants it. It is not built in the mock. |

## Decisions

### Rulebook chat

| Decision | Status |
| --- | --- |
| One input field, sent with Enter; no « Chercher » or « Demander » button. The Grimoire guesses the form of the answer. | Said |
| Five real questions of the GM each get their form: a creature card (goblin), a numeric rule with conditions, a rule with its cases, numbered steps, and yes or no. | Said (the questions and the expected behaviour for the goblin and for one field); the shapes for the other four are the coach's reading, not confirmed |
| For the four forms above (other than the card), the answer shows « Interprétation du Grimoire · [forme] » and the form first, then « Le livre dit : » and the quoted passage, then « Interprétation : » and the reference. | Said |
| Answers without a form (combat sequence, merchant, conflict) keep the quote first, then the interpretation. | Said |
| The goblin card has fixed fields, all visible, with the bestiary page beside it; card and page stand for the quote. The field names are ours and are marked « à vérifier dans le livre ». | Said (card and page); field names assumed |
| A cited page opens beside the conversation without a tap, passage highlighted, and replaces an open entity card. « Voir la source » reopens it. An unanswered question opens nothing. | Said |
| A clarification is asked only when the meaning is really ambiguous (« Dégâts ? » alone, « Combat ? »). A question the book does not answer gets « Le livre ne le dit pas », not a guess. | Said (only when unsure); the wording is assumed |
| Tablet first: the conversation on one side, the source page on the other, usable in landscape and portrait. | Said |
| The first book is a PDF with selectable text. | Said |
| The earlier test timer and test mode are removed. | Said |

### Entities and graph

| Decision | Status |
| --- | --- |
| Entity cards open from a name in the text or from the graph, and show the entity and its campaign links. On a device with a mouse, a hover preview is also built. | Said |
| The graph colours each entity by type with an icon: place purple, creature orange, NPC blue, object green. | Said |
| The mock adds event (red), quest (brown) and player group (slate). | Assumed |
| A navigation trail shows the path taken, for example Chat, then a place, then a merchant. Chat and Graph are independent starting points, each tab being the root of its own trail. | Said |

### Two modes sharing one graph

A start screen offers the two modes at every load. A "Changer de mode" button stays visible.

| Mode | Panels | Status |
| --- | --- | --- |
| **Préparation** | Raconter and the graph in one tabbed panel, with the card of the selected entity beside it. No chat. | Said |
| **Assistance in-game** | Chat and the graph in one tabbed panel, with the card of the selected entity or the rule page beside it. No Raconter. | Said |

| Decision | Status |
| --- | --- |
| Both modes read and write one campaign graph. Switching mode keeps the graph and the narrative text, closes the open card and empties the trail. | Said (one graph); the switching behaviour is assumed. |
| Confidence and doubts appear only in Préparation. The rulebook page stays an in-game feature. | Assumed |

### Raconter

Raconter is a place to tell the campaign in natural language. It is for preparation and for recap after a session, not for use during play.

| Decision | Status |
| --- | --- |
| Above a confidence threshold, a mention is linked automatically. Below it, the GM is asked. | Said |
| A description can resolve to an entity, not only a similar name: "le joueur qui joue un nain" should offer "Gimli". | Said as an imagined example. The GM has no real case yet. In the mock, a button resolves that sentence to Gimli with a simulated 88 percent confidence, above the 80 percent threshold, so he is added to the graph without a question. |
| A branch the story leaves undescribed is flagged, and nothing is invented or suggested to fill it. | Said |
| Automatic links stay visible and can be undone. Doubts are gathered at the end of the story rather than interrupting it. | Assumed, proposed for testing |
| Editing is limited to confirming or removing an extracted entity from its card. There is no type change, repositioning or manual creation. | Assumed |
| Entities still to be confirmed are drawn dashed with a confidence badge in Préparation and do not appear in-game at all. | Assumed |

The mock's Raconter is a single pre-written scene. It does not analyse text. Its simulated threshold is 80 percent. In that scene two proposals stay in doubt: a merchant who could be one of two existing NPCs (62 percent) and an unnamed village (46 percent). Those figures are invented.

## Wished but not built

- **Browsing the whole rulebook** linked to what is shown, with the cited page preselected. Newest wish, not planned yet.
- **Full-text search and occurrence-by-occurrence reading of the book**, like a classic PDF reader. The GM asked for this earlier. The mock only shows the cited page.
- **Voice:** a microphone button in the chat to speak in natural language, without an activation word. Not planned.

## Open or unproven

- **RV-001 (medium):** in portrait the cited page opens below the chat, off screen: at load the highlighted passage is 44 % visible at 768 by 1024 and not visible at 390 by 844. The placement is not decided. See the [handoff](../handoff.md#review-2-of-the-mock-p20) for this and the four low findings.
- No test on a real tablet, with a real mouse hover, with touch, or with a screen reader. The only runs are headless Edge.
- The understanding of questions, the matching of mentions to entities, and all campaign data are simulated. Model accuracy is unknown.
- No real rulebook page has been used; the five questions come from the GM, but no page or search time was measured for them.
- Edition, language and card fields of the book are not confirmed. See the decision record.
- The auto-link threshold versus validation before canon, and tablet first versus desktop Studio first, are open. See the decision record.

## Opening the mock

The file is one self-contained HTML page with no external resource and no network use.

- **On a computer:** open `prototypes/grimoire-mock/grimoire-maquette.html` in a browser.
- **On a tablet:** copy the file to the tablet and open it in a browser, or serve the folder from a computer on the same network, for example with `python -m http.server` run in `prototypes/grimoire-mock`. Neither route has been tried on a real tablet. How a given tablet opens a local file, and whether it runs the page's script, is not verified.

## Checking it again

The checks use headless Microsoft Edge and Node.js 22 or later (they rely on its built-in `WebSocket` and `fetch`), with no installed package. From `prototypes/grimoire-mock/verify`:

```powershell
node check-syntax.js
node verify-modes.js
```

`verify-modes.js` looks for Edge in its usual install locations. Set `EDGE_PATH` to the browser executable to override that. Set `SHOT_DIR` to choose where screenshots go; the default is a temporary folder.

On 2026-12-29, against the file version above, `check-syntax.js` reported one inline script with no syntax error and no external resource, and `verify-modes.js` ended with `PASS: 89 checks`, exit code 0 and no page error.

These checks cover the start screen, both modes, the single field and the five answer forms, the source page opening, confidence and confirmation, the trail, and layout at 1180 by 820, 768 by 1024 and 390 by 844. **One check is weaker than its name:** the portrait check for the visible page (FR-031) passes only because an earlier check leaves the window scrolled (RV-001). They do not show that the design suits the GM, and they do not replace a test on a tablet.

## Screenshots

Headless captures from the run above are in [`prototypes/grimoire-mock/screenshots`](../../prototypes/grimoire-mock/screenshots): an in-game answer with its source page, a numeric answer in the new order, the goblin card with the bestiary page, a portrait view (scrolled by the check, so it shows more than a fresh load does), the Préparation graph, an entity card with its confidence box, the Raconter panel, and the entity card in portrait.

AI assistance prepared these notes from the GM's statements and the mock's records. The product owner must review them.
