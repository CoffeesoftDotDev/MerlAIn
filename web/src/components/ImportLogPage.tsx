import { useEffect, useRef, useState } from 'react'
import { ChevronLeft } from 'lucide-react'
import { api } from '../api'
import { statusLabel, type Book } from '../books'
import { Button } from './ui/button'

type LogEntry = {
  at: string
  level: 'Info' | 'Warning' | 'Error'
  pageNumber: number | null
  message: string
}

const levelLabels = { Info: 'Info', Warning: 'Avertissement', Error: 'Erreur' }
const dateFormat = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'short', timeStyle: 'medium' })

function BookLog({ book }: { book: Book }) {
  const [entries, setEntries] = useState<LogEntry[] | null>(null)
  const [failed, setFailed] = useState(false)

  // Reloaded whenever the import moves forward.
  useEffect(() => {
    let active = true
    api<LogEntry[]>(`/api/v1/books/${book.id}/logs`)
      .then(result => {
        if (!active) return
        setEntries(result)
        setFailed(false)
      })
      .catch(() => {
        if (active) setFailed(true)
      })
    return () => {
      active = false
    }
  }, [book.id, book.status, book.processedPages, book.indexError])

  const titleId = `import-log-${book.id}`
  return (
    <section className="import-log-book" aria-labelledby={titleId}>
      <h2 id={titleId}>{book.title}</h2>
      <p className="muted">
        {book.fileName} · {statusLabel(book.status)} · {book.processedPages} / {book.pageCount} pages traitées
      </p>
      {book.error && <p className="inline-error">{book.error}</p>}
      {book.indexError && <p className="inline-error">Indexation : {book.indexError}</p>}
      {failed ? (
        <p className="error-message" role="alert">Impossible de charger le journal de ce livre.</p>
      ) : entries === null ? (
        <p className="muted">Chargement du journal…</p>
      ) : entries.length === 0 ? (
        <p className="muted">Aucune entrée : ce livre n’a pas été importé depuis l’ajout du journal.</p>
      ) : (
        <ol className="import-log-entries" aria-label={`Journal de ${book.title}`}>
          {entries.map((entry, index) => (
            <li className={`log-${entry.level.toLowerCase()}`} key={index}>
              <time dateTime={entry.at}>{dateFormat.format(new Date(entry.at))}</time>
              <span className="log-level">{levelLabels[entry.level]}</span>
              <span className="log-message">
                {entry.pageNumber !== null && <strong>Page {entry.pageNumber} : </strong>}
                {entry.message}
              </span>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

export default function ImportLogPage({ books, onClose }: { books: Book[]; onClose: () => void }) {
  const titleRef = useRef<HTMLHeadingElement | null>(null)

  useEffect(() => {
    const previous = document.title
    document.title = 'Journal des imports — MerlAIn'
    titleRef.current?.focus()
    return () => {
      document.title = previous
    }
  }, [])

  return (
    <section className="import-log-page" aria-labelledby="import-log-title">
      <header className="import-log-heading">
        <Button variant="ghost" type="button" onClick={onClose}>
          <ChevronLeft aria-hidden="true" /> Retour
        </Button>
        <h1 id="import-log-title" tabIndex={-1} ref={titleRef}>Journal des imports</h1>
      </header>
      {books.length === 0
        ? <p className="muted">Votre bibliothèque est vide.</p>
        : books.map(book => <BookLog book={book} key={book.id} />)}
    </section>
  )
}
