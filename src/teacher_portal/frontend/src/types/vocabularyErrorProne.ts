export interface VocabularyCoverage {
  stateCoverageStart: string | null
  answerCoverageStart: string | null
  knownStateLogCount: number
  unknownStateLogCount: number
  historyInsufficient: boolean
}
export interface VocabularyDirection { attempts: number; errors: number; correctRate: number | null }
export interface VocabularyErrorProneItem extends VocabularyCoverage {
  wordKey: string; meaningKey: string; word: string; meaning: string
  snapshotIncomplete: boolean
  attemptCount: number; errorCount: number; errorRate: number | null
  englishToChinese: VocabularyDirection; chineseToEnglish: VocabularyDirection; fillLetters: VocabularyDirection
  partOfSpeechChoice?: VocabularyDirection
  formChoice?: VocabularyDirection
  relationChoice?: VocabularyDirection
  formFill?: VocabularyDirection
  lastAnsweredAt: string | null
  recordedForgetCount: number; forgetCount: number | null
  reasons: ('high-error-rate' | 'recorded-forgetting')[]
}
export interface VocabularyErrorProne extends VocabularyCoverage {
  studentId: string; requestNow: string; windowStart: string; windowEnd: string
  page: number; size: number; total: number
  thresholds: { windowDays: number; minimumAttempts: number; errorRateThreshold: number; minimumForgetCount: number }
  items: VocabularyErrorProneItem[]
}
