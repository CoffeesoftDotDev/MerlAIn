import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent, KeyboardEvent as ReactKeyboardEvent, RefObject } from 'react'
import {
  BookMarked,
  BookOpen,
  ChevronLeft,
  ChevronRight,
  CircleCheck,
  LogOut,
  Maximize,
  MessageSquare,
  Minimize,
  Minus,
  Plus,
  ScrollText,
  Send,
  Sparkles,
  UserRound,
  X,
} from 'lucide-react'
import { ApiError, api } from './api'
import { statusLabel, type Book, type BookStatus } from './books'
import CitationLink from './components/CitationLink'
import ImportLogPage from './components/ImportLogPage'
import Quill from './components/Quill'
import { Button } from './components/ui/button'
import { Dialog } from './components/ui/dialog'
import './App.css'

const PdfPage = lazy(() => import('./PdfPage'))
const GrimoireDemo = lazy(() => import('./components/GrimoireDemo'))

type Thread = { id: string; title: string; updatedAt: string }
type BookMetadata = { title: string; game: string; edition: string; language: 'fr' | 'en' }
type Citation = {
  bookId: string
  bookTitle: string
  language: string
  page: number
  heading: string
  excerpt: string
  score: number
}
type Answer = {
  status: 'answered' | 'passages' | 'no_reliable_answer'
  form: { kind: string; headline: string; items: { label: string; value: string }[] } | null
  quote: Citation | null
  interpretation: string | null
  citations: Citation[]
  notice: string | null
  searches?: string[] | null
}
type Message = {
  id: number
  role: string
  text: string
  answer: Answer | null
  createdAt: string
}
type Source = { citation: Citation; page: number }
type ThreadMessages = { question: Message; reply: Message }

const completedStatuses = new Set<BookStatus>(['Ready', 'Partial', 'Failed'])

function formatSize(bytes: number) {
  return new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 1 }).format(bytes / 1024 / 1024) + ' Mo'
}

function initials(username: string) {
  const parts = username.split(/[\s._-]+/).filter(Boolean)
  return (parts.length > 1 ? parts[0][0] + parts[1][0] : username.slice(0, 2)).toUpperCase()
}

// Books have no cover image yet: give each one a stable tint.
function coverTint(id: string) {
  let sum = 0
  for (const character of id) sum += character.charCodeAt(0)
  return sum % 4
}

function problemMessage(error: unknown) {
  if (error instanceof ApiError) return error.message
  return 'Le service est momentanément indisponible.'
}

function answerFormLabel(kind: string) {
  switch (kind) {
    case 'number':
      return 'règle chiffrée avec conditions'
    case 'cases':
      return 'règle avec ses cas'
    case 'steps':
      return 'étapes'
    case 'yes_no':
      return 'oui / non'
    default:
      return kind.replaceAll('_', ' ')
  }
}

function useCompactLayout() {
  const [isCompact, setIsCompact] = useState(
    () => window.matchMedia?.('(max-width: 900px)').matches ?? window.innerWidth <= 900,
  )

  useEffect(() => {
    const media = window.matchMedia?.('(max-width: 900px)')
    const update = () => setIsCompact(media?.matches ?? window.innerWidth <= 900)
    media?.addEventListener?.('change', update)
    window.addEventListener('resize', update)
    update()
    return () => {
      media?.removeEventListener?.('change', update)
      window.removeEventListener('resize', update)
    }
  }, [])

  return isCompact
}

function Brand() {
  return (
    <span className="brand-lockup">
      <img className="brand-mark" src="/mark.webp" alt="" width="44" height="44" />
      <span>MerlAIn</span>
    </span>
  )
}

function Login({ onSignedIn, setupRequired, initialError }: { onSignedIn: (username: string) => void; setupRequired: boolean; initialError: string }) {
  const [username, setUsername] = useState('mj')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      await api<void>('/api/v1/auth/login', {
        method: 'POST',
        body: JSON.stringify({ username, password }),
      })
      onSignedIn(username)
    } catch (cause) {
      setError(problemMessage(cause))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="login-shell">
      <section className="login-card" aria-labelledby="login-title">
        <img className="login-logo" src="/logo.webp" alt="MerlAIn" width="200" height="200" />
        <h1 id="login-title">Retrouvez vos règles</h1>
        <p className="muted">Connectez-vous pour retrouver vos livres.</p>
        {setupRequired && (
          <p className="notice" role="status">
            Le compte local n’est pas encore configuré. Lancez la commande <code>--admin-setup</code> sur l’hôte.
          </p>
        )}
        {initialError && <p className="error-message" role="alert">{initialError}</p>}
        <form onSubmit={submit}>
          <label htmlFor="username">Identifiant</label>
          <input id="username" autoComplete="username" value={username} onChange={e => setUsername(e.target.value)} required />
          <label htmlFor="password">Mot de passe</label>
          <input id="password" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required />
          {error && <p className="error-message" role="alert">{error}</p>}
          <button className="primary-button" type="submit" disabled={busy}>
            {busy ? 'Connexion…' : 'Se connecter'}
          </button>
        </form>
      </section>
    </main>
  )
}

