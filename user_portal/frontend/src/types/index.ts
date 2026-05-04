export interface Student {
  id: string
  name: string
  grade?: string
  gradeName?: string
  school?: string
  isDefault: boolean
}

export interface UserInfo {
  id: string
  phone: string
  [key: string]: unknown
}

export interface LoginCredentials {
  phone: string
  code: string
}

export interface LoginResponse {
  success: boolean
  message?: string
  accessToken: string
  refreshToken?: string
  userInfo: UserInfo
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
  description?: string
  knowledgePoint?: string
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  homeworkInfo?: {
    score: number
    teacherComment?: string
    correctedAt?: string
  }
  createdAt: string
  [key: string]: unknown
}
