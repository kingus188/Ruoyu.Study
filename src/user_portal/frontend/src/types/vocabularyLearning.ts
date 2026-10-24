export interface VocabularyToday {
  planId: string
  localDate: string
  /** exhausted: the plan scope has no new words left today (absent from older Student versions). */
  newWords: { target: number; learned: number; exhausted?: boolean }
  review: { inScopeRequired: number; inScopeCompleted: number; allDue: number }
  dayCompleted: boolean
  completedAt: string | null
  canLearnExtra: boolean
  /** Latest teacher parameter change of this plan (UTC ISO); absent from older Student versions. */
  teacherAdjustedAt?: string | null
}
export type VocabularyMode = 'new' | 'review' | 'extra'
export interface VocabularyQuestion {
  id: string
  kind: 'New' | 'Review' | 'Extra'
  direction: 'EnglishToChinese' | 'ChineseToEnglish' | 'FillLetters'
  prompt: string
  options?: { optionId: string; text: string }[]
  pattern?: (string | null)[]
  expiresAt: string
}
export type VocabularyNext = { status: 'question'; question: VocabularyQuestion } | { status: 'done'; reason: string }
export interface VocabularyAnswer {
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
