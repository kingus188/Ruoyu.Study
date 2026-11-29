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
  worksheetOutcome?: 'incorrect' | 'unknown' | 'correct'
}
