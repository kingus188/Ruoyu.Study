import { useAuth } from '@/composables/useAuth'

// ===== Types =====

/** 作业状态：0=全部 / 1=Pending / 2=Submitted / 3=Reviewed */
export type HomeworkStatus = 0 | 1 | 2 | 3

/** 作业类型：Normal 普通作业 / PeriodicCheckIn 打卡任务 */
export type HomeworkType = 'Normal' | 'PeriodicCheckIn'

/** 日历每日状态 */
export type CalendarDayStatus = 'absent' | 'submitted' | 'late' | 'reviewed'

export interface HomeworkDetailView {
  imagePaths: string[]
  comments?: string
}

export interface HomeworkView {
  id: string
  studentId: string
  teacherId?: string | null
  subject: number
  title?: string | null
  status: number
  deadline?: string | null
  createdAt: string
  updatedAt?: string | null
  homeworkType: HomeworkType
  detail: HomeworkDetailView | null
}

export interface PageMeta {
  page: number
  size: number
  totalCount: number
  totalPages: number
}

export interface HomeworkListData {
  items: HomeworkView[]
  pageMeta: PageMeta
}

export interface CalendarDay {
  date: string
  status: CalendarDayStatus
  imageCount: number
  score: number | null
  penalty: number
}

export interface HomeworkResult<T> {
  success: boolean
  data?: T
  errorCode?: string
  message?: string
}

// HOMEWORK_* 错误码 → 中文提示映射（参 06-CONVENTIONS §错误码 + 02-SPEC §2）
const ERROR_CODE_MESSAGES: Record<string, string> = {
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
  const { apiFetch, selectedStudent } = useAuth()

  /** 从 useAuth.selectedStudent 获取 studentId（JWT 无 student_id claim，家长可有多学生，BFF 仅透传不改写） */
  const getStudentId = (): string => {
    const id = selectedStudent.value?.id
    if (!id) throw new Error('未选择学生，无法查询作业')
    return id
  }

  /**
   * 1. 作业清单 GET /api/homework?studentId=&status=&subject=&page=&size=
   * 响应信封: { success, data: { items, pageMeta } }
   */
  const fetchHomeworkList = async (params: {
    status?: number
    subject?: number
    page?: number
    size?: number
  }): Promise<HomeworkResult<HomeworkListData>> => {
    const studentId = getStudentId()
    const query = new URLSearchParams({ studentId })
    if (params.status && params.status > 0) query.set('status', String(params.status))
    if (params.subject !== undefined && params.subject > 0) query.set('subject', String(params.subject))
    if (params.page) query.set('page', String(params.page))
    if (params.size) query.set('size', String(params.size))

    const response = await apiFetch(`/api/homework?${query.toString()}`)
    const result = await response.json()

    if (response.ok && result.success) {
      return { success: true, data: result.data as HomeworkListData }
    }
    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '获取作业列表失败'),
    }
  }

  /**
   * 2. 作业详情 GET /api/homework/{id}?studentId=
   * 响应信封: { success, data: HomeworkView }
   */
  const fetchHomeworkDetail = async (id: string): Promise<HomeworkResult<HomeworkView>> => {
    const studentId = getStudentId()
    const response = await apiFetch(
      `/api/homework/${id}?studentId=${encodeURIComponent(studentId)}`
    )
    const result = await response.json()

    if (response.ok && result.success) {
      return { success: true, data: result.data as HomeworkView }
    }
    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '获取作业详情失败'),
    }
  }

  /**
   * 3. 提交普通作业 POST /api/homework/{id}/submit
   * Body: { studentId, imagePaths, comments }
   * 响应信封: { success, data: null }
   */
  const submitHomework = async (
    id: string,
    body: { imagePaths: string[]; comments?: string }
  ): Promise<HomeworkResult<null>> => {
    const studentId = getStudentId()
    const response = await apiFetch(`/api/homework/${id}/submit`, {
      method: 'POST',
      body: JSON.stringify({
        studentId,
        imagePaths: body.imagePaths,
        comments: body.comments,
      }),
    })
    const result = await response.json()

    if (response.ok && result.success) {
      return { success: true, data: null }
    }
    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '提交作业失败'),
    }
  }

  /**
   * 4. 打卡日历 GET /api/student/homework/{id}/calendar?studentId=
   * 返回裸数组（无信封）：CalendarDay[]
   */
  const fetchCalendar = async (id: string): Promise<HomeworkResult<CalendarDay[]>> => {
    const studentId = getStudentId()
    const response = await apiFetch(
      `/api/student/homework/${id}/calendar?studentId=${encodeURIComponent(studentId)}`
    )

    if (response.ok) {
      const result = await response.json()
      // 裸数组响应（无信封），兼容数组或 { data: [...] } 两种格式
      const rawDays = Array.isArray(result) ? result : (result.data || [])
      const normalized: CalendarDay[] = rawDays.map((d: Record<string, unknown>) => ({
        date: d.date as string,
        status: (d.status as CalendarDayStatus) ?? 'absent',
        imageCount: (d.imageCount ?? d.image_count ?? 0) as number,
        score: (d.score ?? null) as number | null,
        penalty: (d.penalty ?? 0) as number,
      }))
      return { success: true, data: normalized }
    }

    const errorResult = await response.json().catch(() => ({}))
    return {
      success: false,
      errorCode: errorResult.errorCode,
      message: getHomeworkErrorMessage(errorResult.errorCode, errorResult.message || '获取打卡日历失败'),
    }
  }

  /**
   * 5. 每日打卡签到 POST /api/student/homework/{id}/daily-submit
   * Body: { studentId, subDate, imagePaths }
   * 响应信封: { success, data: { submissionId } }
   * 注：后端 DTO 用 SubDate（非 date），且无 comments 字段
   */
  const dailySubmit = async (
    id: string,
    body: { date: string; imagePaths: string[]; comments?: string }
  ): Promise<HomeworkResult<{ submissionId: string }>> => {
    const studentId = getStudentId()
    const response = await apiFetch(`/api/student/homework/${id}/daily-submit`, {
      method: 'POST',
      body: JSON.stringify({
        studentId,
        subDate: body.date,
        imagePaths: body.imagePaths,
        // 后端 DailySubmitRequest 无 comments 字段，此处不传
      }),
    })
    const result = await response.json()

    if (response.ok && result.success) {
      return { success: true, data: result.data }
    }
    return {
      success: false,
      errorCode: result.errorCode,
      message: getHomeworkErrorMessage(result.errorCode, result.message || '打卡签到失败'),
    }
  }

  return {
    fetchHomeworkList,
    fetchHomeworkDetail,
    submitHomework,
    fetchCalendar,
    dailySubmit,
  }
}
