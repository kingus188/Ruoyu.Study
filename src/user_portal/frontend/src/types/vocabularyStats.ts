import { dayLabel, momentLabel } from '@shared/utils/dateTime'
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
export const vocabularyTime = (value: string | null) => value === null ? '无法确定' : momentLabel(value)
/** Plans never complete on their own: an Active plan whose scope is learned reads "新词已学完 · 复习中". */
export const vocabularyPlanStatus = (status: string, learningProgress?: number | null) => status === 'Active'
  ? (learningProgress != null && learningProgress >= 1 ? '新词已学完 · 复习中' : '进行中')
  : ''
export const vocabularyDay = (value: string | null) => value === null ? '' : dayLabel(value)

type Counts = VocabularyErrorProneItem['fillLetters']
/** What one question type asks of the student. The four less frequent types about word forms count as one. */
export type VocabularyErrorType = 'english' | 'chinese' | 'spelling' | 'forms'
export interface VocabularyErrorTypeSummary {
  id: VocabularyErrorType; label: string; hint: string
  attempts: number; errors: number; rate: number
  /** How many of the listed meanings were answered wrong at least once in this type. */
  words: number
}
const ERROR_TYPES: { id: VocabularyErrorType; label: string; hint: string }[] = [
  { id: 'english', label: '英→中', hint: '看英文选释义' },
  { id: 'chinese', label: '中→英', hint: '看释义选单词' },
  { id: 'spelling', label: '填字母', hint: '补全拼写' },
  { id: 'forms', label: '词形词性', hint: '变形与词性' },
]
export function vocabularyErrorCounts(item: VocabularyErrorProneItem, type: VocabularyErrorType): { attempts: number; errors: number } {
  const parts: (Counts | undefined)[] = type === 'english' ? [item.englishToChinese] : type === 'chinese' ? [item.chineseToEnglish]
    : type === 'spelling' ? [item.fillLetters] : [item.partOfSpeechChoice, item.formChoice, item.relationChoice, item.formFill]
  return parts.reduce((sum, part) => ({ attempts: sum.attempts + (part?.attempts ?? 0), errors: sum.errors + (part?.errors ?? 0) }), { attempts: 0, errors: 0 })
}
/** Errors per question type over the listed meanings. A type nobody has answered is left out. */
export function vocabularyErrorTypes(items: VocabularyErrorProneItem[]): VocabularyErrorTypeSummary[] {
  return ERROR_TYPES.flatMap(type => {
    const counts = items.map(item => vocabularyErrorCounts(item, type.id))
    const attempts = counts.reduce((sum, count) => sum + count.attempts, 0), errors = counts.reduce((sum, count) => sum + count.errors, 0)
    return attempts ? [{ ...type, attempts, errors, rate: errors / attempts, words: counts.filter(count => count.errors > 0).length }] : []
  })
}
/** The meanings answered wrong in one type, most errors first; equal ones by error share, then in the order given. */
export function vocabularyErrorsIn(items: VocabularyErrorProneItem[], type: VocabularyErrorType): VocabularyErrorProneItem[] {
  return items.map(item => ({ item, ...vocabularyErrorCounts(item, type) })).filter(row => row.errors > 0)
    .sort((a, b) => b.errors - a.errors || b.errors / b.attempts - a.errors / a.attempts).map(row => row.item)
}
