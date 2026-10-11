import type { VocabPlan } from '@/composables/useVocabulary'

export interface VocabularyOverview {
  studentId: string
  requestNow: string
  localDate: string
  tzOffsetMinutes: number
  vocabularySize: number
  stages: { new: number; learning: number; familiar: number; mastered: number }
  dueReviews: number
  plan: VocabPlan | null
}
