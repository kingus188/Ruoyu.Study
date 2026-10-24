import { useAuth } from '@/composables/useAuth'

// ===== Types =====

/**
 * 指派结果（逐学生）：created 新建计划（或续做本教师中断的指派）并布置作业；
 * hasActivePlan 学生已有进行中计划，未指派也未改动；alreadyAssigned 计划已有作业行；failed 可重试。
 */
export type VocabAssignStatus = 'created' | 'hasActivePlan' | 'alreadyAssigned' | 'failed'

/** 计划范围中的一本书：有序单元，null 或空数组 = 整本书。 */
export interface VocabPlanSegment {
  bookId: string
  unitIds?: string[] | null
}

/** Student 服务返回的词汇学习计划（教师视角只读快照）；bookId / unitIds 是第一本书的兼容字段。 */
export interface VocabPlan {
  id: string
  studentId: string
  bookId: string
  unitIds?: string[] | null
  /** 有序书段列表（ADR-0019「持续计划」）；旧响应没有时按 bookId / unitIds 视为一本书。 */
  segments?: VocabPlanSegment[] | null
  dailyNewWords: number
  controller: 'Student' | 'Teacher'
  controllerTeacherId?: string | null
  status: 'Active' | 'Completed' | 'Ended'
  startDate?: string | null
  totalWords?: number
  version: number
  createdAt?: string
  updatedAt?: string
}

export interface VocabStudentPlanPair {
  active: VocabPlan | null
  latestFinished: VocabPlan | null
}

export interface VocabCatalogBook {
  id: string
  bookName: string
  [key: string]: unknown
}

export interface VocabCatalogUnit {
  id: string
  number: number
  title: string | null
  wordCount: number
  meaningCount: number
}

/** 计划的有序书段；兼容只有 bookId / unitIds 的旧响应。 */
export function planSegments(plan: VocabPlan): VocabPlanSegment[] {
  return plan.segments?.length ? plan.segments : [{ bookId: plan.bookId, unitIds: plan.unitIds ?? null }]
}

/**
 * 计划状态文案：计划不会因新词学完而结束，进行中且当前范围新词已学完时显示“新词已学完 · 复习中”；
 * 只有历史 Completed 计划显示“已完成”。
 */
export function vocabPlanStatusLabel(status: string | undefined, learningProgress?: number | null): string {
  if (status === 'Active') return learningProgress != null && learningProgress >= 1 ? '新词已学完 · 复习中' : '进行中'
  return status ? ({ Completed: '已完成', Ended: '已结束' } as Record<string, string>)[status] ?? '' : ''
}

export function getVocabUnitDisplayName(unit: VocabCatalogUnit): string {
  return unit.title?.trim() || `第${unit.number}单元`
}

export interface VocabAssignResultItem {
  studentId: string
  studentName: string
  status: VocabAssignStatus
  planId?: string
  homeworkId?: string
  errorCode?: string
  message?: string
  plan?: VocabPlan
}

export interface VocabAssignResult {
  success: boolean
  operationId?: string
  results: VocabAssignResultItem[]
  errorCode?: string
  message?: string
}

