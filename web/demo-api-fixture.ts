import type { IncomingMessage, ServerResponse } from 'node:http'
import type { Plugin } from 'vite'

const bookId = '00000000-0000-4000-8000-000000000001'
const threadId = '00000000-0000-4000-8000-000000000002'
const createdThreadId = '00000000-0000-4000-8000-000000000003'
const excerpt = "Les voyageurs peuvent traverser le pont avant l'aube."

const book = {
  id: bookId,
  title: 'Manuel fictif de démonstration',
  game: 'Jeu de démonstration',
  edition: 'Édition synthétique',
  language: 'fr',
  fileName: 'manuel-synthetique.pdf',
  sizeBytes: 512,
  pageCount: 1,
  processedPages: 1,
  status: 'Ready',
  metadataConfirmed: true,
  error: null,
  indexError: null,
}

const thread = {
  id: threadId,
  title: 'Traverser le vieux pont',
  updatedAt: '2026-01-01T00:00:00Z',
}

const citation = {
  bookId,
  bookTitle: book.title,
  game: book.game,
  edition: book.edition,
  language: book.language,
  page: 1,
  heading: 'Fixture locale · PDF synthétique',
  excerpt,
  score: 1,
}

function json(response: ServerResponse, status: number, value?: unknown) {
  response.statusCode = status
  response.setHeader('Cache-Control', 'no-store')
  if (value === undefined) {
    response.end()
    return
  }
  response.setHeader('Content-Type', 'application/json; charset=utf-8')
  response.end(JSON.stringify(value))
}

function createSyntheticPdf() {
  const stream = `BT /F1 16 Tf 72 700 Td (${excerpt}) Tj ET`
  const objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
    `<< /Length ${Buffer.byteLength(stream, 'ascii')} >>\nstream\n${stream}\nendstream`,
  ]
  let pdf = '%PDF-1.4\n'
  const offsets = [0]
  for (const [index, object] of objects.entries()) {
    offsets.push(Buffer.byteLength(pdf, 'ascii'))
    pdf += `${index + 1} 0 obj\n${object}\nendobj\n`
  }
  const xrefOffset = Buffer.byteLength(pdf, 'ascii')
  pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
  pdf += offsets.slice(1).map(offset => `${String(offset).padStart(10, '0')} 00000 n \n`).join('')
  pdf += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xrefOffset}\n%%EOF`
  return Buffer.from(pdf, 'ascii')
}

async function readText(request: IncomingMessage) {
  const chunks: Buffer[] = []
  let size = 0
  for await (const chunk of request) {
    const buffer = Buffer.isBuffer(chunk) ? chunk : Buffer.from(chunk)
    size += buffer.length
    if (size > 4096) return null
    chunks.push(buffer)
  }
  const payload: unknown = JSON.parse(Buffer.concat(chunks).toString('utf8'))
  if (!payload || typeof payload !== 'object' || !('text' in payload) || typeof payload.text !== 'string') return null
  return payload.text
}

async function handleRequest(request: IncomingMessage, response: ServerResponse, pathname: string) {
  const method = request.method ?? 'GET'
  if (method === 'GET' && pathname === '/api/v1/auth/me') {
    json(response, 200, { username: 'demo-local' })
    return
  }
  if (method === 'POST' && pathname === '/api/v1/auth/logout') {
    json(response, 204)
    return
  }
  if (method === 'GET' && pathname === '/api/v1/books') {
    json(response, 200, [book])
    return
  }
  if (method === 'GET' && pathname === '/api/v1/threads') {
    json(response, 200, [thread])
    return
  }
  if (method === 'POST' && pathname === '/api/v1/threads') {
    json(response, 200, { ...thread, id: createdThreadId, title: 'Nouvelle conversation' })
    return
  }
  if (method === 'GET' && /^\/api\/v1\/threads\/[^/]+$/.test(pathname)) {
    json(response, 200, [])
    return
  }
  if (method === 'POST' && /^\/api\/v1\/threads\/[^/]+\/messages$/.test(pathname)) {
    let text: string | null
    try {
      text = await readText(request)
    } catch {
      text = null
    }
    if (!text?.trim()) {
      json(response, 400, { title: 'Question invalide', detail: 'Une question est nécessaire.' })
      return
    }
    json(response, 200, {
      question: { id: 1, role: 'user', text, answer: null, createdAt: '2026-01-01T00:00:00Z' },
      reply: {
        id: 2,
        role: 'assistant',
        text: 'Cette règle provient uniquement du PDF synthétique de la fixture.',
        answer: {
          status: 'answered',
          form: null,
          quote: citation,
          interpretation: 'Cette réponse vérifie le rendu local de la source et du passage surligné.',
          citations: [citation],
          notice: 'Fixture de développement · aucune recherche réelle.',
          searches: [],
        },
        createdAt: '2026-01-01T00:00:00Z',
      },
    })
    return
  }
  if (method === 'GET' && pathname === `/api/v1/books/${bookId}/file`) {
    const pdf = createSyntheticPdf()
    response.statusCode = 200
    response.setHeader('Cache-Control', 'no-store')
    response.setHeader('Content-Type', 'application/pdf')
    response.setHeader('Content-Length', pdf.byteLength)
    response.end(pdf)
    return
  }
  json(response, 404, { title: 'Route de fixture inconnue', detail: `${method} ${pathname} n’existe pas dans la fixture locale.` })
}

export function demoApiFixture(): Plugin {
  return {
    name: 'merlain-demo-api-fixture',
    apply: 'serve',
    configureServer(server) {
      server.middlewares.use((request, response, next) => {
        const pathname = new URL(request.url ?? '/', 'http://localhost').pathname
        if (!pathname.startsWith('/api/v1/')) {
          next()
          return
        }
        void handleRequest(request, response, pathname).catch(error => {
          console.error('Erreur de la fixture API locale:', error)
          if (!response.headersSent) json(response, 500, { title: 'Erreur de la fixture locale' })
        })
      })
    },
  }
}
