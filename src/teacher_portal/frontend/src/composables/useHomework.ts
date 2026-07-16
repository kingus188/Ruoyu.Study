import { useAuth } from '@/composables/useAuth'

// ===== Types =====

export type TaskType = 'normal' | 'periodic'
export type PeriodMode = 'consecutive_days' | 'window_grace'
export type ScoringModel = 'completion_rate' | 'daily_avg' | 'manual'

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
  periodMode: PeriodMode
  periodDays: number
  windowDays: number
  startDate: string
  scoringModel: ScoringModel
}

export interface StudentProgress {
  studentId: string
  studentName: string
  actualDays: number
  requiredDays: number
  completionRate: number
  finalScore: number
  status: string
  lastSubmittedOn: string | null
}

export interface HomeworkListItem {
  id: string
  studentId: string
  teacherId?: string | null
  subject: number
  title?: string | null
  status: number
  deadline?: string | null
  createdAt: string
  updatedAt?: string | null
  homeworkType: string
  detail?: {
    imagePaths: string[]
    comments?: string
  } | null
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
  HOMEWORK_INVALID_WINDOW_DAYS: '窗口天数必须 >= 要求天数',
  HOMEWORK_NOT_PERIODIC: '作业类型不是打卡任务',
  HOMEWORK_INVALID_DATE: '日期格式错误',
  HOMEWORK_NOT_OWNER: '无权操作此作业',
  HOMEWORK_FORBIDDEN: '无权执行此操作',
  HOMEWORK_NOT_FOUND: '作业不存在',
  HOMEWORK_DETAIL_NOT_FOUND: '作业详情不存在',
  HOMEWORK_ALREADY_REVIEWED: '作业已批阅，不能重复提交',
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
        periodMode: payload.periodMode,
        periodDays: payload.periodDays,
        windowDays: payload.windowDays,
        startDate: payload.startDate,
        scoringModel: payload.scoringModel,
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
        finalScore: (item.finalScore ?? item.final_score) as number,
        status: item.status as string,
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
   * 查询作业列表（教师视角，不按 studentId 过滤，可选 subject/status 过滤）
   * GET /api/homework?subject=&status=&page=&size=
   * 响应信封: { success, data: { items, pageMeta: { page, size, totalCount, totalPages } } }
   */
  const fetchHomeworkList = async (params: {
    subject?: number
    status?: number
    page?: number
    size?: number
  }): Promise<HomeworkListResult> => {
    const query = new URLSearchParams()
    if (params.subject !== undefined && params.subject > 0) query.set('subject', String(params.subject))
    if (params.status && params.status > 0) query.set('status', String(params.status))
    query.set('page', String(params.page ?? 1))
    query.set('size', String(params.size ?? 20))

    const response = await apiFetch(`/api/homework?${query.toString()}`)
    const result = await response.json()

    if (response.ok && result.success) {
      return {
        success: true,
        items: result.data?.items ?? [],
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

  return {
    createNormalHomework,
    createPeriodicTask,
    getStudentsProgress,
    fetchHomeworkList,
  }
}
