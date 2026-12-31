import { useEffect, useState } from 'react'
import type { RefObject } from 'react'

function isInView(element: HTMLElement, rect: DOMRect, anchorX: number) {
  return ['.conversation, .source-scroll', '.source-panel'].every(selector => {
    const frame = element.closest(selector)?.getBoundingClientRect()
    return !frame || (rect.top >= frame.top && rect.bottom <= frame.bottom && anchorX >= frame.left && anchorX <= frame.right)
  })
}

function linkPath(citationKey: string, preferred: HTMLElement | null) {
  const pills = Array.from(document.querySelectorAll<HTMLElement>('[data-citation-key]'))
    .filter(pill => pill.dataset.citationKey === citationKey)
  const from = preferred && pills.includes(preferred) ? preferred : pills[pills.length - 1]
  const to = document.querySelector<HTMLElement>('[data-citation-target]')
  if (!from || !to) return null
  const start = from.getBoundingClientRect()
  const end = to.getBoundingClientRect()
  if (!start.width || !end.width || end.left <= start.right || !isInView(from, start, start.right) || !isInView(to, end, end.left)) return null
  const x1 = start.right
  const y1 = start.top + start.height / 2
  const x2 = end.left
  const y2 = end.top + end.height / 2
  // Stay level with the pill and turn down only near the page, clear of the chat content.
  const elbow = Math.max(x1, x2 - 72)
  const bend = (x2 - elbow) / 2
  return { d: `M ${x1} ${y1} L ${elbow} ${y1} C ${elbow + bend} ${y1}, ${x2 - bend} ${y2}, ${x2} ${y2}`, x: x2, y: y2 }
}

/** Gold line from a citation pill to the passage it points at; purely decorative. */
export default function CitationLink({
  citationKey,
  preferredRef,
}: {
  citationKey: string
  preferredRef?: RefObject<HTMLElement | null>
}) {
  const [link, setLink] = useState<ReturnType<typeof linkPath>>(null)

  useEffect(() => {
    let frame = 0
    const update = () => {
      frame = 0
      const next = linkPath(citationKey, preferredRef?.current ?? null)
      setLink(current => current?.d === next?.d ? current : next)
    }
    const schedule = () => {
      if (!frame) frame = window.requestAnimationFrame(update)
    }
    const observer = new MutationObserver(schedule)
    observer.observe(document.body, { childList: true, subtree: true })
    window.addEventListener('resize', schedule)
    window.addEventListener('scroll', schedule, true)
    // Opening a <details> moves content without any child-list change.
    window.addEventListener('toggle', schedule, true)
    schedule()
    return () => {
      observer.disconnect()
      window.removeEventListener('resize', schedule)
      window.removeEventListener('scroll', schedule, true)
      window.removeEventListener('toggle', schedule, true)
      window.cancelAnimationFrame(frame)
    }
  }, [citationKey, preferredRef])

  if (!link) return null
  return (
    <svg className="citation-link" aria-hidden="true">
      <path d={link.d} />
      <circle cx={link.x} cy={link.y} r="3.5" />
    </svg>
  )
}
