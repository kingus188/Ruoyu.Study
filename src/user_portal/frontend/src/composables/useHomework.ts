import type { HomeworkAttachment } from '@shared/components/data/HomeworkAttachments.vue'
import { useAuth } from '@/composables/useAuth'

// ===== Types =====

/** 作业状态：0=全部 / 1=Pending / 2=Submitted / 3=Reviewed */
export type HomeworkStatus = 0 | 1 | 2 | 3

/** 作业类型：Normal 普通作业 / PeriodicCheckIn 打卡任务 */
export type HomeworkType = 'Normal' | 'PeriodicCheckIn'

/** 日历每日状态 */
export type CalendarDayStatus = 'absent' | 'submitted'
export type GradingType = 'Percentage' | 'Points' | 'CommentOnly'

export interface HomeworkDetailView {
  imagePaths: string[]
  assignmentInstructions?: string
  submissionComments?: string
  submittedAt?: string
  score?: number
  gradeValue?: number
  reviewComments?: string
  reviewedBy?: string
  reviewedAt?: string
  comments?: string
  /** 教师在原图上的当前批注，每张原图至多一份（ADR-0007） */
  annotations?: HomeworkAnnotation[]
}

export interface HomeworkAnnotation {
  id: string
  sourceImagePath: string
  documentJson: string
  updatedAt: string
}

export interface HomeworkView {
  attachments?: HomeworkAttachment[]
  id: string
  studentId: string
  teacherId?: string | null
  subject: number
  title?: string | null
  assignmentInstructions?: string | null
  gradingType?: GradingType | null
  maxScore?: number | null
  status: number
  deadline?: string | null
  createdAt: string
  assignedAt?: string | null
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
  statusCounts?: Record<number, number>
}

export interface CalendarDay {
  date: string
  status: CalendarDayStatus
  imageCount: number
  /** 当天已提交的图片路径；未打卡的日期为空数组 */
  imagePaths: string[]
}

export interface CalendarViewModel {
  requiredDays: number
  windowStart: string
  windowEnd: string
  submissions: CalendarDay[]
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
  HOMEWORK_NOT_PERIODIC: '作业类型不是打卡任务',
  HOMEWORK_OUT_OF_RANGE: '提交日期不在任务范围内',
  HOMEWORK_NOT_TODAY: '只能提交今天的打卡',
  HOMEWORK_INVALID_DATE: '日期格式错误',
  HOMEWORK_NOT_OWNER: '无权操作此作业',
  HOMEWORK_FORBIDDEN: '无权执行此操作',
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
  const { apiFetch, selectedStudent } = useAuth()

  /** 从 useAuth.selectedStudent 获取 studentId（JWT 无 student_id claim，一个账号可关联多名学生，BFF 仅透传不改写） */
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
    createdFrom: string
    createdBefore: string
  }, signal?: AbortSignal): Promise<HomeworkResult<HomeworkListData>> => {
    const studentId = getStudentId()
    const query = new URLSearchParams({ studentId })
    if (params.status && params.status > 0) query.set('status', String(params.status))
    if (params.subject !== undefined && params.subject > 0) query.set('subject', String(params.subject))
    if (params.page) query.set('page', String(params.page))
    if (params.size) query.set('size', String(params.size))
    query.set('createdFrom', params.createdFrom)
    query.set('createdBefore', params.createdBefore)

    const response = await apiFetch(`/api/homework?${query.toString()}`, { signal })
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
  const fetchHomeworkDetail = async (id: string, signal?: AbortSignal): Promise<HomeworkResult<HomeworkView>> => {
    const studentId = getStudentId()
    const response = await apiFetch(
      `/api/homework/${id}?studentId=${encodeURIComponent(studentId)}`,
      { signal }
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
   * Body: { studentId, partIds, comments }
   * 响应信封: { success, data: null }
   */
  const submitHomework = async (
    id: string,
    body: { partIds: string[]; comments?: string }
  ): Promise<HomeworkResult<null>> => {
    const studentId = getStudentId()
    const response = await apiFetch(`/api/homework/${id}/submit`, {
      method: 'POST',
      body: JSON.stringify({
        studentId,
        partIds: body.partIds,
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
   * 返回 { requiredDays, windowStart, windowEnd, submissions }
   */
  const fetchCalendar = async (id: string, signal?: AbortSignal): Promise<HomeworkResult<CalendarViewModel>> => {
    const studentId = getStudentId()
    const response = await apiFetch(
      `/api/student/homework/${id}/calendar?studentId=${encodeURIComponent(studentId)}`,
      { signal }
    )

    if (response.ok) {
      const result = await response.json()
      const rawDays = Array.isArray(result.submissions)
        ? result.submissions
        : Array.isArray(result)
          ? result
          : (result.data || [])
      const normalized: CalendarDay[] = rawDays.map((d: Record<string, unknown>) => {
        const rawPaths = d.imagePaths ?? d.image_paths
        return {
          date: d.date as string,
          status: (d.status as CalendarDayStatus) ?? 'absent',
          imageCount: (d.imageCount ?? d.image_count ?? 0) as number,
          imagePaths: Array.isArray(rawPaths) ? (rawPaths as string[]) : [],
        }
      })
      const viewModel: CalendarViewModel = {
        requiredDays: (result.requiredDays ?? result.required_days ?? normalized.length) as number,
        windowStart: (result.windowStart ?? result.window_start ?? '') as string,
        windowEnd: (result.windowEnd ?? result.window_end ?? '') as string,
        submissions: normalized,
      }
      return { success: true, data: viewModel }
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
   * Body: { studentId, subDate, partIds, timezoneOffsetMinutes }
   * 响应信封: { success, data: { submissionId } }
   * 注：只提交 upload-part 返回的 partIds，由 BFF 转正后写入 Homework；浏览器不声明图片路径
   */
  const dailySubmit = async (
    id: string,
    body: { date: string; partIds: string[]; timezoneOffsetMinutes: number }
  ): Promise<HomeworkResult<{ submissionId: string }>> => {
    const studentId = getStudentId()
    const response = await apiFetch(`/api/student/homework/${id}/daily-submit`, {
      method: 'POST',
      body: JSON.stringify({
        studentId,
        subDate: body.date,
        partIds: body.partIds,
        timezoneOffsetMinutes: body.timezoneOffsetMinutes,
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
