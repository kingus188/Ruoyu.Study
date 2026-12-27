export interface Publication {
  revision: number
  publishedAt: string
  stale: boolean
}
export interface ReportNode {
  kind: string
  line: number
  text?: string
  target?: string
  level?: number
  children?: ReportNode[]
  value?: unknown
}
export interface ReportView {
  document: { version: number; blocks: ReportNode[] }
  sources: { originals: { id: string; position: number }[] }
}
export interface PublishedReport extends ReportView { publication: Publication }
export interface ReportPreview extends ReportView {
  ready?: boolean
  issues?: { code: string; severity: string; location: { field: string; page?: number; line?: number } }[]
  revision: number
  published?: number
  fingerprint: string
}
export interface ExamDraft { number: number; body: string }
export interface ExamCorrection {
  id: string
  statement?: string
  studentAnswer?: string
  referenceAnswer?: string
  explanation?: string
}
export interface CorrectionPage { items: ExamCorrection[]; hasMore: boolean; examId: string }
