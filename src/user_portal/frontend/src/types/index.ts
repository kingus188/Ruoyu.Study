import type { MistakeReviewContent } from '@shared/types/mistakeReview'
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
  isTeacher?: boolean
  studentPortalEnabled?: boolean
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

export interface RecordItem extends MistakeReviewContent {
  sourceExam?: { id: string; title: string | null } | null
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
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  fullscreenUrls?: string[]
  originalUrls?: string[]
  createdAt: string
  [key: string]: unknown
}
