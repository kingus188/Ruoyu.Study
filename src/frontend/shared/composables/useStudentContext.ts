import type { InjectionKey, Ref, ComputedRef } from 'vue'
import { inject } from 'vue'

// 共享 Student 接口（最小集合，各 Portal 本地 Student 类型应 extends 此接口）
export interface SharedStudent {
  id: string
  name: string
  isDefault?: boolean
}

export interface StudentContext {
  // 统一学生 ID（user/teacher 取 selectedStudent.value?.id，assistant 取 targetStudentId.value）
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
  setDefaultStudent: (id: string | null) => Promise<void>
}

export const STUDENT_CONTEXT_KEY: InjectionKey<StudentContext> = Symbol('StudentContext')

export function useStudentContext(): StudentContext {
  const ctx = inject(STUDENT_CONTEXT_KEY)
  if (!ctx) throw new Error('useStudentContext must be used within a component that provides StudentContext')
  return ctx
}
