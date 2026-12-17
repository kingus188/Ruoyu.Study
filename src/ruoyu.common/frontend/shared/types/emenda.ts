export interface EmendaOptions {
  enabled: boolean; canUpload: boolean; canReview: boolean
  canReanalyze?: boolean; canRemoveMistake?: boolean; canStart?: boolean; canAdjustQuestion?: boolean
  worksheetArchives?: boolean
  canReadReviewBatch?: boolean
  canReadOriginals?: boolean
  reviewSubjects?: number[]
}
export interface WorksheetUpload {
  id: string
  createdAt: string
  pageCount: number
  reviewJob: string | null
  status: 'saved' | 'pending' | 'complete' | 'available'
}
export interface EmendaJob {
  reanalysisScope?: 'question' | 'upload' | null
  reanalysisStatus?: 'Queued' | 'Running' | 'Succeeded' | 'Failed' | null
  attempt?: number | null
  summary?: {total: number; incorrect: number; collected?: number; uncertain?: number; requested?: number} | null
  id: string; studentId: string; grade: number; status: string; version: number; errorCode: string | null
  createdAt: string; updatedAt: string; sources: EmendaSource[]; questions: EmendaQuestionView[]
}
export interface EmendaRegion { sourceId: string; x0: number; y0: number; x1: number; y1: number }
export interface EmendaSource { links: EmendaDisplayLinks; id: string; contentType: string; width: number; height: number }
export interface EmendaQuestionView {
  question: { id: string; questionNumber?: string | null; subject: number; grade?: number | null; statement: string; studentAnswer?: string | null; referenceAnswer: string; explanation: string; outcome: string; evidence: string; regions: EmendaRegion[] }
  itemId: string | null
  includedByRequest?: boolean
  itemDeleted: boolean
  images: EmendaDisplayImage[]
}
export interface EmendaDisplayImage { links: EmendaDisplayLinks; width: number; height: number }
export interface EmendaItem { id: string; reviewStatus: number; rootCause: string; supplementReason?: string }
export interface EmendaImageState { url: string; error: string; loading: boolean }
export interface EmendaDisplayLinks {
  displayUrl: string; detailUrl: string; thumbnailUrl: string; fullscreenUrl: string; originalUrl: string
}
export type EmendaImagePurpose = keyof EmendaDisplayLinks
export interface EmendaRequestInit extends RequestInit { onUploadProgress?: (percent: number) => void }
export type EmendaFetcher = (url: string, options?: EmendaRequestInit) => Promise<Response>

export interface UploadCardRecord {
  [key: string]: unknown
  id: string; type?: string; status: string; createdAt: string; imageCount: number
  reanalysisScope?: 'question' | 'upload' | null
  thumbnailUrl?: string; returnReason?: string
}
