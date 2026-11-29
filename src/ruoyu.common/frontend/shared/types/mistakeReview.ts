export interface MistakeReviewContent {
  questionText?: string
  studentAnswer?: string
  referenceAnswer?: string
  evidence?: string
  explanation?: string
  description?: string
  rootCause?: string
  knowledgePoint?: string
  knowledgePoints?: string[]
  automaticCollection?: boolean
  worksheetOutcome?: 'incorrect' | 'unknown' | 'correct'
  conversationReview?: {
    analysis?: string
    attempts: { answer: string; outcome: string; evidence: string; retracted: boolean }[]
  }
}
