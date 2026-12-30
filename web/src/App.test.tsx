import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'

vi.mock('./PdfPage', () => ({
  default: ({ page }: { page: number }) => <div>Page PDF {page}</div>,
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

describe('MerlAIn app', () => {
  beforeEach(() => {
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

  it('exposes partial imports as text and keeps the conversation usable', async () => {
    render(<App />)
    expect(await screen.findByText('Import partiel')).toBeInTheDocument()
    expect(screen.getByText('8 / 10 pages traitées')).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Votre question' })).toBeEnabled()
  })

  it('moves keyboard focus to the conversation when the skip link is activated', async () => {
    render(<App />)
    const skipLink = await screen.findByRole('link', { name: 'Aller à la conversation' })
    const heading = screen.getByRole('heading', { name: 'Posez votre question' })

    fireEvent.click(skipLink)

    expect(heading).toHaveAttribute('tabindex', '-1')
    expect(document.activeElement).toBe(heading)
  })

  it('announces an unreliable answer without opening a source', async () => {
    render(<App />)
    const question = await screen.findByRole('textbox', { name: 'Votre question' })
    fireEvent.change(question, { target: { value: 'Que se passe-t-il ?' } })
    fireEvent.click(screen.getByRole('button', { name: 'Envoyer' }))

    expect(await screen.findByText('Aucune réponse fiable trouvée dans les livres importés.')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('region', { name: /SOURCE DU LIVRE/i })).not.toBeInTheDocument())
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
    fireEvent.click(screen.getByRole('button', { name: 'Envoyer' }))

    await waitFor(() => expect(screen.getByRole('region', { name: /Le livre des règles/i })).toBeInTheDocument())
    expect(await screen.findByText('Page PDF 4')).toBeInTheDocument()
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
    fireEvent.click(screen.getByRole('button', { name: 'Envoyer' }))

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

    fireEvent.click(screen.getByRole('button', { name: 'Forcer l’OCR sur toutes les pages' }))
    await waitFor(() => expect(retryRequests).toEqual(['{"forceOcr":false}', '{"forceOcr":true}']))
  })
})
