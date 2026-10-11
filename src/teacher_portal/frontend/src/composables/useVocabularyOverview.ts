import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import type { VocabStudentPlanPair } from '@/composables/useVocabulary'
import type { VocabularyOverview } from '@/types/vocabularyOverview'

/** Reads snapshots independently; generations reject even responses from transports that ignore abort. */
export function useVocabularyOverview() {
  const { apiFetch, isLoggedIn, selectedStudent, teacherSubjects } = useAuth()
  const overview = ref<VocabularyOverview | null>(null)
  const plans = ref<VocabStudentPlanPair | null>(null)
  const overviewError = ref('')
  const planError = ref('')
  const overviewLoading = ref(false)
  const planLoading = ref(false)
  const hasEnglish = computed(() => teacherSubjects.value.includes(3))
  const studentId = computed(() => isLoggedIn.value && hasEnglish.value ? selectedStudent.value?.id ?? null : null)
  const recentPlan = computed(() => plans.value?.latestFinished ?? null)
  const controllers = new Map<string, AbortController>()
  const generations = new Map<string, number>()
  let disposed = false

  const reset = () => {
    for (const controller of controllers.values()) controller.abort()
    controllers.clear()
    for (const key of ['overview', 'plan']) generations.set(key, (generations.get(key) ?? 0) + 1)
    overview.value = null
    plans.value = null
    overviewError.value = ''
    planError.value = ''
    overviewLoading.value = false
    planLoading.value = false
  }

  const read = async (kind: 'overview' | 'plan') => {
    const id = studentId.value
    if (!id || disposed) return
    const loading = kind === 'overview' ? overviewLoading : planLoading
    const error = kind === 'overview' ? overviewError : planError
    controllers.get(kind)?.abort()
    const controller = new AbortController()
    controllers.set(kind, controller)
    const generation = (generations.get(kind) ?? 0) + 1
    generations.set(kind, generation)
    const current = () => !disposed && !controller.signal.aborted && studentId.value === id && generations.get(kind) === generation
    loading.value = true
    error.value = ''
    try {
      const offset = -new Date().getTimezoneOffset()
      const suffix = kind === 'overview' ? `?tzOffsetMinutes=${offset}` : ''
      const response = await apiFetch(`/api/admin/vocabulary/students/${encodeURIComponent(id)}/${kind}${suffix}`, { signal: controller.signal })
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !body.data) {
        if (response.status === 403 || response.status === 404) {
          if (kind === 'overview') overview.value = null
          else plans.value = null
        }
        error.value = response.status === 404 ? '学生不存在' : response.status === 403 ? '无权查看该学生的词汇数据' : '词汇数据暂时不可用，请重试'
        return
      }
      if (kind === 'overview') {
        if (typeof body.data.studentId !== 'string' || body.data.studentId.toLowerCase() !== id.toLowerCase()) throw new Error('Invalid overview owner.')
        overview.value = body.data as VocabularyOverview
      } else {
        const pair = body.data as VocabStudentPlanPair
        if (!Object.prototype.hasOwnProperty.call(pair, 'active') || !Object.prototype.hasOwnProperty.call(pair, 'latestFinished') ||
            [pair.active, pair.latestFinished].some(plan => plan && (typeof plan.studentId !== 'string' || plan.studentId.toLowerCase() !== id.toLowerCase()))) throw new Error('Invalid plan owner.')
        plans.value = pair
      }
    } catch {
      if (current()) error.value = '词汇数据暂时不可用，请重试'
    } finally {
      if (current()) loading.value = false
    }
  }
  const loadOverview = () => read('overview')
  const loadPlan = () => read('plan')
  const refresh = () => Promise.all([loadOverview(), loadPlan()])
  watch(studentId, () => { reset(); void refresh() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { overview, plans, recentPlan, overviewError, planError, overviewLoading, planLoading, hasEnglish,
    isLoggedIn, selectedStudent, loadOverview, loadPlan, refresh }
}
