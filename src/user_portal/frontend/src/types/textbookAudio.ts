export interface TextbookTrack {
  id: string
  bookId: string
  unitId: string
  title: string
  displayOrder: number
  durationSeconds: number
  version: string
}

export interface TextbookTrackPage {
  items: TextbookTrack[]
  totalCount: number
  totalPage: number
}

export interface TextbookPlayback {
  trackId: string
  url: string
  expiresAt: string
}
