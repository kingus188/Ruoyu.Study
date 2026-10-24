import { computed, ref, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import { isoDate, monthRange, weekRange, type VocabularyCheckIns } from '../types/vocabularyCheckIns'

/**
 * Read-only check-in calendar: this week for the summary strip and one month for the expanded calendar.
 * Every request belongs to the current student and its own sequence; switching students, logging out,
 * reloading or unmounting aborts it and late answers are ignored.
 */
export function useVocabularyCheckIns() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const week = ref<VocabularyCheckIns | null>(null), month = ref<VocabularyCheckIns | null>(null)
  const monthKey = ref('')
  const weekError = ref(''), monthError = ref('')
  const weekLoading = ref(false), monthLoading = ref(false)
  let generation = 0, weekSequence = 0, monthSequence = 0, disposed = false
  let weekRequest: AbortController | null = null, monthRequest: AbortController | null = null

  async function fetchRange(id: string, from: string, to: string, signal: AbortSignal) {
    const query = `from=${from}&to=${to}&tzOffsetMinutes=${-new Date().getTimezoneOffset()}`
    const response = await apiFetch(`/api/vocabulary/students/${encodeURIComponent(id)}/check-ins?${query}`, { signal })
    const result = await response.json()
    if (!response.ok || result?.success !== true || !result.data || !Array.isArray(result.data.days)) throw new Error('Check-ins unavailable')
    return result.data as VocabularyCheckIns
  }

  async function loadWeek() {
    weekRequest?.abort()
    const id = studentId.value, epoch = generation, sequence = ++weekSequence
    if (!id) return
    const controller = new AbortController(); weekRequest = controller
    const valid = () => !disposed && epoch === generation && sequence === weekSequence && studentId.value === id && !controller.signal.aborted
    weekLoading.value = true; weekError.value = ''
    try {
      const { from, to } = weekRange(isoDate(new Date()))
      const data = await fetchRange(id, from, to, controller.signal)
      if (valid()) week.value = data
    } catch {
      if (valid()) weekError.value = '打卡记录暂时不可用，请重试'
    } finally { if (!disposed && epoch === generation && sequence === weekSequence) weekLoading.value = false }
  }

  /** Loads one month (yyyy-MM); defaults to the month shown or the current month. */
  async function loadMonth(key = monthKey.value || isoDate(new Date()).slice(0, 7)) {
    monthRequest?.abort()
    const id = studentId.value, epoch = generation, sequence = ++monthSequence
    monthKey.value = key
    if (!id) return
    const controller = new AbortController(); monthRequest = controller
    const valid = () => !disposed && epoch === generation && sequence === monthSequence && studentId.value === id && !controller.signal.aborted
    monthLoading.value = true; monthError.value = ''
    try {
      const { from, to } = monthRange(key)
      const data = await fetchRange(id, from, to, controller.signal)
      if (valid()) month.value = data
    } catch {
      if (valid()) monthError.value = '打卡日历暂时不可用，请重试'
    } finally { if (!disposed && epoch === generation && sequence === monthSequence) monthLoading.value = false }
  }

  /** Refreshes the strip and, when a month was opened, that month (for example after a check-in). */
  const refresh = () => Promise.all([loadWeek(), ...(monthKey.value ? [loadMonth()] : [])])

  function reset() {
    generation++; weekRequest?.abort(); monthRequest?.abort()
    week.value = null; month.value = null; monthKey.value = ''
    weekError.value = ''; monthError.value = ''; weekLoading.value = false; monthLoading.value = false
  }
  watch(studentId, () => { reset(); void loadWeek() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, week, month, monthKey, weekError, monthError, weekLoading, monthLoading, loadWeek, loadMonth, refresh }
}
