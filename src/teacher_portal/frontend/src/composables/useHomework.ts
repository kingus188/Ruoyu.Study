import { useAuth } from '@/composables/useAuth'

// ===== Types =====

export type TaskType = 'normal' | 'periodic'

export interface NormalHomeworkPayload {
  studentId: string
  subject: number
  title: string
  deadline?: string
  imagePaths?: string[]
  comments?: string
}

export interface PeriodicTaskPayload {
  studentIds: string[]
  subject: number
  title: string
  periodDays: number
  startDate: string
}

export interface StudentProgress {
  studentId: string
  studentName: string
  actualDays: number
  requiredDays: number
  completionRate: number
  lastSubmittedOn: string | null
}

/** 打卡日历每日状态 */
export type CalendarDayStatus = 'absent' | 'submitted'

export interface CalendarDay {
  date: string
  status: CalendarDayStatus
  imageCount: number
  /** 当天已提交的图片 OSS 路径；未打卡的日期为空数组 */
  imagePaths: string[]
}

export interface CalendarViewModel {
  requiredDays: number
  windowStart: string
  windowEnd: string
  submissions: CalendarDay[]
}

export interface HomeworkListItem {
  id: string
  batchId?: string
  studentId: string
  teacherId?: string | null
  subject: number
  title?: string | null
  // status 仅 Normal 作业由后端可靠返回；PeriodicCheckIn 批次无稳定批次状态，禁止伪造（如 status: 0）。
  // 允许 null/undefined 表示"无可靠批次状态"，前端不应展示。
  status?: number | null
  startDate?: string
  periodDays?: number
  studentCount?: number
  deadline?: string | null
  createdAt: string
  updatedAt?: string | null
  homeworkType: string
  detail?: {
    imagePaths: string[]
    assignmentInstructions?: string
    submissionComments?: string
    submittedAt?: string
    score?: number
    reviewComments?: string
    reviewedAt?: string
    comments?: string
    annotations?: HomeworkAnnotation[]
  } | null
}

export interface HomeworkAnnotationRevision {
  id: string
  revisionNumber: number
  baseRevisionId?: string | null
  documentJson: string
  renderedImagePath: string
  changeKind: string
  createdAt: string
}

export interface HomeworkAnnotation {
  id: string
  sourceImagePath: string
  currentRevisionId?: string | null
  currentRevisionNumber: number
  currentRenderedImagePath?: string | null
  currentDocumentJson?: string | null
  revisions: HomeworkAnnotationRevision[]
}

export interface HomeworkListResult {
  success: boolean
  items?: HomeworkListItem[]
  totalCount?: number
  totalPages?: number
  errorCode?: string
  message?: string
}

export interface HomeworkErrorCodeMap {
  [key: string]: string
}

// HOMEWORK_* 错误码 → 中文提示映射（参 06-CONVENTIONS §错误码 + 02-SPEC §3）
const ERROR_CODE_MESSAGES: HomeworkErrorCodeMap = {
  HOMEWORK_STUDENT_IDS_REQUIRED: '请选择学生',
  HOMEWORK_INVALID_SUBJECT: '学科值无效',
  HOMEWORK_IMAGE_OR_COMMENT_REQUIRED: '图片和备注不能同时为空',
  HOMEWORK_INVALID_PERIOD_DAYS: '天数必须 >= 1',
  HOMEWORK_NOT_PERIODIC: '作业类型不是打卡任务',
  HOMEWORK_INVALID_DATE: '日期格式错误',
  HOMEWORK_NOT_OWNER: '无权操作此作业',
  HOMEWORK_FORBIDDEN: '无权执行此操作',
  HOMEWORK_TASK_NOT_OWNED: '该任务不属于当前教师',
  HOMEWORK_NOT_FOUND: '作业不存在',
  HOMEWORK_DETAIL_NOT_FOUND: '作业详情不存在',
  HOMEWORK_VALIDATION_ERROR: '参数校验失败',
  HOMEWORK_INTERNAL: '服务器内部错误，请稍后重试',
}

