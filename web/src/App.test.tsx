import { act, createEvent, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'

vi.mock('./PdfPage', () => ({
  default: ({ page, zoom }: { page: number; zoom?: number }) => <div data-zoom={zoom}>Page PDF {page}</div>,
}))

const thread = { id: 'thread-1', title: 'Nouvelle conversation', updatedAt: '2026-12-30T10:00:00Z' }
const partialBook = {
  id: 'book-1',
  title: 'Le livre des règles',
  game: '',
  edition: '',
  language: 'fr',
  fileName: 'regles.pdf',
  sizeBytes: 1024 * 1024,
  pageCount: 10,
  processedPages: 8,
  status: 'Partial',
  metadataConfirmed: false,
  error: 'Deux pages n’ont pas pu être lues.',
  indexError: null,
}
const citation = {
  bookId: 'book-1',
  bookTitle: 'Le livre des règles',
  language: 'fr',
  page: 4,
  heading: 'Les blessures',
  excerpt: 'Quand les points de vie tombent à zéro.',
  score: 0.95,
}
let nextAnswer: {
  status: string
  form: unknown
  quote: unknown
  interpretation: unknown
  citations: unknown[]
  notice: string | null
  searches?: string[]
}

function json(data: unknown, status = 200) {
  return new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
}

async function openLibrary() {
  fireEvent.click(await screen.findByRole('button', { name: 'Bibliothèque' }))
}

function pressEnter(element: HTMLElement) {
  fireEvent.keyDown(element, { key: 'Enter', code: 'Enter' })
}

function mockMediaQueries(compact: boolean, reducedMotion: boolean) {
  const descriptor = Object.getOwnPropertyDescriptor(window, 'matchMedia')
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    value: vi.fn((query: string): MediaQueryList => ({
      matches: query === '(max-width: 900px)' ? compact : query === '(prefers-reduced-motion: reduce)' && reducedMotion,
      media: query,
      onchange: null,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: () => {},
      removeEventListener: () => {},
      dispatchEvent: () => false,
    })),
  })
  return () => {
    if (descriptor) Object.defineProperty(window, 'matchMedia', descriptor)
    else Reflect.deleteProperty(window, 'matchMedia')
  }
}

