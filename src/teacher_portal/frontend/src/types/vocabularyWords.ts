/** Word lists behind the roster counts (Student word-list contract). */
export type VocabularyWordView = 'mastered' | 'due'
/** The three lists of a student's 学习情况 tab. */
export type LearningStatusView = VocabularyWordView | 'errorProne'
export type VocabularyStage = 'learning' | 'familiar' | 'mastered'

export interface VocabularyWordMeaning {
  latestLinkedQuestionType?: 'FormChoice' | 'RelationChoice' | 'FormFill'
  meaningKey: string
  meaning: string
  /** No usable question snapshot: `meaning` is the opaque key. */
  snapshotIncomplete: boolean
  stage: VocabularyStage
  dueAt: string
  reps: number
  lapses: number
  firstLearnedAt: string
  lastReviewedAt: string
}

export interface VocabularyWordItem {
  wordKey: string
  word: string
  snapshotIncomplete: boolean
  /** Mastered view: every learned meaning, mastered first. Due view: exactly the one due meaning. */
  meanings: VocabularyWordMeaning[]
}

export interface VocabularyWordCounts { mastered: number; due: number }

export interface VocabularyWordPage {
  studentId: string
  requestNow: string
  view: VocabularyWordView
  query: string | null
  page: number
  size: number
  total: number
  counts: VocabularyWordCounts
  items: VocabularyWordItem[]
}