function BookLibrary({
  books,
  onUpload,
  onRetry,
  onConfirmMetadata,
  onReindex,
  onOpenLogs,
  logsButtonRef,
  busy,
}: {
  books: Book[]
  onUpload: (file: File) => Promise<void>
  onRetry: (book: Book, forceOcr: boolean) => Promise<void>
  onConfirmMetadata: (book: Book, metadata: BookMetadata) => Promise<void>
  onReindex: (book: Book) => Promise<void>
  onOpenLogs: () => void
  logsButtonRef: RefObject<HTMLButtonElement | null>
  busy: boolean
}) {
  const [file, setFile] = useState<File | null>(null)
  const [error, setError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!file) return
    const formElement = event.currentTarget
    setError('')
    try {
      await onUpload(file)
      setFile(null)
      formElement.reset()
    } catch (cause) {
      setError(problemMessage(cause))
    }
  }

  return (
    <section className="library-panel" aria-labelledby="library-title">
      <form className="upload-form" onSubmit={submit}>
        <div className="section-heading">
          <h2 id="library-title">Bibliothèque</h2>
          <div className="section-actions">
            <button
              ref={logsButtonRef}
              className="add-button log-button"
              type="button"
              title="Journal des imports"
              aria-label="Journal des imports"
              onClick={onOpenLogs}
            >
              <ScrollText aria-hidden="true" />
            </button>
            <label className="add-button" title="Ajouter un PDF">
              <input
                type="file"
                accept="application/pdf,.pdf"
                aria-label="Ajouter un PDF"
                onChange={event => setFile(event.currentTarget.files?.[0] ?? null)}
              />
              <Plus aria-hidden="true" />
            </label>
          </div>
        </div>
        {file && (
          <div className="upload-pending">
            <span>{file.name}</span>
            <button className="primary-button" type="submit" disabled={busy}>
              {busy ? 'Envoi…' : 'Importer'}
            </button>
          </div>
        )}
      </form>
      {error && <p className="error-message" role="alert">{error}</p>}
      {books.length === 0 ? (
        <p className="empty-state">Votre bibliothèque est vide. Ajoutez un PDF avec le bouton +.</p>
      ) : (
        <ul className="book-list">
          {books.map(book => {
            const progress = book.pageCount === 0 ? 0 : Math.min(100, Math.round(book.processedPages / book.pageCount * 100))
            const running = book.status === 'Queued' || book.status === 'Processing'
            const retryPages = (book.status === 'Failed' || book.status === 'Partial') && !book.indexError
            return (
              <li className="book-item" key={book.id}>
                <span className={`book-cover book-cover-${coverTint(book.id)}`} aria-hidden="true"><BookMarked /></span>
                <div className="book-copy">
                  <strong>{book.title}</strong>
                  {book.metadataConfirmed && (
                    <p className="book-metadata">{[book.game, book.edition, book.language.toUpperCase()].filter(Boolean).join(' · ')}</p>
                  )}
                  {book.status === 'Ready' && !book.indexError ? (
                    <p className="book-indexed"><CircleCheck aria-hidden="true" /> Indexé</p>
                  ) : (
                    <div className={`book-status status-${book.status.toLowerCase()}`}>
                      <span>{statusLabel(book.status)}{running ? ` ${progress} %` : ''}</span>
                      <span>{book.processedPages} / {book.pageCount} pages traitées</span>
                    </div>
                  )}
                  {running && (
                    <progress aria-label={`Progression de l’import de ${book.title}`} value={progress} max="100" />
                  )}
                  {book.error && <p className="inline-error">{book.error}</p>}
                  {book.indexError && <p className="inline-error">Indexation : {book.indexError}</p>}
                  {book.indexError && (
                    <button className="text-button" type="button" onClick={() => void onReindex(book)}>
                      Réessayer l’indexation
                    </button>
                  )}
                  {retryPages && (
                    <button className="text-button" type="button" onClick={() => void onRetry(book, false)}>
                      Réessayer les pages en échec
                    </button>
                  )}
                  <details className="book-options">
                    <summary>Détails<span className="visually-hidden"> de {book.title}</span></summary>
                    <p>{book.pageCount} pages · {formatSize(book.sizeBytes)}</p>
                    {completedStatuses.has(book.status) && (
                      <button className="text-button" type="button" onClick={() => void onRetry(book, true)}>
                        Forcer l’OCR sur toutes les pages
                      </button>
                    )}
                  </details>
                </div>
                {!book.metadataConfirmed && <MetadataForm book={book} onSave={onConfirmMetadata} />}
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}

function ConversationList({
  threads,
  threadId,
  loading,
  onSelect,
  onCreate,
}: {
  threads: Thread[]
  threadId: string
  loading: boolean
  onSelect: (id: string) => Promise<void>
  onCreate: () => Promise<void>
}) {
  return (
    <section className="threads-panel" aria-labelledby="threads-title">
      <div className="section-heading">
        <h2 id="threads-title">Conversations</h2>
        <button className="add-button add-button-small" type="button" onClick={() => void onCreate()} aria-label="Nouvelle conversation" title="Nouvelle conversation">
          <Plus aria-hidden="true" />
        </button>
      </div>
      <p className="section-caption">Gardées 30 jours après le dernier échange</p>
      {loading && <p className="muted">Chargement…</p>}
      <ul className="thread-list">
        {threads.map(thread => (
          <li key={thread.id}>
            <button
              className={`thread-button${thread.id === threadId ? ' active' : ''}`}
              type="button"
              aria-current={thread.id === threadId ? 'page' : undefined}
              onClick={() => void onSelect(thread.id)}
            >
              <MessageSquare aria-hidden="true" /><span>{thread.title}</span>
            </button>
          </li>
        ))}
      </ul>
    </section>
  )
}

function MetadataForm({
  book,
  onSave,
}: {
  book: Book
  onSave: (book: Book, metadata: BookMetadata) => Promise<void>
}) {
  const [title, setTitle] = useState(book.title)
  const [game, setGame] = useState(book.game)
  const [edition, setEdition] = useState(book.edition)
  const [language, setLanguage] = useState<BookMetadata['language']>(book.language === 'en' ? 'en' : 'fr')
  const [error, setError] = useState('')
  const prefix = `book-${book.id}`

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    try {
      await onSave(book, { title, game, edition, language })
    } catch (cause) {
      setError(problemMessage(cause))
    }
  }

  return (
    <details className="metadata-details" open={!book.metadataConfirmed}>
      <summary>Informations à confirmer</summary>
      <form className="metadata-form" onSubmit={submit}>
        <label htmlFor={`${prefix}-title`}>Titre</label>
        <input id={`${prefix}-title`} value={title} onChange={event => setTitle(event.target.value)} required />
        <label htmlFor={`${prefix}-game`}>Jeu</label>
        <input id={`${prefix}-game`} value={game} onChange={event => setGame(event.target.value)} />
        <label htmlFor={`${prefix}-edition`}>Édition</label>
        <input id={`${prefix}-edition`} value={edition} onChange={event => setEdition(event.target.value)} />
        <label htmlFor={`${prefix}-language`}>Langue du livre</label>
        <select id={`${prefix}-language`} value={language} onChange={event => setLanguage(event.target.value === 'en' ? 'en' : 'fr')}>
          <option value="fr">Français</option>
          <option value="en">English</option>
        </select>
        {error && <p className="error-message" role="alert">{error}</p>}
        <button className="text-button" type="submit">Confirmer les informations</button>
      </form>
    </details>
  )
}

function MessageContent({
  message,
  onCitation,
}: {
  message: Message
  onCitation: (citation: Citation, trigger: HTMLButtonElement) => void
}) {
  const answer = message.answer
  if (!answer) return <p className="plain-message">{message.text}</p>
  const severalBooks = new Set(answer.citations.map(citation => citation.bookId)).size > 1

  return (
    <div className="answer-content">
      {answer.status === 'no_reliable_answer' && (
        <p className="answer-state no-answer" role="status">Aucune réponse fiable trouvée dans les livres importés.</p>
      )}
      {answer.status === 'passages' && (
        <p className="answer-state passages-state" role="status">Passages trouvés, sans interprétation.</p>
      )}
      {answer.form && (
        <>
          <p className="answer-shape-label">Interprétation du Grimoire · {answerFormLabel(answer.form.kind)}</p>
          <section className="answer-form" aria-label={answer.form.headline}>
            <h3>{answer.form.headline}</h3>
            <dl>
              {answer.form.items.map(item => (
                <div key={`${item.label}-${item.value}`}><dt>{item.label}</dt><dd>{item.value}</dd></div>
              ))}
            </dl>
          </section>
        </>
      )}
      {answer.quote && (
        <blockquote className="book-quote">
          {answer.form && <p className="quote-label">Le livre dit :</p>}
          <p>{answer.quote.excerpt}</p>
          <cite>{answer.quote.bookTitle} · page {answer.quote.page}</cite>
        </blockquote>
      )}
      {answer.interpretation && (
        <p className="interpretation">
          <strong>Interprétation : </strong>{answer.interpretation}
        </p>
      )}
      {answer.notice && <p className="answer-notice">{answer.notice}</p>}
      {answer.citations.length > 0 && (
        <div className="citation-list" role="group" aria-label="Sources">
          {answer.citations.map((citation, index) => (
            <button
              key={`${citation.bookId}-${citation.page}-${index}`}
              className="citation-pill"
              type="button"
              title={`${citation.bookTitle} · page ${citation.page}${citation.heading ? ` · ${citation.heading}` : ''}`}
              data-citation-key={`${citation.bookId}:${citation.page}`}
              onClick={event => onCitation(citation, event.currentTarget)}
            >
              <BookOpen aria-hidden="true" />
              <span>p. {citation.page}</span>{' '}
              {severalBooks && <span className="citation-book" aria-hidden="true">{citation.bookTitle}</span>}
              <span className="visually-hidden">
                Voir la source : {citation.bookTitle}{citation.heading ? `, ${citation.heading}` : ''}
              </span>
            </button>
          ))}
        </div>
      )}
      {answer.searches && answer.searches.length > 0 && (
        <details className="answer-searches">
          <summary>Recherches effectuées ({answer.searches.length})</summary>
          <ul>
            {answer.searches.map(query => <li key={query}>{query}</li>)}
          </ul>
        </details>
      )}
    </div>
  )
}

function ChatPanel({
  messages,
  busy,
  error,
  question,
  onQuestionChange,
  onSend,
  onCitation,
  questionRef,
}: {
  messages: Message[]
  busy: boolean
  error: string
  question: string
  onQuestionChange: (value: string) => void
  onSend: (text: string) => Promise<boolean>
  onCitation: (citation: Citation, trigger: HTMLButtonElement) => void
  questionRef: RefObject<HTMLTextAreaElement | null>
}) {
  const endRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const reducedMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
    endRef.current?.scrollIntoView?.({ block: 'end', behavior: reducedMotion ? 'auto' : 'smooth' })
  }, [messages, busy])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!question.trim() || busy) return
    if (await onSend(question.trim())) onQuestionChange('')
  }

  function handleQuestionKeyDown(event: ReactKeyboardEvent<HTMLTextAreaElement>) {
    if (event.key !== 'Enter' || event.shiftKey || event.nativeEvent.isComposing) return
    event.preventDefault()
    event.currentTarget.form?.requestSubmit()
  }

  return (
    <section className="chat-panel" aria-labelledby="chat-title">
      <header className="panel-tabs">
        <h1 id="chat-title" className="panel-tab active" tabIndex={-1}><MessageSquare aria-hidden="true" /> Chat</h1>
      </header>
      <div className="conversation" aria-label="Conversation" aria-live="polite" aria-relevant="additions">
        {messages.length === 0 ? (
          <div className="welcome-card">
            <img className="welcome-logo" src="/logo.webp" alt="" width="200" height="200" />
            <h2>À vous de jouer</h2>
            <p>Posez une question sur vos livres. Les réponses utiles sont accompagnées de leurs sources.</p>
          </div>
        ) : messages.map(message => (
          <article className={`message message-${message.role}`} key={message.id}>
            <span className="message-avatar" aria-hidden="true">{message.role === 'user' ? <UserRound /> : <Quill />}</span>
            <div className="message-bubble">
              <p className="visually-hidden">{message.role === 'user' ? 'Vous' : 'MerlAIn'}</p>
              <MessageContent message={message} onCitation={onCitation} />
            </div>
          </article>
        ))}
        {busy && <p className="loading-message" role="status">Recherche dans les règles…</p>}
        <div ref={endRef} />
      </div>
      {error && <p className="error-message chat-error" role="alert">{error}</p>}
      <form className="composer" onSubmit={submit}>
        <label className="visually-hidden" htmlFor="question">Votre question</label>
        <div className="composer-field">
          <textarea
            id="question"
            ref={questionRef}
            value={question}
            maxLength={2000}
            rows={2}
            aria-describedby="question-help"
            placeholder="Posez votre question…"
            onChange={event => onQuestionChange(event.target.value)}
            onKeyDown={handleQuestionKeyDown}
            disabled={busy}
          />
          <button className="send-button" type="submit" disabled={busy || !question.trim()} aria-label="Envoyer">
            <Send aria-hidden="true" />
          </button>
        </div>
        <div className="composer-footer">
          <span id="question-help">Entrée pour envoyer · Maj + Entrée pour une nouvelle ligne</span>
          <span>{question.length} / 2000</span>
        </div>
      </form>
    </section>
  )
}

function SourcePane({
  source,
  fullscreen,
  onClose,
  onToggleFullscreen,
  onPageChange,
  closeButtonRef,
  modal = false,
  showFullscreen = true,
}: {
  source: Source
  fullscreen: boolean
  onClose: () => void
  onToggleFullscreen: () => void
  onPageChange: (page: number) => void
  closeButtonRef: RefObject<HTMLButtonElement | null>
  modal?: boolean
  showFullscreen?: boolean
}) {
  const { citation } = source
  const [pageCount, setPageCount] = useState(0)
  const [zoom, setZoom] = useState(100)
  const dialogRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!fullscreen) return
    const previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
    closeButtonRef.current?.focus()

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault()
        onToggleFullscreen()
        return
      }
      if (event.key !== 'Tab' || !dialogRef.current) return
      const focusable = Array.from(dialogRef.current.querySelectorAll<HTMLElement>(
        'button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])',
      ))
      if (focusable.length === 0) return
      const first = focusable[0]
      const last = focusable[focusable.length - 1]
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault()
        last.focus()
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault()
        first.focus()
      }
    }

    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      previousFocus?.focus()
    }
  }, [closeButtonRef, fullscreen, onToggleFullscreen])

  return (
    <section
      ref={dialogRef}
      className={`source-panel${fullscreen ? ' source-fullscreen' : ''}`}
      aria-labelledby="source-kicker source-title"
      role={fullscreen ? 'dialog' : 'region'}
      aria-modal={fullscreen && !modal ? true : undefined}
      tabIndex={fullscreen ? -1 : undefined}
    >
      <header className="source-heading">
        <p className="source-kicker" id="source-kicker"><BookOpen aria-hidden="true" /> Source</p>
        <button ref={closeButtonRef} className="icon-button" type="button" onClick={onClose} aria-label="Fermer la source"><X aria-hidden="true" /></button>
        <div className="source-heading-copy">
          {modal ? <Dialog.Title id="source-title" className="source-title">{citation.bookTitle}</Dialog.Title> : <h2 id="source-title" className="source-title">{citation.bookTitle}</h2>}
          {modal
            ? <Dialog.Description className="source-meta">{citation.heading || 'Page de référence'} · p. {source.page}</Dialog.Description>
            : <p className="source-meta">{citation.heading || 'Page de référence'} · p. {source.page}</p>}
        </div>
      </header>
      <div className="pdf-toolbar">
        <div className="toolbar-group">
          <button className="toolbar-button" type="button" onClick={() => onPageChange(source.page - 1)} disabled={source.page <= 1} aria-label="Page précédente"><ChevronLeft aria-hidden="true" /></button>
          <label className="visually-hidden" htmlFor="source-page">Page</label>
          <input
            id="source-page"
            type="number"
            min={1}
            max={pageCount || undefined}
            value={source.page}
            onChange={event => {
              const next = Number(event.currentTarget.value)
              if (Number.isInteger(next) && next > 0) onPageChange(next)
            }}
          />
          <span aria-live="polite">/ {pageCount || '…'}</span>
          <button className="toolbar-button" type="button" onClick={() => onPageChange(source.page + 1)} disabled={pageCount > 0 && source.page >= pageCount} aria-label="Page suivante"><ChevronRight aria-hidden="true" /></button>
        </div>
        <div className="toolbar-group">
          <button className="toolbar-button" type="button" onClick={() => setZoom(value => Math.max(75, value - 25))} disabled={zoom <= 75} aria-label="Réduire la page"><Minus aria-hidden="true" /></button>
          <span className="zoom-value" aria-live="polite">{zoom} %</span>
          <button className="toolbar-button" type="button" onClick={() => setZoom(value => Math.min(200, value + 25))} disabled={zoom >= 200} aria-label="Agrandir la page"><Plus aria-hidden="true" /></button>
        </div>
      </div>
      <div className="source-scroll">
        <Suspense fallback={<p className="pdf-loading" role="status">Préparation du lecteur PDF…</p>}>
          <PdfPage
            bookId={citation.bookId}
            page={source.page}
            excerpt={source.page === citation.page ? citation.excerpt : ''}
            onPageCount={setPageCount}
            zoom={zoom / 100}
          />
        </Suspense>
      </div>
      <div className="source-excerpt-card">
        <p className="source-excerpt-label">Passage cité · preuve</p>
        <blockquote className="source-excerpt">{citation.excerpt}</blockquote>
      </div>
      {showFullscreen && (
        <button className="source-expand" type="button" onClick={onToggleFullscreen}>
          {fullscreen ? <Minimize aria-hidden="true" /> : <Maximize aria-hidden="true" />}
          {fullscreen ? 'Quitter le plein écran' : 'Ouvrir la page complète'}
        </button>
      )}
    </section>
  )
}

