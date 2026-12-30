// Shared characters needed, in a row, to tie page text to the cited passage.
const MATCH_LENGTH = 20

// Letters and digits only: spacing, punctuation, line-end hyphens and ligatures
// differ between the import's extraction and the viewer's.
function compact(value: string) {
  return value.normalize('NFKD').replace(/[^\p{L}\p{N}]/gu, '').toLowerCase()
}

/** Tells, for each text item of a page, whether it belongs to the cited passage. */
export function findPassageItems(items: string[], passage: string): boolean[] {
  const wanted = compact(passage)
  const parts = items.map(compact)
  const pageText = parts.join('')
  const length = Math.min(MATCH_LENGTH, wanted.length)
  const matched = new Uint8Array(pageText.length)

  if (length > 0) {
    const sequences = new Set<string>()
    for (let i = 0; i + length <= wanted.length; i++) sequences.add(wanted.slice(i, i + length))
    for (let i = 0; i + length <= pageText.length; i++) {
      if (sequences.has(pageText.slice(i, i + length))) matched.fill(1, i, i + length)
    }
  }

  // The longest unbroken match is the heart of the citation, even when it is shorter than a line.
  let coreStart = 0
  let coreEnd = 0
  for (let i = 0, start = 0; i <= pageText.length; i++) {
    if (matched[i]) continue
    if (i - start > coreEnd - coreStart) [coreStart, coreEnd] = [start, i]
    start = i + 1
  }

  let end = 0
  return parts.map(part => {
    const start = end
    end += part.length
    const shared = matched.subarray(start, end).reduce((sum, flag) => sum + flag, 0)
    // Elsewhere, a line that only brushes the passage (a repeated phrase) stays unmarked.
    return part.length > 0 && ((start < coreEnd && end > coreStart) || shared * 5 >= part.length * 3)
  })
}
