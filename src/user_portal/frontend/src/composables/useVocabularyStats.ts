import { computed, ref, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyOverview, VocabularyErrorProne } from '../types/vocabularyStats'

export function useVocabularyStats() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const overview = ref<VocabularyOverview | null>(null), errorProne = ref<VocabularyErrorProne | null>(null)
  const overviewError = ref(''), errorProneError = ref('')
  const overviewLoading = ref(false), errorProneLoading = ref(false)
  const failedPage = ref<number>()
  let generation = 0, pageRequest = 0, disposed = false
  let overviewRequest: AbortController | null = null, listRequest: AbortController | null = null
  const current = (epoch: number, id: string) => !disposed && epoch === generation && studentId.value === id
  async function request<T>(path: string, controller: AbortController): Promise<T> {
    const response = await apiFetch('/api/vocabulary/' + path, { signal: controller.signal })
    const result = await response.json()
    if (!response.ok || result.success !== true || !result.data) throw new Error('Statistics unavailable')
    return result.data as T
  }
  async function loadOverview() {
    overviewRequest?.abort()
    const id = studentId.value, epoch = generation
    if (!id) return
    const controller = new AbortController(); overviewRequest = controller
    overviewLoading.value = true; overviewError.value = ''
    try {
      const data = await request<VocabularyOverview>(`students/${encodeURIComponent(id)}/overview?tzOffsetMinutes=${480}`, controller)
      if (current(epoch, id) && overviewRequest === controller && !controller.signal.aborted) overview.value = data
    } catch {
      if (current(epoch, id) && overviewRequest === controller && !controller.signal.aborted) overviewError.value = overview.value ? '词汇概览暂时不可用，请重试；已显示的数据未刷新' : '词汇概览暂时不可用，请重试'
    } finally { if (current(epoch, id) && overviewRequest === controller) overviewLoading.value = false }
  }
  async function loadPage(page = errorProne.value?.page ?? 1) {
    listRequest?.abort()
    const id = studentId.value, epoch = generation, sequence = ++pageRequest
    if (!id || page < 1) return
    const controller = new AbortController(); listRequest = controller
    errorProneLoading.value = true; errorProneError.value = ''; failedPage.value = undefined
    try {
      const data = await request<VocabularyErrorProne>(`students/${encodeURIComponent(id)}/error-prone?page=${page}&size=20`, controller)
      if (current(epoch, id) && sequence === pageRequest && !controller.signal.aborted) errorProne.value = data
    } catch {
      if (current(epoch, id) && sequence === pageRequest && !controller.signal.aborted) {
        failedPage.value = page
        errorProneError.value = errorProne.value ? '易错词统计暂时不可用，请重试；已显示的数据未刷新' : '易错词统计暂时不可用，请重试'
      }
    } finally { if (current(epoch, id) && sequence === pageRequest) errorProneLoading.value = false }
  }
  const reload = () => Promise.all([loadOverview(), loadPage()])
  function reset() {
    failedPage.value = undefined
    generation++; pageRequest++; overviewRequest?.abort(); listRequest?.abort()
    overview.value = null; errorProne.value = null; overviewError.value = ''; errorProneError.value = ''
    overviewLoading.value = false; errorProneLoading.value = false
  }
  watch(studentId, () => { reset(); void reload() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, overview, errorProne, overviewLoading, errorProneLoading, overviewError, errorProneError, failedPage, reload, loadOverview, loadPage }
}