// VOCAB_* / 相关 HOMEWORK_* 错误码 → 中文提示（Teacher Portal BFF 语义）
const VOCAB_ERROR_MESSAGES: Record<string, string> = {
  VOCAB_FORBIDDEN: '无权执行该操作（需教师身份、英语学科与管辖学生）',
  VOCAB_INVALID_REQUEST: '请求格式无效',
  VOCAB_STUDENT_IDS_REQUIRED: '请选择学生',
  VOCAB_BOOK_ID_REQUIRED: '请选择词书',
  VOCAB_UNIT_IDS_INVALID: '单元选择无效',
  VOCAB_DAILY_NEW_WORDS_INVALID: '每日新词数量必须在 1 到 200 之间',
  VOCAB_VERSION_REQUIRED: '计划版本缺失，请刷新后重试',
  VOCAB_PLAN_IDS_REQUIRED: '缺少计划编号',
  VOCAB_PLAN_IDS_TOO_MANY: '计划编号数量超限',
  VOCAB_PLAN_NOT_FOUND: '词汇学习计划不存在',
  VOCAB_PLAN_VERSION_CONFLICT: '计划已被其他人修改，请刷新后重试',
  VOCAB_PLAN_NOT_ACTIVE: '计划已不在进行中，请刷新列表',
  VOCAB_PLAN_FORBIDDEN: '当前无权修改该计划',
  VOCAB_PLAN_ACTIVE_EXISTS: '该学生已有进行中的计划',
  VOCAB_PLAN_SCOPE_EMPTY: '所选范围没有可学的词，请调整词书或单元',
  VOCAB_PLAN_SCOPE_INVALID: '词书范围无效：至少一本书，同一本书只能出现一次',
  VOCAB_SERVICE_UNAVAILABLE: '词汇学习服务暂时不可用，请稍后重试',
  VOCAB_PLAN_INTERNAL: '词汇学习服务内部错误，请稍后重试',
  HOMEWORK_PLAN_ALREADY_ASSIGNED: '该计划已被布置',
  HOMEWORK_OPERATION_CONFLICT: '操作号冲突，请重新提交',
}

export function getVocabErrorMessage(errorCode: string | undefined, fallback: string): string {
  if (!errorCode) return fallback
  return VOCAB_ERROR_MESSAGES[errorCode] ?? fallback
}

interface VocabEnvelope<T> {
  success: boolean
  data?: T
  errorCode?: string
  message?: string
}

async function requestVocab<T>(
  path: string,
  init?: RequestInit
): Promise<{ ok: true; data: T } | { ok: false; errorCode?: string; message: string }> {
  const { apiFetch } = useAuth()
  const response = await apiFetch(path, init)
  let result: VocabEnvelope<T>
  try {
    result = await response.json()
  } catch {
    return { ok: false, message: '服务响应无法解析，请稍后重试' }
  }

  if (response.ok && result.success) {
    return { ok: true, data: result.data as T }
  }

  return {
    ok: false,
    errorCode: result.errorCode,
    message: getVocabErrorMessage(result.errorCode, result.message || '操作失败，请稍后重试'),
  }
}

// ===== API functions =====

