export interface VocabularyExtraBatch {
  id: string
  target: number
  required: number
  completed: number
  completedAt: string | null
}
export interface VocabularyToday {
  planId: string
  localDate: string
  /** exhausted: the plan scope has no new words left today (absent from older Student versions). */
  newWords: { target: number; learned: number; exhausted?: boolean }
  learning?: { required: number; completed: number; fillReviewRequired: number; fillReviewCompleted: number }
  review: { inScopeRequired: number; inScopeCompleted: number; allDue: number }
  /** Distinct words credited today from every source and the words assigned today; absent from older Lexarbor builds. */
  dailyWords?: { counted: number; target: number }
  dayCompleted: boolean
  completedAt: string | null
  canLearnExtra: boolean
  extraReviewBatchSize?: number
  extraReviewBatch?: VocabularyExtraBatch | null
  /** Latest teacher parameter change of this plan (UTC ISO); absent from older Student versions. */
  teacherAdjustedAt?: string | null
}
export type VocabularyMode = 'new' | 'review' | 'extra'
export interface VocabularyQuestion {
  id: string
  kind: 'New' | 'Review' | 'Extra'
  direction: 'EnglishToChinese' | 'ChineseToEnglish' | 'FillLetters' | 'PartOfSpeechChoice' | 'FormChoice' | 'RelationChoice' | 'FormFill'
  prompt: string
  anchorWord?: string
  partOfSpeech?: string
  relationType?: string
  familySource?: { word: string; relationType: string; direction: 'incoming' | 'outgoing' }
  options?: { optionId: string; text: string }[]
  pattern?: (string | null)[]
  expiresAt: string
}
export type VocabularyNext = ({ status: 'question'; question: VocabularyQuestion } | { status: 'done'; reason: string }) & { extraBatch?: VocabularyExtraBatch | null }
export interface VocabularyAnswer {
  extraBatch?: VocabularyExtraBatch
  questionId: string
  result: 'Correct' | 'Wrong' | 'Unknown'
  correctOptionId: string | null
  correctWord?: string
  rating: string
  dueAt: string
}

export interface VocabularyReviews { studentId: string; localDate: string; allDue: number }

export interface VocabularyAudio {
  locale: 'en-GB' | 'en-US'
  status: 'missing' | 'ready' | 'stale'
  url: string | null
  expiresAt: string | null
}