export function getHomeworkErrorMessage(errorCode: string | undefined, fallback: string): string {
  if (!errorCode) return fallback
  return ERROR_CODE_MESSAGES[errorCode] ?? fallback
}

// ===== API functions =====

export function useHomework() {
  const { apiFetch } = useAuth()

  /**
   * 创建通用作业（Normal）
   * POST /api/homework → BFF(5004) → homework:5009
   * 响应信封: { success: true, data: { homework_id } }
   */
  const createNormalHomework = async (payload: NormalHomeworkPayload): Promise<{ success: boolean; homeworkId?: string; errorCode?: string; message?: string }> => {
    const response = await apiFetch('/api/homework', {
      method: 'POST',
      body: JSON.stringify({
        studentId: payload.studentId,
        subject: payload.subject,
        title: payload.title,
        deadline: payload.deadline,
        imagePaths: payload.imagePaths,
        comments: payload.comments,
      }),
    })

    const result = await response.json()

    if (response.ok && result.success) {
      // HomeworkHttpResponse.Ok uses anonymous type { homework_id = ... } → serialized as homework_id
      return { success: true, homeworkId: result.data?.homework_id ?? result.data?.homeworkId }
    }

    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '创建作业失败'),
    }
  }

  /**
   * 创建周期性打卡任务（PeriodicCheckIn）
   * POST /api/admin/homework/periodic → BFF(5004) → homework:5009
   * 注意：此端点成功响应不使用统一信封，直接返回 { homework_ids: [...] }
   * 错误响应才有 { success: false, errorCode, message } 格式
   */
  const createPeriodicTask = async (payload: PeriodicTaskPayload): Promise<{ success: boolean; homeworkIds?: string[]; errorCode?: string; message?: string }> => {
    const response = await apiFetch('/api/admin/homework/periodic', {
      method: 'POST',
      body: JSON.stringify({
        studentIds: payload.studentIds,
        subject: payload.subject,
        title: payload.title,
        periodDays: payload.periodDays,
        startDate: payload.startDate,
      }),
    })

    const result = await response.json()

    if (response.ok) {
      // 成功响应：{ homework_ids: [...] }（无 success 信封，字段名为 snake_case）
      const ids: string[] = result.homework_ids ?? result.homeworkIds ?? []
      return { success: true, homeworkIds: ids }
    }

    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '创建打卡任务失败'),
    }
  }

  /**
   * 查询打卡任务全部学生进度
   * GET /api/admin/homework/{id}/students-progress → BFF(5004) → homework:5009
   * 成功响应直接返回数组（无信封），错误响应有信封
   */
  const getStudentsProgress = async (homeworkId: string): Promise<{ success: boolean; data?: StudentProgress[]; errorCode?: string; message?: string }> => {
    const response = await apiFetch(`/api/admin/homework/${homeworkId}/students-progress`)

    const result = await response.json()

    if (response.ok) {
      // 成功响应可能是数组或带信封的对象，兼容两种格式
      const data = Array.isArray(result) ? result : (result.data || [])
      // 将 snake_case 字段映射为 camelCase（后端返回 snake_case）
      const normalized: StudentProgress[] = data.map((item: Record<string, unknown>) => ({
        studentId: (item.studentId ?? item.student_id) as string,
        studentName: (item.studentName ?? item.student_name) as string,
        actualDays: (item.actualDays ?? item.actual_days) as number,
        requiredDays: (item.requiredDays ?? item.required_days) as number,
        completionRate: (item.completionRate ?? item.completion_rate) as number,
        lastSubmittedOn: (item.lastSubmittedOn ?? item.last_submitted_on ?? null) as string | null,
      }))
      return { success: true, data: normalized }
    }

    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '获取进度失败'),
    }
  }

  /**
   * 查询当前教师的打卡任务批次列表（教师视角，按 teacherId 过滤，BFF 注入 teacherId）。
   * GET /api/admin/homework/teacher/periodic-tasks?subject=&page=&size=
   * 响应信封: { success, data: { items: PeriodicBatchSummary[], pageMeta: { page, size, totalCount, totalPages } } }
   *
   * 一个批次 = 一次教师指派请求（一个 BatchId），而不是"一名学生 = 一个列表项"。
   * 每个批次摘要包含：batchId、representativeHomeworkId、title、subject、startDate、
   * periodDays、createdAt、studentCount、homeworkType。
   *
   * 注意：教师列表不再使用 /api/homework（该接口按 studentId 过滤，教师不传 studentId 会导致刷新后为空）。
   * 本接口由 BFF 从 JWT claims 注入 teacherId，前端不传。
   */
  const fetchTeacherPeriodicTasks = async (params: {
    subject?: number
    page?: number
    size?: number
  }): Promise<HomeworkListResult> => {
    const query = new URLSearchParams()
    if (params.subject !== undefined && params.subject > 0) query.set('subject', String(params.subject))
    query.set('page', String(params.page ?? 1))
    query.set('size', String(params.size ?? 20))

    const response = await apiFetch(`/api/admin/homework/teacher/periodic-tasks?${query.toString()}`)
    const result = await response.json()

    if (response.ok && result.success) {
      // 后端返回 items 为批次摘要列表，直接映射为 HomeworkListItem。
      // 注意：PeriodicCheckIn 批次无稳定批次状态，不伪造 status（如 status: 0），
      // 前端应允许 status 缺失，不得展示无意义的"0"状态。
      const batches: Record<string, unknown>[] = result.data?.items ?? []
      const items: HomeworkListItem[] = batches.map((b) => ({
        id: (b.representativeHomeworkId ?? b.batchId ?? '') as string,
        batchId: (b.batchId as string) || undefined,
        studentId: '',
        subject: (b.subject as number) ?? 0,
        title: (b.title as string) ?? '',
        status: null,
        startDate: (b.startDate as string) || undefined,
        periodDays: (b.periodDays as number) || 0,
        studentCount: (b.studentCount as number) ?? 0,
        createdAt: (b.createdAt as string) ?? '',
        homeworkType: (b.homeworkType as string) || 'PeriodicCheckIn',
        detail: null,
      }))
      return {
        success: true,
        items,
        totalCount: result.data?.pageMeta?.totalCount ?? 0,
        totalPages: result.data?.pageMeta?.totalPages ?? 0,
      }
    }
    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '获取作业列表失败'),
    }
  }

  const fetchTeacherTasks = async (params: {
    subject?: number
    status?: number
    page?: number
    size?: number
  }): Promise<HomeworkListResult> => {
    const query = new URLSearchParams()
    if (params.subject !== undefined && params.subject > 0) query.set('subject', String(params.subject))
    if (params.status !== undefined && params.status > 0) query.set('status', String(params.status))
    query.set('page', String(params.page ?? 1))
    query.set('size', String(params.size ?? 20))
    const response = await apiFetch(`/api/homework?${query.toString()}`)
    const result = await response.json()
    if (response.ok && result.success) {
      return {
        success: true,
        items: (result.data?.items ?? []) as HomeworkListItem[],
        totalCount: result.data?.pageMeta?.totalCount ?? 0,
        totalPages: result.data?.pageMeta?.totalPages ?? 0,
      }
    }
    return { success: false, errorCode: result.errorCode, message: result.message || '获取作业列表失败' }
  }

  const fetchHomeworkDetail = async (id: string) => {
    const response = await apiFetch(`/api/homework/${id}`)
    const result = await response.json()
    return response.ok && result.success
      ? { success: true, data: result.data as HomeworkListItem }
      : { success: false, errorCode: result.errorCode, message: result.message || '获取作业详情失败' }
  }

  const reviewHomework = async (id: string, score: number, reviewComments?: string) => {
    const response = await apiFetch(`/api/homework/${id}/review`, {
      method: 'POST',
      body: JSON.stringify({ score, reviewComments }),
    })
    const result = await response.json()
    return response.ok && result.success
      ? { success: true }
      : { success: false, errorCode: result.errorCode, message: result.message || '批阅失败' }
  }

  const saveHomeworkAnnotation = async (
    id: string,
    sourceImagePath: string,
    documentJson: string,
    baseRevisionNumber: number,
    image: Blob,
    changeKind = 'save'
  ) => {
    const body = new FormData()
    body.append('file', image, 'review.jpg')
    body.append('sourceImagePath', sourceImagePath)
    body.append('documentJson', documentJson)
    body.append('baseRevisionNumber', String(baseRevisionNumber))
    body.append('changeKind', changeKind)
    const response = await apiFetch(`/api/homework/${id}/annotations`, { method: 'POST', body })
    const result = await response.json()
    return response.ok && result.success
      ? { success: true, data: result.data as HomeworkAnnotationRevision }
      : { success: false, errorCode: result.errorCode, message: result.message || '保存批注失败' }
  }

  const fetchHomeworkAnnotationRevision = async (
    id: string,
    annotationId: string,
    revisionId: string
  ) => {
    const response = await apiFetch(`/api/homework/${id}/annotations/${annotationId}/revisions/${revisionId}`)
    const result = await response.json()
    return response.ok && result.success
      ? { success: true, data: result.data as HomeworkAnnotationRevision }
      : { success: false, errorCode: result.errorCode, message: result.message || '获取批注版本失败' }
  }

  const rollbackHomeworkAnnotation = async (
    id: string,
    annotationId: string,
    targetRevisionId: string,
    baseRevisionNumber: number
  ) => {
    const response = await apiFetch(`/api/homework/${id}/annotations/${annotationId}/rollback`, {
      method: 'POST',
      body: JSON.stringify({ targetRevisionId, baseRevisionNumber }),
    })
    const result = await response.json()
    return response.ok && result.success
      ? { success: true, data: result.data as HomeworkAnnotationRevision }
      : { success: false, errorCode: result.errorCode, message: result.message || '回退批注失败' }
  }

  /**
   * 查询某个学生在打卡任务中的日历（含每日提交的图片路径），供教师查看打卡照片。
   * GET /api/admin/homework/{id}/student-calendar?studentId= → BFF(5004) → homework:5009
   *
   * homeworkId 传批次的 representativeHomeworkId 即可，服务端按批次定位该学生自己那行作业。
   * teacherId 由 BFF 从 JWT claims 注入，前端不传。
   * 成功响应直接返回日历对象（无信封），错误响应有信封。
   */
  const fetchStudentCalendar = async (
    homeworkId: string,
    studentId: string
  ): Promise<{ success: boolean; data?: CalendarViewModel; errorCode?: string; message?: string }> => {
    const response = await apiFetch(
      `/api/admin/homework/${homeworkId}/student-calendar?studentId=${encodeURIComponent(studentId)}`
    )
    const result = await response.json()

    if (response.ok) {
      const rawDays: Record<string, unknown>[] = Array.isArray(result.submissions)
        ? result.submissions
        : Array.isArray(result)
          ? result
          : (result.data?.submissions ?? [])
      const submissions: CalendarDay[] = rawDays.map((d) => {
        const rawPaths = d.imagePaths ?? d.image_paths
        return {
          date: d.date as string,
          status: (d.status as CalendarDayStatus) ?? 'absent',
          imageCount: (d.imageCount ?? d.image_count ?? 0) as number,
          imagePaths: Array.isArray(rawPaths) ? (rawPaths as string[]) : [],
        }
      })
      return {
        success: true,
        data: {
          requiredDays: (result.requiredDays ?? result.required_days ?? submissions.length) as number,
          windowStart: (result.windowStart ?? result.window_start ?? '') as string,
          windowEnd: (result.windowEnd ?? result.window_end ?? '') as string,
          submissions,
        },
      }
    }

    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '获取打卡日历失败'),
    }
  }

  return {
    createNormalHomework,
    createPeriodicTask,
    getStudentsProgress,
    fetchTeacherPeriodicTasks,
    fetchTeacherTasks,
    fetchHomeworkDetail,
    reviewHomework,
    saveHomeworkAnnotation,
    fetchHomeworkAnnotationRevision,
    rollbackHomeworkAnnotation,
    fetchStudentCalendar,
  }
}
