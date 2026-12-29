# The Grimoire tablet mock: design notes

**Status:** Prototype notes, written 2026-12-29. The mock is a design-validation page, not application code. All of its content is invented (the one borrowed name is the placeholder "Gimli", taken from the GM's own example), its rulebook page is simulated in HTML, and no model or service is called. Nothing here has been tried on a real tablet or at a table.

**Mock version described:** [`grimoire-maquette.html`](../../prototypes/grimoire-mock/grimoire-maquette.html), SHA-256 `5BF29D301EDBEF21BEDA22082D9C8D5C99FABD00B4E8C4A83A33DDD27FE80FD5` for the file as produced on Windows (CRLF line endings). Git stores it with LF endings, so a checkout with LF endings hashes to `1EAB5E5933E4FD0E7E48548ACAF9E0A412901B3C2240185289BC6900CA537B57`; both hashes describe the same content. If the file changes, update this page and the screenshots.

The direction behind the mock, rulebook chat first, is recorded in [Resume the rulebook chat as the first milestone](../decisions/rulebook-chat-first.md).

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
| An answer shows the quoted passage first, then a separate, labelled interpretation, then a section and page reference. Touching the reference opens that page beside the conversation with the passage highlighted. | Said (the page beside the answer); the exact layout is assumed. |
| Tablet first: the conversation on one side, the source page on the other, usable in landscape and portrait. | Said |
| The first book is a PDF with selectable text. | Said |
| A question the book does not answer gets an explicit "no evidence found" reply, not a guess. A vague question such as "Combat ?" gets a clarifying choice first. | Assumed |
| Four example questions are covered: the combat sequence, how much a player can talk with a merchant, who rules on a player and NPC conflict, and the vague "Combat ?". | Said (the examples); the answers are invented text for a fictional game. |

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

- **Full-text search and occurrence-by-occurrence reading of the book**, like a classic PDF reader. The GM asked for this. The mock only shows the cited page.
- Browsing the book beyond the cited page.

## Open or unproven

- No test on a real tablet, with a real mouse hover, with touch, or with a screen reader. The only runs are headless Edge.
- The matching of mentions to entities is simulated, and so is all campaign data. Model accuracy is unknown.
- No real rulebook question has been collected, so the example questions may not resemble real ones.
- The book, its edition, its language and the lawful use of its text are undecided. See the decision record.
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

On 2026-12-29, against the file version above, `check-syntax.js` reported one inline script with no syntax error and no external resource, and `verify-modes.js` ended with `PASS: 61 checks`, exit code 0 and no page error.

These checks cover the start screen, both modes, the rule flows, confidence and confirmation, the trail, and layout at 1180 by 820, 768 by 1024 and 390 by 844. They do not show that the design suits the GM, and they do not replace a test on a tablet.

## Screenshots

Headless captures from the run above are in [`prototypes/grimoire-mock/screenshots`](../../prototypes/grimoire-mock/screenshots): an in-game answer with its source page, the Préparation graph, an entity card with its confidence box, the Raconter panel, and the entity card in portrait.

AI assistance prepared these notes from the GM's statements and the mock's records. The product owner must review them.
