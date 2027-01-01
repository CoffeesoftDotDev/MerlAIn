import { useRef, useState } from 'react'
import type { FormEvent, KeyboardEvent } from 'react'
import { flushSync } from 'react-dom'
import { Tabs } from '@base-ui/react/tabs'
import {
  BookOpen,
  Check,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  CircleCheck,
  Drama,
  ExternalLink,
  Gem,
  Link,
  MapPin,
  MessageCircle,
  MessageSquare,
  Minus,
  PawPrint,
  Plus,
  Scroll,
  Send,
  Skull,
  Sparkles,
  User,
  UserRound,
  Users,
  Waypoints,
} from 'lucide-react'
import CitationLink from './CitationLink'
import Quill from './Quill'
import {
  AtlasCover,
  BestiaryCover,
  BridgeEngraving,
  BridgeMapArt,
  ChroniclesCover,
  FloristArt,
  GoblinArt,
} from './demo-art'
import './GrimoireDemo.css'

type EntityId = 'goblins' | 'bridge' | 'louise' | 'bell'
type Entity = {
  id: EntityId
  name: string
  kind: 'Créature' | 'Lieu' | 'PNJ' | 'Objet'
  description: string
  links: EntityId[]
}

const entities: Record<EntityId, Entity> = {
  // Order sets the graph grid: each drawn line joins two linked entities.
  goblins: { id: 'goblins', name: 'Gobelin du Pont Moussu', kind: 'Créature', description: 'Un guetteur fictif qui attaque en bande et évite la lumière.', links: ['bridge', 'bell'] },
  bridge: { id: 'bridge', name: 'Pont Moussu', kind: 'Lieu', description: 'Un vieux pont de pierre au-dessus de la rivière Brune.', links: ['louise', 'goblins'] },
  bell: { id: 'bell', name: 'Cloche de cuivre', kind: 'Objet', description: 'Un objet inventé pour illustrer les liens de cette campagne de démonstration.', links: ['louise', 'goblins'] },
  louise: { id: 'louise', name: 'Louise, fleuriste', kind: 'PNJ', description: 'Une fleuriste inventée qui vend ses bouquets près du pont.', links: ['bridge', 'bell'] },
}

const books = [
  { title: 'Les Chroniques de Brumelune', edition: '2e édition · FR', progress: 100, Cover: ChroniclesCover },
  { title: 'Bestiaire du Val Moussu', edition: '1re édition · FR', progress: 100, Cover: BestiaryCover },
  { title: 'Atlas des Marais', edition: '1re édition · FR', progress: 64, Cover: AtlasCover },
]

const categories = [
  { label: 'Créatures', count: 12, Icon: PawPrint, tone: 'red' },
  { label: 'Monstres', count: 8, Icon: Skull, tone: 'purple' },
  { label: 'Objets', count: 23, Icon: Gem, tone: 'gold' },
  { label: 'Lieux', count: 9, Icon: MapPin, tone: 'teal' },
  { label: 'Quêtes', count: 5, Icon: Scroll, tone: 'green' },
  { label: 'PNJ', count: 14, Icon: User, tone: 'violet' },
  { label: 'Personnages joueurs', count: 4, Icon: Users, tone: 'blue' },
]

const suggestions = {
  'Caractéristiques': { Icon: Sparkles, reply: 'Réponse simulée : PV 12, Défense 13, Vitesse 9 m.' },
  'Quêtes liées': { Icon: Link, reply: 'Réponse simulée : « La cloche engloutie », une quête inventée.' },
  'Raconter la scène': { Icon: Drama, reply: 'Réponse simulée : la brume monte, des yeux jaunes brillent sous l’arche.' },
}

const sampleStory = 'Le groupe retrouve Louise près du Pont Moussu. Elle leur parle d’une cloche emportée par la rivière.'

