import type { MistakeReviewContent } from '@shared/types/mistakeReview'
export interface Student {
  id: string
  name: string
  grade?: string
  gradeName?: string
  school?: string
  isDefault: boolean
}

export interface TeacherUserInfo {
  userId: string
  phone: string
  displayName?: string | null
  username?: string
  authMethod?: string
  roles?: string[]
  hasSubjects?: boolean
  subjects?: number[]
  subjectsName?: string
  [key: string]: unknown
}

export type { LoginCredentials } from '@shared/types/auth'

export interface LoginResponse {
  success: boolean
  message?: string
  accessToken: string | null
  refreshToken?: string | null
  userInfo: TeacherUserInfo | null
  isTeacher: boolean
  students: Student[]
  hasStudent: boolean
}

export interface RecordItem extends MistakeReviewContent {

  id: string
  recordType?: string
  type?: string
  // status 仅 pending/mistake 卡片由后端可靠返回；
  // PeriodicCheckIn 批次无稳定批次状态，禁止伪造（如 status: "0"），允许 null/undefined。
  status?: string | null
  taskType?: string
  deadline?: string | null
  thumbnailUrl?: string
  imageUrl?: string
  imageCount: number
  subject?: string | number
  subjectName?: string
  grade?: string | number
  gradeName?: string
  comments?: string
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  fullscreenUrls?: string[]
  originalUrls?: string[]
  createdAt: string
  assignedAt?: string | null
  [key: string]: unknown
}
