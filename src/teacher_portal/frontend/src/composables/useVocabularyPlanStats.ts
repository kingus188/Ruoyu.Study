import { ref, watch, onUnmounted, type Ref } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { VocabularyPlanStats } from '@/types/vocabularyPlanStats'

export class VocabularyPlanStatsError extends Error {
  constructor(public readonly status: number) { super('Statistics unavailable.') }
}

export async function fetchVocabularyPlanStats(studentId: string, planIds: string[], signal?: AbortSignal): Promise<VocabularyPlanStats[]> {
  if (!planIds.length) return []
  const { apiFetch } = useAuth()
  const response = await apiFetch(`/api/admin/vocabulary/plans/stats?studentId=${encodeURIComponent(studentId)}`, {
    method: 'POST', signal, body: JSON.stringify({ planIds, tzOffsetMinutes: -new Date().getTimezoneOffset() }),
  })
  const body = await response.json()
  if (response.status !== 200 || body?.success !== true || !Array.isArray(body.data)) throw new VocabularyPlanStatsError(response.status)
  const seen = new Set<string>()
  for (const row of body.data as VocabularyPlanStats[]) {
    if (!row || typeof row.planId !== 'string' || !planIds.some(id => id.toLowerCase() === row.planId.toLowerCase()) || seen.has(row.planId.toLowerCase()) ||
        (row.missing !== true && (row.missing !== false || typeof row.studentId !== 'string' || row.studentId.toLowerCase() !== studentId.toLowerCase()))) throw new Error('Invalid statistics owner.')
    seen.add(row.planId.toLowerCase())
  }
  if (seen.size !== new Set(planIds.map(id => id.toLowerCase())).size) throw new Error('Incomplete statistics.')
  return body.data as VocabularyPlanStats[]
}

export function useVocabularyPlanStats(planId: Ref<string | null | undefined>, enabled: Ref<boolean>) {
  const { isLoggedIn, selectedStudent } = useAuth()
  const stats = ref<VocabularyPlanStats | null>(null)
  const error = ref('')
  const loading = ref(false)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false
  const reset = () => { generation++; controller?.abort(); controller = null; stats.value = null; error.value = ''; loading.value = false }
  const refresh = async () => {
    const id = planId.value
    const student = selectedStudent.value?.id
    if (!enabled.value || !isLoggedIn.value || !id || !student || disposed) return
    controller?.abort(); controller = new AbortController()
    const signal = controller.signal
    const epoch = ++generation
    const current = () => !disposed && !signal.aborted && epoch === generation && enabled.value && isLoggedIn.value && selectedStudent.value?.id === student && planId.value === id
    error.value = ''; loading.value = true
    try {
      const rows = await fetchVocabularyPlanStats(student, [id], signal)
      if (current()) stats.value = rows[0]
    } catch (failure) {
      if (current()) {
        if (failure instanceof VocabularyPlanStatsError && [403, 404].includes(failure.status)) stats.value = null
        error.value = failure instanceof VocabularyPlanStatsError && failure.status === 404 ? '计划不存在' : failure instanceof VocabularyPlanStatsError && failure.status === 403 ? '无权查看该计划统计' : '统计暂不可用，请重试'
      }
    }
    finally { if (current()) loading.value = false }
  }
  watch(() => [planId.value, enabled.value, selectedStudent.value?.id, isLoggedIn.value], () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { stats, error, loading, refresh, reset }
}
