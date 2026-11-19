export interface EmendaOptions { enabled: boolean; canUpload: boolean; canReview: boolean }
export interface EmendaJob {
  id: string; studentId: string; grade: number; status: string; version: number; attempt: number; errorCode: string | null
  createdAt: string; updatedAt: string; sources: EmendaSource[]; questions: EmendaQuestionView[]
  versions: { version: number; actor: string; reason: string; model: string; createdAt: string }[]
}
export interface EmendaRegion { sourceId: string; x0: number; y0: number; x1: number; y1: number }
export interface EmendaSource { id: string; contentType: string; width: number; height: number }
export interface EmendaQuestionView {
  question: { id: string; questionNumber?: string | null; subject: number; statement: string; studentAnswer?: string | null; referenceAnswer: string; explanation: string; outcome: string; evidence: string; regions: EmendaRegion[] }
  itemId: string | null
  itemDeleted: boolean
  images: { sourceId: string; width: number; height: number }[]
}
export interface EmendaItem { id: string; reviewStatus: number; rootCause: string }
export interface EmendaPractice { id: string; studentAnswer: string; isCorrect: boolean; comments: string; practiceDate: string }
export interface EmendaImageState { url: string; error: string; loading: boolean }
export interface EmendaRequestInit extends RequestInit { onUploadProgress?: (percent: number) => void }
export type EmendaFetcher = (url: string, options?: EmendaRequestInit) => Promise<Response>
