export interface EmendaOptions {
  enabled: boolean; canUpload: boolean; canReview: boolean
  canReanalyze?: boolean; canRemoveMistake?: boolean; canAdjustQuestion?: boolean
  canReadOriginals?: boolean
  reviewSubjects?: number[]
}
export interface EmendaReviewProgress {
  state: 'pending' | 'otherSubjects' | 'reviewed' | 'notRequired'
  pendingCount: number
}
export interface EmendaJob {
  reviewProgress?: EmendaReviewProgress | null
  id: string; studentId: string; grade: number; status: string; version: number; errorCode: string | null
  createdAt: string; updatedAt: string; sources: EmendaSource[]; questions: EmendaQuestionView[]
}
export interface EmendaRegion { sourceId: string; x0: number; y0: number; x1: number; y1: number }
export interface EmendaSource { id: string; contentType: string; width: number; height: number }
export interface EmendaQuestionView {
  question: { id: string; questionNumber?: string | null; subject: number; statement: string; studentAnswer?: string | null; referenceAnswer: string; explanation: string; outcome: string; evidence: string; regions: EmendaRegion[] }
  itemId: string | null
  includedByRequest?: boolean
  itemDeleted: boolean
  images: { sourceId: string; width: number; height: number }[]
}
export interface EmendaItem { id: string; reviewStatus: number; rootCause: string; supplementReason?: string }
export interface EmendaImageState { url: string; error: string; loading: boolean }
/** Emenda display sizes: lists and cards use variants; viewers use full. */
export type EmendaImageSize = 'full' | 'medium' | 'small' | 'thumbnail'
export interface EmendaRequestInit extends RequestInit { onUploadProgress?: (percent: number) => void }
export type EmendaFetcher = (url: string, options?: EmendaRequestInit) => Promise<Response>

export interface UploadCardRecord {
  [key: string]: unknown
  id: string; type?: string; status: string; createdAt: string; imageCount: number
  thumbnailUrl?: string; returnReason?: string; reviewProgress?: EmendaReviewProgress | null
}
