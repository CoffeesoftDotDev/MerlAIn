import { useEffect, useRef, useState } from 'react'
import * as pdfjs from 'pdfjs-dist'
import workerUrl from 'pdfjs-dist/build/pdf.worker.min.mjs?url'
import { findPassageItems } from './highlight'

pdfjs.GlobalWorkerOptions.workerSrc = workerUrl

type TextItemLike = {
  str: string
  transform: number[]
  width: number
  fontName: string
}

function isTextItem(item: unknown): item is TextItemLike {
  return typeof item === 'object' && item !== null && 'str' in item && typeof item.str === 'string'
}

export default function PdfPage({
  bookId,
  page,
  excerpt,
  onPageCount,
  zoom = 1,
}: {
  bookId: string
  page: number
  excerpt: string
  onPageCount: (count: number) => void
  zoom?: number
}) {
  const containerRef = useRef<HTMLDivElement>(null)
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const textLayerRef = useRef<HTMLDivElement>(null)
  const [containerWidth, setContainerWidth] = useState(0)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const container = containerRef.current
    if (!container) return
    const observer = new ResizeObserver(entries => setContainerWidth(entries[0]?.contentRect.width ?? 0))
    observer.observe(container)
    return () => observer.disconnect()
  }, [])

  useEffect(() => {
    if (!containerWidth || !canvasRef.current || !textLayerRef.current) return
    let active = true
    let loadingTask: ReturnType<typeof pdfjs.getDocument> | undefined
    setError('')
    setLoading(true)
    textLayerRef.current.replaceChildren()

    async function renderPage() {
      try {
        loadingTask = pdfjs.getDocument({
          url: `/api/v1/books/${bookId}/file`,
          withCredentials: true,
        })
        const document = await loadingTask.promise
        if (!active) return
        onPageCount(document.numPages)
        const pdfPage = await document.getPage(page)
        if (!active) return
        const baseViewport = pdfPage.getViewport({ scale: 1 })
        const viewport = pdfPage.getViewport({ scale: Math.min(containerWidth / baseViewport.width, 1.5) * zoom })
        const canvas = canvasRef.current
        const context = canvas?.getContext('2d')
        if (!canvas || !context) throw new Error('Le lecteur PDF ne peut pas afficher cette page.')
        const outputScale = window.devicePixelRatio || 1
        canvas.width = Math.floor(viewport.width * outputScale)
        canvas.height = Math.floor(viewport.height * outputScale)
        canvas.style.width = `${viewport.width}px`
        canvas.style.height = `${viewport.height}px`
        await pdfPage.render({
          canvas,
          canvasContext: context,
          viewport,
          transform: outputScale === 1 ? undefined : [outputScale, 0, 0, outputScale, 0, 0],
        }).promise
        if (!active) return

        const content = await pdfPage.getTextContent()
        const layer = textLayerRef.current
        if (!layer) return
        layer.style.width = `${viewport.width}px`
        layer.style.height = `${viewport.height}px`
        const items = (content.items as unknown[]).filter(isTextItem).filter(item => item.str.trim())
        const cited = findPassageItems(items.map(item => item.str), excerpt)
        for (const [index, item] of items.entries()) {
          const transform = pdfjs.Util.transform(viewport.transform, item.transform)
          const height = Math.hypot(transform[2], transform[3])
          const span = window.document.createElement('span')
          span.textContent = item.str
          span.style.left = `${transform[4]}px`
          span.style.top = `${transform[5] - height}px`
          span.style.width = `${item.width * viewport.scale}px`
          span.style.fontSize = `${height}px`
          span.style.fontFamily = content.styles[item.fontName]?.fontFamily ?? 'sans-serif'
          span.className = cited[index] ? 'pdf-text-hit' : 'pdf-text-item'
          layer.append(span)
        }
        const target = layer.querySelector<HTMLElement>('.pdf-text-hit')
        const scroller = layer.closest<HTMLElement>('.source-scroll')
        if (target) {
          target.dataset.citationTarget = ''
          if (scroller) {
            scroller.scrollTop += target.getBoundingClientRect().top - scroller.getBoundingClientRect().top - scroller.clientHeight / 3
          }
        }
        setLoading(false)
      } catch (cause) {
        if (active) {
          setError(cause instanceof Error ? cause.message : 'Impossible de charger la page PDF.')
          setLoading(false)
        }
      }
    }

    void renderPage()
    return () => {
      active = false
      void loadingTask?.destroy()
    }
  }, [bookId, containerWidth, excerpt, onPageCount, page, zoom])

  return (
    <div className="pdf-viewer" ref={containerRef}>
      {error ? <p className="error-message" role="alert">{error}</p> : null}
      {loading && <p className="pdf-loading" role="status">Chargement de la page…</p>}
      <div className="pdf-page">
        <canvas ref={canvasRef} aria-label={`Page ${page} de ${bookId}`} />
        <div ref={textLayerRef} className="pdf-text-layer" aria-label={`Texte de la page ${page}`} />
      </div>
    </div>
  )
}