export default function GrimoireDemo({ mode, compact }: { mode: 'prep' | 'game'; compact: boolean }) {
  const [tab, setTab] = useState('chat')
  const [detailId, setDetailId] = useState<EntityId | null>(null)
  const [confirmed, setConfirmed] = useState<EntityId[]>([])
  const [story, setStory] = useState(sampleStory)
  const [showProposals, setShowProposals] = useState(false)
  const [suggestion, setSuggestion] = useState<keyof typeof suggestions | null>(null)
  const [draft, setDraft] = useState('')
  const [notice, setNotice] = useState('')
  const [sourceNotice, setSourceNotice] = useState(false)
  const passageRef = useRef<HTMLDivElement>(null)
  const detailRef = useRef<HTMLElement>(null)
  const suggestionRef = useRef<HTMLElement>(null)

  function openFiche(id: EntityId) {
    flushSync(() => setDetailId(id))
    detailRef.current?.focus({ preventScroll: true })
    detailRef.current?.scrollIntoView?.({ block: 'nearest' })
  }

  function selectNode(id: EntityId) {
    flushSync(() => setDetailId(id))
    detailRef.current?.scrollIntoView?.({ block: 'nearest' })
  }

  function showSuggestion(label: keyof typeof suggestions) {
    flushSync(() => {
      setTab('chat')
      setSuggestion(label)
    })
    suggestionRef.current?.scrollIntoView?.({ block: 'nearest' })
  }

  function toggleConfirmed(id: EntityId) {
    setConfirmed(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id])
  }

  function showPassage() {
    passageRef.current?.focus()
    passageRef.current?.scrollIntoView?.({ block: 'nearest' })
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!draft.trim()) return
    setNotice('Aperçu fictif : aucune question n’est envoyée.')
  }

  function handleKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key !== 'Enter' || event.shiftKey || event.nativeEvent.isComposing) return
    event.preventDefault()
    event.currentTarget.form?.requestSubmit()
  }

  const fiche = detailId ? entities[detailId] : null
  const detail = fiche && (
    <aside className="entity-detail" aria-label={`Fiche de ${fiche.name}`} ref={detailRef} tabIndex={-1}>
      <p className="entity-detail-kicker">Fiche · note inventée · {fiche.kind}</p>
      <h3>{fiche.name}</h3>
      <p>{fiche.description}</p>
      <p className="entity-detail-links">Liens : {fiche.links.map(id => entities[id].name).join(' · ')}</p>
      <button type="button" className="outline-button" aria-pressed={confirmed.includes(fiche.id)} onClick={() => toggleConfirmed(fiche.id)}>
        {confirmed.includes(fiche.id) ? 'Retirer la confirmation locale' : 'Confirmer cette note (local seulement)'}
      </button>
      {confirmed.includes(fiche.id) && <p className="local-status" role="status">Confirmation locale uniquement — rien n’a été enregistré.</p>}
    </aside>
  )

  const cards = (
    <ul className="entity-cards">
      <li className="entity-card">
        <div className="entity-art"><GoblinArt /><span className="entity-chip chip-creature"><PawPrint aria-hidden="true" /> Créature</span></div>
        <h3>{entities.goblins.name}</h3>
        <dl className="stat-chips">
          <div><dt>PV</dt><dd>12</dd></div>
          <div><dt>Défense</dt><dd>13</dd></div>
          <div><dt>Vitesse</dt><dd>9 m</dd></div>
        </dl>
        <button type="button" className="outline-button" onClick={() => openFiche('goblins')}>Ouvrir la fiche{' '}<span className="visually-hidden">: {entities.goblins.name}</span><ExternalLink aria-hidden="true" /></button>
      </li>
      <li className="entity-card">
        <div className="entity-art"><BridgeMapArt /><span className="entity-chip chip-place"><MapPin aria-hidden="true" /> Lieu</span></div>
        <h3>{entities.bridge.name}</h3>
        <p className="entity-summary">Pont de pierre sur la Brune, à une lieue du village.</p>
        <button type="button" className="outline-button" onClick={() => openFiche('bridge')}>Ouvrir la fiche{' '}<span className="visually-hidden">: {entities.bridge.name}</span><ExternalLink aria-hidden="true" /></button>
      </li>
      <li className="entity-card">
        <div className="entity-art"><FloristArt /><span className="entity-chip chip-npc"><User aria-hidden="true" /> PNJ</span></div>
        <h3>{entities.louise.name}</h3>
        {confirmed.includes('louise')
          ? <p className="local-status" role="status">Confirmation locale uniquement — rien n’a été enregistré.</p>
          : <p className="entity-pending">À confirmer · 62 %</p>}
        <button type="button" className="outline-button" aria-pressed={confirmed.includes('louise')} onClick={() => toggleConfirmed('louise')}>
          <Check aria-hidden="true" />
          {confirmed.includes('louise') ? 'Retirer' : 'Confirmer'}{' '}
          <span className="visually-hidden">: {entities.louise.name}</span>
        </button>
      </li>
    </ul>
  )

  const sidebar = (
    <aside className="sidebar" aria-label="Bibliothèque fictive">
      <section aria-labelledby="demo-library-title">
        <div className="section-heading">
          <h2 id="demo-library-title">Bibliothèque</h2>
          <button type="button" className="add-button" disabled aria-label="Ajouter un livre (indisponible dans l’aperçu)">
            <Plus aria-hidden="true" />
          </button>
        </div>
        <ul className="book-list">
          {books.map(({ title, edition, progress, Cover }) => (
            <li className="book-item" key={title}>
              <span className="book-cover" aria-hidden="true"><Cover /></span>
              <div className="book-copy">
                <strong>{title}</strong>
                <p className="book-metadata">{edition}</p>
                {progress === 100 ? (
                  <p className="book-indexed"><CircleCheck aria-hidden="true" /> Indexé</p>
                ) : (
                  <>
                    <p className="book-status"><span>Indexation {progress} %</span></p>
                    <progress aria-label={`Indexation fictive de ${title}`} value={progress} max="100" />
                  </>
                )}
              </div>
            </li>
          ))}
        </ul>
      </section>
      <section className="threads-panel" aria-labelledby="demo-threads-title">
        <div className="section-heading"><h2 id="demo-threads-title">Conversations</h2></div>
        <p className="section-caption">Gardées 30 jours après le dernier échange</p>
        <ul className="thread-list">
          <li><div className="thread-button active" aria-current="page"><MessageCircle aria-hidden="true" /><span>Séquence de combat</span></div></li>
          <li><div className="thread-button"><MessageSquare aria-hidden="true" /><span>Le Pont Moussu</span></div></li>
        </ul>
      </section>
      <details className="grimoire-index" open>
        <summary><BookOpen aria-hidden="true" /><span>Le Grimoire</span><ChevronDown className="summary-chevron" aria-hidden="true" /></summary>
        <ul>
          {categories.map(({ label, count, Icon, tone }) => (
            <li key={label}>
              <span className={`category-icon tone-${tone}`} aria-hidden="true"><Icon /></span>
              <span>{label}</span>
              <span className="category-count">{count}</span>
            </li>
          ))}
        </ul>
      </details>
    </aside>
  )

  return (
    <div className="app-body demo-body">
      {!compact && sidebar}

      <section className="chat-panel" aria-labelledby="demo-title">
        <Tabs.Root className="demo-tabs" value={tab} onValueChange={value => setTab(value as string)}>
          <Tabs.List className="panel-tabs" aria-label="Vue de campagne">
            <Tabs.Tab className="panel-tab" value="chat"><MessageSquare aria-hidden="true" /> Chat</Tabs.Tab>
            <Tabs.Tab className="panel-tab" value="graph"><Waypoints aria-hidden="true" /> Graphe</Tabs.Tab>
          </Tabs.List>
          <header className="demo-banner">
            <h1 id="demo-title" tabIndex={-1}>Les Chroniques de Brumelune</h1>
            <strong>Démo — données fictives</strong>
            <span>Rien n’est envoyé ni enregistré.</span>
          </header>
          <Tabs.Panel className="conversation" value="chat">
            {mode === 'game' ? (
              <>
                <article className="message message-user">
                  <span className="message-avatar" aria-hidden="true"><UserRound /></span>
                  <div className="message-bubble"><p className="visually-hidden">Vous</p><p className="plain-message">Que sait-on des gobelins du Pont Moussu ?</p></div>
                </article>
                <article className="message message-assistant">
                  <span className="message-avatar" aria-hidden="true"><Quill /></span>
                  <div className="message-bubble answer-content">
                    <p className="visually-hidden">MerlAIn (simulé)</p>
                    <p>Ils attaquent en bande et fuient la lumière vive.</p>
                    <div className="citation-list">
                      <button type="button" className="citation-pill" data-citation-key="demo:42" onClick={showPassage}>
                        <BookOpen aria-hidden="true" /> p. 42{' '}<span className="visually-hidden">Voir le passage simulé</span>
                      </button>
                    </div>
                  </div>
                </article>
                {cards}
                {detail}
                {suggestion && (
                  <article className="message message-assistant" ref={suggestionRef}>
                    <span className="message-avatar" aria-hidden="true"><Quill /></span>
                    <div className="message-bubble" role="status"><p className="plain-message">{suggestions[suggestion].reply}</p></div>
                  </article>
                )}
              </>
            ) : (
              <>
                <div className="story-panel">
                  <h2>Raconter la campagne</h2>
                  <label htmlFor="demo-story">Récit de démonstration</label>
                  <textarea id="demo-story" value={story} onChange={event => setStory(event.target.value)} rows={3} />
                  <div className="story-actions">
                    <button type="button" className="gold-button" onClick={() => setShowProposals(true)} disabled={!story.trim()}>
                      Afficher les propositions simulées
                    </button>
                    <button type="button" className="outline-button" onClick={() => {
                      setStory(sampleStory)
                      setShowProposals(false)
                    }}>
                      Réinitialiser la scène
                    </button>
                  </div>
                  {showProposals && (
                    <p className="local-status" role="status">
                      Simulation affichée — aucun modèle n’a analysé ce récit. Les propositions sont des exemples fixes.
                    </p>
                  )}
                </div>
                {showProposals && cards}
                {detail}
              </>
            )}
          </Tabs.Panel>
          <Tabs.Panel className="conversation" value="graph">
            <div className="demo-graph" role="group" aria-label="Entités reliées dans le graphe de démonstration">
              <svg viewBox="0 0 600 260" preserveAspectRatio="none" aria-hidden="true">
                <path d="M150 65 H450 M150 65 V195 M450 65 V195 M150 195 H450" />
              </svg>
              {Object.values(entities).map(entity => (
                <button
                  className={`demo-node node-${entity.kind === 'Créature' ? 'creature' : entity.kind === 'Lieu' ? 'place' : entity.kind === 'PNJ' ? 'npc' : 'item'}`}
                  key={entity.id}
                  type="button"
                  aria-label={entity.name}
                  aria-pressed={detailId === entity.id}
                  onClick={() => selectNode(entity.id)}
                >
                  <span>{entity.kind}</span>
                  <strong>{entity.name}</strong>
                </button>
              ))}
            </div>
            <p className="demo-graph-description">
              Liens illustrés : le Pont Moussu rejoint Louise et le gobelin ; ces deux notes sont aussi reliées à la Cloche de cuivre.
            </p>
            {detail}
          </Tabs.Panel>
        </Tabs.Root>
        {mode === 'game' && (
          <form className="composer" onSubmit={submit}>
            <div className="suggestion-chips" role="group" aria-label="Suggestions fictives">
              {(Object.keys(suggestions) as (keyof typeof suggestions)[]).map(label => {
                const { Icon } = suggestions[label]
                return <button type="button" key={label} onClick={() => showSuggestion(label)}><Icon aria-hidden="true" /> {label}</button>
              })}
            </div>
            <label className="visually-hidden" htmlFor="demo-question">Question fictive</label>
            <div className="composer-field">
              <textarea
                id="demo-question"
                rows={1}
                value={draft}
                placeholder="Posez votre question…"
                onChange={event => { setDraft(event.target.value); setNotice('') }}
                onKeyDown={handleKeyDown}
              />
              <button type="submit" className="send-button" aria-label="Envoyer (aperçu fictif)" disabled={!draft.trim()}>
                <Send aria-hidden="true" />
              </button>
            </div>
            {notice && <p className="composer-footer" role="status">{notice}</p>}
          </form>
        )}
      </section>

      <section className="source-panel" aria-labelledby="demo-source-title">
        <header className="source-heading">
          <p className="source-kicker"><BookOpen aria-hidden="true" /> Source</p>
          <div className="source-heading-copy">
            <h2 id="demo-source-title" className="source-title">Les Chroniques de Brumelune <span>· p. 42</span></h2>
          </div>
        </header>
        <div className="pdf-toolbar">
          <div className="toolbar-group">
            <button type="button" className="toolbar-button" disabled aria-label="Page précédente"><ChevronLeft aria-hidden="true" /></button>
            <span>42 / 312</span>
            <button type="button" className="toolbar-button" disabled aria-label="Page suivante"><ChevronRight aria-hidden="true" /></button>
          </div>
          <div className="toolbar-group">
            <button type="button" className="toolbar-button" disabled aria-label="Réduire la page"><Minus aria-hidden="true" /></button>
            <span className="zoom-value">100 %</span>
            <button type="button" className="toolbar-button" disabled aria-label="Agrandir la page"><Plus aria-hidden="true" /></button>
          </div>
        </div>
        <div className="source-scroll">
          <article className="demo-page">
            <p className="demo-page-flag">Extrait simulé — pas un PDF</p>
            <p className="demo-page-chapter">Chapitre 4 — Les affrontements</p>
            <h3>4.2 Les gobelins des ponts</h3>
            <p>Sous les arches moussues, les clans gobelins guettent les voyageurs qui s’attardent après la tombée du jour. Ils connaissent chaque pierre et chaque remous de la Brune.</p>
            <div className="demo-passage" ref={passageRef} tabIndex={-1} data-citation-target="">
              <p className="demo-passage-label">Passage cité · preuve</p>
              <p>Les gobelins des ponts attaquent en bande. Ils fuient toute lumière vive.</p>
            </div>
            <p>Un groupe prudent garde une lanterne haute et évite de se séparer sur le tablier du pont.</p>
            <figure>
              <BridgeEngraving />
              <figcaption>Gobelins en embuscade sur le Pont Moussu</figcaption>
            </figure>
          </article>
        </div>
        <button type="button" className="source-expand" onClick={() => setSourceNotice(true)}>
          <BookOpen aria-hidden="true" /> Ouvrir la page complète <ExternalLink aria-hidden="true" />
        </button>
        {sourceNotice && <p className="local-status" role="status">Aperçu fictif : aucun PDF à ouvrir.</p>}
      </section>
      {compact && sidebar}
      <CitationLink citationKey="demo:42" />
    </div>
  )
}
