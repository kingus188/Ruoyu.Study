import { ref, computed, watch, onUnmounted, type Ref } from 'vue'
import { useAuth } from '@/composables/useAuth'

/**
 * One class roster read (every managed student). A failed refresh keeps the last successful rows and
 * says so; logout, losing English or leaving the module cancels and clears. Generations reject late
 * responses even from transports that ignore abort.
 */
export function useDailyRoster<Row extends { studentId: string }>(path: string, active: Ref<boolean>, { reportPartial = true } = {}) {
  const { apiFetch, isLoggedIn, teacherSubjects } = useAuth()
  const rows = ref<Row[] | null>(null) as Ref<Row[] | null>
  const error = ref('')
  const loading = ref(false)
  const hasEnglish = computed(() => teacherSubjects.value.includes(3))
  const enabled = computed(() => active.value && isLoggedIn.value && hasEnglish.value)
  let controller: AbortController | null = null
  let generation = 0
  let disposed = false

  const reset = () => {
    generation++
    controller?.abort()
    rows.value = null
    error.value = ''
    loading.value = false
  }
  const load = async () => {
    if (!enabled.value || disposed) return
    controller?.abort()
    const request = new AbortController()
    controller = request
    const epoch = ++generation
    const current = () => !disposed && !request.signal.aborted && enabled.value && generation === epoch
    loading.value = true
    error.value = ''
    try {
      const response = await apiFetch(path, { signal: request.signal })
      const body = await response.json()
      if (!current()) return
      if (response.status !== 200 || body?.success !== true || !Array.isArray(body.data?.students)) {
        if (response.status === 403) rows.value = null
        error.value = response.status === 403 ? '需要英语学科授权才能查看日常' : '日常数据暂时不可用，请重试'
        return
      }
      rows.value = body.data.students as Row[]
      if (reportPartial && body.data.unavailableCount > 0) error.value = '部分日常数据暂时无法读取，已显示可读取的记录'
    } catch {
      if (current()) error.value = '日常数据暂时不可用，请重试'
    } finally {
      if (current()) loading.value = false
    }
  }
  watch(enabled, value => { reset(); if (value) void load() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { rows, error, loading, hasEnglish, load }
}