export function useVocabulary() {
  /**
   * 查询一名学生的当前计划对（active / latestFinished）。
   * GET /api/admin/vocabulary/students/{studentId}/plan → BFF(5004) → Student:5005
   */
  const fetchStudentPlan = async (
    studentId: string,
    signal?: AbortSignal
  ): Promise<{ success: boolean; data?: VocabStudentPlanPair; errorCode?: string; message?: string }> => {
    const result = await requestVocab<VocabStudentPlanPair>(
      `/api/admin/vocabulary/students/${encodeURIComponent(studentId)}/plan`,
      signal ? { signal } : undefined
    )
    return result.ok
      ? { success: true, data: result.data ?? { active: null, latestFinished: null } }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /** 词书列表（Student 转发 Lexarbor 公共只读接口）。 */
  const fetchCatalogBooks = async (signal?: AbortSignal): Promise<{
    success: boolean
    data?: VocabCatalogBook[]
    errorCode?: string
    message?: string
  }> => {
    const result = await requestVocab<{ books: VocabCatalogBook[] }>('/api/admin/vocabulary/catalog/books', { signal })
    return result.ok
      ? { success: true, data: result.data?.books ?? [] }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /** 某本词书的单元列表。 */
  const fetchCatalogUnits = async (
    bookId: string, signal?: AbortSignal
  ): Promise<{ success: boolean; data?: VocabCatalogUnit[]; errorCode?: string; message?: string }> => {
    const result = await requestVocab<{ units: VocabCatalogUnit[] }>(
      `/api/admin/vocabulary/catalog/books/${encodeURIComponent(bookId)}/units`, { signal }
    )
    return result.ok
      ? { success: true, data: result.data?.units ?? [] }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /**
   * 指派背单词计划并布置打卡作业（BFF 编排，逐学生返回结果）。
   * POST /api/admin/vocabulary/assign
   * 只给没有进行中计划的学生新建计划；已有计划的学生返回 hasActivePlan，不接管、不改参数。
   * 失败后重试可携带同一 operationId：BFF 续做本教师中断的指派，Homework 侧按 operationId 重放。
   */
  const assignVocabularyPlans = async (payload: {
    studentIds: string[]
    bookId: string
    unitIds?: string[]
    dailyNewWords: number
    title?: string
    assignmentInstructions?: string
    operationId?: string
  }): Promise<VocabAssignResult> => {
    const body: Record<string, unknown> = {
      studentIds: payload.studentIds,
      bookId: payload.bookId,
      dailyNewWords: payload.dailyNewWords,
    }
    if (payload.unitIds !== undefined) body.unitIds = payload.unitIds
    if (payload.title !== undefined) body.title = payload.title
    if (payload.assignmentInstructions !== undefined) body.assignmentInstructions = payload.assignmentInstructions
    if (payload.operationId !== undefined) body.operationId = payload.operationId

    const result = await requestVocab<{ operationId: string; results: VocabAssignResultItem[] }>(
      '/api/admin/vocabulary/assign',
      { method: 'POST', body: JSON.stringify(body) }
    )

    if (result.ok) {
      return { success: true, operationId: result.data?.operationId, results: result.data?.results ?? [] }
    }
    return {
      success: false,
      results: [],
      errorCode: result.errorCode,
      message: getVocabErrorMessage(result.errorCode, result.message || '指派失败，请稍后重试'),
    }
  }

  /** 批量查询计划参数（卡片显示用，BFF 已按管辖学生过滤）。 */
  const fetchPlansByIds = async (
    planIds: string[], signal?: AbortSignal
  ): Promise<{ success: boolean; data?: VocabPlan[]; errorCode?: string; message?: string }> => {
    if (planIds.length === 0) return { success: true, data: [] }
    const result = await requestVocab<{ plans: VocabPlan[] }>('/api/admin/vocabulary/plans/batch-get', {
      method: 'POST',
      body: JSON.stringify({ planIds }), signal,
    })
    return result.ok
      ? { success: true, data: result.data?.plans ?? [] }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /**
   * 修改计划参数（透传 version，409 提示刷新）。segments 是完整的有序书单，与 bookId / unitIds 二选一；
   * 教师修改学生自建的计划后，计划转为该教师控制。
   */
  const updateVocabPlan = async (
    planId: string,
    payload: { version: number; bookId?: string; unitIds?: string[]; segments?: VocabPlanSegment[]; dailyNewWords?: number }
  ): Promise<{ success: boolean; data?: VocabPlan; errorCode?: string; message?: string }> => {
    const body: Record<string, unknown> = { version: payload.version }
    if (payload.segments !== undefined) body.segments = payload.segments
    if (payload.bookId !== undefined) body.bookId = payload.bookId
    if (payload.unitIds !== undefined) body.unitIds = payload.unitIds
    if (payload.dailyNewWords !== undefined) body.dailyNewWords = payload.dailyNewWords

    const result = await requestVocab<VocabPlan>(`/api/admin/vocabulary/plans/${planId}`, {
      method: 'PUT',
      body: JSON.stringify(body),
    })
    return result.ok
      ? { success: true, data: result.data }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /** 结束计划。 */
  const endVocabPlan = async (
    planId: string
  ): Promise<{ success: boolean; errorCode?: string; message?: string }> => {
    const result = await requestVocab<unknown>(`/api/admin/vocabulary/plans/${planId}/end`, { method: 'POST' })
    return result.ok
      ? { success: true }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  /** 撤销指派：删除作业行并把计划控制权还给学生。 */
  const revokeVocabAssignment = async (
    planId: string
  ): Promise<{ success: boolean; errorCode?: string; message?: string }> => {
    const result = await requestVocab<unknown>(`/api/admin/vocabulary/plans/${planId}/revoke`, { method: 'POST' })
    return result.ok
      ? { success: true }
      : { success: false, errorCode: result.errorCode, message: result.message }
  }

  return {
    fetchStudentPlan,
    fetchCatalogBooks,
    fetchCatalogUnits,
    assignVocabularyPlans,
    fetchPlansByIds,
    updateVocabPlan,
    endVocabPlan,
    revokeVocabAssignment,
  }
}