function SourcePlaceholder() {
  return (
    <section className="source-panel" aria-labelledby="source-empty-title">
      <header className="source-heading">
        <p className="source-kicker"><BookOpen aria-hidden="true" /> Source</p>
      </header>
      <div className="source-empty">
        <h2 id="source-empty-title">Aucune page ouverte</h2>
        <p>Les passages cités s’affichent ici, surlignés dans leur page.</p>
      </div>
    </section>
  )
}

export default function App() {
  const [authState, setAuthState] = useState<'checking' | 'signed-in' | 'signed-out'>('checking')
  const [setupRequired, setSetupRequired] = useState(false)
  const [authError, setAuthError] = useState('')
  const [books, setBooks] = useState<Book[]>([])
  const [threads, setThreads] = useState<Thread[]>([])
  const [threadId, setThreadId] = useState('')
  const [messages, setMessages] = useState<Message[]>([])
  const [question, setQuestion] = useState('')
  const [workspaceBusy, setWorkspaceBusy] = useState(false)
  const [uploadBusy, setUploadBusy] = useState(false)
  const [chatBusy, setChatBusy] = useState(false)
  const [workspaceError, setWorkspaceError] = useState('')
  const [chatError, setChatError] = useState('')
  const [pollingBookId, setPollingBookId] = useState('')
  const [source, setSource] = useState<Source | null>(null)
  const [fullscreen, setFullscreen] = useState(false)
  const [libraryOpen, setLibraryOpen] = useState(false)
  const [demoOpen, setDemoOpen] = useState(false)
  const [logsOpen, setLogsOpen] = useState(false)
  const logsButtonRef = useRef<HTMLButtonElement | null>(null)
  const [demoMode, setDemoMode] = useState<'prep' | 'game'>('game')
  const [username, setUsername] = useState('')
  const demoOpenRef = useRef(false)
  const demoEnabled = import.meta.env.VITE_GRIMOIRE_DEMO === 'true'
  const isCompact = useCompactLayout()
  const sourceTriggerRef = useRef<HTMLButtonElement | null>(null)
  const sourceCloseButtonRef = useRef<HTMLButtonElement | null>(null)
  const questionInputRef = useRef<HTMLTextAreaElement | null>(null)
  const libraryTriggerRef = useRef<HTMLButtonElement | null>(null)
  // Bumped when the session ends, so a late answer never reaches the next session.
  const sessionRef = useRef(0)

  const loadMessages = useCallback(async (id: string) => {
    const result = await api<Message[]>(`/api/v1/threads/${id}`)
    setMessages(result)
  }, [])

  const loadWorkspace = useCallback(async () => {
    setWorkspaceBusy(true)
    setWorkspaceError('')
    try {
      const [loadedBooks, loadedThreads] = await Promise.all([
        api<Book[]>('/api/v1/books'),
        api<Thread[]>('/api/v1/threads'),
      ])
      setBooks(loadedBooks)
      let activeThreads = loadedThreads
      if (activeThreads.length === 0) {
        const created = await api<Thread>('/api/v1/threads', { method: 'POST' })
        activeThreads = [created]
      }
      setThreads(activeThreads)
      const activeId = activeThreads[0].id
      setThreadId(activeId)
      await loadMessages(activeId)
    } catch (cause) {
      setWorkspaceError(problemMessage(cause))
    } finally {
      setWorkspaceBusy(false)
    }
  }, [loadMessages])

  useEffect(() => {
    api<{ username: string }>('/api/v1/auth/me')
      .then(user => {
        setUsername(user.username)
        setAuthState('signed-in')
        void loadWorkspace()
      })
      .catch(error => {
        if (error instanceof ApiError && error.status === 401) {
          setSetupRequired(Boolean((error.body as { setupRequired?: boolean } | null)?.setupRequired))
          setAuthState('signed-out')
        } else {
          setAuthError(problemMessage(error))
          setAuthState('signed-out')
        }
      })
  }, [loadWorkspace])

  useEffect(() => {
    if (!pollingBookId) return
    let active = true
    const poll = async () => {
      try {
        const book = await api<Book>(`/api/v1/books/${pollingBookId}`)
        if (!active) return
        setBooks(current => current.map(item => item.id === book.id ? book : item))
        if (completedStatuses.has(book.status)) setPollingBookId('')
      } catch (cause) {
        if (!active) return
        setWorkspaceError(problemMessage(cause))
        setPollingBookId('')
      }
    }
    const timer = window.setInterval(() => void poll(), 1500)
    void poll()
    return () => {
      active = false
      window.clearInterval(timer)
    }
  }, [pollingBookId])

  function signIn(name: string) {
    setAuthError('')
    setUsername(name)
    setAuthState('signed-in')
    void loadWorkspace()
  }

  async function uploadBook(file: File) {
    setUploadBusy(true)
    setWorkspaceError('')
    const form = new FormData()
    form.set('file', file)
    try {
      const book = await api<Book>('/api/v1/books', { method: 'POST', body: form })
      setBooks(current => [book, ...current.filter(item => item.id !== book.id)])
      setPollingBookId(book.id)
    } finally {
      setUploadBusy(false)
    }
  }

  async function retryBookWithOcr(book: Book, forceOcr: boolean) {
    setWorkspaceError('')
    try {
      const updated = await api<Book>(`/api/v1/books/${book.id}/retry`, {
        method: 'POST',
        body: JSON.stringify({ forceOcr }),
      })
      setBooks(current => current.map(item => item.id === updated.id ? updated : item))
      setPollingBookId(updated.id)
    } catch (cause) {
      setWorkspaceError(problemMessage(cause))
    }
  }

  async function confirmMetadata(book: Book, metadata: BookMetadata) {
    const updated = await api<Book>(`/api/v1/books/${book.id}/metadata`, {
      method: 'POST',
      body: JSON.stringify(metadata),
    })
    setBooks(current => current.map(item => item.id === updated.id ? updated : item))
  }

  async function reindexBook(book: Book) {
    setWorkspaceError('')
    try {
      const updated = await api<Book>(`/api/v1/books/${book.id}/reindex`, { method: 'POST' })
      setBooks(current => current.map(item => item.id === updated.id ? updated : item))
    } catch (cause) {
      setWorkspaceError(problemMessage(cause))
    }
  }

  function openLogs() {
    setLibraryOpen(false)
    showDemo(false)
    setLogsOpen(true)
  }

  function closeLogs() {
    setLogsOpen(false)
    window.requestAnimationFrame(() => (isCompact ? libraryTriggerRef : logsButtonRef).current?.focus())
  }

  async function createConversation() {
    setLibraryOpen(false)
    setLogsOpen(false)
    showDemo(false)
    setWorkspaceError('')
    try {
      const thread = await api<Thread>('/api/v1/threads', { method: 'POST' })
      setThreads(current => [thread, ...current])
      setThreadId(thread.id)
      setMessages([])
    } catch (cause) {
      setWorkspaceError(problemMessage(cause))
    }
  }

  async function selectConversation(id: string) {
    setLibraryOpen(false)
    setLogsOpen(false)
    setWorkspaceError('')
    setThreadId(id)
    try {
      await loadMessages(id)
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 404) {
        await recoverLostConversation()
      } else {
        setWorkspaceError(problemMessage(cause))
      }
    }
  }

  // A conversation can expire, or become unreadable when the keys are lost: reload the list.
  async function recoverLostConversation() {
    setSource(null)
    setMessages([])
    await loadWorkspace()
    setChatError('Cette conversation n’existe plus. Vous pouvez continuer dans celle-ci.')
  }

  async function sendMessage(text: string): Promise<boolean> {
    if (!threadId) return false
    const session = sessionRef.current
    setChatBusy(true)
    setChatError('')
    try {
      const result = await api<ThreadMessages>(`/api/v1/threads/${threadId}/messages`, {
        method: 'POST',
        body: JSON.stringify({ text }),
      })
      if (session !== sessionRef.current) return false
      setMessages(current => [...current, result.question, result.reply])
      const firstCitation = result.reply.answer?.quote ?? result.reply.answer?.citations[0]
      if (firstCitation && result.reply.answer?.status !== 'no_reliable_answer' && !demoOpenRef.current) {
        sourceTriggerRef.current = null
        setSource({ citation: firstCitation, page: firstCitation.page })
      }
      setThreads(current => current.map(thread =>
        thread.id === threadId ? { ...thread, title: result.question.text } : thread,
      ))
      return true
    } catch (cause) {
      if (session !== sessionRef.current) return false
      if (cause instanceof ApiError && cause.status === 401) {
        endSession()
      } else if (cause instanceof ApiError && cause.status === 404) {
        await recoverLostConversation()
      } else {
        setChatError(problemMessage(cause))
      }
      return false
    } finally {
      setChatBusy(false)
    }
  }

  function openCitation(citation: Citation, trigger: HTMLButtonElement) {
    sourceTriggerRef.current = trigger
    setFullscreen(false)
    setSource({ citation, page: citation.page })
  }

  function closeSource() {
    setSource(null)
    setFullscreen(false)
    if (!isCompact) {
      const target = sourceTriggerRef.current ?? questionInputRef.current
      window.requestAnimationFrame(() => target?.focus())
    }
  }

  function changeSourcePage(page: number) {
    if (page < 1) return
    setSource(current => current ? { ...current, page } : current)
  }

  const toggleFullscreen = useCallback(() => setFullscreen(value => !value), [])

  function showDemo(open: boolean) {
    demoOpenRef.current = open
    setDemoOpen(open)
    if (open) {
      setLogsOpen(false)
      setSource(null)
      sourceTriggerRef.current = null
      setFullscreen(false)
    }
  }

  function endSession() {
    sessionRef.current += 1
    setAuthState('signed-out')
    setThreads([])
    setMessages([])
    setThreadId('')
    setSource(null)
    setFullscreen(false)
    setLibraryOpen(false)
    setLogsOpen(false)
    showDemo(false)
    setChatError('')
  }

  async function signOut() {
    try {
      await api<void>('/api/v1/auth/logout', { method: 'POST' })
      endSession()
    } catch (cause) {
      // An expired session is already signed out.
      if (cause instanceof ApiError && cause.status === 401) endSession()
      else setWorkspaceError(problemMessage(cause))
    }
  }

  if (authState === 'checking') {
    return <main className="loading-shell" role="status">Vérification de la session…</main>
  }
  if (authState === 'signed-out') {
    return <Login onSignedIn={signIn} setupRequired={setupRequired} initialError={authError} />
  }

  const library = (
    <>
      <BookLibrary
        books={books}
        onUpload={uploadBook}
        onRetry={retryBookWithOcr}
        onConfirmMetadata={confirmMetadata}
        onReindex={reindexBook}
        onOpenLogs={openLogs}
        logsButtonRef={logsButtonRef}
        busy={uploadBusy}
      />
      <ConversationList
        threads={threads}
        threadId={threadId}
        loading={workspaceBusy}
        onSelect={selectConversation}
        onCreate={createConversation}
      />
    </>
  )

  const [skipTarget, skipLabel] = demoOpen
    ? ['demo-title', 'Aller à l’aperçu fictif']
    : logsOpen
      ? ['import-log-title', 'Aller au journal des imports']
      : ['chat-title', 'Aller à la conversation']

  return (
    <main className={`app-shell${source && !isCompact ? ' has-source' : ''}${fullscreen ? ' has-fullscreen-source' : ''}`}>
      <a
        className="skip-link"
        href={`#${skipTarget}`}
        aria-label={skipLabel}
        onClick={() => document.getElementById(skipTarget)?.focus()}
      >
        {skipLabel}
      </a>
      <header className="app-header">
        <a className="brand" href="/" aria-label="MerlAIn, accueil"><Brand /></a>
        {demoOpen && (
          <div className="mode-switch" role="group" aria-label="Mode de démonstration">
            <button type="button" aria-pressed={demoMode === 'prep'} onClick={() => setDemoMode('prep')}>Préparation</button>
            <button type="button" aria-pressed={demoMode === 'game'} onClick={() => setDemoMode('game')}>En jeu</button>
          </div>
        )}
        <div className="header-actions">
          {isCompact && (
            <>
              <Button
                ref={libraryTriggerRef}
                variant="icon"
                type="button"
                onClick={() => setLibraryOpen(true)}
                aria-label="Bibliothèque"
              >
                <BookOpen aria-hidden="true" />
              </Button>
              <Button variant="icon" type="button" onClick={() => void createConversation()} aria-label="Nouvelle conversation">
                <Plus aria-hidden="true" />
              </Button>
            </>
          )}
          {demoEnabled && (
            <Button
              className="demo-button"
              variant="ghost"
              type="button"
              aria-label={demoOpen ? 'Revenir à la conversation' : 'Ouvrir l’aperçu fictif'}
              aria-pressed={demoOpen}
              onClick={() => showDemo(!demoOpen)}
            >
              <Sparkles aria-hidden="true" />
              <span className="button-label">{demoOpen ? 'Conversation' : 'Aperçu fictif'}</span>
            </Button>
          )}
          <span className="user-avatar" role="img" aria-label={`Connecté : ${username}`} title={username}>{initials(username || 'MJ')}</span>
          <Button className="signout-button" variant="ghost" type="button" onClick={() => void signOut()} aria-label="Se déconnecter">
            <LogOut aria-hidden="true" />
          </Button>
        </div>
      </header>
      <Dialog.Root open={isCompact && libraryOpen} onOpenChange={setLibraryOpen}>
        <Dialog.Portal>
          <Dialog.Backdrop className="dialog-backdrop" />
          <Dialog.Popup
            className="library-dialog"
            finalFocus={() => (logsOpen ? document.getElementById('import-log-title') : libraryTriggerRef.current)}
          >
            <div className="dialog-heading">
              <Dialog.Title className="dialog-title">Bibliothèque et conversations</Dialog.Title>
              <Button className="dialog-close-button" variant="icon" type="button" onClick={() => setLibraryOpen(false)} aria-label="Fermer la bibliothèque">
                <X aria-hidden="true" />
              </Button>
            </div>
            <Dialog.Description className="library-dialog-description">
              Gérez vos livres importés et retrouvez vos conversations des 30 derniers jours.
            </Dialog.Description>
            {workspaceError && <p className="global-error" role="alert">{workspaceError}</p>}
            <div className="library-dialog-content">{library}</div>
          </Dialog.Popup>
        </Dialog.Portal>
      </Dialog.Root>
      {workspaceError && !(isCompact && libraryOpen) && <p className="global-error" role="alert">{workspaceError}</p>}
      {demoEnabled && demoOpen ? (
        <Suspense fallback={<p className="loading-shell" role="status">Préparation de l’aperçu fictif…</p>}>
          <GrimoireDemo mode={demoMode} compact={isCompact} />
        </Suspense>
      ) : logsOpen ? (
        <ImportLogPage books={books} onClose={closeLogs} />
      ) : (
        <div className="app-body">
          {!isCompact && <aside className="sidebar" aria-label="Bibliothèque et conversations">{library}</aside>}
          <ChatPanel
            messages={messages}
            busy={chatBusy}
            error={chatError}
            question={question}
            onQuestionChange={setQuestion}
            onSend={sendMessage}
            onCitation={openCitation}
            questionRef={questionInputRef}
          />
          {!isCompact && (source ? (
            <SourcePane
              source={source}
              fullscreen={fullscreen}
              onClose={closeSource}
              onToggleFullscreen={toggleFullscreen}
              onPageChange={changeSourcePage}
              closeButtonRef={sourceCloseButtonRef}
            />
          ) : <SourcePlaceholder />)}
          {!isCompact && source && !fullscreen && (
            <CitationLink citationKey={`${source.citation.bookId}:${source.citation.page}`} preferredRef={sourceTriggerRef} />
          )}
        </div>
      )}
      {source && isCompact && (
        <Dialog.Root open onOpenChange={open => { if (!open) closeSource() }}>
          <Dialog.Portal>
            <Dialog.Backdrop className="dialog-backdrop source-backdrop" />
            <Dialog.Popup
              className="source-dialog"
              initialFocus={sourceCloseButtonRef}
              finalFocus={() => sourceTriggerRef.current ?? questionInputRef.current}
            >
              <SourcePane
                source={source}
                fullscreen={false}
                onClose={closeSource}
                onToggleFullscreen={toggleFullscreen}
                onPageChange={changeSourcePage}
                closeButtonRef={sourceCloseButtonRef}
                modal
                showFullscreen={false}
              />
            </Dialog.Popup>
          </Dialog.Portal>
        </Dialog.Root>
      )}
    </main>
  )
}
