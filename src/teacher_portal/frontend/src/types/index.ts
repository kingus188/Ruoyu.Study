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
  createdAt: string
  assignedAt?: string | null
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

