import type { VocabularyPlanStats } from './vocabularyPlanStats'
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

export interface JwtPayload {
  exp?: number
  [key: string]: unknown
}

export interface RecordItem {
  vocabStats?: VocabularyPlanStats | null
  vocabStatsError?: string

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
  description?: string
  knowledgePoint?: string
  failReason?: string
  pdfUrl?: string
  title?: string
  imageUrls?: string[]
  thumbnailUrls?: string[]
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

// ===== Reanalyze Job (async AI re-analysis) =====

export type ReanalyzeJobStatus =
  | 'REANALYZE_JOB_STATUS_UNSPECIFIED'
  | 'REANALYZE_JOB_STATUS_PENDING'
  | 'REANALYZE_JOB_STATUS_RUNNING'
  | 'REANALYZE_JOB_STATUS_COMPLETED'
  | 'REANALYZE_JOB_STATUS_FAILED'

/**
 * Derived simplified status for UI consumption. Maps the 4 proto enums to a
 * single string the UI cares about: 'pending' / 'running' / 'done' / 'failed'.
 */
export type ReanalyzeJobUiStatus = 'pending' | 'running' | 'done' | 'failed'

export interface ReanalyzeJob {
  jobId: string
  itemId: string
  studentId: string
  status: ReanalyzeJobStatus | ReanalyzeJobUiStatus
  newRootCause?: string | null
  errorMessage?: string | null
  createdAt?: string
  startedAt?: string
  completedAt?: string
  vlDurationMs?: number | null
}

export interface StartReanalyzeJobResponse {
  success: boolean
  message?: string
  data?: { jobId: string }
}

export interface GetReanalyzeJobsResponse {
  success: boolean
  message?: string
  data?: ReanalyzeJob[]
}

export interface GetActiveReanalyzeJobsResponse {
  success: boolean
  message?: string
  data?: ReanalyzeJob[]
}

/** Map any status (proto enum string OR simplified UI string) to the UI 4-state. */
export function toReanalyzeUiStatus(status: string | undefined | null): ReanalyzeJobUiStatus {
  if (!status) return 'pending'
  const upper = status.toUpperCase()
  if (upper === 'PENDING' || upper === 'REANALYZE_JOB_STATUS_PENDING') return 'pending'
  if (upper === 'RUNNING' || upper === 'REANALYZE_JOB_STATUS_RUNNING') return 'running'
  if (upper === 'COMPLETED' || upper === 'REANALYZE_JOB_STATUS_COMPLETED') return 'done'
  if (upper === 'FAILED' || upper === 'REANALYZE_JOB_STATUS_FAILED') return 'failed'
  return 'pending'
}

