export interface Student {
  id: string
  name: string
  grade?: string
  gradeName?: string
  school?: string
  isDefault: boolean
}

export interface TeacherUserInfo {
  id?: string
  userId?: string
  phone: string
  username?: string
  subjects?: number[]
  subjectsName?: string[]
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
  userInfo: TeacherUserInfo
  isTeacher: boolean
  students: Student[]
  hasStudent: boolean
}

export interface JwtPayload {
  exp?: number
  [key: string]: unknown
}

export interface RecordItem {
  id: string
  recordType?: string
  type?: string
  status: string
  taskType?: string
  thumbnailUrl?: string
  imageUrl?: string
  imageCount: number
  subject?: string | number
  subjectName?: string
  grade?: string | number
  gradeName?: string
  comments?: string
  description?: string
  knowledgePoint?: string
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  errorType?: string | number
  errorTypeName?: string
  createdAt: string
  [key: string]: unknown
}

export interface PendingReviewUpload {
  sourceUploadId: string
  studentId: string
  subject: number
  subjectName: string
  grade: number
  gradeName: string
  pendingCount: number
  totalCount: number
  earliestCreatedAt: string
}

export interface SourceRegion {
  sourceImagePath: string
  boundingBox?: {
    x1: number
    y1: number
    x2: number
    y2: number
  }
}

export interface MistakeItemReview {
  id: string
  studentId: string
  subject: number
  subjectName: string
  grade: number
  gradeName: string
  sourceUploadId: string
  sourceRegions: SourceRegion[]
  reviewStatus: number
  reviewStatusName: string
  reviewerId: string
  reviewedAt: string
  reviewComment: string
  type: number
  errorTypeName: string
  createdAt: string
}

export interface PendingRecordItem {
  id: string
  studentId: string
  status: number
  statusName: string
  classification: number
  imagePaths: string[]
  thumbnailUrls: string[]
  imageUrls: string[]
  imageCount: number
  comments: string
  createdAt: string
  updatedAt: string
}

export const SUBJECT_OPTIONS = [
  { value: 1, label: '语文' },
  { value: 2, label: '数学' },
  { value: 3, label: '英语' },
  { value: 4, label: '物理' },
  { value: 5, label: '化学' },
  { value: 6, label: '生物' },
  { value: 7, label: '历史' },
  { value: 8, label: '地理' },
  { value: 9, label: '政治' },
] as const

export const GRADE_OPTIONS = [
  { value: 1, label: '一年级' },
  { value: 2, label: '二年级' },
  { value: 3, label: '三年级' },
  { value: 4, label: '四年级' },
  { value: 5, label: '五年级' },
  { value: 6, label: '六年级' },
  { value: 7, label: '初一' },
  { value: 8, label: '初二' },
  { value: 9, label: '初三' },
  { value: 10, label: '高一' },
  { value: 11, label: '高二' },
  { value: 12, label: '高三' },
] as const
