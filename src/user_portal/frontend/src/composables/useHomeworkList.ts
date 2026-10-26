import { computed, ref, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import { useHomework, type CalendarViewModel, type HomeworkDetailView, type HomeworkView } from './useHomework'
import type { VocabularyPlanStats } from '../types/vocabularyStats'
import { homeworkDateBounds, homeworkRangeError, recentHomeworkRange } from '../utils/homeworkDates'

export function useHomeworkList() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const { fetchHomeworkList, fetchHomeworkDetail, fetchCalendar } = useHomework()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const allItems = ref<HomeworkView[]>([]), planStats = ref<Record<string, VocabularyPlanStats>>({})
  // Card extras the list response does not carry: check-in calendars and submitted/reviewed details.
  const calendars = ref<Record<string, CalendarViewModel>>({}), details = ref<Record<string, HomeworkDetailView>>({})
  const isLoading = ref(false), statsLoading = ref(false), listError = ref(''), statsError = ref('')
  const selectedStatus = ref(0), currentPage = ref(1), pageSize = ref(20), totalCount = ref(0), totalPages = ref(0)
  const appliedRange = ref(recentHomeworkRange()), startDate = ref(appliedRange.value.start), endDate = ref(appliedRange.value.end)
  const rangeError = ref(''), statusCounts = ref<Record<number, number> | null>(null)
  let sequence = 0, statsSequence = 0, disposed = false
  let listController: AbortController | null = null, statsController: AbortController | null = null, extrasController: AbortController | null = null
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
  // Best effort: a failed calendar or detail only leaves that card without its extras.
  async function loadExtras() {
    extrasController?.abort()
    const id = studentId.value, seq = sequence
    if (!id) return
    const controller = new AbortController(); extrasController = controller
    const live = () => current(id, seq) && !controller.signal.aborted
    await Promise.allSettled(allItems.value.map(async item => {
      if (item.homeworkType === 'PeriodicCheckIn') {
        const result = await fetchCalendar(item.id, controller.signal)
        if (live() && result.success && result.data) calendars.value = { ...calendars.value, [item.id]: result.data }
      } else if (item.homeworkType === 'Normal' && item.status !== 1) {
        const result = await fetchHomeworkDetail(item.id, controller.signal)
        if (live() && result.success && result.data?.detail) details.value = { ...details.value, [item.id]: result.data.detail }
      }
    }))
  }
  async function loadList() {
    listController?.abort(); statsController?.abort(); extrasController?.abort()
    const id = studentId.value, seq = ++sequence
    isLoading.value = false; statsLoading.value = false; listError.value = ''; statsError.value = ''
    allItems.value = []; planStats.value = {}; calendars.value = {}; details.value = {}
    totalCount.value = 0; totalPages.value = 0; statusCounts.value = null
    if (!id) return
    const controller = new AbortController(); listController = controller; isLoading.value = true
    try {
      const result = await fetchHomeworkList({ status: selectedStatus.value,
        page: currentPage.value, size: pageSize.value, ...homeworkDateBounds(appliedRange.value) }, controller.signal)
      if (!current(id, seq) || controller.signal.aborted) return
      if (!result.success || !result.data) throw new Error('Homework unavailable')
      allItems.value = result.data.items
      totalCount.value = result.data.pageMeta.totalCount; totalPages.value = result.data.pageMeta.totalPages
      statusCounts.value = result.data.statusCounts ?? null
      if (currentPage.value > Math.max(1, totalPages.value)) {
        currentPage.value = Math.max(1, totalPages.value)
        await loadList(); return
      }
      void loadExtras()
      await loadStats()
    } catch {
      if (current(id, seq) && !controller.signal.aborted) listError.value = '获取作业列表失败，请重试'
    } finally { if (current(id, seq)) isLoading.value = false }
  }
  const setStatus = (status: number) => { selectedStatus.value = status; currentPage.value = 1; void loadList() }
  const goToPage = (page: number) => { if (page >= 1 && page <= totalPages.value) { currentPage.value = page; void loadList() } }
  function applyDates() {
    const range = { start: startDate.value, end: endDate.value }
    rangeError.value = homeworkRangeError(range)
    if (rangeError.value) return
    if (range.start === appliedRange.value.start && range.end === appliedRange.value.end) return
    appliedRange.value = range; currentPage.value = 1; void loadList()
  }
  function setRecent(days: number) {
    const range = recentHomeworkRange(days)
    startDate.value = range.start; endDate.value = range.end; applyDates()
  }
  function reset() {
    sequence++; statsSequence++; listController?.abort(); statsController?.abort(); extrasController?.abort()
    allItems.value = []; planStats.value = {}; calendars.value = {}; details.value = {}; isLoading.value = false; statsLoading.value = false
    currentPage.value = 1; selectedStatus.value = 0; totalCount.value = 0; totalPages.value = 0
    listError.value = ''; statsError.value = ''
    statusCounts.value = null; appliedRange.value = recentHomeworkRange()
    startDate.value = appliedRange.value.start; endDate.value = appliedRange.value.end; rangeError.value = ''
  }
  watch(studentId, () => { reset(); void loadList() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, allItems, planStats, calendars, details, isLoading, statsLoading, listError, statsError, selectedStatus, currentPage, pageSize, totalCount, totalPages, loadList, loadStats, setStatus, goToPage,
    appliedRange, startDate, endDate, rangeError, applyDates, setRecent, statusCounts }
}
