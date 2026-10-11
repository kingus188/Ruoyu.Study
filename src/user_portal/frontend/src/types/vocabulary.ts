export interface VocabularyBook {
  id: string
  bookName: string
  description?: string | null
  category?: string | null
  educationLevel?: string | null
  grade?: string | null
}
export interface VocabularyUnit {
  id: string
  number: number
  title?: string | null
  wordCount: number
  meaningCount: number
}
export interface VocabularyPlan {
  id: string
  studentId: string
  bookId: string
  unitIds: string[] | null
  dailyNewWords: number
  controller: 'Student' | 'Teacher'
  controllerTeacherId?: string | null
  status: 'Active' | 'Completed' | 'Ended'
  startDate: string
  totalWords: number
  version: number
  createdAt: string
  updatedAt: string
}
export interface VocabularyPlans { active: VocabularyPlan | null; latestFinished: VocabularyPlan | null }
