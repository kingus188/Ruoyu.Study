export interface Student {
  id: string
  name: string
  grade?: string
  gradeName?: string
  school?: string
  isDefault: boolean
}

export interface UserInfo {
  userId: string
  username: string
  authMethod?: string
  [key: string]: unknown
}

export type { LoginCredentials } from '@shared/types/auth'

export interface LoginResponse {
  studentLookupConfirmed?: boolean
  success: boolean
  message?: string
  accessToken: string | null
  refreshToken?: string | null
  userInfo: UserInfo | null
  students: Student[]
  hasStudent: boolean
}

export interface JwtPayload {
  exp?: number
  [key: string]: unknown
}

export type PendingAction = 'view-list' | 'upload' | null

export interface RecordItem {
  id: string
  recordType?: string
  type?: string
  status: string
  taskType?: string
  thumbnailUrl?: string
  imageUrl?: string
  imageCount: number
  subject?: string
  grade?: string
  gradeName?: string
  comments?: string
  returnReason?: string
  description?: string
  questionText?: string
  studentAnswer?: string
  evidence?: string
  explanation?: string
  referenceAnswer?: string
  automaticCollection?: boolean
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  createdAt: string
  [key: string]: unknown
}
