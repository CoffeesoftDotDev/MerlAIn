import { useState } from 'react'
import './GrimoireDemo.css'

type DemoEntity = {
  id: string
  name: string
  kind: 'lieu' | 'personnage' | 'créature' | 'objet'
  description: string
  links: string[]
}

const entities: DemoEntity[] = [
  { id: 'bridge', name: 'Pont Moussu', kind: 'lieu', description: 'Un vieux pont de pierre au-dessus de la rivière Brune.', links: ['merchant', 'goblins'] },
  { id: 'merchant', name: 'Maëlle la marchande', kind: 'personnage', description: 'Une marchande itinérante qui tient parfois un étal près du pont.', links: ['bridge', 'bell'] },
  { id: 'goblins', name: 'Gobelins des berges', kind: 'créature', description: 'Un clan fictif qui récupère des objets emportés par la rivière.', links: ['bridge', 'bell'] },
  { id: 'bell', name: 'Cloche de cuivre', kind: 'objet', description: 'Un objet inventé pour illustrer les liens de cette campagne de démonstration.', links: ['merchant', 'goblins'] },
]

const sampleStory = 'Le groupe retrouve Maëlle près du Pont Moussu. Elle leur parle d’une cloche emportée par la rivière.'

export default function GrimoireDemo() {
  const [mode, setMode] = useState<'prep' | 'game'>('prep')
  const [selectedId, setSelectedId] = useState(entities[0].id)
  const [confirmedId, setConfirmedId] = useState<string | null>(null)
  const [story, setStory] = useState(sampleStory)
  const [showProposals, setShowProposals] = useState(false)
  const selectedEntity = entities.find(entity => entity.id === selectedId) ?? entities[0]
  const linkedEntities = selectedEntity.links
    .map(id => entities.find(entity => entity.id === id))
    .filter((entity): entity is DemoEntity => Boolean(entity))

  return (
    <section className="grimoire-demo" aria-labelledby="demo-title">
      <header className="demo-heading">
        <div>
          <p className="eyebrow">ESPACE DE CAMPAGNE · APERÇU LOCAL</p>
          <h1 id="demo-title" tabIndex={-1}>Les Chroniques de Brumelune</h1>
        </div>
        <strong className="demo-fiction-label">Démo — données fictives</strong>
      </header>
      <p className="demo-boundary" role="note">
        Tout ce qui suit est inventé. Les commandes ne font qu’actualiser cet aperçu local : aucune donnée n’est envoyée ni enregistrée.
      </p>
      <div className="demo-mode-picker" role="group" aria-label="Mode de démonstration">
        <button type="button" aria-pressed={mode === 'prep'} onClick={() => setMode('prep')}>Préparation</button>
        <button type="button" aria-pressed={mode === 'game'} onClick={() => setMode('game')}>Assistance en jeu</button>
      </div>

      <div className="demo-workspace">
        <div className="demo-main">
          <section className="demo-panel demo-graph-panel" aria-labelledby="demo-graph-title">
            <div className="demo-panel-heading">
              <div>
                <p className="eyebrow">APERÇU STATIQUE</p>
                <h2 id="demo-graph-title">Graphe de campagne</h2>
              </div>
              <span className="demo-count">{entities.length} entités fictives</span>
            </div>
            <div className="demo-graph" role="group" aria-label="Entités reliées dans le graphe de démonstration">
              <svg className="demo-graph-edges" viewBox="0 0 600 200" preserveAspectRatio="none" aria-hidden="true">
                <line x1="150" y1="55" x2="450" y2="55" />
                <line x1="150" y1="55" x2="150" y2="145" />
                <line x1="450" y1="55" x2="450" y2="145" />
                <line x1="150" y1="145" x2="450" y2="145" />
              </svg>
              <div className="demo-node-grid">
                {entities.map(entity => (
                  <button
                    className="demo-node"
                    data-kind={entity.kind}
                    key={entity.id}
                    type="button"
                    aria-label={entity.name}
                    aria-pressed={selectedId === entity.id}
                    onClick={() => setSelectedId(entity.id)}
                  >
                    <span className="demo-node-kind">{entity.kind}</span>
                    <strong>{entity.name}</strong>
                  </button>
                ))}
              </div>
            </div>
            <p className="demo-graph-description">
              Liens illustrés : Pont Moussu ↔ Maëlle et Gobelins des berges ; ces deux notes sont aussi reliées à la Cloche de cuivre.
            </p>
          </section>

          {mode === 'prep' ? (
            <section className="demo-panel demo-story-panel" aria-labelledby="demo-story-title">
              <div className="demo-panel-heading">
                <div>
                  <p className="eyebrow">PRÉPARATION · SIMULATION LOCALE</p>
                  <h2 id="demo-story-title">Raconter la campagne</h2>
                </div>
              </div>
              <label htmlFor="demo-story">Récit de démonstration</label>
              <textarea id="demo-story" value={story} onChange={event => setStory(event.target.value)} rows={3} />
              <div className="demo-actions">
                <button type="button" onClick={() => setShowProposals(true)} disabled={!story.trim()}>
                  Afficher les propositions simulées
                </button>
                <button type="button" className="demo-secondary-button" onClick={() => {
                  setStory(sampleStory)
                  setShowProposals(false)
                }}>
                  Réinitialiser la scène
                </button>
              </div>
              {showProposals && (
                <div className="demo-result" role="status">
                  <strong>Simulation affichée — aucun modèle n’a analysé ce récit.</strong>
                  <p>Les entités ci-dessus sont des exemples fixes; elles ne sont ni créées ni modifiées par le texte.</p>
                </div>
              )}
            </section>
          ) : (
            <section className="demo-panel demo-game-panel" aria-labelledby="demo-game-title">
              <div className="demo-panel-heading">
                <div>
                  <p className="eyebrow">ASSISTANCE EN JEU · APERÇU STATIQUE</p>
                  <h2 id="demo-game-title">Une scène fictive</h2>
                </div>
              </div>
              <p className="demo-question"><strong>Vous :</strong> Que voit-on près du vieux pont ?</p>
              <p className="demo-answer"><strong>Grimoire :</strong> Maëlle tient son étal près du Pont Moussu.</p>
              <blockquote className="demo-quote">
                Extrait simulé — ce texte inventé n’est pas une citation de livre ni une source PDF.
              </blockquote>
            </section>
          )}
        </div>

        <aside className="demo-panel demo-entity-card" aria-labelledby="demo-entity-title">
          <p className="eyebrow">FICHE · NOTE INVENTÉE</p>
          <h2 id="demo-entity-title">{selectedEntity.name}</h2>
          <p className="demo-entity-kind">{selectedEntity.kind} · campagne fictive</p>
          <p>{selectedEntity.description}</p>
          <h3>Liens de démonstration</h3>
          <ul>
            {linkedEntities.map(entity => <li key={entity.id}>{entity.name}</li>)}
          </ul>
          <button
            type="button"
            className="demo-confirm-button"
            aria-pressed={confirmedId === selectedId}
            onClick={() => setConfirmedId(current => current === selectedId ? null : selectedId)}
          >
            {confirmedId === selectedId ? 'Retirer la confirmation locale' : 'Confirmer cette note (local seulement)'}
          </button>
          {confirmedId === selectedId && <p className="demo-local-status" role="status">Confirmation locale uniquement — rien n’a été enregistré.</p>}
        </aside>
      </div>
    </section>
  )
}
