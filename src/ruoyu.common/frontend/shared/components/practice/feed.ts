import { ref, computed, inject, provide, watch, onBeforeUnmount, type InjectionKey, type Ref } from 'vue'
import { changed, request, filters, type Fetcher, type Summary } from './practice'

const key: InjectionKey<Ref<Summary[]>> = Symbol('practice-feed')
export function providePractice(student: () => string | undefined, fetcher: Fetcher, teacher = false) {
  const rows = ref<Summary[]>([])
  provide(key, rows)
  let sequence = 0
  async function refresh() {
    const studentId = student(),
      turn = ++sequence
    if (!studentId) return
    try {
      const data = await request<Summary[]>({ studentId, fetcher, teacher }, 'tasks')
      if (turn === sequence && studentId === student()) rows.value = Array.isArray(data) ? data : []
    } catch {
      if (turn === sequence) rows.value = []
    }
  }
  watch(
    student,
    (id) => {
      rows.value = []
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
  const rows = inject(key) ?? ref<Summary[]>([])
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
  return { type, only, active, practiceId, closePractice }
}
