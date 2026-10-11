export type VocabularyPlanStats = { planId: string; missing: true } | {
  planId: string; missing: false; studentId: string; status: 'Active' | 'Completed' | 'Ended'
  totalWords: number; learnedWords: number; learningProgress: number
  checkInDays: number; elapsedDays: number; checkInRate: number; previouslyLearnedWords: number
}
