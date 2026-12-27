import type { InjectionKey, Ref, ComputedRef } from 'vue'
import { inject } from 'vue'

// 共享 Student 接口（最小集合，各 Portal 本地 Student 类型应 extends 此接口）
export interface SharedStudent {
  id: string
  name: string
  gradeName?: string
  grade?: string | number
  school?: string
  isDefault?: boolean
}

export interface StudentContext {
  // 统一学生 ID（三端均取 selectedStudent.value?.id）
  currentStudentId: ComputedRef<string | null>
  // 当前选中学生是否为 default（统一三端语义）
  currentStudentIsDefault: ComputedRef<boolean>
  // StudentSelector 需要的完整字段
  students: Ref<SharedStudent[]>
  selectedStudent: Ref<SharedStudent | null>
  defaultStudentId: Ref<string | null>
  showStudentSelector: Ref<boolean>
  closeStudentSelector: () => void
  selectStudent: (s: SharedStudent) => void
  setDefaultStudent: (id: string | null) => Promise<boolean>
}

export const STUDENT_CONTEXT_KEY: InjectionKey<StudentContext> = Symbol('StudentContext')

export function useStudentContext(): StudentContext {
  const ctx = inject(STUDENT_CONTEXT_KEY)
  if (!ctx) throw new Error('useStudentContext must be used within a component that provides StudentContext')
  return ctx
}

// A session refresh can replace the same account’s roster while the POST is pending.
export async function saveStudentDefault(
  studentId: string | null,
  students: Ref<SharedStudent[]>,
  defaultStudentId: Ref<string | null>,
  isCurrent: () => boolean,
  apiFetch: (url: string, options: RequestInit) => Promise<Response>,
) {
  if (!studentId) {
    defaultStudentId.value = null
    return true
  }
  if (!students.value.some(s => s.id === studentId)) return false
  const controller = new AbortController()
  const deadline = new Promise<false>(resolve => {
    controller.signal.addEventListener('abort', () => resolve(false), { once: true })
  })
  const timer = setTimeout(() => controller.abort(), 10_000)
  try {
    // Token renewal may be shared with other requests. Stop waiting for it
    // at the same deadline without cancelling the shared renewal.
    const request = apiFetch('/api/student/set-default', {
      method: 'POST',
      body: JSON.stringify({ studentId }),
      signal: controller.signal,
    }).then(async response => response.ok && (await response.json()).success === true)
    if (!await Promise.race([request, deadline])) return false
    const roster = students.value
    if (!isCurrent() || !roster.some(s => s.id === studentId)) return false
    defaultStudentId.value = studentId
    roster.forEach(s => { s.isDefault = s.id === studentId })
    return true
  } catch {
    return false
  } finally {
    clearTimeout(timer)
  }
}