describe('MerlAIn app', () => {
  beforeEach(() => {
    vi.unstubAllEnvs()
    vi.restoreAllMocks()
    nextAnswer = {
      status: 'no_reliable_answer',
      form: null,
      quote: null,
      interpretation: null,
      citations: [],
      notice: 'Le service de recherche est indisponible.',
    }
    globalThis.fetch = vi.fn(async (input, init) => {
      const url = String(input)
      if (url === '/api/v1/auth/me') return json({ username: 'mj' })
      if (url === '/api/v1/books') return json([partialBook])
      if (url === '/api/v1/threads') return json([thread])
      if (url === '/api/v1/threads/thread-1') return json([])
      if (url === '/api/v1/threads/thread-1/messages' && init?.method === 'POST') {
        return json({
          question: { id: 2, role: 'user', text: 'Que se passe-t-il ?', answer: null, createdAt: '' },
          reply: {
            id: 3,
            role: 'assistant',
            text: nextAnswer.status === 'no_reliable_answer' ? 'Aucune réponse fiable trouvée.' : 'Réponse fondée sur les règles.',
            answer: nextAnswer,
            createdAt: '',
          },
        })
      }
      return json({}, 404)
    }) as typeof fetch
  })

  it('shows the library beside the conversation, with import progress as text', async () => {
    render(<App />)
    const sidebar = await screen.findByRole('complementary', { name: 'Bibliothèque et conversations' })
    expect(await within(sidebar).findByText('Import partiel')).toBeInTheDocument()
    expect(within(sidebar).getByText('8 / 10 pages traitées')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Bibliothèque' })).not.toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Votre question' })).toBeEnabled()
  })

  it('marks a book as indexed only when it is ready without an indexing error', async () => {
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/books') {
        const ready = { ...partialBook, status: 'Ready', processedPages: 10, error: null }
        return json([ready, { ...ready, id: 'book-2', indexError: 'Indexation incomplète.' }])
      }
      return defaultFetch(input, init)
    })

    render(<App />)

    expect(await screen.findByText('Indexé')).toBeInTheDocument()
    expect(screen.getAllByText('Indexé')).toHaveLength(1)
    expect(screen.getByRole('button', { name: 'Réessayer l’indexation' })).toBeInTheDocument()
  })

  it('moves keyboard focus to the conversation when the skip link is activated', async () => {
    render(<App />)
    const skipLink = await screen.findByRole('link', { name: 'Aller à la conversation' })
    const heading = screen.getByRole('heading', { name: 'Chat' })

    fireEvent.click(skipLink)

    expect(heading).toHaveAttribute('tabindex', '-1')
    expect(document.activeElement).toBe(heading)
  })

  it('keeps the campaign preview disabled by default', async () => {
    render(<App />)
    await screen.findByRole('textbox', { name: 'Votre question' })
    expect(screen.queryByRole('button', { name: 'Ouvrir l’aperçu fictif' })).not.toBeInTheDocument()
  })

  it('keeps the labeled campaign preview local when explicitly enabled', async () => {
    vi.stubEnv('VITE_GRIMOIRE_DEMO', 'true')
    try {
      render(<App />)
      const openDemo = await screen.findByRole('button', { name: 'Ouvrir l’aperçu fictif' })
      await screen.findByRole('textbox', { name: 'Votre question' })
      const fetchMock = vi.mocked(globalThis.fetch)
      await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(4))
      const requestCount = fetchMock.mock.calls.length

      fireEvent.click(openDemo)
      expect(await screen.findByRole('heading', { name: 'Les Chroniques de Brumelune', level: 1 })).toBeInTheDocument()
      expect(screen.getByText('Démo — données fictives')).toBeInTheDocument()
      expect(screen.getByText(/Extrait simulé/)).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: /^Confirmer ?: Louise, fleuriste$/ }))
      expect(screen.getByText(/Confirmation locale uniquement/)).toBeInTheDocument()
      fireEvent.change(screen.getByRole('textbox', { name: 'Question fictive' }), { target: { value: 'Une question' } })
      fireEvent.click(screen.getByRole('button', { name: 'Envoyer (aperçu fictif)' }))
      expect(screen.getByText(/aucune question n’est envoyée/i)).toBeInTheDocument()

      fireEvent.click(screen.getByRole('button', { name: /^Ouvrir la fiche ?: Pont Moussu$/ }))
      expect(screen.getByRole('complementary', { name: 'Fiche de Pont Moussu' })).toHaveFocus()
      fireEvent.click(screen.getByRole('tab', { name: 'Graphe' }))
      fireEvent.click(screen.getByRole('button', { name: 'Quêtes liées' }))
      expect(screen.getByRole('tab', { name: 'Chat' })).toHaveAttribute('aria-selected', 'true')
      expect(screen.getByText(/La cloche engloutie/)).toBeInTheDocument()

      fireEvent.click(screen.getByRole('button', { name: 'Préparation' }))
      fireEvent.click(screen.getByRole('button', { name: 'Afficher les propositions simulées' }))
      expect(screen.getByText(/aucun modèle n’a analysé ce récit/i)).toBeInTheDocument()

      fireEvent.click(screen.getByRole('tab', { name: 'Graphe' }))
      fireEvent.click(await screen.findByRole('button', { name: 'Cloche de cuivre' }))
      fireEvent.click(screen.getByRole('button', { name: 'Confirmer cette note (local seulement)' }))
      expect(screen.getByText(/Confirmation locale uniquement/)).toBeInTheDocument()
      expect(fetchMock).toHaveBeenCalledTimes(requestCount)

      fireEvent.click(screen.getByRole('button', { name: 'Revenir à la conversation' }))
      expect(await screen.findByRole('textbox', { name: 'Votre question' })).toBeInTheDocument()
      expect(fetchMock).toHaveBeenCalledTimes(requestCount)
    } finally {
      vi.unstubAllEnvs()
    }
  })

  it('preserves an unsent question when switching to and from the campaign preview', async () => {
    vi.stubEnv('VITE_GRIMOIRE_DEMO', 'true')
    try {
      render(<App />)
      const question = await screen.findByRole('textbox', { name: 'Votre question' })
      fireEvent.change(question, { target: { value: 'Question à reprendre' } })
      fireEvent.click(screen.getByRole('button', { name: 'Ouvrir l’aperçu fictif' }))
      expect(await screen.findByRole('heading', { name: 'Les Chroniques de Brumelune', level: 1 })).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: 'Revenir à la conversation' }))

      expect(await screen.findByRole('textbox', { name: 'Votre question' })).toHaveValue('Question à reprendre')
    } finally {
      vi.unstubAllEnvs()
    }
  })

  it('keeps a delayed citation out of the preview and available in live chat', async () => {
    const restoreMediaQueries = mockMediaQueries(true, false)
    vi.stubEnv('VITE_GRIMOIRE_DEMO', 'true')
    const fetchMock = vi.mocked(globalThis.fetch)
    const originalFetch = fetchMock.getMockImplementation()
    let releaseResponse!: (response: Response) => void
    const pendingResponse = new Promise<Response>(resolve => { releaseResponse = resolve })
    fetchMock.mockImplementation((input, init) => {
      if (String(input) === '/api/v1/threads/thread-1/messages' && init?.method === 'POST') {
        return pendingResponse
      }
      return originalFetch!(input, init)
    })
    nextAnswer = {
      status: 'answered',
      form: null,
      quote: citation,
      interpretation: 'Réponse fondée sur les règles.',
      citations: [citation],
      notice: null,
    }

    try {
      render(<App />)
      const question = await screen.findByRole('textbox', { name: 'Votre question' })
      fireEvent.change(question, { target: { value: 'Question avec une citation' } })
      pressEnter(question)
      await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(
        '/api/v1/threads/thread-1/messages',
        expect.objectContaining({ method: 'POST' }),
      ))

      fireEvent.click(screen.getByRole('button', { name: 'Ouvrir l’aperçu fictif' }))
      expect(await screen.findByText('Démo — données fictives')).toBeInTheDocument()
      await act(async () => {
        releaseResponse(json({
          question: { id: 2, role: 'user', text: 'Question avec une citation', answer: null, createdAt: '' },
          reply: {
            id: 3,
            role: 'assistant',
            text: 'Réponse fondée sur les règles.',
            answer: nextAnswer,
            createdAt: '',
          },
        }))
        await pendingResponse
      })
      expect(screen.queryByRole('dialog', { name: 'Le livre des règles' })).not.toBeInTheDocument()

      fireEvent.click(screen.getByRole('button', { name: 'Revenir à la conversation' }))
      expect(await screen.findByText('Réponse fondée sur les règles.')).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: /Voir la source/ }))
      expect(await screen.findByRole('dialog', { name: 'Le livre des règles' })).toBeInTheDocument()
    } finally {
      restoreMediaQueries()
      vi.unstubAllEnvs()
    }
  })

  it('closes the library dialog with Escape and restores focus to its opener', async () => {
    const restoreMediaQueries = mockMediaQueries(true, false)
    try {
      render(<App />)
      const trigger = await screen.findByRole('button', { name: 'Bibliothèque' })
      fireEvent.click(trigger)
      expect(await screen.findByRole('dialog', { name: 'Bibliothèque et conversations' })).toBeInTheDocument()

      fireEvent.keyDown(document, { key: 'Escape', code: 'Escape' })

      await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Bibliothèque et conversations' })).not.toBeInTheDocument())
      expect(document.activeElement).toBe(trigger)
    } finally {
      restoreMediaQueries()
    }
  })

  it.each([
    ['desktop', false],
    ['compact', true],
  ])('shows the import log page from the %s library', async (_, compact) => {
    const restoreMediaQueries = mockMediaQueries(compact, false)
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/books/book-1/logs') {
        return json([{ at: '2026-12-31T09:00:00Z', level: 'Error', pageNumber: 2, message: 'OCR nécessaire.' }])
      }
      return defaultFetch(input, init)
    })
    try {
      render(<App />)
      if (compact) await openLibrary()
      fireEvent.click(await screen.findByRole('button', { name: 'Journal des imports' }))

      const heading = await screen.findByRole('heading', { name: 'Journal des imports', level: 1 })
      await waitFor(() => expect(document.activeElement).toBe(heading))
      const log = await screen.findByRole('list', { name: 'Journal de Le livre des règles' })
      expect(within(log).getByText('Erreur')).toBeInTheDocument()
      expect(log).toHaveTextContent('Page 2 : OCR nécessaire.')

      fireEvent.click(screen.getByRole('button', { name: 'Retour' }))
      expect(screen.getByRole('textbox', { name: 'Votre question' })).toBeInTheDocument()
      await waitFor(() => expect(document.activeElement).toBe(
        screen.getByRole('button', { name: compact ? 'Bibliothèque' : 'Journal des imports' })))
    } finally {
      restoreMediaQueries()
    }
  })

  it('announces an unreliable answer without opening a source', async () => {
    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
    pressEnter(question)

    expect(await screen.findByText('Aucune réponse fiable trouvée dans les livres importés.')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('region', { name: 'Aucune page ouverte' })).toBeInTheDocument())
    expect(screen.queryByText(/Page PDF/)).not.toBeInTheDocument()
  })

  it('leaves Shift+Enter available for a newline and submits with Enter', async () => {
    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })

    const shiftEnter = createEvent.keyDown(question, { key: 'Enter', code: 'Enter', shiftKey: true })
    fireEvent(question, shiftEnter)

    expect(shiftEnter.defaultPrevented).toBe(false)
    expect(globalThis.fetch).not.toHaveBeenCalledWith(
      '/api/v1/threads/thread-1/messages',
      expect.objectContaining({ method: 'POST' }),
    )

    pressEnter(question)

    expect(await screen.findByText('Aucune réponse fiable trouvée dans les livres importés.')).toBeInTheDocument()
    expect(globalThis.fetch).toHaveBeenCalledWith(
      '/api/v1/threads/thread-1/messages',
      expect.objectContaining({ method: 'POST' }),
    )
  })

  it('also sends the question with the send button', async () => {
    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    const send = screen.getByRole('button', { name: 'Envoyer' })
    expect(send).toBeDisabled()

    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
    fireEvent.click(send)

    expect(await screen.findByText('Aucune réponse fiable trouvée dans les livres importés.')).toBeInTheDocument()
    expect(question).toHaveValue('')
  })

  it('renders structured answers before the cited quotation and interpretation', async () => {
    nextAnswer = {
      status: 'answered',
      form: {
        kind: 'cases',
        headline: 'Les conséquences selon la situation',
        items: [{ label: 'Si les points de vie tombent à zéro', value: 'Le personnage tombe inconscient.' }],
      },
      quote: citation,
      interpretation: 'Le personnage ne peut plus agir.',
      citations: [citation],
      notice: null,
    }

    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il à 0 PV ?' } })
    pressEnter(question)

    const answer = await screen.findByText('Interprétation du Grimoire · règle avec ses cas')
    const message = answer.closest('.message-assistant')
    expect(message).not.toBeNull()
    const content = message as HTMLElement
    const form = content.querySelector('.answer-form')
    const quote = content.querySelector('.book-quote')
    const interpretation = content.querySelector('.interpretation')
    expect(form).not.toBeNull()
    expect(quote).not.toBeNull()
    expect(interpretation).not.toBeNull()
    expect(form!.compareDocumentPosition(quote!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(quote!.compareDocumentPosition(interpretation!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(quote).toHaveTextContent('Le livre dit :')
    expect(interpretation).toHaveTextContent('Interprétation : Le personnage ne peut plus agir.')
  })

  it('uses a source dialog on compact screens and restores focus to the right trigger', async () => {
    const restoreMediaQueries = mockMediaQueries(true, false)
    try {
      nextAnswer = {
        status: 'answered',
        form: null,
        quote: citation,
        interpretation: 'Le personnage tombe inconscient.',
        citations: [citation],
        notice: null,
      }

      render(<App />)
      const question = await screen.findByRole('textbox', { name: 'Votre question' })
      fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
      pressEnter(question)

      expect(await screen.findByRole('dialog', { name: 'Le livre des règles' })).toBeInTheDocument()
      expect(document.querySelector('.app-shell')).not.toHaveClass('has-source')
      expect(await screen.findByText('Page PDF 4')).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: 'Fermer la source' }))
      await waitFor(() => expect(document.activeElement).toBe(question))

      const citationTrigger = screen.getByRole('button', { name: /Voir la source/ })
      fireEvent.click(citationTrigger)
      expect(await screen.findByRole('dialog', { name: 'Le livre des règles' })).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: 'Fermer la source' }))
      await waitFor(() => expect(document.activeElement).toBe(citationTrigger))
    } finally {
      restoreMediaQueries()
    }
  })

  it.each([
    ['normal motion', false, 'smooth'],
    ['reduced motion', true, 'auto'],
  ] as const)('uses %s for conversation scrolling', async (_label, reducedMotion, behavior) => {
    const restoreMediaQueries = mockMediaQueries(false, reducedMotion)
    const originalDescriptor = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'scrollIntoView')
    const scrollIntoView = vi.fn()
    Object.defineProperty(HTMLElement.prototype, 'scrollIntoView', { configurable: true, value: scrollIntoView })
    try {
      render(<App />)
      await screen.findByRole('textbox', { name: 'Votre question' })
      expect(scrollIntoView).toHaveBeenCalledWith({ block: 'end', behavior })
    } finally {
      restoreMediaQueries()
      if (originalDescriptor) Object.defineProperty(HTMLElement.prototype, 'scrollIntoView', originalDescriptor)
      else Reflect.deleteProperty(HTMLElement.prototype, 'scrollIntoView')
    }
  })

  it('opens a cited page when a reliable answer has a source', async () => {
    nextAnswer = {
      status: 'answered',
      form: null,
      quote: citation,
      interpretation: 'Le personnage tombe inconscient.',
      citations: [citation],
      notice: null,
      searches: ['inconscience', 'points de vie à zéro'],
    }

    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
    pressEnter(question)

    await waitFor(() => expect(screen.getByRole('region', { name: /Le livre des règles/i })).toBeInTheDocument())
    expect(await screen.findByText('Page PDF 4')).toHaveAttribute('data-zoom', '1')
    fireEvent.click(screen.getByRole('button', { name: 'Agrandir la page' }))
    expect(screen.getByText('Page PDF 4')).toHaveAttribute('data-zoom', '1.25')
    expect(screen.getByRole('button', { name: /Voir la source/ })).toHaveAttribute('data-citation-key', 'book-1:4')
    expect(screen.getByText('Recherches effectuées (2)')).toBeInTheDocument()
    expect(screen.getByText('points de vie à zéro')).toBeInTheDocument()
  })

  it('reloads the conversations and says so when the current one is gone', async () => {
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()
    if (!defaultFetch) throw new Error('Expected the test fetch implementation.')

    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/threads/thread-1/messages' && init?.method === 'POST') return json({}, 404)
      return defaultFetch(input, init)
    })

    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
    pressEnter(question)

    expect(await screen.findByText(/Cette conversation n’existe plus/)).toBeInTheDocument()
    expect(fetchMock.mock.calls.filter(([url]) => String(url) === '/api/v1/threads')).toHaveLength(2)
    expect(question).toHaveValue('Que se passe-t-il ?')
  })

  it('confirms imported book metadata', async () => {
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()
    if (!defaultFetch) throw new Error('Expected the test fetch implementation.')

    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/books/book-1/metadata' && init?.method === 'POST') {
        return json({
          ...partialBook,
          title: 'Guide du donjon',
          game: 'Dungeons & Dragons',
          edition: 'Cinquième édition',
          language: 'en',
          metadataConfirmed: true,
        })
      }

      return defaultFetch(input, init)
    })

    render(<App />)
    fireEvent.change(await screen.findByRole('textbox', { name: 'Titre' }), { target: { value: 'Guide du donjon' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Jeu' }), { target: { value: 'Dungeons & Dragons' } })
    fireEvent.change(screen.getByRole('textbox', { name: 'Édition' }), { target: { value: 'Cinquième édition' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Langue du livre' }), { target: { value: 'en' } })
    fireEvent.click(screen.getByRole('button', { name: 'Confirmer les informations' }))

    expect(await screen.findByText('Dungeons & Dragons · Cinquième édition · EN')).toBeInTheDocument()
    expect(screen.queryByText('Informations à confirmer')).not.toBeInTheDocument()
    const request = fetchMock.mock.calls.find(([url, init]) =>
      String(url) === '/api/v1/books/book-1/metadata' && init?.method === 'POST')
    expect(JSON.parse(request?.[1]?.body as string)).toEqual({
      title: 'Guide du donjon',
      game: 'Dungeons & Dragons',
      edition: 'Cinquième édition',
      language: 'en',
    })
  })

  it.each([
    ['page retry', partialBook, '/api/v1/books/book-1/retry', 'Réessayer les pages en échec'],
    ['reindex', { ...partialBook, indexError: 'Indexation incomplète.' }, '/api/v1/books/book-1/reindex', 'Réessayer l’indexation'],
  ] as const)('keeps a failed %s alert visible in the library dialog', async (_operation, book, requestPath, buttonName) => {
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()
    if (!defaultFetch) throw new Error('Expected the test fetch implementation.')

    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/books') return json([book])
      if (String(input) === requestPath && init?.method === 'POST') {
        return json({ detail: 'Le traitement a échoué.' }, 500)
      }
      return defaultFetch(input, init)
    })

    const restoreMediaQueries = mockMediaQueries(true, false)
    try {
      render(<App />)
      await openLibrary()
      const dialog = await screen.findByRole('dialog', { name: 'Bibliothèque et conversations' })
      fireEvent.click(await within(dialog).findByRole('button', { name: buttonName }))

      const alert = await within(dialog).findByRole('alert')
      expect(alert).toHaveTextContent('Le traitement a échoué.')
      expect(dialog).toContainElement(alert)
    } finally {
      restoreMediaQueries()
    }
  })

  it('offers separate retries for failed pages and forced OCR', async () => {
    const fetchMock = vi.mocked(globalThis.fetch)
    const defaultFetch = fetchMock.getMockImplementation()
    if (!defaultFetch) throw new Error('Expected the test fetch implementation.')
    const retryRequests: string[] = []

    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/v1/books/book-1/retry' && init?.method === 'POST') {
        retryRequests.push(String(init.body))
        return json(partialBook)
      }
      if (String(input) === '/api/v1/books/book-1') return json(partialBook)
      return defaultFetch(input, init)
    })

    render(<App />)
    fireEvent.click(await screen.findByRole('button', { name: 'Réessayer les pages en échec' }))
    await waitFor(() => expect(retryRequests).toEqual(['{"forceOcr":false}']))

    fireEvent.click(screen.getByText('Détails'))
    fireEvent.click(screen.getByRole('button', { name: 'Forcer l’OCR sur toutes les pages' }))
    await waitFor(() => expect(retryRequests).toEqual(['{"forceOcr":false}', '{"forceOcr":true}']))
  })
})
