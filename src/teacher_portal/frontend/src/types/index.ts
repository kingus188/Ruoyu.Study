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

export interface PendingReviewItem {
  id: string
  studentId: string
  subject: number
  subjectName: string
  grade: number
  gradeName: string
  sourceUploadId: string
  thumbnailUrl: string | null
  imageUrl: string | null
  imageCount: number
  type: number
  errorTypeName: string
  createdAt: string
}

export interface ReviewDetailData {
  id: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
  imageUrl?: string
  thumbnailUrl?: string
  subject?: number
  grade?: number
  rootCause?: string
  createdAt?: string
  [key: string]: unknown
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

