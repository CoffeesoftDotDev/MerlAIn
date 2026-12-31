export type BookStatus = 'Queued' | 'Processing' | 'Ready' | 'Partial' | 'Failed'

export type Book = {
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

export function statusLabel(status: BookStatus) {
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
