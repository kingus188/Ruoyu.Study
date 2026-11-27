export interface EmendaOptions {
  enabled: boolean; canUpload: boolean; canReview: boolean
  canAddQuestion?: boolean; canAnalyzeRegion?: boolean; editableSubjects?: number[]
  canReadOriginals?: boolean; canReviseQuestion?: boolean; canSuggest?: boolean; canSupplement?: boolean
}
export interface EmendaSuggestion {
  id: string; expectedVersion: number
  changes: { questionId?: string; summary: string; regions: EmendaRegion[] }[]
}
export interface EmendaJob {
  id: string; studentId: string; grade: number; status: string; version: number; attempt: number; errorCode: string | null
  createdAt: string; updatedAt: string; sources: EmendaSource[]; questions: EmendaQuestionView[]
  versions: { version: number; requestKey: string; actor: string; reason: string; model: string; createdAt: string }[]
}
export interface EmendaRegion { sourceId: string; x0: number; y0: number; x1: number; y1: number }
export interface EmendaSource { id: string; contentType: string; width: number; height: number }
export interface EmendaQuestionView {
  question: { id: string; questionNumber?: string | null; subject: number; statement: string; studentAnswer?: string | null; referenceAnswer: string; explanation: string; outcome: string; evidence: string; regions: EmendaRegion[] }
  itemId: string | null
  itemDeleted: boolean
  images: { sourceId: string; width: number; height: number }[]
}
export interface EmendaItem { id: string; reviewStatus: number; rootCause: string; supplementReason?: string }
export interface EmendaPractice { id: string; studentAnswer: string; isCorrect: boolean; comments: string; practiceDate: string }
export interface EmendaImageState { url: string; error: string; loading: boolean }
/** Emenda display sizes: lists and cards use variants; viewers and the box editor use full. */
export type EmendaImageSize = 'full' | 'medium' | 'small' | 'thumbnail'
export interface EmendaRequestInit extends RequestInit { onUploadProgress?: (percent: number) => void }
export type EmendaFetcher = (url: string, options?: EmendaRequestInit) => Promise<Response>

export type EmendaQuestionDraft = Pick<EmendaQuestionView['question'], 'questionNumber' | 'subject' | 'statement' | 'studentAnswer' | 'referenceAnswer' | 'evidence'>
export interface EmendaRegionResult { question: EmendaQuestionView['question'] | null; region: EmendaRegion | null }
export type AnalyzeRegion = (questionId: string | null, region: EmendaRegion) => Promise<EmendaRegionResult | undefined>

export interface UploadCardRecord {
  [key: string]: unknown
  id: string; type?: string; status: string; createdAt: string; imageCount: number
  thumbnailUrl?: string; returnReason?: string
}
