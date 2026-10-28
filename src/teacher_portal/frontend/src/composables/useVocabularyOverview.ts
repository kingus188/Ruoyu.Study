import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { VocabularyOverview } from '@/types/vocabularyOverview'

/** Generations reject even responses from transports that ignore abort. */
export function useVocabularyOverview() {
  const { apiFetch, isLoggedIn, selectedStudent, teacherSubjects } = useAuth()
  const overview = ref<VocabularyOverview | null>(null)
  const overviewError = ref('')
  const overviewLoading = ref(false)
  const hasEnglish = computed(() => teacherSubjects.value.includes(3))
  const studentId = computed(() => isLoggedIn.value && hasEnglish.value ? selectedStudent.value?.id ?? null : null)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false

  const reset = () => {
    generation++
    controller?.abort()
    overview.value = null
    overviewError.value = ''
    overviewLoading.value = false
  }
  const loadOverview = async () => {
    const id = studentId.value
    if (!id || disposed) return
    controller?.abort()
    const request = new AbortController()
    controller = request
    const epoch = ++generation
    const current = () => !disposed && !request.signal.aborted && studentId.value === id && generation === epoch
    overviewLoading.value = true
    overviewError.value = ''
    try {
      const response = await apiFetch(`/api/admin/vocabulary/students/${encodeURIComponent(id)}/overview?tzOffsetMinutes=480`, { signal: request.signal })
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !body.data) {
        if (response.status === 403 || response.status === 404) overview.value = null
        overviewError.value = response.status === 404 ? '学生不存在' : response.status === 403 ? '无权查看该学生的词汇数据' : '词汇数据暂时不可用，请重试'
        return
      }
      if (typeof body.data.studentId !== 'string' || body.data.studentId.toLowerCase() !== id.toLowerCase()) throw new Error('Invalid overview owner.')
      overview.value = body.data as VocabularyOverview
    } catch {
      if (current()) overviewError.value = '词汇数据暂时不可用，请重试'
    } finally {
      if (current()) overviewLoading.value = false
    }
  }
  const refresh = loadOverview
  watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { overview, overviewError, overviewLoading, hasEnglish,
    isLoggedIn, selectedStudent, loadOverview, refresh }
}
