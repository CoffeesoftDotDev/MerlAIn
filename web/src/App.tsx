import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent, KeyboardEvent as ReactKeyboardEvent, RefObject } from 'react'
import { BookOpen, ChevronLeft, ChevronRight, LogOut, Maximize, Minimize, Plus, Sparkles, X } from 'lucide-react'
import { ApiError, api } from './api'
import { Button } from './components/ui/button'
import { Dialog } from './components/ui/dialog'
import './App.css'

const PdfPage = lazy(() => import('./PdfPage'))
const GrimoireDemo = lazy(() => import('./components/GrimoireDemo'))

type BookStatus = 'Queued' | 'Processing' | 'Ready' | 'Partial' | 'Failed'

type Book = {
  id: string
  title: string
  game: string
  edition: string
  language: string
  fileName: string
  sizeBytes: number
  pageCount: number
  processedPages: number
  status: BookStatus
  metadataConfirmed: boolean
  error: string | null
  indexError: string | null
}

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

function statusLabel(status: BookStatus) {
  switch (status) {
    case 'Queued':
      return 'En attente'
    case 'Processing':
      return 'Import en cours'
    case 'Ready':
      return 'Prêt'
    case 'Partial':
      return 'Import partiel'
    case 'Failed':
      return 'Échec de l’import'
  }
}

function formatSize(bytes: number) {
  return new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 1 }).format(bytes / 1024 / 1024) + ' Mo'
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

