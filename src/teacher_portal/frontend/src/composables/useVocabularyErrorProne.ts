import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { VocabularyErrorProne } from '@/types/vocabularyErrorProne'

/** Independent paged snapshots; cancellation plus generations reject late results. */
/** `student` overrides the page's current student, e.g. a roster drawer showing one student. */
export function useVocabularyErrorProne(student?: () => string | null | undefined, onDenied?: () => void) {
  const { apiFetch, isLoggedIn, selectedStudent, teacherSubjects } = useAuth()
  const snapshot = ref<VocabularyErrorProne | null>(null)
  const error = ref('')
  const loading = ref(false)
  const page = ref(1)
  const size = 20
  const studentId = computed(() => isLoggedIn.value && teacherSubjects.value.includes(3) ? (student?.() ?? selectedStudent.value?.id ?? null) : null)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false
  const reset = () => {
    controller?.abort()
    controller = null
    generation++
    snapshot.value = null
    error.value = ''
    loading.value = false
    page.value = 1
  }
  const load = async (requestedPage = page.value) => {
    const id = studentId.value
    if (!id || disposed || !Number.isInteger(requestedPage) || requestedPage < 1) return
    controller?.abort()
    const request = new AbortController()
    controller = request
    const epoch = ++generation
    page.value = requestedPage
    const current = () => !disposed && !request.signal.aborted && generation === epoch && studentId.value === id
    loading.value = true
    error.value = ''
    try {
      const response = await apiFetch(`/api/admin/vocabulary/students/${encodeURIComponent(id)}/error-prone?page=${requestedPage}&size=${size}`, { signal: request.signal })
      if (!current()) return
      if (response.status === 403 || response.status === 404) {
        snapshot.value = null
        error.value = response.status === 404 ? '学生不存在' : '无权查看该学生的易错词'
        onDenied?.()
        return
      }
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !body.data) {
        error.value = '易错词暂时不可用，请重试'
        return
      }
      const data = body.data as VocabularyErrorProne
      if (typeof data.studentId !== 'string' || data.studentId.toLowerCase() !== id.toLowerCase()
          || data.page !== requestedPage || data.size !== size || !Array.isArray(data.items)) throw new Error('Invalid error-prone owner or page.')
      snapshot.value = data
    } catch {
      if (current()) error.value = '易错词暂时不可用，请重试'
    } finally {
      if (current()) loading.value = false
    }
  }
  watch(studentId, () => { reset(); void load() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { snapshot, error, loading, page, load }
}
