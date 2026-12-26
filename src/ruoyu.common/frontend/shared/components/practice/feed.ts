import { ref, computed, inject, provide, watch, onBeforeUnmount, type InjectionKey, type Ref } from 'vue'
import { changed, request, filters, type Fetcher, type Summary } from './practice'

/** `failed` also covers a refresh that fails after a good read; nothing is known about the rows until one succeeds. */
export type FeedState = 'loading' | 'ready' | 'failed'
const key: InjectionKey<{ rows: Ref<Summary[]>; state: Ref<FeedState> }> = Symbol('practice-feed')
export function providePractice(student: () => string | undefined, fetcher: Fetcher, teacher = false) {
  const rows = ref<Summary[]>([])
  const state = ref<FeedState>('loading')
  provide(key, { rows, state })
  let sequence = 0
  async function refresh() {
    const studentId = student(),
      turn = ++sequence
    if (!studentId) return
    try {
      const data = await request<Summary[]>({ studentId, fetcher, teacher }, 'tasks')
      if (turn === sequence && studentId === student()) {
        rows.value = Array.isArray(data) ? data : []
        state.value = 'ready'
      }
    } catch {
      if (turn === sequence) {
        rows.value = []
        state.value = 'failed'
      }
    }
  }
  watch(
    student,
    (id) => {
      rows.value = []
      // Without a student nothing is on its way, so the lists show their empty state.
      state.value = id ? 'loading' : 'ready'
      if (!id) filters.clear()
      void refresh()
    },
    { immediate: true, flush: 'sync' },
  )
  window.addEventListener('practice-change', refresh)
  window.addEventListener('focus', refresh)
  const timer = setInterval(() => {
    if (!document.hidden) void refresh()
  }, 60000)
  onBeforeUnmount(() => {
    sequence++
    clearInterval(timer)
    window.removeEventListener('practice-change', refresh)
    window.removeEventListener('focus', refresh)
  })
  return computed(() => rows.value.filter((r) => r.todo).length)
}
export function usePractice(student: () => string | undefined) {
  const { rows, state } = inject(key, () => ({ rows: ref<Summary[]>([]), state: ref<FeedState>('ready') }), true)
  const type = ref('all')
  const only = computed(() => type.value === 'practice')
  const active = computed(() => (type.value === 'ordinary' ? [] : rows.value))
  // A refresh can move the card to another group while its dialog is still open.
  const practiceId = ref('')
  watch(student, () => { practiceId.value = '' }, { flush: 'sync' })
  function closePractice() {
    practiceId.value = ''
    changed()
  }
  return { type, only, active, state, practiceId, closePractice }
}
