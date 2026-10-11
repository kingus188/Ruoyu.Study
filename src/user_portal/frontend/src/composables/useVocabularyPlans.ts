import { ref, computed, watch, onUnmounted } from 'vue'
import { useAuth } from './useAuth'
import type { VocabularyBook, VocabularyUnit, VocabularyPlans } from '../types/vocabulary'

class VocabularyError extends Error {
  constructor(public status: number) { super('Vocabulary request failed') }
}

export function useVocabularyPlans() {
  const { isLoggedIn, selectedStudent, apiFetch } = useAuth()
  const books = ref<VocabularyBook[]>([])
  const units = ref<VocabularyUnit[]>([])
  const plans = ref<VocabularyPlans>({ active: null, latestFinished: null })
  const loading = ref(false)
  const saving = ref(false)
  const unitsLoading = ref(false)
  const unitsReady = ref(false)
  const error = ref('')
  const notice = ref('')
  const bookId = ref('')
  const unitIds = ref<string[]>([])
  const dailyNewWords = ref(20)
  const category = ref('')
  const educationLevel = ref('')
  const grade = ref('')
  const ready = ref(false)
  let generation = 0
  let unitsGeneration = 0
  let disposed = false
  const requests = new Set<AbortController>()
  let unitsController: AbortController | null = null
  const studentId = computed(() => isLoggedIn.value ? selectedStudent.value?.id ?? '' : '')
  const teacherControlled = computed(() => plans.value.active?.controller === 'Teacher')
  const filteredBooks = computed(() => books.value.filter(book =>
    (!category.value || book.category === category.value) &&
    (!educationLevel.value || book.educationLevel === educationLevel.value) &&
    (!grade.value || book.grade === grade.value)))
  const values = (field: 'category' | 'educationLevel' | 'grade') =>
    [...new Set(books.value.map(book => book[field]).filter((value): value is string => !!value))]
  const current = (epoch: number, id: string) => !disposed && epoch === generation && studentId.value === id

  async function request<T>(path: string, controller: AbortController, method = 'GET', body?: object): Promise<T> {
    const response = await apiFetch('/api/vocabulary/' + path, {
      signal: controller.signal, method, ...(body ? { body: JSON.stringify(body) } : {})
    })
    if (!response.ok) throw new VocabularyError(response.status)
    const json = await response.json()
    if (!json || json.success !== true || !Object.prototype.hasOwnProperty.call(json, 'data')) throw new VocabularyError(503)
    return json.data as T
  }
  const message = (failure: unknown) => failure instanceof VocabularyError ? (
    failure.status === 403 ? '无权访问或修改该计划，请刷新或联系老师' :
    failure.status === 404 ? '词书、单元或计划不存在，请重新选择' :
    failure.status === 422 ? '词书已停用，请重新选书' :
    failure.status === 400 ? '计划参数或范围无效，请检查后重试' :
    '词汇服务暂时不可用，请重试') : '词汇服务暂时不可用，请重试'

  async function loadUnits() {
    unitsController?.abort()
    const unitEpoch = ++unitsGeneration
    const epoch = generation, id = studentId.value, selectedBook = bookId.value
    units.value = []
    unitsLoading.value = false
    unitsReady.value = false
    if (!id || !selectedBook) return
    const controller = new AbortController()
    unitsController = controller
    requests.add(controller)
    unitsLoading.value = true
    try {
      const data = await request<{ units: VocabularyUnit[] }>(
        `catalog/books/${encodeURIComponent(selectedBook)}/units?studentId=${encodeURIComponent(id)}`, controller)
      if (!current(epoch, id) || unitEpoch !== unitsGeneration || controller.signal.aborted) return
      if (!Array.isArray(data.units)) throw new VocabularyError(503)
      units.value = data.units
      unitsReady.value = true
    } catch (failure) {
      if (current(epoch, id) && unitEpoch === unitsGeneration && !controller.signal.aborted) error.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id) && unitEpoch === unitsGeneration) unitsLoading.value = false
    }
  }

  async function reload() {
    if (!studentId.value || loading.value || saving.value) return
    const epoch = generation, id = studentId.value
    const controller = new AbortController()
    requests.add(controller)
    loading.value = true
    ready.value = false
    error.value = ''
    try {
      const [catalog, state] = await Promise.all([
        request<{ books: VocabularyBook[] }>(`catalog/books?studentId=${encodeURIComponent(id)}`, controller),
        request<VocabularyPlans>(`students/${encodeURIComponent(id)}/plan`, controller)
      ])
      if (!current(epoch, id) || controller.signal.aborted) return
      if (!Array.isArray(catalog.books) || !state || !Object.prototype.hasOwnProperty.call(state, 'active') || !Object.prototype.hasOwnProperty.call(state, 'latestFinished'))
        throw new VocabularyError(503)
      books.value = catalog.books
      plans.value = state
      bookId.value = state.active?.bookId ?? ''
      unitIds.value = [...(state.active?.unitIds ?? [])]
      dailyNewWords.value = state.active?.dailyNewWords ?? 20
      ready.value = true
      await loadUnits()
    } catch (failure) {
      if (current(epoch, id) && !controller.signal.aborted) error.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id)) loading.value = false
    }
  }

  async function selectBook(id: string) {
    if (saving.value || loading.value || teacherControlled.value) return
    bookId.value = id
    unitIds.value = []
    error.value = ''
    await loadUnits()
  }

  async function mutate(end = false) {
    if (!studentId.value || saving.value || loading.value || unitsLoading.value || !ready.value || (!end && !teacherControlled.value && !unitsReady.value)) return
    const active = plans.value.active
    if (teacherControlled.value && (end || dailyNewWords.value <= active!.dailyNewWords)) {
      error.value = '老师控制的计划只能提高每日新词数量'; return
    }
    if (!end && (!bookId.value || !Number.isInteger(dailyNewWords.value) || dailyNewWords.value < 1 || dailyNewWords.value > 200)) {
      error.value = '请选择词书，每日新词数量须为 1–200 的整数'; return
    }
    const epoch = generation, id = studentId.value
    const controller = new AbortController()
    requests.add(controller)
    saving.value = true
    error.value = ''
    notice.value = ''
    let refresh = false
    try {
      const path = active ? `plans/${encodeURIComponent(active.id)}${end ? '/end' : ''}?studentId=${encodeURIComponent(id)}` :
        `students/${encodeURIComponent(id)}/plans`
      const body = end ? {} : teacherControlled.value ? { version: active!.version, dailyNewWords: dailyNewWords.value } : {
        ...(active ? { version: active.version } : {}), bookId: bookId.value,
        unitIds: [...unitIds.value], dailyNewWords: dailyNewWords.value
      }
      await request(path, controller, active && !end ? 'PUT' : 'POST', body)
      if (!current(epoch, id) || controller.signal.aborted) return
      notice.value = end ? '计划已结束' : active ? '计划已更新' : '计划已创建'
      refresh = true
    } catch (failure) {
      if (!current(epoch, id) || controller.signal.aborted) return
      if (failure instanceof VocabularyError && failure.status === 409) {
        notice.value = '计划已变化，已重新读取；请核对后再操作'
        refresh = true
      } else error.value = message(failure)
    } finally {
      requests.delete(controller)
      if (current(epoch, id)) saving.value = false
    }
    if (refresh && current(epoch, id)) await reload()
  }

  function reset() {
    generation++
    unitsGeneration++
    requests.forEach(controller => controller.abort())
    requests.clear()
    plans.value = { active: null, latestFinished: null }
    books.value = []; units.value = []; bookId.value = ''; unitIds.value = []
    dailyNewWords.value = 20; category.value = ''; educationLevel.value = ''; grade.value = ''
    loading.value = false; saving.value = false; unitsLoading.value = false; unitsReady.value = false; ready.value = false
    error.value = ''; notice.value = ''
  }
  watch(studentId, () => { reset(); void reload() }, { immediate: true, flush: 'sync' })
  onUnmounted(() => { disposed = true; reset() })
  return { studentId, books, units, plans, loading, saving, unitsLoading, unitsReady, ready, error, notice,
    bookId, unitIds, dailyNewWords, category, educationLevel, grade, teacherControlled, filteredBooks,
    values, reload, selectBook, save: () => mutate(), end: () => mutate(true) }
}
