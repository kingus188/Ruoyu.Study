import { momentLabel } from '@shared/utils/dateTime'
import type { VocabularyPlan } from './vocabulary'
export interface VocabularyOverview {
  studentId: string; requestNow: string; localDate: string; tzOffsetMinutes: number
  vocabularySize: number; stages: { new: number; learning: number; familiar: number; mastered: number }
  dueReviews: number; plan: VocabularyPlan | null
}
export interface VocabularyCoverage {
  stateCoverageStart: string | null; answerCoverageStart: string | null
  knownStateLogCount: number; unknownStateLogCount: number; historyInsufficient: boolean
}
export interface VocabularyErrorProneItem extends VocabularyCoverage {
  wordKey: string; meaningKey: string; word: string; meaning: string; snapshotIncomplete: boolean
  attemptCount: number; errorCount: number; errorRate: number | null; lastAnsweredAt: string | null
  englishToChinese: { attempts: number; errors: number; correctRate: number | null }
  chineseToEnglish: { attempts: number; errors: number; correctRate: number | null }
  fillLetters: { attempts: number; errors: number; correctRate: number | null }
  partOfSpeechChoice?: { attempts: number; errors: number; correctRate: number | null }
  formChoice?: { attempts: number; errors: number; correctRate: number | null }
  relationChoice?: { attempts: number; errors: number; correctRate: number | null }
  formFill?: { attempts: number; errors: number; correctRate: number | null }
  recordedForgetCount: number; forgetCount: number | null
  reasons: ('high-error-rate' | 'recorded-forgetting')[]
}
export interface VocabularyErrorProne extends VocabularyCoverage {
  studentId: string; requestNow: string; windowStart: string; windowEnd: string
  page: number; size: number; total: number
  thresholds: { windowDays: number; minimumAttempts: number; errorRateThreshold: number; minimumForgetCount: number }
  items: VocabularyErrorProneItem[]
}
export const vocabularyPercent = (value: number | null) => value === null ? '暂无作答' :
  new Intl.NumberFormat('zh-CN', { style: 'percent', maximumFractionDigits: 1 }).format(value)
export const vocabularyTime = (value: string | null) => value === null ? '暂无可验证起点' : momentLabel(value)
/** Plans never complete on their own: an Active plan whose scope is learned reads "新词已学完 · 复习中". */
export const vocabularyPlanStatus = (status: string, learningProgress?: number | null) => status === 'Active'
  ? (learningProgress != null && learningProgress >= 1 ? '新词已学完 · 复习中' : '进行中')
  : ''