function Login({ onSignedIn, setupRequired, initialError }: { onSignedIn: () => void; setupRequired: boolean; initialError: string }) {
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
      onSignedIn()
    } catch (cause) {
      setError(problemMessage(cause))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="login-shell">
      <section className="login-card" aria-labelledby="login-title">
        <p className="eyebrow">MERLAIN · GRIMOIRE DE TABLE</p>
        <h1 id="login-title">Retrouver vos règles</h1>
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
  busy,
}: {
  books: Book[]
  onUpload: (file: File) => Promise<void>
  onRetry: (book: Book, forceOcr: boolean) => Promise<void>
  onConfirmMetadata: (book: Book, metadata: BookMetadata) => Promise<void>
  onReindex: (book: Book) => Promise<void>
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
      <div className="section-heading">
        <div>
          <p className="eyebrow">VOTRE BIBLIOTHÈQUE</p>
          <h2 id="library-title">Livres de règles</h2>
        </div>
        <span className="count-pill" aria-label={`${books.length} livres`}>{books.length}</span>
      </div>
      <form className="upload-form" onSubmit={submit}>
        <label className="file-picker">
          <input
            id="book-file"
            type="file"
            accept="application/pdf,.pdf"
            onChange={event => setFile(event.currentTarget.files?.[0] ?? null)}
          />
          <span aria-hidden="true">＋</span>
          <span>{file?.name ?? 'Ajouter un PDF'}</span>
        </label>
        <button className="secondary-button" type="submit" disabled={!file || busy}>
          {busy ? 'Envoi…' : 'Importer'}
        </button>
      </form>
      {error && <p className="error-message" role="alert">{error}</p>}
      {books.length === 0 ? (
        <p className="empty-state">Votre bibliothèque est vide. Ajoutez un PDF pour commencer.</p>
      ) : (
        <ul className="book-list">
          {books.map(book => {
            const progress = book.pageCount === 0 ? 0 : Math.min(100, Math.round(book.processedPages / book.pageCount * 100))
            return (
              <li className="book-item" key={book.id}>
                <div className="book-title-row">
                  <span className="book-icon" aria-hidden="true">▤</span>
                  <div className="book-copy">
                    <strong>{book.title}</strong>
                    <span>{book.pageCount} pages · {formatSize(book.sizeBytes)}</span>
                  </div>
                </div>
                {book.metadataConfirmed ? (
                  <p className="book-metadata">{[book.game, book.edition, book.language.toUpperCase()].filter(Boolean).join(' · ')}</p>
                ) : (
                  <MetadataForm book={book} onSave={onConfirmMetadata} />
                )}
                <div className={`book-status status-${book.status.toLowerCase()}`}>
                  <span>{statusLabel(book.status)}</span>
                  <span>{book.processedPages} / {book.pageCount} pages traitées</span>
                </div>
                {(book.status === 'Queued' || book.status === 'Processing') && (
                  <progress aria-label={`Progression de l’import de ${book.title}`} value={progress} max="100" />
                )}
                {book.error && <p className="inline-error">{book.error}</p>}
                {book.indexError && <p className="inline-error">Indexation : {book.indexError}</p>}
                {book.indexError && (
                  <button className="text-button" type="button" onClick={() => void onReindex(book)}>
                    Réessayer l’indexation
                  </button>
                )}
                {(book.status === 'Failed' || book.status === 'Partial') && !book.indexError && (
                  <button className="text-button" type="button" onClick={() => void onRetry(book, false)}>
                    Réessayer les pages en échec
                  </button>
                )}
                {completedStatuses.has(book.status) && (
                  <button className="text-button" type="button" onClick={() => void onRetry(book, true)}>
                    Forcer l’OCR sur toutes les pages
                  </button>
                )}
              </li>
            )
          })}
        </ul>
      )}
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
        <div className="citation-list" aria-label="Sources">
          {answer.citations.map((citation, index) => (
            <button
              key={`${citation.bookId}-${citation.page}-${index}`}
              className="citation-button"
              type="button"
              onClick={event => onCitation(citation, event.currentTarget)}
            >
              <span className="citation-number" aria-hidden="true">{index + 1}</span>
              <span><strong>{citation.bookTitle}</strong><span>Page {citation.page}{citation.heading ? ` · ${citation.heading}` : ''}</span></span>
              <span className="citation-action">Voir la source</span>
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
      <header className="panel-heading">
        <div>
          <p className="eyebrow">ASSISTANT DE TABLE</p>
          <h1 id="chat-title" tabIndex={-1}>Posez votre question</h1>
        </div>
        <span className="connection-indicator"><span aria-hidden="true" /> Bibliothèque locale</span>
      </header>
      <div className="conversation" aria-label="Conversation" aria-live="polite" aria-relevant="additions">
        {messages.length === 0 ? (
          <div className="welcome-card">
            <span className="welcome-mark" aria-hidden="true">✦</span>
            <h2>À vous de jouer</h2>
            <p>Posez une question sur vos livres. Les réponses utiles sont accompagnées de leurs sources.</p>
          </div>
        ) : messages.map(message => (
          <article className={`message message-${message.role}`} key={message.id}>
            <p className="message-author">{message.role === 'user' ? 'Vous' : 'MerlAIn'}</p>
            <MessageContent message={message} onCitation={onCitation} />
          </article>
        ))}
        {busy && <p className="loading-message" role="status">Recherche dans les règles…</p>}
        <div ref={endRef} />
      </div>
      {error && <p className="error-message chat-error" role="alert">{error}</p>}
      <form className="composer" onSubmit={submit}>
        <label className="visually-hidden" htmlFor="question">Votre question</label>
        <textarea
          id="question"
          ref={questionRef}
          value={question}
          maxLength={2000}
          rows={2}
          aria-describedby="question-help"
          placeholder="Ex. Que se passe-t-il si un personnage tombe à 0 PV ?"
          onChange={event => onQuestionChange(event.target.value)}
          onKeyDown={handleQuestionKeyDown}
          disabled={busy}
        />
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
      aria-labelledby="source-title"
      role={fullscreen ? 'dialog' : 'region'}
      aria-modal={fullscreen && !modal ? true : undefined}
      tabIndex={fullscreen ? -1 : undefined}
    >
      <header className="source-heading">
        <div className="source-heading-copy">
          <p className="eyebrow">SOURCE DU LIVRE</p>
          {modal ? <Dialog.Title id="source-title" className="source-dialog-title">{citation.bookTitle}</Dialog.Title> : <h2 id="source-title">{citation.bookTitle}</h2>}
          {modal
            ? <Dialog.Description className="source-dialog-description">{citation.heading || 'Page de référence'} · page {source.page}</Dialog.Description>
            : <p>{citation.heading || 'Page de référence'} · page {source.page}</p>}
        </div>
        <div className="source-actions">
          {showFullscreen && (
            <button className="icon-button" type="button" onClick={onToggleFullscreen} aria-label={fullscreen ? 'Quitter le plein écran' : 'Afficher la source en plein écran'}>
              {fullscreen ? <Minimize aria-hidden="true" /> : <Maximize aria-hidden="true" />}
            </button>
          )}
          <button ref={closeButtonRef} className="icon-button" type="button" onClick={onClose} aria-label="Fermer la source"><X aria-hidden="true" /></button>
        </div>
      </header>
      <div className="pdf-toolbar">
        <button className="secondary-button" type="button" onClick={() => onPageChange(source.page - 1)} disabled={source.page <= 1} aria-label="Page précédente"><ChevronLeft aria-hidden="true" /> Précédente</button>
        <label htmlFor="source-page">Page</label>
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
        <button className="secondary-button" type="button" onClick={() => onPageChange(source.page + 1)} disabled={pageCount > 0 && source.page >= pageCount} aria-label="Page suivante">Suivante <ChevronRight aria-hidden="true" /></button>
      </div>
      <div className="source-scroll">
        <Suspense fallback={<p className="pdf-loading" role="status">Préparation du lecteur PDF…</p>}>
          <PdfPage
            bookId={citation.bookId}
            page={source.page}
            excerpt={source.page === citation.page ? citation.excerpt : ''}
            onPageCount={setPageCount}
          />
        </Suspense>
      </div>
      <p className="source-excerpt-label">Passage cité</p>
      <blockquote className="source-excerpt">{citation.excerpt}</blockquote>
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
      .then(() => {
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

  function signIn() {
    setAuthError('')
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

  async function createConversation() {
    setLibraryOpen(false)
    setDemoOpen(false)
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

  // Conversations live in the server's memory: a restart discards them.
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

  function toggleDemo() {
    const open = !demoOpenRef.current
    demoOpenRef.current = open
    setDemoOpen(open)
    if (open) {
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
    setDemoOpen(false)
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

  return (
    <main className={`app-shell${source && !isCompact ? ' has-source' : ''}${fullscreen ? ' has-fullscreen-source' : ''}`}>
      <a
        className="skip-link"
        href={demoOpen ? '#demo-title' : '#chat-title'}
        aria-label={demoOpen ? 'Aller à l’aperçu fictif' : 'Aller à la conversation'}
        onClick={() => document.getElementById(demoOpen ? 'demo-title' : 'chat-title')?.focus()}
      >
        {demoOpen ? 'Aller à l’aperçu fictif' : 'Aller à la conversation'}
      </a>
      <Dialog.Root open={libraryOpen} onOpenChange={setLibraryOpen}>
        <header className="app-header">
          <a className="brand" href="/" aria-label="MerlAIn, accueil">
            <span className="brand-mark" aria-hidden="true">M</span>
            <span>MerlAIn</span>
            <span className="brand-subtitle">Le Grimoire ouvert</span>
          </a>
          <div className="header-actions">
            <Button
              ref={libraryTriggerRef}
              className="library-button"
              variant="secondary"
              type="button"
              onClick={() => setLibraryOpen(true)}
              aria-label="Bibliothèque"
            >
              <BookOpen aria-hidden="true" />
              <span className="button-label">Bibliothèque</span>
            </Button>
            {demoEnabled && (
              <Button
                className="demo-button"
                variant="secondary"
                type="button"
                aria-label={demoOpen ? 'Revenir à la conversation' : 'Ouvrir l’aperçu fictif'}
                aria-pressed={demoOpen}
                onClick={toggleDemo}
              >
                <Sparkles aria-hidden="true" />
                <span className="button-label">{demoOpen ? 'Conversation' : 'Aperçu fictif'}</span>
              </Button>
            )}
            <Button className="new-thread-button" variant="primary" type="button" onClick={() => void createConversation()} aria-label="Nouvelle conversation">
              <Plus aria-hidden="true" />
              <span className="button-label">Nouvelle conversation</span>
            </Button>
            <Button className="signout-button" variant="icon" type="button" onClick={() => void signOut()} aria-label="Se déconnecter">
              <LogOut aria-hidden="true" />
            </Button>
          </div>
        </header>
        <Dialog.Portal>
          <Dialog.Backdrop className="dialog-backdrop" />
          <Dialog.Popup className="library-dialog" finalFocus={libraryTriggerRef}>
            <div className="dialog-heading">
              <div>
                <p className="eyebrow">VOTRE ESPACE</p>
                <Dialog.Title className="dialog-title">Bibliothèque et conversations</Dialog.Title>
              </div>
              <Button className="dialog-close-button" variant="icon" type="button" onClick={() => setLibraryOpen(false)} aria-label="Fermer la bibliothèque">
                <X aria-hidden="true" />
              </Button>
            </div>
            <Dialog.Description className="library-dialog-description">
              Gérez vos livres importés et retrouvez les conversations de cette session.
            </Dialog.Description>
            {workspaceError && libraryOpen && <p className="global-error" role="alert">{workspaceError}</p>}
            <div className="library-dialog-content">
              <BookLibrary
                books={books}
                onUpload={uploadBook}
                onRetry={retryBookWithOcr}
                onConfirmMetadata={confirmMetadata}
                onReindex={reindexBook}
                busy={uploadBusy}
              />
              <section className="threads-panel" aria-labelledby="threads-title">
                <div className="section-heading">
                  <div><p className="eyebrow">CETTE SESSION</p><h2 id="threads-title">Conversations</h2></div>
                  <button className="icon-button small-icon-button" type="button" onClick={() => void createConversation()} aria-label="Nouvelle conversation"><Plus aria-hidden="true" /></button>
                </div>
                {workspaceBusy && <p className="muted">Chargement…</p>}
                <ul className="thread-list">
                  {threads.map(thread => (
                    <li key={thread.id}>
                      <button
                        className={`thread-button${thread.id === threadId ? ' active' : ''}`}
                        type="button"
                        aria-current={thread.id === threadId ? 'page' : undefined}
                        onClick={() => void selectConversation(thread.id)}
                      >
                        <span aria-hidden="true">◷</span><span>{thread.title}</span>
                      </button>
                    </li>
                  ))}
                </ul>
              </section>
            </div>
          </Dialog.Popup>
        </Dialog.Portal>
      </Dialog.Root>
      {workspaceError && !libraryOpen && <p className="global-error" role="alert">{workspaceError}</p>}
      {demoEnabled && demoOpen ? (
        <Suspense fallback={<p className="loading-shell" role="status">Préparation de l’aperçu fictif…</p>}>
          <GrimoireDemo />
        </Suspense>
      ) : (
        <div className="app-body">
          <div className="workspace">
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
            {source && !isCompact && (
              <SourcePane
                source={source}
                fullscreen={fullscreen}
                onClose={closeSource}
                onToggleFullscreen={toggleFullscreen}
                onPageChange={changeSourcePage}
                closeButtonRef={sourceCloseButtonRef}
              />
            )}
          </div>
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
