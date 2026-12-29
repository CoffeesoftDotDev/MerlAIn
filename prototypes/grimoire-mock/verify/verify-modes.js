const {spawn}=require('node:child_process');
const fs=require('node:fs');
const path=require('node:path');
const assert=require('node:assert/strict');
const os=require('node:os');
const {pathToFileURL}=require('node:url');
const mockFile=path.join(__dirname,'..','grimoire-maquette.html');
const profile=path.join(os.tmpdir(),'grimoire-mock-edge-profile-'+Date.now());
const shotDir=path.resolve(process.env.SHOT_DIR||path.join(os.tmpdir(),'grimoire-mock-screenshots'));
const url=pathToFileURL(mockFile).href;
function findEdge(){
 if(process.env.EDGE_PATH)return process.env.EDGE_PATH;
 const candidates=process.platform==='win32'?['C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe','C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe']
  :process.platform==='darwin'?['/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge']
  :['/usr/bin/microsoft-edge','/usr/bin/microsoft-edge-stable'];
 const found=candidates.find(candidate=>fs.existsSync(candidate));
 if(!found)throw new Error('Microsoft Edge not found. Set EDGE_PATH to the browser executable.');
 return found;
}
fs.mkdirSync(shotDir,{recursive:true});
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const results=[];
(async()=>{
 const edge=spawn(findEdge(),['--headless=new','--disable-gpu','--no-first-run','--remote-debugging-port=0',`--user-data-dir=${profile}`,'about:blank']);
 let ws,browserWs;
 try {
  const active=path.join(profile,'DevToolsActivePort');
  for(let i=0;i<150&&!fs.existsSync(active);i++)await sleep(100);
  assert.ok(fs.existsSync(active),'Edge DevTools did not start');
  const [port,browserPath]=fs.readFileSync(active,'utf8').trim().split(String.fromCharCode(10));
  let target;let lastBody='';for(let i=0;i<30&&!target;i++){const response=await fetch(`http://127.0.0.1:${port}/json/list`);lastBody=await response.text();if(lastBody)try{target=JSON.parse(lastBody).find(x=>x.type==='page');}catch{}if(!target)await sleep(100);}assert.ok(target,'DevTools page not found');
  ws=new WebSocket(target.webSocketDebuggerUrl);
  await new Promise(resolve=>ws.addEventListener('open',resolve,{once:true}));
  browserWs=new WebSocket(`ws://127.0.0.1:${port}${browserPath}`);
  await new Promise(resolve=>browserWs.addEventListener('open',resolve,{once:true}));
  let nextId=0;const pending=new Map(),pageErrors=[];
  ws.addEventListener('message',event=>{const message=JSON.parse(event.data);if(message.id&&pending.has(message.id)){pending.get(message.id)(message);pending.delete(message.id);}else if(message.method==='Runtime.exceptionThrown')pageErrors.push(message.params.exceptionDetails.exception?.description||message.params.exceptionDetails.text);else if(message.method==='Runtime.consoleAPICalled'&&message.params.type==='error')pageErrors.push('console.error: '+message.params.args.map(a=>a.value||a.description).join(' '));});
  const send=(method,params={})=>new Promise(resolve=>{const id=++nextId;pending.set(id,resolve);ws.send(JSON.stringify({id,method,params}));});
  const ev=async expression=>{const response=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(response.result.exceptionDetails)throw new Error(response.result.exceptionDetails.exception?.description||response.result.exceptionDetails.text);return response.result.result.value;};
  const shot=async name=>{const response=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(shotDir,name),Buffer.from(response.result.data,'base64'));};
  const check=(name,fn)=>fn().then(()=>{results.push('ok   '+name);},error=>{results.push('FAIL '+name+' :: '+error.message.split('\n')[0]);process.exitCode=1;});
  await send('Page.enable');await send('Runtime.enable');
  async function load(width,height,mobile=false){await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile});await send('Emulation.setTouchEmulationEnabled',{enabled:mobile,maxTouchPoints:mobile?1:0});await send('Page.navigate',{url});await sleep(500);}
  const click=selector=>ev(`document.querySelector(${JSON.stringify(selector)}).click();true`);
  const clickText=(scope,text)=>ev(`[...document.querySelectorAll(${JSON.stringify(scope)})].find(b=>b.textContent==${JSON.stringify(text)}).click();true`);
  const ask=text=>ev(`document.querySelector('#question').value=${JSON.stringify(text)};document.querySelector('#ask-form').dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}));true`);
  const trailLabels=()=>ev("[...document.querySelectorAll('#trail button')].map(b=>b.textContent)");
  const visibleTabs=()=>ev("[...document.querySelectorAll('[data-view]')].filter(b=>!b.hidden&&b.offsetParent!==null).sort((a,b)=>a.getBoundingClientRect().left-b.getBoundingClientRect().left).map(b=>b.dataset.view)");
  const nodes=()=>ev("[...document.querySelectorAll('#view-graph .graph-node')].map(n=>n.dataset.entity).sort()");
  const goPrepAnalysis=async()=>{await click('#mode-prep');await click('#analyze-story');};
  const graphTab=async()=>{await click('#tab-graph');await sleep(80);};

  // ---------- Start screen ----------
  await load(1180,820);
  await check('start screen: two mode buttons, layout hidden, no switch',async()=>{
   assert.equal(await ev("document.querySelector('#mode-start').hidden"),false);
   assert.equal(await ev("document.querySelector('#layout').hidden"),true);
   assert.equal(await ev("document.querySelector('#mode-switch').hidden"),true);
   assert.match(await ev("document.querySelector('#mode-prep').textContent"),/Préparation/);
   assert.match(await ev("document.querySelector('#mode-game').textContent"),/Assistance in-game/);
   assert.ok(await ev("document.querySelector('#mode-prep').getBoundingClientRect().height>=44&&document.querySelector('#mode-game').getBoundingClientRect().height>=44"));
  });
  await shot('modes-start-1180x820.png');

  // ---------- In-game mode: rule flows from v1 ----------
  await click('#mode-game');
  await check('in-game: label, tabs Chat+Graphe only, no Raconter, switch visible',async()=>{
   assert.equal(await ev("document.querySelector('#mode-label').textContent"),'Mode : Assistance in-game');
   assert.deepEqual(await visibleTabs(),['chat','graph']);
   assert.equal(await ev("document.querySelector('#tab-narration').offsetParent===null"),true);
   assert.equal(await ev("document.querySelector('#tab-chat').getAttribute('aria-pressed')"),'true');
   assert.equal(await ev("document.querySelector('#mode-switch').offsetParent!==null"),true);
   assert.equal(await ev("document.querySelector('#mode-start').offsetParent===null"),true);
  });
  await check('in-game: placeholder mentions the rule page, not Raconter',async()=>{
   const text=await ev("document.querySelector('#source-page').textContent");
   assert.match(text,/la page s’ouvre ici/);assert.doesNotMatch(text,/Raconter/);
   assert.match(await ev("document.querySelector('#page-heading').textContent"),/Livre fictif/);
  });
  await check('rules: four questions classify, suggestion answer shows quote + interpretation + source',async()=>{
   assert.equal(await ev("classify('Quelle est la séquence de combat ?')"),'sequence');
   assert.equal(await ev("classify('Est-ce que je peux discuter autant que je veux avec un marchand ?')"),'merchant');
   assert.equal(await ev("classify('Qui tranche en cas de conflit entre un joueur et un NPC ?')"),'conflict');
   assert.equal(await ev("classify('Combat ?')"),'clarify');assert.equal(await ev("classify('question inconnue')"),'unknown');
   await ev("document.querySelector('[data-question=\\\"Quelle est la séquence de combat ?\\\"]').click();true");
   assert.match(await ev("document.querySelector('#conversation').textContent"),/Interprétation/);
   await click('.source-link');
   assert.match(await ev("document.querySelector('#page-heading').textContent"),/p\. 42/);assert.ok(await ev("document.querySelector('.highlight')!==null"));
  });
     await shot('modes-game-answer-1180x820.png');
  await check('rules: vague « Combat ? » asks which aspect then answers; unknown says no evidence',async()=>{
   await ask('Combat ?');assert.equal(await ev("document.querySelectorAll('.clarify-options button').length"),3);
   await click('.clarify-options button');assert.match(await ev("document.querySelector('#conversation').textContent"),/Interprétation/);
   await ask('Quelle est la couleur du ciel ?');assert.match(await ev("document.querySelector('#conversation').textContent"),/ne trouve pas d’élément probant/);
  });
  await check('in-game graph: only 6 baseline entities, no badges, no dashed nodes',async()=>{
   await graphTab();
   assert.deepEqual(await nodes(),['bridge','cloche','crue','frere','goblins','maelle']);
   assert.equal(await ev("document.querySelectorAll('#view-graph .badge,#view-graph .legend-note').length"),0);
   assert.equal(await ev("document.querySelectorAll('#view-graph .graph-node[data-status]').length"),0);
  });
  await check('in-game: graph root then entity gives trail Graphe > Gobelins; card has no edit block',async()=>{
   await click('.graph-node[data-entity="goblins"]');
   assert.deepEqual(await trailLabels(),['Graphe','🐉 Gobelins du Pont Moussu']);
   assert.equal(await ev("document.querySelectorAll('.confidence-box,.card-actions').length"),0);
  });
  await check('in-game: chat root > Maëlle trail; close returns to the rule-page placeholder',async()=>{
   await click('#tab-chat');await ask('Qui est Maëlle la marchande ?');
   await ev("[...document.querySelectorAll('#conversation .entity-link')].at(-1).click();true");
   assert.deepEqual(await trailLabels(),['Chat','👤 Maëlle la marchande']);
   await click('#source-page .entity-card > button:last-child');
   assert.equal(await ev("document.querySelector('#trail').hidden"),true);
   assert.match(await ev("document.querySelector('#source-page').textContent"),/la page s’ouvre ici/);
  });
   await check('the four example questions each answer with a quote, an interpretation and a source',async()=>{
   const before=await ev("document.querySelectorAll('#conversation .bubble').length");
   for(const q of ['Quelle est la séquence de combat ?','Est-ce que je peux discuter autant que je veux avec un marchand ?','Qui tranche en cas de conflit entre un joueur et un NPC ?']){await ask(q);}
   await ask('Combat ?');await click('.clarify-options button');
   assert.ok(await ev(`[...document.querySelectorAll('#conversation .interpret')].length>=4`));
   assert.ok(await ev(`document.querySelectorAll('#conversation .bubble').length>${before}+4`));
  });
  await shot('modes-game-1180x820.png');

  // ---------- Mode switch keeps state, closes card, clears trail ----------
  await check('switch: opening a card then « Changer de mode » shows start, clears trail',async()=>{
   await graphTab();await click('.graph-node[data-entity="goblins"]');
   await click('#mode-switch');
   assert.equal(await ev("document.querySelector('#mode-start').hidden"),false);assert.equal(await ev("document.querySelector('#layout').hidden"),true);
   assert.equal(await ev("trail.length"),0);assert.equal(await ev("document.querySelector('#mode-switch').hidden"),true);
  });
  await check('switch: chat history survives going to Préparation and back',async()=>{
   await click('#mode-prep');
   assert.deepEqual(await visibleTabs(),['narration','graph']);
   await click('#mode-switch');await click('#mode-game');
   assert.match(await ev("document.querySelector('#conversation').textContent"),/Interprétation/);
   assert.equal(await ev("document.querySelector('#trail').hidden"),true);
   assert.match(await ev("document.querySelector('#source-page').textContent"),/la page s’ouvre ici/);
  });

  // ---------- Préparation ----------
  await load(1180,820);
  await click('#mode-prep');
  await check('prep: label, tabs Raconter then Graphe, no chat, Raconter first',async()=>{
   assert.equal(await ev("document.querySelector('#mode-label').textContent"),'Mode : Préparation');
   assert.deepEqual(await visibleTabs(),['narration','graph']);
   assert.equal(await ev("document.querySelector('#tab-chat').offsetParent===null"),true);
   assert.equal(await ev("document.querySelector('#tab-narration').getAttribute('aria-pressed')"),'true');
   assert.equal(await ev("document.querySelector('#view-chat').hidden"),true);assert.equal(await ev("document.querySelector('#view-narration').hidden"),false);
   assert.match(await ev("document.querySelector('#page-heading').textContent"),/Fiche de l’entité sélectionnée/);
   assert.doesNotMatch(await ev("document.querySelector('#source-page').textContent"),/référence/);
  });
  await check('prep: before analysis the graph has 6 baseline nodes and no badges',async()=>{
   await graphTab();assert.deepEqual(await nodes(),['bridge','cloche','crue','frere','goblins','maelle']);
   assert.equal(await ev("document.querySelectorAll('#view-graph .badge').length"),0);
   assert.match(await ev("document.querySelector('#view-graph .legend-note').textContent"),/pointillés/);
   await click('#tab-narration');
  });
  await click('#analyze-story');
  await check('prep: analysis creates 17 entities with invented confidences, 9 auto + 2 pending',async()=>{
   assert.equal(await ev("Object.keys(ENTITIES).length"),17);
   assert.equal(await ev("Object.values(ENTITIES).filter(e=>e.origin==='story'&&e.status==='auto').length"),9);
   assert.equal(await ev("Object.values(ENTITIES).filter(e=>e.status==='pending').length"),2);
   assert.equal(await ev("ENTITIES.louise.confidence"),62);assert.equal(await ev("ENTITIES.village.confidence"),46);
   assert.match(await ev("document.querySelector('#story-result').textContent"),/aucune analyse par IA/);
   assert.equal(await ev("document.querySelectorAll('#story-result .story-item[data-confidence=high]').length"),9);
   assert.match(await ev("document.querySelector('#story-result').textContent"),/62 %.*Louise ou Maëlle/s);
   assert.match(await ev("document.querySelector('#story-result').textContent"),/Suite non décrite dans le récit/);
  });
  await shot('modes-prep-raconter-1180x820.png');
  await graphTab();
  await check('prep graph: 17 nodes; Louise and village dashed with a text badge, others solid; 16 edges, 3 dashed',async()=>{
   assert.equal((await nodes()).length,17);
   for(const id of ['louise','village']){
    assert.equal(await ev(`getComputedStyle(document.querySelector('.graph-node[data-entity="${id}"]')).borderTopStyle`),'dashed');
    assert.match(await ev(`document.querySelector('.graph-node[data-entity="${id}"] .badge').textContent`),/à confirmer/);
   }
   assert.equal(await ev("document.querySelector('.graph-node[data-entity=\"louise\"] .badge').textContent"),'62 % · à confirmer');
   assert.equal(await ev("document.querySelector('.graph-node[data-entity=\"market\"] .badge').textContent"),'97 % · auto');
   assert.equal(await ev("getComputedStyle(document.querySelector('.graph-node[data-entity=\"market\"]')).borderTopStyle"),'solid');
   assert.equal(await ev("document.querySelectorAll('.graph-node[data-entity=\"goblins\"] .badge').length"),0);
   assert.equal(await ev("document.querySelectorAll('#view-graph svg line').length"),16);
   assert.equal(await ev("document.querySelectorAll('#view-graph svg line[stroke-dasharray]').length"),3);
  });
  await shot('modes-prep-graph-1180x820.png');
  await check('prep card: root Graphe > Louise shows confidence box and Confirmer / Retirer; last button is Fermer',async()=>{
   await click('.graph-node[data-entity="louise"]');
   assert.deepEqual(await trailLabels(),['Graphe','👤 Louise la vendeuse de fleurs']);
   assert.match(await ev("document.querySelector('.confidence-box').textContent"),/62 % · moyenne · à confirmer/);
   assert.deepEqual(await ev("[...document.querySelectorAll('.card-actions button')].map(b=>b.textContent)"),['Confirmer','Retirer du graphe']);
   assert.ok(await ev("[...document.querySelectorAll('.card-actions button')].every(b=>b.getBoundingClientRect().height>=44)"));
   assert.equal(await ev("document.querySelector('#source-page .entity-card > button:last-child').textContent"),'Fermer la fiche');
   assert.match(await ev("document.querySelector('.entity-card').textContent"),/Louise tient un étal de fleurs/);
  });
  await shot('modes-prep-card-1180x820.png');
  await check('prep card: no edit block on baseline entity (goblins)',async()=>{
   await click('#tab-graph');await click('.graph-node[data-entity="goblins"]');
   assert.equal(await ev("document.querySelectorAll('.confidence-box,.card-actions').length"),0);
  });
  await check('prep: Confirmer on Louise makes her solid, « confirmée », and resolves the merchant doubt',async()=>{
   await click('.graph-node[data-entity="louise"]');await clickText('.card-actions button','Confirmer');await sleep(80);
   assert.equal(await ev("ENTITIES.louise.status"),'confirmed');
   assert.equal(await ev("getComputedStyle(document.querySelector('.graph-node[data-entity=\"louise\"]')).borderTopStyle"),'solid');
   assert.equal(await ev("document.querySelector('.graph-node[data-entity=\"louise\"] .badge').textContent"),'confirmée');
   assert.equal(await ev("document.querySelectorAll('#view-graph svg line[stroke-dasharray]').length"),1);
   assert.match(await ev("document.querySelector('.confidence-box').textContent"),/Confirmée par le meneur/);
   assert.equal(await ev("document.querySelectorAll('.card-actions button').length"),1);
   await click('#tab-narration');
   const merchant=await ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.includes('Louise ou Maëlle')).textContent");
   assert.match(merchant,/Choix confirmé : Louise la vendeuse de fleurs/);
   assert.equal(await ev("[...document.querySelectorAll('#story-result button')].filter(b=>b.textContent.startsWith('C’est')).every(b=>b.disabled)"),true);
   assert.match(await ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.toLowerCase().includes('marché aux fleurs')&&e.dataset.confidence==='high').querySelector('.story-status').textContent"),/lien\(s\) actif\(s\)/);
  });
  await check('prep: Retirer du graphe on the village deletes it everywhere and closes the card',async()=>{
   await graphTab();await click('.graph-node[data-entity="village"]');await clickText('.card-actions button','Retirer du graphe');await sleep(80);
   assert.equal(await ev("ENTITIES.village===undefined"),true);
   assert.equal(await ev("ENTITIES.illness.connections.includes('village')"),false);
   assert.equal((await nodes()).length,16);
   assert.equal(await ev("document.querySelector('#trail').hidden"),true);
   assert.match(await ev("document.querySelector('#page-heading').textContent"),/Fiche de l’entité sélectionnée/);
   await click('#tab-narration');
   assert.match(await ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.includes('le village')).textContent"),/retiré du graphe/);
   assert.equal(await ev("[...document.querySelectorAll('#story-result button')].find(b=>b.textContent==='Confirmer le lieu provisoire').disabled"),true);
  });
  await check('prep: Gimli by description adds a 88 % auto node linked to the group',async()=>{
   await clickText('#story-result button','Tester cette résolution et ajouter Gimli au graphe');await graphTab();
   assert.equal(await ev("document.querySelector('.graph-node[data-entity=\"gimli\"] .badge').textContent"),'88 % · auto');
   assert.ok(await ev("ENTITIES.gimli.connections.includes('party')"));assert.equal((await nodes()).length,17);
  });
  await check('prep: Raconter link opens card with root Raconter',async()=>{
   await click('#tab-narration');await click('#view-narration .story-item [data-entity=market]');
   assert.deepEqual(await trailLabels(),['Raconter','📍 Marché des Fleurs épanouies']);
   assert.equal(await ev("document.querySelector('#source-page .entity-card > button:last-child').textContent"),'Fermer la fiche');
   assert.ok(await ev("document.querySelector('#view-narration .story-item .entity-link').getBoundingClientRect().height>=44"));
   await click('#source-page .entity-card > button:last-child');assert.equal(await ev("document.querySelector('#tab-narration').getAttribute('aria-pressed')"),'true');
  });

  // ---------- Switch from Préparation to in-game: confirmed visible, nothing pending ----------
  await check('switch prep → in-game: confirmed Louise and Gimli appear, no badges, no edit block, village gone',async()=>{
   await click('#mode-switch');await click('#mode-game');await graphTab();
   const list=await nodes();assert.ok(list.includes('louise')&&list.includes('gimli')&&!list.includes('village'));
   assert.equal(await ev("document.querySelectorAll('#view-graph .badge').length"),0);
   assert.equal(await ev("document.querySelectorAll('#view-graph .graph-node[data-status=pending]').length"),0);
   await click('.graph-node[data-entity="louise"]');
   assert.equal(await ev("document.querySelectorAll('.confidence-box,.card-actions').length"),0);
  });

  // ---------- Pending entities invisible in game (D16, option A) ----------
  await load(1180,820);
  await goPrepAnalysis();
  await click('#mode-switch');await click('#mode-game');await graphTab();
  await check('D16: pending Louise and village are absent from the in-game graph (15 nodes, 13 edges)',async()=>{
   const list=await nodes();assert.equal(list.length,15);assert.ok(!list.includes('louise')&&!list.includes('village'));
   assert.equal(await ev("document.querySelectorAll('#view-graph svg line').length"),13);
   assert.equal(await ev("document.querySelectorAll('#view-graph .badge').length"),0);
  });
  await check('D16: card link lists in game exclude pending entities (illness has no village, market has no Louise)',async()=>{
   await click('.graph-node[data-entity="illness"]');
   assert.equal(await ev("[...document.querySelectorAll('.entity-card [data-entity]')].some(b=>b.dataset.entity==='village')"),false);
   assert.equal(await ev("[...document.querySelectorAll('.entity-card [data-entity]')].length>=1"),true);
   await click('#tab-graph');await click('.graph-node[data-entity="market"]');
   assert.equal(await ev("[...document.querySelectorAll('.entity-card [data-entity]')].some(b=>b.dataset.entity==='louise')"),false);
   assert.match(await ev("document.querySelector('.entity-card').textContent"),/Quête|quête/);
  });
  await check('D16: typing « Louise la vendeuse de fleurs » in game gives no entity link and no note',async()=>{
   await click('#tab-chat');await ask('Qui est Louise la vendeuse de fleurs ?');
   assert.match(await ev("document.querySelector('#conversation').textContent"),/ne trouve pas d’élément probant/);
   assert.equal(await ev("document.querySelectorAll('#conversation .entity-link').length"),0);
   assert.doesNotMatch(await ev("document.querySelector('#conversation').textContent"),/Notes de campagne/);
   await ask('Que sait-on du village ?');
   assert.equal(await ev("document.querySelectorAll('#conversation .entity-link').length"),0);
  });
  await check('D16: a confirmed entity (Marché) typed in game is linkable',async()=>{
   await ask('Que sait-on du Marché des Fleurs épanouies ?');
   assert.ok(await ev("document.querySelectorAll('#conversation .entity-link[data-entity=market]').length>=1"));
  });
  await check('prep reset: « Réinitialiser la scène » removes all extracted entities and the graph returns to 6 nodes',async()=>{
   await click('#mode-switch');await click('#mode-prep');
   assert.equal(await ev("document.querySelector('#story-result').hidden"),false);
   await click('#reset-story');await graphTab();
   assert.equal(await ev("Object.keys(ENTITIES).length"),6);assert.equal((await nodes()).length,6);
   assert.equal(await ev("document.querySelector('#story-result').hidden"),true);
   assert.equal(await ev("document.querySelector('#analyze-story').disabled"),false);
   assert.equal(await ev("ENTITIES.maelle.connections.join()"),'bridge,goblins');
   await click('#tab-narration');await click('#analyze-story');assert.equal(await ev("Object.keys(ENTITIES).length"),17);
  });
  await check('prep: another text keeps the simulated-scene guard',async()=>{
   await click('#reset-story');await ev("document.querySelector('#campaign-text').value='une autre scène';true");await click('#analyze-story');
   assert.match(await ev("document.querySelector('#story-result').textContent"),/simule uniquement la scène préécrite/);
   await click('#reset-story');assert.ok(await ev("document.querySelector('#campaign-text').value.includes('joncquilles')"));
  });

  // ---------- Review candidates (C1-C12) ----------
  const prepAnalysis=async()=>{await load(1180,820);await click('#mode-prep');await click('#analyze-story');};
  const trailSteps=()=>ev("trail.map(s=>s.type+':'+(s.id||''))");
  await prepAnalysis();await graphTab();await click('.graph-node[data-entity="louise"]');await clickText('.card-actions button','Confirmer');
  await check('C7: after Confirmer the focus lands on the card, not on the page body',async()=>{assert.equal(await ev("document.activeElement.classList.contains('entity-card')"),true);});
  await click('#mode-switch');await click('#mode-game');await ask('Qui est Louise la vendeuse de fleurs ?');
  await check('C1: confirmed Louise is linkable in the chat',async()=>{assert.ok(await ev("document.querySelectorAll('#conversation .entity-link[data-entity=louise]').length>=1"));});
  await click('#mode-switch');await click('#mode-prep');await graphTab();await click('.graph-node[data-entity="louise"]');await clickText('.card-actions button','Retirer du graphe');
  await check('C7: after Retirer the focus lands on a tab, not on the page body',async()=>{assert.equal(await ev("document.activeElement.dataset.view!==undefined"),true);});
  await click('#mode-switch');await click('#mode-game');
  await check('C1: after Louise is removed in Préparation, the chat keeps her name as plain text, no dead link',async()=>{
   assert.equal(await ev("document.querySelectorAll('#conversation .entity-link[data-entity=louise]').length"),0);
   assert.match(await ev("document.querySelector('#conversation').textContent"),/Louise la vendeuse de fleurs/);
  });
  await check('C10/C11/C6: in-game caption does not claim « confirmées », aria-label and DOM tab order follow the mode',async()=>{
   await graphTab();assert.doesNotMatch(await ev("document.querySelector('#view-graph .suggest-label').textContent"),/entités confirmées/);
   assert.match(await ev("document.querySelector('#left-panel').getAttribute('aria-label')"),/Chat/);
   assert.deepEqual(await ev("[...document.querySelectorAll('.tabs [data-view]')].filter(b=>!b.hidden).map(b=>b.dataset.view)"),['chat','graph']);
   await click('#mode-switch');await click('#mode-prep');
   assert.match(await ev("document.querySelector('#left-panel').getAttribute('aria-label')"),/Raconter/);
   assert.deepEqual(await ev("[...document.querySelectorAll('.tabs [data-view]')].filter(b=>!b.hidden).map(b=>b.dataset.view)"),['narration','graph']);
  });
  await prepAnalysis();await graphTab();await click('.graph-node[data-entity="market"]');await click('#source-page .entity-card [data-entity=louise]');
  await check('C2: Retirer on a card reached through links returns the trail to its root (D19)',async()=>{
   assert.deepEqual(await trailLabels(),['Graphe','📍 Marché des Fleurs épanouies','👤 Louise la vendeuse de fleurs']);
   await clickText('.card-actions button','Retirer du graphe');
   assert.equal(await ev("document.querySelector('#trail').hidden"),true);assert.equal(await ev("trail.length"),0);
   assert.match(await ev("document.querySelector('#page-heading').textContent"),/Fiche de l’entité sélectionnée/);
  });
  await prepAnalysis();await graphTab();await click('.graph-node[data-entity="market"]');await click('#source-page .entity-card [data-entity=louise]');await click('#source-page .entity-card [data-entity=market]');
  await click('#tab-narration');await clickText('#story-result button','C’est Maëlle');
  await check('C8: a removed entity never leaves two identical consecutive steps in the trail',async()=>{
   const steps=await trailSteps();for(let i=1;i<steps.length;i++)assert.notEqual(steps[i],steps[i-1],'consecutive duplicate in '+JSON.stringify(steps));
  });
  await check('P14-T01: « C’est Maëlle » links Maëlle to the market and the quest, removes Louise, and resolves the row',async()=>{
   assert.equal(await ev("ENTITIES.louise===undefined"),true);
   assert.ok(await ev("ENTITIES.maelle.connections.includes('market')&&ENTITIES.maelle.connections.includes('flowerquest')"));
   const merchant=await ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.includes('Louise ou Maëlle')).textContent");
   assert.match(merchant,/Choix confirmé : Maëlle la marchande reliée au marché et à la quête\./);
   assert.equal(await ev("[...document.querySelectorAll('#story-result button')].filter(b=>b.textContent.startsWith('C’est')).every(b=>b.disabled)"),true);
   assert.equal(await ev("document.querySelectorAll('#story-result .entity-link[data-entity=louise]').length"),0);
   await click('#mode-switch');await click('#mode-game');await graphTab();
   assert.equal((await nodes()).length,15);assert.equal(await ev("document.querySelectorAll('#view-graph svg line').length"),15);
  });
  await prepAnalysis();await clickText('#story-result button','C’est Louise');
  await check('P14-T01: « C’est Louise » confirms Louise and links her; then cancelling the market links updates the doubt row (C3)',async()=>{
   const row=()=>ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.includes('Louise ou Maëlle')).querySelector('.story-status').textContent");
   assert.match(await row(),/Choix confirmé : Louise la vendeuse de fleurs reliée au marché et à la quête\./);
   await ev("[...document.querySelectorAll('#story-result .story-item[data-confidence=high]')].find(e=>e.textContent.includes('marché aux fleurs')).querySelector(':scope > button').click();true");
   const text=await row();assert.match(text,/Louise la vendeuse de fleurs reliée à la quête\./);assert.doesNotMatch(text,/marché/);
  });
  await prepAnalysis();await clickText('#story-result button','Confirmer le lieu provisoire');
  await check('P14-T01: « Confirmer le lieu provisoire » links the village to the illness and shows it in-game',async()=>{
   assert.match(await ev("[...document.querySelectorAll('#story-result .story-item')].find(e=>e.textContent.includes('le village')).textContent"),/confirmé et relié à la maladie/);
   await click('#mode-switch');await click('#mode-game');await graphTab();
   const list=await nodes();assert.equal(list.length,16);assert.ok(list.includes('village'));
   assert.equal(await ev("document.querySelectorAll('#view-graph svg line').length"),14);
   assert.equal(await ev("document.querySelectorAll('#view-graph .badge').length"),0);
  });
  await prepAnalysis();await graphTab();await click('.graph-node[data-entity="market"]');await click('#tab-narration');await click('#reset-story');
  await check('prep reset with a card open closes the card and returns to the placeholder',async()=>{
   assert.equal(await ev("document.querySelector('#trail').hidden"),true);assert.equal(await ev("document.querySelectorAll('.entity-card').length"),0);
   assert.equal(await ev("Object.keys(ENTITIES).length"),6);
  });
  await prepAnalysis();await clickText('#story-result button','Tester cette résolution et ajouter Gimli au graphe');await graphTab();await click('.graph-node[data-entity="gimli"]');await clickText('.card-actions button','Confirmer');await click('#tab-narration');
  await check('Gimli confirmed from his card updates the Raconter line',async()=>{assert.match(await ev("document.querySelector('#story-result').textContent"),/Gimli \(confirmée\)/);});
  await load(1180,820);await click('#mode-game');await ask('Quelle est la séquence de combat ?');
  await check('C4: suggestions and source link are at least 44 px high',async()=>{
   assert.ok(await ev("[...document.querySelectorAll('.suggestions button')].every(b=>b.getBoundingClientRect().height>=44)"),'suggestions');
   assert.ok(await ev("[...document.querySelectorAll('.source-link')].every(b=>b.getBoundingClientRect().height>=44)"),'source link');
  });
  await prepAnalysis();await graphTab();
  await check('C12: the graph edges are redrawn after every resize, not only the first',async()=>{
   for(const width of [1100,1000,1180]){await send('Emulation.setDeviceMetricsOverride',{width,height:820,deviceScaleFactor:1,mobile:false});await sleep(150);
    assert.ok(await ev("Math.abs(+document.querySelector('#view-graph svg').getAttribute('width')-document.querySelector('#view-graph .graph').getBoundingClientRect().width)<2"),'stale edges after resize to '+width);}
  });
  for(const [width,height] of [[1024,768],[900,700],[800,600]]){
   await load(width,height);
   for(const mode of ['#mode-game','#mode-prep']){
    await click(mode);await sleep(80);
    await check(`header wrap: ${mode.slice(6)} at ${width}x${height} fits the window without page scroll`,async()=>{
     assert.equal(await ev("document.documentElement.scrollHeight<=innerHeight+1"),true);assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
    });
    await click('#mode-switch');
   }
  }

  // ---------- Layout at three sizes ----------
  for(const [width,height,mobile] of [[1180,820,false],[768,1024,true],[390,844,true]]){
   await load(width,height,mobile);
   await check(`layout ${width}x${height}: start screen has no horizontal overflow, buttons >= 44 px`,async()=>{
    assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
    assert.ok(await ev("document.querySelector('#mode-prep').getBoundingClientRect().height>=44"));
    if(width<=768)assert.equal(await ev("getComputedStyle(document.querySelector('.mode-choices')).gridTemplateColumns.split(' ').length"),1);
   });
   if(width===390||width===768)await shot(`modes-start-${width}x${height}.png`);
   await goPrepAnalysis();await click('#tab-graph');await sleep(120);
   await check(`layout ${width}x${height}: prep graph no overflow, 17 nodes, switch and tabs >= 44 px, entity links >= 44 px`,async()=>{
    assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
    assert.equal((await nodes()).length,17);
    assert.ok(await ev("document.querySelector('#mode-switch').getBoundingClientRect().height>=44"));
    assert.ok(await ev("[...document.querySelectorAll('[data-view]')].filter(b=>b.offsetParent!==null).every(b=>b.getBoundingClientRect().height>=44)"));
    await click('#tab-narration');assert.ok(await ev("document.querySelector('#story-result .entity-link').getBoundingClientRect().height>=44"));
    assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
   });
   await click('#tab-graph');await sleep(80);await click('.graph-node[data-entity="louise"]');await sleep(80);
   await shot(`modes-prep-card-${width}x${height}.png`);
   await check(`layout ${width}x${height}: Louise card actions visible without horizontal overflow`,async()=>{
    assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
    assert.equal(await ev("document.querySelectorAll('.card-actions button').length"),2);
    assert.ok(await ev("[...document.querySelectorAll('.card-actions button')].every(b=>b.getBoundingClientRect().height>=44)"));
   });
   await click('#mode-switch');await click('#mode-game');await sleep(120);
   await check(`layout ${width}x${height}: in-game fits (header + panels) with no horizontal overflow`,async()=>{
    assert.equal(await ev("document.documentElement.scrollWidth>innerWidth"),false);
    if(width>768)assert.equal(await ev("document.documentElement.scrollHeight<=innerHeight+1"),true);
   });
   await shot(`modes-game-${width}x${height}.png`);
  }
  await check('no uncaught page errors or console.error during the whole run',async()=>{assert.deepEqual(pageErrors,[]);});
 } finally {
  try{if(browserWs&&browserWs.readyState===1)browserWs.send(JSON.stringify({id:777,method:'Browser.close'}));}catch{}
  try{if(ws)ws.close();if(browserWs)browserWs.close();}catch{}
  edge.kill();await sleep(300);try{fs.rmSync(profile,{recursive:true,force:true});}catch{}
  console.log(results.join('\n'));
  const failed=results.filter(line=>line.startsWith('FAIL')).length;
  console.log(failed?`${failed} CHECK(S) FAILED of ${results.length}`:`PASS: ${results.length} checks`);
 }
})().catch(error=>{console.error(error);process.exitCode=1;});
