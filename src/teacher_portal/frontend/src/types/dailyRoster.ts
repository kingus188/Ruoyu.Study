import type { VocabPlan } from '@/composables/useVocabulary'

/** Student check-in day states (Student CheckIns contract). */
export type CheckInState = 'checkedIn' | 'missed' | 'noPlan' | 'pending' | 'future'

export interface RosterCheckIns {
  today: string
  firstPlanDate: string | null
  totalCheckInDays: number
  currentStreak: number
  /** Ascending, the last seven days and today. */
  days: { date: string; state: CheckInState }[]
}

/** One managed student on the vocabulary roster; a null part was not read and is never shown as zero. */
export interface VocabularyRosterRow {
  studentId: string
  available: boolean
  localDate?: string
  vocabularySize?: number | null
  dueReviews?: number | null
  plan?: VocabPlan | null
  checkIns?: RosterCheckIns | null
  errorProne?: { total: number } | null
  progress?: { learnedWords: number; totalWords: number; learningProgress: number } | null
}

export interface ListeningRosterDay {
  date: string
  listenedMs: number | null
  completed: boolean
  state: string
}

export interface ListeningRosterRow {
  studentId: string
  available: boolean
  today?: string
  trackingFrom?: string
  /** Ascending, the last seven days and today. */
  days?: ListeningRosterDay[]
  monthCheckIns?: number
  /** Studia's daily check-in goal: a day checks in after strictly more than this. Absent from a Studia that predates it. */
  goalMs?: number
}
