import { computed, ref, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import { useHomework, type HomeworkView } from './useHomework'
import type { VocabularyPlanStats } from '../types/vocabularyStats'

export function useHomeworkList() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const { fetchHomeworkList } = useHomework()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const allItems = ref<HomeworkView[]>([]), planStats = ref<Record<string, VocabularyPlanStats>>({})
  const isLoading = ref(false), statsLoading = ref(false), listError = ref(''), statsError = ref('')
  const selectedStatus = ref(0), currentPage = ref(1), pageSize = ref(20), totalCount = ref(0), totalPages = ref(0)
  let sequence = 0, statsSequence = 0, disposed = false
  let listController: AbortController | null = null, statsController: AbortController | null = null
  const current = (id: string, seq: number) => !disposed && id === studentId.value && seq === sequence
  async function loadStats() {
    statsController?.abort()
    const id = studentId.value, seq = sequence, statsSeq = ++statsSequence
    const ids = [...new Set(allItems.value.filter(item => item.homeworkType === 'VocabularyPlan' && item.planId).map(item => item.planId!))]
    statsError.value = ''; statsLoading.value = false
    if (!id || !ids.length) { planStats.value = {}; return }
    const controller = new AbortController(); statsController = controller; statsLoading.value = true
    try {
      const response = await apiFetch(`/api/vocabulary/plans/stats?studentId=${encodeURIComponent(id)}`, {
        method: 'POST', signal: controller.signal,
        body: JSON.stringify({ planIds: ids, tzOffsetMinutes: -new Date().getTimezoneOffset() })
      })
      const result = await response.json()
      if (!response.ok || result.success !== true || !Array.isArray(result.data)) throw new Error('Statistics unavailable')
      if (current(id, seq) && statsSeq === statsSequence && !controller.signal.aborted)
        planStats.value = Object.fromEntries((result.data as VocabularyPlanStats[]).map(item => [item.planId, item]))
    } catch {
      if (current(id, seq) && statsSeq === statsSequence && !controller.signal.aborted) statsError.value = '词汇进度暂时不可用，请重试；已显示的进度未刷新'
    } finally { if (current(id, seq) && statsSeq === statsSequence) statsLoading.value = false }
  }
  async function loadList() {
    listController?.abort(); statsController?.abort()
    const id = studentId.value, seq = ++sequence
    isLoading.value = false; statsLoading.value = false; listError.value = ''; statsError.value = ''
    allItems.value = []; planStats.value = {}
    if (!id) return
    const controller = new AbortController(); listController = controller; isLoading.value = true
    try {
      const result = await fetchHomeworkList({ status: selectedStatus.value, page: currentPage.value, size: pageSize.value }, controller.signal)
      if (!current(id, seq) || controller.signal.aborted) return
      if (!result.success || !result.data) throw new Error('Homework unavailable')
      allItems.value = result.data.items
      totalCount.value = result.data.pageMeta.totalCount; totalPages.value = result.data.pageMeta.totalPages
      await loadStats()
    } catch {
      if (current(id, seq) && !controller.signal.aborted) listError.value = '获取作业列表失败，请重试'
    } finally { if (current(id, seq)) isLoading.value = false }
  }
  const setStatus = (status: number) => { selectedStatus.value = status; currentPage.value = 1; void loadList() }
  const goToPage = (page: number) => { if (page >= 1 && page <= totalPages.value) { currentPage.value = page; void loadList() } }
  function reset() {
    sequence++; statsSequence++; listController?.abort(); statsController?.abort()
    allItems.value = []; planStats.value = {}; isLoading.value = false; statsLoading.value = false
    currentPage.value = 1; selectedStatus.value = 0; totalCount.value = 0; totalPages.value = 0
    listError.value = ''; statsError.value = ''
  }
  watch(studentId, () => { reset(); void loadList() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, allItems, planStats, isLoading, statsLoading, listError, statsError, selectedStatus, currentPage, pageSize, totalCount, totalPages, loadList, loadStats, setStatus, goToPage }
}
